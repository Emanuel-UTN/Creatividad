# Quimera online v2

Cada jugador puede crear una sala desde Cooperativo → Crear sala online. Solo quienes tengan la invitación pueden unirse. La sala se cierra al desconectarse su anfitrión. Al empezar la partida se bloquean nuevos ingresos.

El servidor usa un proceso ASGI con ocho salas simultáneas como límite predeterminado, configurable mediante QUIMERA_MAX_ROOMS. Cada sala admite un anfitrión y hasta tres invitados. Cualquier cliente que conozca el servidor puede ocupar una sala. El límite real depende de la capacidad del alojamiento.

## Actualizar la instalación existente

Subí quimera-online-v2.zip al directorio de inicio de PythonAnywhere. Cuando no haya partidas activas, ejecutá en Bash

```bash
cd ~ && unzip -o quimera-online-v2.zip && pa website reload --domain matias111.pythonanywhere.com
```

Comprobá que la página muestre «Quimera online v2». Usá clientes actualizados. La clave antigua ya no interviene.

## Pruebas

Con las dependencias de requirements.txt instaladas, ejecutá `python test_online.py` en esta carpeta.
