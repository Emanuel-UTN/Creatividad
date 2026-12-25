"""Quimera: one private room per ASGI process, no external storage."""
import asyncio
import os
import secrets
from pathlib import Path

keyfile = Path.home() / ".quimera-host"
owner = os.environ.get("QUIMERA_HOST_KEY") or (keyfile.read_text().strip() if keyfile.is_file() else "")
room = None


class Peer:
    def __init__(self, send):
        self.send = send
        self.lock = asyncio.Lock()
        self.closed = False

    async def write(self, text=None, code=1000):
        async with self.lock:
            if self.closed:
                return False
            try:
                if text is None:
                    self.closed = True
                    event = {"type": "websocket.close", "code": code}
                else:
                    event = {"type": "websocket.send", "text": text}
                await asyncio.wait_for(self.send(event), 4)
                return True
            except (OSError, RuntimeError, asyncio.TimeoutError):
                self.closed = True
                return False


class Room:
    def __init__(self, host):
        self.host = host
        self.key = secrets.token_urlsafe(18)
        self.guests = {}
        self.started = False


async def read(receive, limit=16384):
    event = await asyncio.wait_for(receive(), 110)
    text = event.get("text")
    if not text or len(text.encode()) > limit:
        return None
    return text


async def serve(peer, receive):
    global room
    hello = await asyncio.wait_for(read(receive, 128), 10)
    if not hello or not hello.isascii() or len(owner) < 24:
        return
    if hello.startswith("host:"):
        if not secrets.compare_digest(hello[5:], owner):
            return
        if room is not None:
            await peer.write("@busy")
            return
        current = room = Room(peer)
        try:
            if not await peer.write("@room " + current.key):
                return
            while True:
                data = await read(receive, 16386)
                if not data:
                    return
                if data == "ping":
                    continue
                if data == "lock":
                    current.started = True
                    continue
                if len(data) < 3 or data[0] not in "123" or data[1] != "|":
                    return
                guest = current.guests.get(int(data[0]))
                if guest:
                    payload = data[2:]
                    if payload == "@drop":
                        await guest.write(code=4001)
                    elif not payload.startswith("@"):
                        await guest.write(payload)
        finally:
            room = None
            for guest in list(current.guests.values()):
                await guest.write(code=4002)
        return

    current = room
    if not current or not secrets.compare_digest(hello, current.key):
        await peer.write("@invalid")
        return
    if current.started or len(current.guests) >= 3:
        await peer.write("@full")
        return
    slot = next(i for i in range(1, 4) if i not in current.guests)
    current.guests[slot] = peer
    prefix = str(slot) + "|"
    try:
        if not await current.host.write(prefix + "@open"):
            return
        while not peer.closed:
            data = await read(receive)
            if not data or data.startswith("@"):
                return
            if not await current.host.write(prefix + data):
                return
    finally:
        if room is current:
            await current.host.write(prefix + "@close")
        current.guests.pop(slot, None)


async def app(scope, receive, send):
    if scope["type"] == "lifespan":
        while True:
            event = await receive()
            if event["type"] == "lifespan.shutdown":
                await send({"type": "lifespan.shutdown.complete"})
                return
            await send({"type": "lifespan.startup.complete"})
    if scope["type"] == "http":
        await send({"type": "http.response.start", "status": 200 if len(owner) >= 24 else 503,
                    "headers": [(b"content-type", b"text/plain")]})
        await send({"type": "http.response.body", "body": b"Quimera online" if len(owner) >= 24 else b"Missing host key"})
        return
    await receive()
    if scope["path"] != "/play":
        await send({"type": "websocket.close", "code": 1008})
        return
    await send({"type": "websocket.accept"})
    peer = Peer(send)
    try:
        await serve(peer, receive)
    except (OSError, asyncio.TimeoutError):
        pass
    finally:
        await peer.write(code=1008)
