using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The one dialog: a title, a line of text, anything extra, and at most two buttons.</summary>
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
        private Func<bool> canConfirm;

        public DialogView(VisualElement veil)
        {
            this.veil = veil;
            title = veil.Q<Label>("dialog-title");
            text = veil.Q<Label>("dialog-text");
            content = veil.Q("dialog-content");
            primary = veil.Q<Button>("dialog-primary");
            secondary = veil.Q<Button>("dialog-secondary");
            primary.clicked += Confirm;
            secondary.clicked += Hide;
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
        /// <param name="secondaryText">The button that only closes the dialog. Null for a dialog that needs a choice.</param>
        /// <param name="canConfirm">While this returns false, the main button is disabled. Call <see cref="Refresh"/> when it may have changed.</param>
        /// <param name="danger">Makes the main button red, for actions that cannot be undone.</param>
        public void Show(string titleText, string bodyText, string primaryText, Action onPrimary, string secondaryText,
            VisualElement content = null, Func<bool> canConfirm = null, bool danger = false)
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
            this.canConfirm = canConfirm;
            CanDismiss = secondaryText != null;
            IsOpen = true;
            veil.AddToClassList(OpenClass);
            Refresh();
        }

        public void Refresh() => primary.SetEnabled(canConfirm == null || canConfirm());

        public void Hide()
        {
            IsOpen = false;
            veil.RemoveFromClassList(OpenClass);
        }

        private void Confirm()
        {
            if (!IsOpen || onPrimary == null || !primary.enabledSelf) return;
            Hide();
            onPrimary();
        }

        private static void SetShown(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
