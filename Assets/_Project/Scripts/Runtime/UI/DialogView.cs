using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A dialog: a title, a line of text, anything extra, and at most two buttons. There are two: one over
    /// the whole window, and one over the game table for the game's own questions, which leaves the top bar free.
    /// </summary>
    public sealed class DialogView
    {
        private const string OpenClass = "veil--open";

        private readonly VisualElement veil;
        private readonly Label title;
        private readonly Label text;
        private readonly VisualElement content;
        private readonly Button primary;
        private readonly Button secondary;
        private Action onPrimary;
        private Action onSecondary;
        private Func<bool> canConfirm;

        public DialogView(VisualElement veil)
        {
            this.veil = veil;
            title = veil.Q<Label>(className: "dialog__title");
            text = veil.Q<Label>(className: "dialog__text");
            content = veil.Q(className: "dialog__content");
            primary = veil.Q<Button>(className: "dialog__primary");
            secondary = veil.Q<Button>(className: "dialog__secondary");
            primary.clicked += Confirm;
            secondary.clicked += Cancel;
            veil.RegisterCallback<KeyDownEvent>(key =>
            {
                // Enter in a text field confirms. On a focused button, Unity already turns Enter into a click.
                if (key.keyCode is KeyCode.Return or KeyCode.KeypadEnter && !(key.target is Button)) Confirm();
            }, TrickleDown.TrickleDown);
        }

        public bool IsOpen { get; private set; }

        /// <summary>True when the player may close it without choosing.</summary>
        public bool CanDismiss { get; private set; }

        /// <param name="primaryText">The main button, on the right. Null for none.</param>
        /// <param name="secondaryText">The button that closes the dialog, also with Esc. Null for a dialog that needs a choice.</param>
        /// <param name="canConfirm">While this returns false, the main button is disabled. Call <see cref="Refresh"/> when it may have changed.</param>
        /// <param name="onSecondary">What closing it does. Null for nothing.</param>
        /// <param name="danger">Makes the main button red, for actions that cannot be undone.</param>
        public void Show(string titleText, string bodyText, string primaryText, Action onPrimary, string secondaryText,
            VisualElement content = null, Func<bool> canConfirm = null, bool danger = false, Action onSecondary = null)
        {
            title.text = titleText;
            text.text = bodyText;
            SetShown(text, !string.IsNullOrEmpty(bodyText));
            this.content.Clear();
            if (content != null) this.content.Add(content);
            SetShown(this.content, content != null);

            primary.text = primaryText;
            SetShown(primary, primaryText != null);
            primary.EnableInClassList("btn--danger", danger);
            primary.EnableInClassList("btn--primary", !danger);
            secondary.text = secondaryText;
            SetShown(secondary, secondaryText != null);
            SetShown(primary.parent, primaryText != null || secondaryText != null);

            this.onPrimary = onPrimary;
            this.onSecondary = onSecondary;
            this.canConfirm = canConfirm;
            CanDismiss = secondaryText != null;
            IsOpen = true;
            veil.AddToClassList(OpenClass);
            Refresh();
        }

        /// <summary>Changes the main button's text while the dialog is open, for example the price.</summary>
        public void SetPrimary(string text) => primary.text = text;

        public void Refresh() => primary.SetEnabled(canConfirm == null || canConfirm());

        public void Hide()
        {
            IsOpen = false;
            veil.RemoveFromClassList(OpenClass);
        }

        /// <summary>Closes the dialog the way its second button does.</summary>
        public void Cancel()
        {
            if (!IsOpen || !CanDismiss) return;
            Hide();
            onSecondary?.Invoke();
        }

        /// <summary>Presses the main button.</summary>
        public void Confirm()
        {
            if (!IsOpen || onPrimary == null || !primary.enabledSelf) return;
            Hide();
            onPrimary();
        }

        private static void SetShown(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
