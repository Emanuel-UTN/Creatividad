mergeInto(LibraryManager.library, {
  QConnect: function(url, secret) {
    const roomKey = UTF8ToString(secret);
    let ws = new WebSocket(UTF8ToString(url));
    Module.quimeraSocket = ws; Module.quimeraMessages = [];
    ws.onopen = () => ws.send(roomKey);
    ws.onmessage = e => Module.quimeraMessages.push(e.data);
    ws.onclose = () => Module.quimeraMessages.push('@close');
    ws.onerror = () => Module.quimeraMessages.push('@error No se pudo conectar');
  },
  QPoll: function() {
    let q = Module.quimeraMessages;
    if (!q || !q.length) return 0;
    let s = q.shift(), n = lengthBytesUTF8(s) + 1, p = _malloc(n);
    stringToUTF8(s, p, n); return p;
  },
  QSend: function(message) { let w = Module.quimeraSocket; if(w && w.readyState === 1) w.send(UTF8ToString(message)); },
  QClose: function() { let w = Module.quimeraSocket; if(w) { w.onclose = null; w.close(); } Module.quimeraSocket = null; Module.quimeraMessages = []; }
});
