// Starts a temporary Cloudflare tunnel and local game bridge.
const { spawn } = require('child_process');
const { randomBytes } = require('crypto');
const path = require('path');
const secret = randomBytes(18).toString('base64url');
const bridge = spawn(process.execPath, [path.join(__dirname, 'websocket-bridge.js')], { env: { ...process.env, QUIMERA_SECRET: secret }, stdio: 'inherit' });
const tunnel = spawn(process.env.QUIMERA_CLOUDFLARED || 'cloudflared', ['tunnel', '--protocol', 'http2', '--url', 'http://127.0.0.1:27842'], { stdio: ['ignore', 'pipe', 'pipe'] });
console.log('Clave de la sala: ' + secret);
console.log('Esperando enlace temporal de Cloudflare...');
for (const stream of [tunnel.stdout, tunnel.stderr]) stream.on('data', chunk => { const text = chunk.toString(); const match = text.match(/https:\/\/[a-z0-9-]+\.trycloudflare\.com/); if (match) console.log('Enlace de la sala: ' + match[0]); });
tunnel.on('error', err => { console.error('No se pudo iniciar cloudflared:', err.message); bridge.kill(); process.exitCode = 1; });
tunnel.on('exit', code => { bridge.kill(); process.exitCode = code || 0; });
bridge.on('exit', code => { if (code) { console.error('El puente se cerró:', code); tunnel.kill(); process.exitCode = code; } });
process.on('SIGINT', () => { tunnel.kill(); bridge.kill(); });

process.stdin.resume();
process.stdin.on('end', () => { tunnel.kill(); bridge.kill(); });
