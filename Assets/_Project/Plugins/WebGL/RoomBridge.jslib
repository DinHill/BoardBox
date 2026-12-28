// Connects the game to the page's room client (web/public/room-client.js), which the website serves.
// The game asks for news once a frame, so nothing calls into it while it sleeps in a background tab.
var RoomBridge = {
  $BoardBox: {
    room: null,
    inbox: [],
    wanted: null,
    loading: false,
    retry: null,

    // Speaking changes can pile up while the game sleeps, and old ones do not matter.
    add: function (event) {
      if (event.t === "speaking" && BoardBox.inbox.length > 200) return;
      BoardBox.inbox.push({ at: performance.now(), event: event });
    },

    open: function () {
      var wanted = BoardBox.wanted;
      if (!wanted || BoardBox.loading) return;
      clearTimeout(BoardBox.retry);
      if (window.BoardBoxRoom) {
        BoardBox.room = BoardBox.room || new window.BoardBoxRoom(BoardBox.add);
        BoardBox.room.open(wanted.server, wanted.code, wanted.hello);
        return;
      }
      var script = document.createElement("script");
      script.src = new URL("/room-client.js", wanted.server || location.origin).href;
      BoardBox.loading = true;
      script.onload = function () {
        BoardBox.loading = false;
        BoardBox.open();
      };
      script.onerror = function () {
        BoardBox.loading = false;
        script.remove();
        if (!BoardBox.wanted) return;
        BoardBox.add({ t: "status", state: "reconnecting", reason: 0 });
        BoardBox.retry = setTimeout(BoardBox.open, 4000);
      };
      document.head.appendChild(script);
    }
  },

  BoardBoxRoomOpen: function (server, code, hello) {
    BoardBox.wanted = { server: UTF8ToString(server), code: UTF8ToString(code), hello: JSON.parse(UTF8ToString(hello)) };
    BoardBox.open();
  },
  BoardBoxStats: function () {
    return stringToNewUTF8(BoardBox.room && BoardBox.room.stats ? BoardBox.room.stats() : "Room offline");
  },
  BoardBoxReload: function () {
    window.location.reload();
  },
  BoardBoxRetry: function () {
    if (BoardBox.room) BoardBox.room.wake();
    else BoardBox.open();
  },
  BoardBoxForgetRooms: function () {
    // Both preference paths are mounted in Unity's IDBFS. Remove the original
    // copy on explicit reset so a future restore cannot recover this profile.
    if (typeof window !== "undefined" && window.boardBoxLegacyPrefs) {
      var legacy = window.boardBoxLegacyPrefs;
      if (/^\/idbfs\/[a-f0-9]{32}\/PlayerPrefs$/.test(legacy) && FS.analyzePath(legacy).exists)
        FS.unlink(legacy);
    }
    // Forget also works before room-client.js has loaded on this visit.
    try {
      for (var i = sessionStorage.length - 1; i >= 0; --i) {
        var key = sessionStorage.key(i);
        if (key && key.indexOf("boardbox.room.") === 0) sessionStorage.removeItem(key);
      }
    } catch (_) { /* Storage may be disabled. */ }
  },
  BoardBoxRoomSend: function (json) {
    if (BoardBox.room) BoardBox.room.send(JSON.parse(UTF8ToString(json)));
  },
  BoardBoxRoomClose: function () {
    BoardBox.wanted = null;
    if (BoardBox.room) BoardBox.room.close();
  },
  BoardBoxRoomRead: function () {
    var next = BoardBox.inbox.shift();
    if (!next) return 0;
    next.event.waited = performance.now() - next.at;
    return stringToNewUTF8(JSON.stringify(next.event));
  },

  BoardBoxVoiceJoin: function (muted) {
    if (BoardBox.room) BoardBox.room.voice.join(!!muted);
  },
  BoardBoxVoiceLeave: function () {
    if (BoardBox.room) BoardBox.room.voice.leave();
  },
  BoardBoxVoiceMute: function (muted) {
    if (BoardBox.room) BoardBox.room.voice.setMuted(!!muted);
  },
  BoardBoxVoiceVolume: function (playerId, volume) {
    if (BoardBox.room) BoardBox.room.voice.setVolume(UTF8ToString(playerId), volume);
  },
  BoardBoxVoiceHold: function (on, held) {
    if (BoardBox.room) BoardBox.room.voice.setHoldToTalk(!!on, !!held);
  }
};

autoAddDeps(RoomBridge, "$BoardBox");
mergeInto(LibraryManager.library, RoomBridge);
