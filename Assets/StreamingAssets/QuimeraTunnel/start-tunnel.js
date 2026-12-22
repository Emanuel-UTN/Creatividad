// Starts a temporary Cloudflare tunnel and local game bridge.
const { spawn } = require('child_process');
const { randomBytes } = require('crypto');
const path = require('path');
const secret = randomBytes(18).toString('base64url');
const probe = randomBytes(16).toString('hex');
const bridge = spawn(process.execPath, [path.join(__dirname, 'websocket-bridge.js')], { env: { ...process.env, QUIMERA_SECRET: secret, QUIMERA_PROBE: probe }, stdio: 'inherit' });
const tunnel = spawn(process.env.QUIMERA_CLOUDFLARED || 'cloudflared', ['tunnel', '--protocol', 'http2', '--url', 'http://127.0.0.1:27842'], { stdio: ['ignore', 'pipe', 'pipe'] });
console.log('Clave de la sala: ' + secret);
console.log('Esperando enlace temporal de Cloudflare...');
let pendingLink = null;
let cloudflareOutput = '';
let stopped = false;
let socket, retry, watchdog;
function stop() {
  stopped = true;
  clearTimeout(retry);
  clearTimeout(watchdog);
  clearTimeout(deadline);
  socket?.close();
  tunnel.kill();
  bridge.kill();
  process.stdin.pause();
}
const deadline = setTimeout(() => {
  console.error(pendingLink ? 'El túnel no respondió por WebSocket. Volvé a crear la sala.' : 'Cloudflare no entregó un enlace. Volvé a crear la sala.');
  stop();
}, 90000);

// Verify the public route reaches this bridge without occupying a player slot.
function checkRoute() {
  if (stopped) return;
  const ws = socket = new WebSocket(pendingLink.replace('https:', 'wss:') + '/play');
  let done = false;
  function finish(ready) {
    if (done || stopped) return;
    done = true;
    clearTimeout(watchdog);
    ws.close();
    if (ready) {
      clearTimeout(deadline);
      console.log('Enlace de la sala: ' + pendingLink);
    } else retry = setTimeout(checkRoute, 2000);
  }
  watchdog = setTimeout(() => finish(false), 5000);
  ws.onopen = () => ws.send(probe);
  ws.onmessage = event => finish(event.data === '@ready');
  ws.onerror = ws.onclose = () => finish(false);
}
for (const stream of [tunnel.stdout, tunnel.stderr]) stream.on('data', chunk => {
  cloudflareOutput = (cloudflareOutput + chunk.toString()).slice(-8192);
  const match = cloudflareOutput.match(/https:\/\/[a-z0-9-]+\.trycloudflare\.com/);
  if (match && pendingLink === null) {
    pendingLink = match[0];
    retry = setTimeout(checkRoute, 3000);
  }
});
tunnel.on('error', () => { console.error('No se pudo iniciar cloudflared.'); stop(); });
tunnel.on('exit', stop);
bridge.on('exit', stop);
process.on('SIGINT', stop);
process.on('SIGTERM', stop);
if (process.env.QUIMERA_CLOUDFLARED) {
  process.stdin.resume();
  process.stdin.on('end', stop);
}
