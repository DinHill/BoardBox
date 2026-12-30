using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A dialog with a fixed header, optional scrolling content and a row of actions. There are two: one over
    /// the whole window, and one over the game table for the game's own questions, which leaves the top bar free.
    /// </summary>
    public sealed class DialogView
    {
        private const string OpenClass = "veil--open";

        // A second tap that was meant for the table must not answer a question that has just opened.
        private const float TooSoon = 0.25f;

        private readonly VisualElement veil;
        private readonly Label title;
        private readonly Label text;
        private readonly VisualElement content;
        private readonly ScrollView overflow = new ScrollView(ScrollViewMode.Vertical);
        private readonly Button primary;
        private readonly Button secondary;
        private readonly Button close;
        private VisualElement opener;
        private Button extra;
        private Action onPrimary;
        private Action onSecondary;
        private Func<bool> canConfirm;
        private float openedAt;

        public DialogView(VisualElement veil)
        {
            this.veil = veil;
            title = veil.Q<Label>(className: "dialog__title");
            text = veil.Q<Label>(className: "dialog__text");
            content = veil.Q(className: "dialog__content");
            overflow.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            overflow.AddToClassList("fit");
            overflow.style.width = Length.Percent(100);
            overflow.contentContainer.style.alignItems = Align.Center;
            primary = veil.Q<Button>(className: "dialog__primary");
            secondary = veil.Q<Button>(className: "dialog__secondary");
            primary.clicked += Confirm;
            secondary.clicked += ChooseSecondary;
            close = veil.Q<Button>(className: "dialog__close");
            close.clicked += Cancel;
            veil.RegisterCallback<KeyDownEvent>(key =>
            {
                // Enter in a text field confirms. On a focused button, Unity already turns Enter into a click.
                if (key.keyCode is KeyCode.Return or KeyCode.KeypadEnter &&
                    key.target is VisualElement target && (target is TextField || target.GetFirstAncestorOfType<TextField>() != null))
                    Confirm();
            }, TrickleDown.TrickleDown);
        }

        public bool IsOpen { get; private set; }
        public bool IsShowing(Action action) => IsOpen && onPrimary == action;

        /// <summary>True when closing cannot commit a game move.</summary>
        public bool CanDismiss { get; private set; }

        /// <param name="primaryText">The main button, on the right. Null for none.</param>
        /// <param name="secondaryText">The button that closes the dialog, also with Esc. Null for a dialog that needs a choice.</param>
        /// <param name="canConfirm">While this returns false, the main button is disabled. Call <see cref="Refresh"/> when it may have changed.</param>
        /// <param name="onSecondary">What the secondary button does.</param>
        /// <param name="closeOnly">Provide an X instead of a separate cancel button.</param>
        /// <param name="secondaryCommits">The second button makes a move. Neither X nor Back should choose it.</param>
        /// <param name="danger">Makes the main button red, for actions that cannot be undone.</param>
        public void Show(string titleText, string bodyText, string primaryText, Action onPrimary, string secondaryText,
            VisualElement content = null, Func<bool> canConfirm = null, bool danger = false, Action onSecondary = null,
            Button extraAction = null, bool closeOnly = false, bool secondaryCommits = false)
        {
            if (!IsOpen) opener = veil.panel?.focusController.focusedElement as VisualElement;
            title.text = titleText;
            text.text = bodyText;
            SetShown(text, !string.IsNullOrEmpty(bodyText));
            this.content.Clear();
            bool rooms = content != null && content.ClassListContains("room-list");
            this.content.parent.EnableInClassList("dialog--rooms", rooms);
            this.content.parent.EnableInClassList("dialog--wide", content != null && !rooms);
            overflow.Clear();
            // Lists already own a scroll view. Give other content one without moving the actions.
            if (content is ScrollView) this.content.Add(content);
            else if (content != null)
            {
                overflow.Add(content);
                overflow.scrollOffset = Vector2.zero;
                this.content.Add(overflow);
            }
            SetShown(this.content, content != null);

            primary.text = primaryText;
            SetShown(primary, primaryText != null);
            primary.EnableInClassList("btn--danger", danger);
            primary.EnableInClassList("btn--primary", !danger);
            secondary.text = secondaryText;
            SetShown(secondary, secondaryText != null);
            extra?.RemoveFromHierarchy();
            extra = extraAction;
            if (extra != null) primary.parent.Insert(1, extra);
            primary.parent.EnableInClassList("dialog__buttons--three", extra != null && secondaryText != null);
            secondary.EnableInClassList("btn--text", extra != null);
            secondary.EnableInClassList("btn--secondary", extra == null);
            SetShown(primary.parent, primaryText != null || secondaryText != null || extra != null);

            this.onPrimary = onPrimary;
            this.onSecondary = onSecondary;
            this.canConfirm = canConfirm;
            CanDismiss = !secondaryCommits && (secondaryText != null || closeOnly);
            SetShown(close, CanDismiss);
            IsOpen = true;
            openedAt = Time.unscaledTime;
            veil.AddToClassList(OpenClass);
            Refresh();
            FocusFirst(danger);
        }

        // Enter must never leave the room or erase a profile just because a dialog opened.
        private void FocusFirst(bool danger)
        {
            VisualElement first = content.Q<TextField>();
            first ??= content.Q<Button>(className: "choice-item--selected");
            if (first == null && danger && CanDismiss) first = secondary;
            if (first == null && primary.style.display != DisplayStyle.None) first = primary;
            if (first == null) first = CanDismiss ? close : content.Q<Button>() ?? secondary;
            focusing?.Pause();
            focusing = veil.schedule.Execute(() =>
            {
                // It takes the focus only once it is on the screen, which is a moment later. Until then, and while a button
                // is disabled, asking for it would take the focus away from everything else.
                if (IsOpen && !HasFocus && first.canGrabFocus) first.Focus();
            }).Every(16).Until(() => !IsOpen || veil.panel == null || HasFocus);
        }

        private bool HasFocus => veil.panel?.focusController.focusedElement is VisualElement focused && veil.Contains(focused);

        private IVisualElementScheduledItem focusing;

        private bool IsTooSoon => Time.unscaledTime - openedAt < TooSoon;

        /// <summary>Changes the main button's text while the dialog is open, for example the price.</summary>
        public void SetPrimary(string text) => primary.text = text;

        public void Refresh() => primary.SetEnabled(canConfirm == null || canConfirm());

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            veil.RemoveFromClassList(OpenClass);
            // Otherwise Enter would still press a button nobody can see.
            if (veil.panel?.focusController.focusedElement is VisualElement focused && veil.Contains(focused)) focused.Blur();
            if (opener?.panel != null && opener.canGrabFocus) opener.Focus();
            opener = null;
        }

        /// <summary>X and Back only dismiss a question when it is safe to do so.</summary>
        public void Cancel()
        {
            if (CanDismiss) ChooseSecondary();
        }

        private void ChooseSecondary()
        {
            if (!IsOpen || IsTooSoon) return;
            Hide();
            onSecondary?.Invoke();
        }

        /// <summary>Presses the main button.</summary>
        public void Confirm()
        {
            if (!IsOpen || onPrimary == null || !primary.enabledSelf || IsTooSoon) return;
            Hide();
            onPrimary();
        }

        private static void SetShown(VisualElement element, bool shown) => element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
