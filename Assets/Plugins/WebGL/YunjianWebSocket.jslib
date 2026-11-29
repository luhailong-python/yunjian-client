mergeInto(LibraryManager.library, {
  YunjianWS_Init: function (goNamePtr) {
    var goName = UTF8ToString(goNamePtr);
    if (!window.__yunjianWs) {
      window.__yunjianWs = {
        nextId: 1,
        sockets: {},
        goName: goName
      };
    } else {
      window.__yunjianWs.goName = goName;
    }
  },

  YunjianWS_Connect: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var state = window.__yunjianWs;
    var id = state.nextId++;

    function sendToUnity(method, payload) {
      try {
        SendMessage(state.goName, method, payload);
      } catch (e) {
        console.error('[YunjianWS] SendMessage failed:', method, e);
      }
    }

    // WeChat MiniGame runtime support (wx.connectSocket)
    if (typeof wx !== 'undefined' && typeof wx.connectSocket === 'function') {
      var task = wx.connectSocket({ url: url });
      state.sockets[id] = { kind: 'wx', sock: task };
      task.onOpen(function () {
        sendToUnity('OnJsWebSocketOpen', String(id));
      });
      task.onMessage(function (res) {
        var text = typeof res.data === 'string' ? res.data : '';
        sendToUnity('OnJsWebSocketMessage', id + '|' + text);
      });
      task.onError(function (err) {
        var msg = (err && err.errMsg) ? err.errMsg : 'wx socket error';
        sendToUnity('OnJsWebSocketError', id + '|' + msg);
      });
      task.onClose(function (res) {
        delete state.sockets[id];
        var reason = (res && res.reason) ? res.reason : 'closed';
        sendToUnity('OnJsWebSocketClose', id + '|' + reason);
      });
      return id;
    }

    // Standard Browser WebGL WebSocket
    try {
      var ws = new WebSocket(url);
      state.sockets[id] = { kind: 'browser', sock: ws };
      ws.onopen = function () {
        sendToUnity('OnJsWebSocketOpen', String(id));
      };
      ws.onmessage = function (ev) {
        var text = typeof ev.data === 'string' ? ev.data : '';
        sendToUnity('OnJsWebSocketMessage', id + '|' + text);
      };
      ws.onerror = function () {
        sendToUnity('OnJsWebSocketError', id + '|WebSocket error');
      };
      ws.onclose = function (ev) {
        delete state.sockets[id];
        sendToUnity('OnJsWebSocketClose', id + '|' + (ev.reason || ('code=' + ev.code)));
      };
    } catch (e) {
      sendToUnity('OnJsWebSocketError', id + '|' + String(e));
    }
    return id;
  },

  YunjianWS_Send: function (id, msgPtr) {
    var state = window.__yunjianWs;
    if (!state || !state.sockets[id]) return 0;
    var entry = state.sockets[id];
    var msg = UTF8ToString(msgPtr);
    try {
      if (entry.kind === 'wx') {
        entry.sock.send({ data: msg });
      } else if (entry.sock.readyState === 1) {
        entry.sock.send(msg);
      } else {
        return 0;
      }
      return 1;
    } catch (e) {
      console.error('[YunjianWS] send failed:', e);
      return 0;
    }
  },

  YunjianWS_Close: function (id) {
    var state = window.__yunjianWs;
    if (!state || !state.sockets[id]) return;
    var entry = state.sockets[id];
    delete state.sockets[id];
    try {
      if (entry.kind === 'wx') {
        entry.sock.close({});
      } else {
        entry.sock.close();
      }
    } catch (e) {
      // ignore close errors
    }
  }
});
