"""Run once in your private PythonAnywhere console."""
from pathlib import Path
import secrets

path = Path.home() / ".quimera-host"
if not path.exists():
    with path.open("x") as file:
        path.chmod(0o600)
        file.write(secrets.token_urlsafe(24))
print("Clave privada del anfitrión. No la compartas con los jugadores.")
print(path.read_text().strip())
