using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>One big word over the table for a moment, for example "Skip!".</summary>
    public sealed class ShoutLabel : Label
    {
        private const string OpenClass = "table__shout--open";
        private const int ShowMs = 800;

        private readonly IVisualElementScheduledItem hide;

        public ShoutLabel()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("table__shout");
            hide = schedule.Execute(() => RemoveFromClassList(OpenClass));
            hide.Pause();
        }

        /// <param name="colour">The colour of the letters' edge.</param>
        public void Show(string word, Color colour)
        {
            text = word;
            style.color = UiPalette.Cream;
            style.unityTextOutlineColor = Color.Lerp(colour, UiPalette.Ink, 0.55f);
            AddToClassList(OpenClass);
            hide.ExecuteLater(ShowMs);
        }
    }
}
