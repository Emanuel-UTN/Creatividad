const net = require('node:net');
const { spawn } = require('node:child_process');
const assert = require('node:assert/strict');
const secret = 'clave-de-prueba-123';
let accepted = 0;
const tcp = net.createServer(socket => {
  accepted++;
  socket.on('data', data => { const n = data.readUInt32BE(); assert.equal(data.subarray(4,4+n).toString(), 'hola'); const reply = Buffer.from('respuesta'); const header = Buffer.alloc(4); header.writeUInt32BE(reply.length); socket.write(Buffer.concat([header,reply])); });
});
const bridge = spawn(process.execPath, [require('node:path').join(__dirname,'websocket-bridge.js')], {env:{...process.env, QUIMERA_SECRET:secret}});
const timer = setTimeout(() => {console.error('Timeout'); process.exit(1)},5000);
async function test() {
 await new Promise(resolve => tcp.listen(27841,'127.0.0.1',resolve));
 await new Promise(resolve => setTimeout(resolve,300));
 const wrong = new WebSocket('ws://127.0.0.1:27842/play');
 await new Promise((resolve,reject) => { wrong.onopen=()=>wrong.send('clave-incorrecta'); wrong.onclose=resolve; wrong.onerror=()=>{}; });
 assert.equal(accepted,0);
 const ws = new WebSocket('ws://127.0.0.1:27842/play');
 await new Promise((resolve,reject) => { ws.onopen=()=>ws.send(secret); ws.onerror=reject; ws.onmessage=e=>{ if(e.data==='@open') ws.send('hola'); else if(e.data==='respuesta') resolve(); else reject(new Error('Mensaje inesperado '+e.data)); }; });
 assert.equal(accepted,1); ws.close(); console.log('OK: clave incorrecta rechazada y mensajes transmitidos en ambos sentidos');
}
test().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>{ clearTimeout(timer); bridge.kill(); tcp.close(); });
