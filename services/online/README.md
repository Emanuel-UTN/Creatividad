# Quimera en PythonAnywhere

Una sala por cuenta. El anfitrión ejecuta la partida y el servidor distribuye mensajes por WebSocket. Usá un único proceso ASGI. Si se reinicia o el anfitrión se desconecta, la sala se pierde. La clave cambia al crear otra.

## Instalación inicial

1. Usá una cuenta con espacio para una aplicación web. Si ya tenés un sitio en esa cuenta, no lo borres. Revisá el espacio disponible antes de continuar.
2. En Account → API token, generá el token de PythonAnywhere. Dejalo allí. El juego nunca lo pide.
3. En Files, subí quimera-online.zip a tu directorio de inicio. Abrí una consola Bash nueva en PythonAnywhere.
4. Ejecutá lo siguiente. Si tu cuenta está en Europa agregá un espacio y eu al final de la segunda línea.

```bash
cd ~ && unzip -o quimera-online.zip
bash quimera-online/instalar.sh
```

5. Guardá la clave privada de 32 caracteres que imprime el instalador. Para verla otra vez ejecutá `python3 ~/quimera-online/setup_key.py`. No la envíes a otros jugadores.
6. Abrí https://USUARIO.pythonanywhere.com o https://USUARIO.eu.pythonanywhere.com. Debería mostrar «Quimera online». Una prueba HTTP confirma el arranque, pero hace falta probar también una partida.
7. En Cooperativo → Crear sala online ingresá tu dominio y la clave privada. Elegí Abrir sala online y Copiar invitación. Solo se recuerda el dominio. Compartí la invitación por privado. Cualquier persona con esa invitación puede entrar hasta que comience la partida.
8. Los invitados usan la misma versión del juego, eligen Cooperativo → Pegar invitación → Unirse por Internet. Con dos a cuatro jugadores conectados, el anfitrión inicia la partida.

La invitación se pega dentro del juego. Abrirla en el navegador solo muestra el estado del servidor. La cuenta gratuita requiere renovación periódica. La compatibilidad de ASGI está en beta. No se incluyen credenciales en el ZIP.

Documentación oficial https://help.pythonanywhere.com/pages/ASGICommandLine

## Prueba local

En un entorno de Python 3.10 o superior con las dependencias de requirements.txt, ejecutá `python test_online.py`. Usa solo la interfaz local y una clave efímera.
