// What the game asks of the page it runs in: the room in the address, copying, sharing and a short buzz.
// Copying and sharing are answered later: the game asks for the answer once a frame (0 not yet, 1 worked, 2 did not).
var BrowserPage = {
  $BoardBoxPage: {
    answer: 0,
    fullscreenFailed: false,
    canFullscreen: function () {
      var root = document.documentElement;
      return (document.fullscreenEnabled && root.requestFullscreen) ||
             (document.webkitFullscreenEnabled && root.webkitRequestFullscreen);
    },

    // For browsers that refuse the clipboard, for example on a page without https.
    copyByHand: function (text) {
      var field = document.createElement("textarea");
      field.value = text;
      field.setAttribute("readonly", "");
      field.style.cssText = "position:fixed;top:0;left:0;opacity:0";
      document.body.appendChild(field);
      field.select();
      var worked = false;
      try { worked = document.execCommand("copy"); } catch (error) { /* Not allowed: the answer stays no. */ }
      field.remove();
      return worked;
    }
  },

  BoardBoxPageRoom: function () {
    return stringToNewUTF8(new URLSearchParams(location.search).get("room") || "");
  },
  BoardBoxPageReducesMotion: function () {
    return !!(window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches);
  },
  BoardBoxPageFullscreen: function () {
    if (document.fullscreenElement || document.webkitFullscreenElement) return 1;
    if (navigator.standalone || window.matchMedia("(display-mode: standalone)").matches) return -1;
    if (BoardBoxPage.canFullscreen()) return 0;
    if (/iPhone|iPod/.test(navigator.userAgent) && window["toggleBoardBoxBars"])
      return document.documentElement.classList.contains("toolbar-scroll") ? 2 : -2;
    return -1;
  },
  BoardBoxPageToggleFullscreen: function () {
    // Keep the page's safe-area padding and HTML text fields inside fullscreen.
    var root = document.documentElement;
    if (window["toggleBoardBoxBars"] && !BoardBoxPage.canFullscreen() &&
        !(document.fullscreenElement || document.webkitFullscreenElement)) {
      window["toggleBoardBoxBars"]();
      return;
    }
    var failed = function () { BoardBoxPage.fullscreenFailed = true; };
    try {
      var result = document.fullscreenElement || document.webkitFullscreenElement
        ? (document.exitFullscreen || document.webkitExitFullscreen).call(document)
        : document.fullscreenEnabled && root.requestFullscreen
          ? root.requestFullscreen({ navigationUI: "hide" }) : root.webkitRequestFullscreen();
      if (result) result.catch(failed);
    } catch (error) { failed(); }
  },
  BoardBoxPageFullscreenFailed: function () {
    var failed = BoardBoxPage.fullscreenFailed;
    BoardBoxPage.fullscreenFailed = false;
    return failed;
  },
  // Computers have a share menu too, but there a copied link is what people expect.
  BoardBoxPageCanShare: function () {
    return !!navigator.share && !!(window.matchMedia && window.matchMedia("(pointer: coarse)").matches);
  },
  BoardBoxPageLink: function (code) {
    return stringToNewUTF8(location.origin + "/r/" + UTF8ToString(code));
  },
  BoardBoxPageShowRoom: function (code) {
    var room = UTF8ToString(code);
    // Guard real navigations (Back, reload, closing the tab) without trapping users in history.
    if (!BoardBoxPage.warn) BoardBoxPage.warn = function (event) {
      event.preventDefault();
      event.returnValue = true;
    };
    if (room) window.addEventListener("beforeunload", BoardBoxPage.warn);
    else window.removeEventListener("beforeunload", BoardBoxPage.warn);
    history.replaceState(null, "", room ? "?room=" + room : location.pathname);
  },
  BoardBoxPageCopy: function (text) {
    var wanted = UTF8ToString(text);
    BoardBoxPage.answer = 0;
    var byHand = function () { BoardBoxPage.answer = BoardBoxPage.copyByHand(wanted) ? 1 : 2; };
    if (!navigator.clipboard) byHand();
    else navigator.clipboard.writeText(wanted).then(function () { BoardBoxPage.answer = 1; }, byHand);
  },
  BoardBoxPageShare: function (title, link) {
    BoardBoxPage.answer = 0;
    navigator.share({ title: UTF8ToString(title), url: UTF8ToString(link) }).then(
      function () { BoardBoxPage.answer = 1; },
      function (error) { BoardBoxPage.answer = error && error.name === "AbortError" ? 1 : 2; }
    );
  },
  BoardBoxPageAnswer: function () {
    var answer = BoardBoxPage.answer;
    BoardBoxPage.answer = 0;
    return answer;
  },
  BoardBoxPageVibrate: function (milliseconds) {
    if (navigator.vibrate) navigator.vibrate(milliseconds);
  }
};

autoAddDeps(BrowserPage, "$BoardBoxPage");
mergeInto(LibraryManager.library, BrowserPage);
