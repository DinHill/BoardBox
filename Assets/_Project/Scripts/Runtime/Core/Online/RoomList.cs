using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace BaseGame.Core.Online
{
    /// <summary>An open room that its host lets everybody find.</summary>
    [Serializable]
    public sealed class RoomListing
    {
        public string code;
        public int game;
        public string host;
        public string avatar;

        /// <summary>Seats with a person or a bot.</summary>
        public int taken;
        public int seats;
        public bool playing;
    }

    /// <summary>What the player can see of the room list.</summary>
    public enum RoomListState { Loading, Ready, Failed }

    /// <summary>
    /// The open rooms on the website. It asks the server only between <see cref="Open"/> and <see cref="Close"/>,
    /// so nobody costs anything by just being on the first screen.
    /// </summary>
    public sealed class RoomList
    {
        private const string Path = "/api/rooms";
        private const float AskEvery = 10f;
        private const int Patience = 10;

        private readonly string server;
        private UnityWebRequest request;
        private string shown;
        private float wait;

        /// <param name="server">The room server. Empty for the website the game runs on.</param>
        public RoomList(string server) => this.server = server;

        /// <summary>Raised when <see cref="Rooms"/> or <see cref="State"/> changed.</summary>
        public event Action OnChanged;

        public RoomListState State { get; private set; }

        /// <summary>Rooms that wait for players first.</summary>
        public IReadOnlyList<RoomListing> Rooms { get; private set; } = Array.Empty<RoomListing>();

        /// <summary>Starts looking, and looks again every few seconds.</summary>
        public void Open()
        {
            Close();
            Rooms = Array.Empty<RoomListing>();
            State = RoomListState.Loading;
            shown = null;
            wait = 0f;
        }

        public void Close()
        {
            if (request == null) return;
            request.Abort();
            request.Dispose();
            request = null;
        }

        /// <summary>Call every frame while the list is on the screen.</summary>
        public void Tick(float deltaTime)
        {
            if (request == null)
            {
                if ((wait -= deltaTime) > 0f) return;
                wait = AskEvery;
                string site = string.IsNullOrEmpty(server) ? Application.absoluteURL : server;
                request = UnityWebRequest.Get(new Uri(new Uri(site), Path));
                request.timeout = Patience;
                request.SendWebRequest();
                return;
            }
            if (!request.isDone) return;
            string answer = request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null;
            request.Dispose();
            request = null;
            Take(answer);
        }

        // A list that did not change is not drawn again, so no row moves away under a finger.
        private void Take(string answer)
        {
            List<RoomListing> rooms = Read(answer);
            if (rooms == null)
            {
                // What was there a moment ago is better than nothing.
                if (State != RoomListState.Loading) return;
                State = RoomListState.Failed;
            }
            else
            {
                if (State == RoomListState.Ready && answer == shown) return;
                shown = answer;
                Rooms = rooms;
                State = RoomListState.Ready;
            }
            OnChanged?.Invoke();
        }

        /// <summary>Reads the server's answer. Null when it makes no sense.</summary>
        public static List<RoomListing> Read(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                RoomListing[] rooms = JsonUtility.FromJson<Answer>(json)?.rooms;
                if (rooms == null) return null;
                var good = new List<RoomListing>();
                foreach (RoomListing room in rooms)
                {
                    if (RoomCode.IsComplete(room.code)) good.Add(room);
                }
                return good;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        [Serializable]
        private sealed class Answer
        {
            public RoomListing[] rooms;
        }
    }
}
