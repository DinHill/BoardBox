// The game sleeps while its tab is hidden, but the browser would play the music on. This keeps the game's own sound in step with
// the page. Voice chat has its own sound (web/public/room-client.js), so people can still talk from a hidden tab.
var SoundPage = {
  BoardBoxSoundWatchPage__deps: ["$WEBAudio"],
  BoardBoxSoundWatchPage: function () {
    var quiet = function () { /* The browser says no until the page is touched. The next touch asks again. */ };
    var wake = function () {
      var audio = WEBAudio.audioContext;
      if (audio && !document.hidden && audio.state !== "running" && audio.state !== "closed") audio.resume().catch(quiet);
    };
    document.addEventListener("visibilitychange", function () {
      var audio = WEBAudio.audioContext;
      if (document.hidden && audio && audio.state === "running") audio.suspend().catch(quiet);
      else wake();
    });
    // Unity itself only listens to mousedown and touchstart. iPhones allow sound at the end of a touch, and some people use only the keyboard.
    ["touchend", "keydown", "click"].forEach(function (name) { window.addEventListener(name, wake, true); });
  }
};

mergeInto(LibraryManager.library, SoundPage);
