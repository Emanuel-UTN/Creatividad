"""Local integration test. Uses loopback, an ephemeral key and no hosting account."""
import asyncio
import json
import socket
import uvicorn
import websockets
import main


async def test(url):
    async def connect(key):
        ws = await websockets.connect(url, proxy=None)
        await ws.send(key)
        return ws

    async def expect(ws, text):
        assert await asyncio.wait_for(ws.recv(), 3) == text

    bad = await connect("host:wrong")
    await asyncio.wait_for(bad.wait_closed(), 3)
    host = await connect("create")
    room = await host.recv()
    assert room.startswith("@room ") and len(room) == 30
    key = room[6:]
    second = await connect("create")
    other_key = (await second.recv())[6:]
    assert other_key != key
    other = await connect(other_key)
    await expect(second, "1|@open")
    await expect(await connect("create"), "@busy")
    await expect(await connect("bad"), "@invalid")
    clients = []
    for i in range(1,4):
        guest = await connect(key)
        clients.append(guest)
        await expect(host, f"{i}|@open")
        roster = json.dumps(dict(op="room", id=i, n=(2 << i)-1))
        await host.send(f"{i}|"+roster)
        await expect(guest, roster)
    await expect(await connect(key), "@full")
    await clients[1].close()
    await expect(host, "2|@close")
    clients[1] = await connect(key)
    await expect(host, "2|@open")
    await host.send("lock")
    for i, guest in enumerate(clients,1):
        await host.send(f'{i}|{{"op":"start","n":123}}')
        await expect(guest,'{"op":"start","n":123}')
        await guest.send('{"op":"loaded"}')
        await expect(host,str(i)+'|{"op":"loaded"}')
    for tick in range(60):
        for i, guest in enumerate(clients,1):
            pose = json.dumps(dict(op="pose", id=i, yaw=tick))
            await guest.send(pose)
            await expect(host,f"{i}|"+pose)
            for j in range(1,4):
                if i != j:
                    await host.send(f"{j}|"+pose)
                    await expect(clients[j-1],pose)
    await clients[0].send("@open")
    await expect(host, "1|@close")
    await expect(await connect(key), "@full")
    await host.close()
    for ws in clients:
        await asyncio.wait_for(ws.wait_closed(), 3)
    await other.send("still alive")
    await expect(second, "1|still alive")
    await second.close()
    await other.wait_closed()
    host = await connect("create")
    assert (await host.recv())[6:] != key
    await expect(await connect(key), "@invalid")
    await host.close()
    print("OK: isolated rooms, 4 players, capacity, rejoin, start, 180 poses, lock, cleanup and expired invite")


async def run():
    main.MAX_ROOMS = 2
    with socket.socket() as sock:
        sock.bind(("127.0.0.1",0))
        port = sock.getsockname()[1]
        server = uvicorn.Server(uvicorn.Config(main.app, log_level="error",ws="websockets-sansio"))
        task = asyncio.create_task(server.serve(sockets=[sock]))
        try:
            while not server.started:
                if task.done(): await task
                await asyncio.sleep(.02)
            await asyncio.wait_for(test(f"ws://127.0.0.1:{port}/play"), 20)
        finally:
            server.should_exit = True
            await task


if __name__ == "__main__":
    asyncio.run(run())
