mergeInto(LibraryManager.library, {
  ForgeCoopSocket_Connect: function (goNamePtr, urlPtr) {
    var goName = UTF8ToString(goNamePtr);
    var url = UTF8ToString(urlPtr);

    // Clean up any existing socket
    if (Module._ftCoopSocket) {
      try {
        if (Module._ftCoopIsWx) {
          Module._ftCoopSocket.close({});
        } else {
          Module._ftCoopSocket.close();
        }
      } catch (e) {}
      Module._ftCoopSocket = null;
    }

    var safeSend = function (method, payload) {
      try {
        SendMessage(goName, method, payload || "");
      } catch (e) {}
    };

    var hasWx = (typeof wx !== "undefined" && wx && typeof wx.connectSocket === "function");
    Module._ftCoopIsWx = hasWx;

    if (hasWx) {
      try {
        var task = wx.connectSocket({ url: url, tcpNoDelay: true });
        Module._ftCoopSocket = task;
        task.onOpen(function () { safeSend("OnJsSocketOpen", ""); });
        task.onMessage(function (res) {
          var data = res && res.data;
          if (typeof data === "string") {
            safeSend("OnJsSocketMessage", data);
          }
        });
        task.onError(function (err) {
          var msg = (err && (err.errMsg || err.message)) || "wx_socket_error";
          safeSend("OnJsSocketError", String(msg));
        });
        task.onClose(function (res) {
          var reason = (res && res.reason) || "";
          safeSend("OnJsSocketClose", String(reason));
        });
      } catch (e) {
        safeSend("OnJsSocketError", String(e));
      }
      return;
    }

    try {
      var ws = new WebSocket(url);
      Module._ftCoopSocket = ws;
      ws.onopen = function () { safeSend("OnJsSocketOpen", ""); };
      ws.onmessage = function (ev) {
        if (typeof ev.data === "string") {
          safeSend("OnJsSocketMessage", ev.data);
        }
      };
      ws.onerror = function () { safeSend("OnJsSocketError", "webgl_socket_error"); };
      ws.onclose = function (ev) { safeSend("OnJsSocketClose", (ev && ev.reason) || ""); };
    } catch (e) {
      safeSend("OnJsSocketError", String(e));
    }
  },

  ForgeCoopSocket_Send: function (msgPtr) {
    var s = Module._ftCoopSocket;
    if (!s) return;
    var msg = UTF8ToString(msgPtr);
    try {
      if (Module._ftCoopIsWx) {
        s.send({ data: msg });
      } else if (s.readyState === 1) {
        s.send(msg);
      }
    } catch (e) {}
  },

  ForgeCoopSocket_Close: function () {
    var s = Module._ftCoopSocket;
    Module._ftCoopSocket = null;
    if (!s) return;
    try {
      if (Module._ftCoopIsWx) {
        s.close({});
      } else {
        s.close();
      }
    } catch (e) {}
  }
});
