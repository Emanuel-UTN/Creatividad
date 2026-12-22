# Cooperativo web de Quimera

El anfitrión crea la sala desde la aplicación de escritorio. En esa misma computadora, con Node.js y cloudflared instalados, ejecuta `node tools/start-tunnel.js`. El iniciador muestra la dirección temporal y la clave. Quien juegue desde un navegador abre la versión web, elige Cooperativo e ingresa esos dos datos. Los jugadores con la aplicación de escritorio también pueden unirse por LAN o por su VPN.

El túnel termina al cerrar el iniciador. El puente escucha solamente en la interfaz local y el túnel expone únicamente el servicio WebSocket. Compartí la clave con tu equipo.

Para publicar una versión, subí la compilación de Unity WebGL y los ZIP de escritorio. Completá `docs/version.json` con las direcciones públicas, `latest` y `minimum`. Publicá primero las compilaciones y después el manifiesto. El juego lee la versión mínima antes de entrar al cooperativo y presenta el botón Actualizar si encuentra una versión anterior. Si el manifiesto no está accesible, permite jugar por LAN.
