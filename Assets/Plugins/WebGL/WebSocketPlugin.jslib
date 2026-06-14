var LibraryWebSocket = {
    $ws: null,

    WebSocket_Connect: function(urlPtr) {
        var url = UTF8ToString(urlPtr);
        try {
            _ws = new WebSocket(url);
            _ws.onopen = function() {
                SendMessage("NetworkManager", "OnWebSocketOpen", "");
            };
            _ws.onmessage = function(event) {
                SendMessage("NetworkManager", "OnWebSocketMessage", event.data);
            };
            _ws.onclose = function() {
                SendMessage("NetworkManager", "OnWebSocketClose", "");
            };
            _ws.onerror = function(err) {
                SendMessage("NetworkManager", "OnWebSocketError", "Connection error");
            };
        } catch (e) {
            SendMessage("NetworkManager", "OnWebSocketError", e.toString());
        }
    },

    WebSocket_Send: function(msgPtr) {
        var msg = UTF8ToString(msgPtr);
        if (_ws && _ws.readyState === WebSocket.OPEN) {
            _ws.send(msg);
        }
    },

    WebSocket_Close: function() {
        if (_ws) {
            _ws.close();
            _ws = null;
        }
    },

    WebSocket_GetState: function() {
        if (!_ws) return 3;
        return _ws.readyState;
    }
};

autoAddDeps(LibraryWebSocket, '$ws');
mergeInto(LibraryManager.library, LibraryWebSocket);
