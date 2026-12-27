#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace BaseGame.Core.Online
{
    /// <summary>
    /// The browser's room connection (web/public/room-client.js), through Plugins/WebGL/RoomBridge.jslib. The page
    /// owns it, so chat and voice stay connected while the game sleeps in a background tab.
    /// </summary>
    public sealed class WebTransport : IRoomTransport
    {
        [DllImport("__Internal")] private static extern void BoardBoxRoomOpen(string server, string code, string hello);
        [DllImport("__Internal")] private static extern void BoardBoxRoomSend(string json);
        [DllImport("__Internal")] private static extern void BoardBoxRoomClose();
        [DllImport("__Internal")] private static extern string BoardBoxRoomRead();
        [DllImport("__Internal")] public static extern string BoardBoxStats();
        [DllImport("__Internal")] public static extern void BoardBoxReload();
        [DllImport("__Internal")] public static extern void BoardBoxRetry();
        [DllImport("__Internal")] public static extern void BoardBoxForgetRooms();

        // The page adds the ID and secret itself when it reconnects.
        public void Open(string server, string code, Func<string> hello) => BoardBoxRoomOpen(server, code, hello());
        public void Send(string json) => BoardBoxRoomSend(json);
        public void Close() => BoardBoxRoomClose();

        public bool TryRead(out string json)
        {
            json = BoardBoxRoomRead();
            return !string.IsNullOrEmpty(json);
        }
    }
}
#endif
