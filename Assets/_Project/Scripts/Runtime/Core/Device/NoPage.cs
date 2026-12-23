using System;
using UnityEngine;

namespace BaseGame.Core
{
    /// <summary>The Editor and desktop builds: no web page, but copying works.</summary>
    public sealed class NoPage : IBrowserPage
    {
        private const string Site = "http://127.0.0.1:8787/r/";

        public string RoomInAddress => null;
        public bool ReducesMotion => false;
        public bool CanShare => false;

        public string LinkTo(string code) => Site + code;

        public void ShowRoom(string code) { }

        public void Copy(string text, Action<bool> done)
        {
            GUIUtility.systemCopyBuffer = text;
            done(true);
        }

        public void Share(string title, string link, Action<bool> done) => done(false);

        public void Vibrate(int milliseconds) { }

        public void Tick() { }
    }
}
