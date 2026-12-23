using System;

namespace BaseGame.Core
{
    /// <summary>What the game asks of the web page it runs in. Outside a browser, <see cref="NoPage"/> stands in.</summary>
    public interface IBrowserPage
    {
        /// <summary>The room code in the page's address, or null.</summary>
        string RoomInAddress { get; }

        /// <summary>True when the device is set to show less motion.</summary>
        bool ReducesMotion { get; }

        /// <summary>True on phones and tablets that have their own share menu.</summary>
        bool CanShare { get; }

        /// <summary>The link that opens a room.</summary>
        string LinkTo(string code);

        /// <summary>Puts the room in the page's address, so a refresh comes back to it. Null takes it out.</summary>
        void ShowRoom(string code);

        /// <summary>Copies a text. The answer says whether it worked: browsers can refuse.</summary>
        void Copy(string text, Action<bool> done);

        /// <summary>Opens the device's share menu.</summary>
        /// <param name="done">False when it could not open. Closing it without sharing counts as true.</param>
        void Share(string title, string link, Action<bool> done);

        /// <summary>A short buzz on phones that allow it.</summary>
        void Vibrate(int milliseconds);

        /// <summary>Passes on the browser's answers. Call once a frame.</summary>
        void Tick();
    }
}
