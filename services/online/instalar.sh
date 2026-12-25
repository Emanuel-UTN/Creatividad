#!/usr/bin/env bash
set -eu
cd "$HOME/quimera-online"
domain="${USER}.pythonanywhere.com"
if [ "${1:-}" = eu ]; then domain="${USER}.eu.pythonanywhere.com"; fi
python3 -m pip install --user --upgrade pythonanywhere
export PATH="$HOME/.local/bin:$PATH"
python3 -m venv "$HOME/.quimera-env"
"$HOME/.quimera-env/bin/python" -m pip install -r requirements.txt
"$HOME/.quimera-env/bin/python" setup_key.py
pa website create --domain "$domain" --command "$HOME/.quimera-env/bin/uvicorn --app-dir $HOME/quimera-online --uds \${DOMAIN_SOCKET} --workers 1 --ws-max-size 16386 main:app"
printf 'Dominio para el juego: %s\n' "$domain"
