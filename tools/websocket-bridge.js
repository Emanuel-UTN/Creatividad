// Local WebSocket-to-TCP bridge for Quimera. Run with QUIMERA_SECRET set.
const http = require('http');
const net = require('net');
const crypto = require('crypto');
const secret = process.env.QUIMERA_SECRET;
if (!secret || secret.length < 12) throw new Error('Set QUIMERA_SECRET to at least 12 characters');
const port = Number(process.env.QUIMERA_BRIDGE_PORT || 27842);
const server = http.createServer((req, res) => { res.writeHead(404); res.end(); });
server.on('upgrade', (req, socket, head) => {
  const key = req.headers['sec-websocket-key'];
  if (req.url !== '/play' || req.headers.upgrade?.toLowerCase() !== 'websocket' || !key) return socket.destroy();
  const accept = crypto.createHash('sha1').update(key + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
  socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' + accept + '\r\n\r\n');
  let buffer = head, tcp = null, authenticated = false, incoming = Buffer.alloc(0);
  const timeout = setTimeout(() => socket.destroy(), 10000);
  function frame(payload, op = 1) {
    if (!socket.writable || payload.length > 16384) return;
    const h = payload.length < 126 ? Buffer.from([0x80 | op, payload.length]) : Buffer.from([0x80 | op, 126, payload.length >> 8, payload.length & 255]);
    socket.write(Buffer.concat([h, payload]));
  }
  function parse() {
    while (buffer.length >= 2) {
      const a = buffer[0], b = buffer[1]; let size = b & 127, off = 2;
      if (!(a & 128) || !(b & 128) || size === 127) return socket.destroy();
      if (size === 126) { if (buffer.length < 4) return; size = buffer.readUInt16BE(2); off = 4; }
      if (size > 16384) return socket.destroy();
      if (buffer.length < off + 4 + size) return;
      const mask = buffer.subarray(off, off + 4); off += 4;
      const data = Buffer.from(buffer.subarray(off, off + size)); buffer = buffer.subarray(off + size);
      for (let i = 0; i < data.length; i++) data[i] ^= mask[i % 4];
      const op = a & 15;
      if (op === 8) return socket.end();
      if (op === 9) { frame(data, 10); continue; }
      if (op !== 1) return socket.destroy();
      if (!authenticated) {
        if (process.env.QUIMERA_PROBE && data.toString() === process.env.QUIMERA_PROBE) {
          frame(Buffer.from('@ready'));
          return socket.end();
        }
        const supplied = Buffer.from(data.toString()); const expected = Buffer.from(secret);
        if (supplied.length !== expected.length || !crypto.timingSafeEqual(supplied, expected)) return socket.destroy();
        authenticated = true; clearTimeout(timeout); tcp = net.createConnection({host:'127.0.0.1', port:27841});
        tcp.on('connect', () => frame(Buffer.from('@open')));
        tcp.on('data', chunk => {
          incoming = Buffer.concat([incoming, chunk]);
          while (incoming.length >= 4) {
            const n = incoming.readUInt32BE(0);
            if (!n || n > 16384) return tcp.destroy();
            if (incoming.length < n + 4) break;
            frame(incoming.subarray(4, n + 4)); incoming = incoming.subarray(n + 4);
          }
        });
        tcp.on('error', () => socket.destroy()); tcp.on('close', () => socket.destroy());
      } else {
        if (!tcp) return socket.destroy();
        const h = Buffer.alloc(4); h.writeUInt32BE(data.length); tcp.write(Buffer.concat([h, data]));
      }
    }
  }
  socket.on('data', chunk => { buffer = Buffer.concat([buffer, chunk]); parse(); });
  socket.on('close', () => { clearTimeout(timeout); if (tcp) tcp.destroy(); });
  socket.on('error', () => { if (tcp) tcp.destroy(); });
  if (buffer.length) parse();
});
server.listen(port, '127.0.0.1');
