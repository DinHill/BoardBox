using UnityEngine;

namespace BaseGame.Core
{
    /// <summary>What a text box is for. It decides which keyboard a phone opens.</summary>
    public enum PageFieldKind
    {
        Text = 0,
        Number = 1,
        Code = 2,
        Message = 3
    }

    /// <summary>What happened in a text box of the page.</summary>
    public enum PageFieldEvent
    {
        Text,
        Enter,
        Focus,
        Blur
    }

    /// <summary>The page's own text boxes, laid over the game's on phones and tablets so that a tap opens the keyboard.</summary>
    public interface IPageFields
    {
        /// <summary>Puts a box on the page, or moves it.</summary>
        /// <param name="place">Its place as shares of the window, from the top left: 0 to 1.</param>
        /// <param name="letters">The height of its letters, as a share of the window's height.</param>
        /// <param name="longest">The most characters it takes. 0 or less for no limit.</param>
        /// <param name="hint">The grey words in an empty box.</param>
        void Show(int id, PageFieldKind kind, Rect place, float letters, int longest, string hint);

        /// <summary>Replaces the text of a box.</summary>
        void Write(int id, string text);

        /// <summary>Takes a box off the page, and closes its keyboard.</summary>
        void Hide(int id);

        /// <summary>The next thing that happened in a box. False when there is nothing more.</summary>
        bool Read(out int id, out PageFieldEvent what, out string text);
    }
}
