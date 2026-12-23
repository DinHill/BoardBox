using System;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Emotes and ready-made phrases, one tap away from the table. It closes after one, or with a tap beside it.</summary>
    public sealed class ReactionTray
    {
        private readonly VisualElement veil;

        /// <param name="veil">The invisible sheet over the table that holds the tray.</param>
        /// <param name="send">Gets the quick chat number.</param>
        public ReactionTray(VisualElement veil, Action<int> send)
        {
            this.veil = veil;
            VisualElement emotes = veil.Q("tray-emotes");
            VisualElement phrases = veil.Q("tray-phrases");
            for (int i = 0; i < UiText.Emotes.Length; i++) Add(emotes, "emote", UiText.QuickPhrases.Length + i, send).AddToClassList("emote-" + UiText.Emotes[i]);
            for (int i = 0; i < UiText.QuickPhrases.Length; i++) Add(phrases, "phrase", i, send).text = UiText.QuickPhrases[i];
            veil.RegisterCallback<PointerDownEvent>(down => { if (down.target == veil) Hide(); });
            Hide();
        }

        public bool IsOpen { get; private set; }

        public void Toggle()
        {
            if (IsOpen) Hide();
            else SetOpen(true);
        }

        public void Hide() => SetOpen(false);

        private void SetOpen(bool open)
        {
            IsOpen = open;
            veil.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private Button Add(VisualElement list, string look, int number, Action<int> send)
        {
            var button = new Button(() =>
            {
                Hide();
                send(number);
            });
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList(look);
            list.Add(button);
            return button;
        }
    }
}
