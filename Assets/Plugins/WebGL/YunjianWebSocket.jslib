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

    // 统一识别国内全主流小游戏 / 快游戏宿主（微信 wx / 抖音 tt / 快手 ks / QQ qq / B站 bl / 支付宝 my / 厂商快游戏 qg）
    function findMiniGameHost() {
      var hosts = [
        { name: 'wx', obj: typeof wx !== 'undefined' ? wx : null },
        { name: 'tt', obj: typeof tt !== 'undefined' ? tt : null },
        { name: 'ks', obj: typeof ks !== 'undefined' ? ks : null },
        { name: 'qq', obj: typeof qq !== 'undefined' ? qq : null },
        { name: 'bl', obj: typeof bl !== 'undefined' ? bl : null },
        { name: 'my', obj: typeof my !== 'undefined' ? my : null },
        { name: 'qg', obj: typeof qg !== 'undefined' ? qg : null }
      ];
      for (var i = 0; i < hosts.length; i++) {
        if (hosts[i].obj && typeof hosts[i].obj.connectSocket === 'function') {
          return hosts[i];
        }
      }
      return null;
    }

    var mini = findMiniGameHost();
    if (mini) {
      try {
        var task = mini.obj.connectSocket({ url: url });
        state.sockets[id] = { kind: 'minigame', hostName: mini.name, sock: task };
        if (task && typeof task.onOpen === 'function') {
          task.onOpen(function () {
            sendToUnity('OnJsWebSocketOpen', String(id));
          });
          task.onMessage(function (res) {
            var text = (res && typeof res.data === 'string') ? res.data : '';
            sendToUnity('OnJsWebSocketMessage', id + '|' + text);
          });
          task.onError(function (err) {
            var msg = (err && err.errMsg) ? err.errMsg : (mini.name + ' socket error');
            sendToUnity('OnJsWebSocketError', id + '|' + msg);
          });
          task.onClose(function (res) {
            delete state.sockets[id];
            var reason = (res && res.reason) ? res.reason : 'closed';
            sendToUnity('OnJsWebSocketClose', id + '|' + reason);
          });
        }
        return id;
      } catch (e) {
        sendToUnity('OnJsWebSocketError', id + '|' + String(e));
        return id;
      }
    }

    // 标准浏览器 WebGL / Discord Activities / YouTube Playables / Poki / CrazyGames / Telegram Mini Apps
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
      if (entry.kind === 'minigame') {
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
      if (entry.kind === 'minigame') {
        entry.sock.close({});
      } else {
        entry.sock.close();
      }
    } catch (e) {
      // ignore close errors
    }
  }
});
