from pathlib import Path
import os, shutil, sys
if len(sys.argv) != 4:
    raise SystemExit("Uso: stage-tunnel.py CARPETA_STREAMING_ASSETS BINARIO_NODE BINARIO_CLOUDFLARED")
target = Path(sys.argv[1]) / "QuimeraTunnel"
target.mkdir(parents=True, exist_ok=True)
source = Path(__file__).resolve().parent.parent / "Assets/StreamingAssets/QuimeraTunnel"
for name in ("start-tunnel.js", "websocket-bridge.js"):
    if (source / name).resolve() != (target / name).resolve():
        shutil.copyfile(source / name, target / name)
for label, value in zip(("node", "cloudflared"), sys.argv[2:]):
    binary = Path(value)
    destination = target / (label + (".exe" if binary.suffix.lower() == ".exe" else ""))
    shutil.copyfile(binary, destination)
    destination.chmod(0o755)
