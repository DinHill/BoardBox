#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace BaseGame.Core
{
    /// <summary>The web page around the game, through Plugins/WebGL/BrowserPage.jslib.</summary>
    public sealed class WebPage : IBrowserPage
    {
        private const int Worked = 1;

        [DllImport("__Internal")] private static extern string BoardBoxPageRoom();
        [DllImport("__Internal")] private static extern bool BoardBoxPageReducesMotion();
        [DllImport("__Internal")] private static extern bool BoardBoxPageCanShare();
        [DllImport("__Internal")] internal static extern void BoardBoxPageInsets(out float left, out float top, out float right, out float bottom);
        public enum FullscreenState { Unavailable = -1, Windowed = 0, Fullscreen = 1 }
        [DllImport("__Internal")] internal static extern FullscreenState BoardBoxPageFullscreen();
        [DllImport("__Internal")] internal static extern void BoardBoxPageToggleFullscreen();
        [DllImport("__Internal")] internal static extern bool BoardBoxPageFullscreenFailed();
        [DllImport("__Internal")] private static extern string BoardBoxPageLink(string code);
        [DllImport("__Internal")] private static extern void BoardBoxPageShowRoom(string code);
        [DllImport("__Internal")] private static extern void BoardBoxPageCopy(string text);
        [DllImport("__Internal")] private static extern void BoardBoxPageShare(string title, string link);
        [DllImport("__Internal")] private static extern int BoardBoxPageAnswer();
        [DllImport("__Internal")] private static extern void BoardBoxPageVibrate(int milliseconds);

        private Action<bool> waiting;

        public WebPage()
        {
            string code = RoomCode.Normalize(BoardBoxPageRoom());
            RoomInAddress = RoomCode.IsComplete(code) ? code : null;
            ReducesMotion = BoardBoxPageReducesMotion();
            CanShare = BoardBoxPageCanShare();
        }

        public string RoomInAddress { get; }
        public bool ReducesMotion { get; }
        public bool CanShare { get; }

        public string LinkTo(string code) => BoardBoxPageLink(code);
        public void ShowRoom(string code) => BoardBoxPageShowRoom(code ?? string.Empty);
        public void Vibrate(int milliseconds) => BoardBoxPageVibrate(milliseconds);

        public void Copy(string text, Action<bool> done)
        {
            waiting = done;
            BoardBoxPageCopy(text);
        }

        public void Share(string title, string link, Action<bool> done)
        {
            waiting = done;
            BoardBoxPageShare(title, link);
        }

        // The browser answers later, so the game asks for it.
        public void Tick()
        {
            if (waiting == null) return;
            int answer = BoardBoxPageAnswer();
            if (answer == 0) return;
            Action<bool> done = waiting;
            waiting = null;
            done(answer == Worked);
        }
    }
}
#endif
