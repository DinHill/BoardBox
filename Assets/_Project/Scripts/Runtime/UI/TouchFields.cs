using System;
using System.Collections.Generic;
using BaseGame.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Keeps one of the page's text boxes over every text field that can be tapped, and both texts the same.
    /// On phones a tap on a field that Unity draws does not always open the keyboard. On computers Unity's own fields lose
    /// letters that take several key presses, for example with the Vietnamese keyboards of Windows and macOS.
    /// </summary>
    public sealed class TouchFields
    {
        // Fields slide in with their screens, so their place is looked up again this often.
        private const float LookTime = 0.1f;

        private sealed class Twin
        {
            public int Id;
            public string Text;
            public Rect Place;
            public bool IsThere;
        }

        private readonly VisualElement app;
        private readonly IPageFields page;
        private readonly TextField message;
        private readonly UQueryState<TextField> all;
        private readonly List<TextField> found = new List<TextField>();
        private readonly List<TextField> gone = new List<TextField>();
        private readonly Dictionary<TextField, Twin> twins = new Dictionary<TextField, Twin>();
        private int lastId;
        private float wait;
        private TextField asked;

        /// <param name="app">Everything the player can see.</param>
        /// <param name="message">The chat's line, where the keyboard stays open after sending.</param>
        public TouchFields(VisualElement app, IPageFields page, TextField message)
        {
            this.app = app;
            this.page = page;
            this.message = message;
            all = app.Query<TextField>().Build();
        }

        /// <summary>Esc was pressed while typing. The page has the keys then, so the game does not see it.</summary>
        public event Action OnEscape;

        public void Tick(float delta)
        {
            while (page.Read(out int id, out PageFieldEvent what, out string text)) Happened(id, what, text);
            if ((wait -= delta) <= 0f)
            {
                wait = LookTime;
                Look();
            }
            Follow();
            // The game changed a text itself: a line was sent, or a character is not allowed.
            foreach (KeyValuePair<TextField, Twin> pair in twins)
            {
                string text = pair.Key.value ?? string.Empty;
                // Only the case differs: the page keeps what was typed, so the phone's keyboard is not interrupted.
                if (string.Equals(text, pair.Value.Text, StringComparison.OrdinalIgnoreCase)) continue;
                pair.Value.Text = text;
                page.Write(pair.Value.Id, text);
            }
        }

        // The game chose a field itself, for example when the chat opens: the typing goes to the page's box.
        private void Follow()
        {
            var focused = app.panel?.focusController.focusedElement as VisualElement;
            TextField field = focused as TextField ?? focused?.GetFirstAncestorOfType<TextField>();
            if (field == asked) return;
            if (field == null) asked = null;
            else if (twins.TryGetValue(field, out Twin twin))
            {
                asked = field;
                page.Focus(twin.Id);
            }
        }

        private void Happened(int id, PageFieldEvent what, string text)
        {
            TextField field = null;
            foreach (KeyValuePair<TextField, Twin> pair in twins)
            {
                if (pair.Value.Id == id) field = pair.Key;
            }
            if (field?.panel == null) return;

            switch (what)
            {
                case PageFieldEvent.Text:
                    twins[field].Text = text;
                    field.value = text;
                    break;
                case PageFieldEvent.Focus:
                    asked = field;
                    field.Focus();
                    break;
                case PageFieldEvent.Blur:
                    if (field.panel.focusController.focusedElement is VisualElement focused && (focused == field || field.Contains(focused))) focused.Blur();
                    break;
                case PageFieldEvent.Next:
                case PageFieldEvent.Previous:
                    var way = what == PageFieldEvent.Next ? NavigationMoveEvent.Direction.Next : NavigationMoveEvent.Direction.Previous;
                    using (NavigationMoveEvent move = NavigationMoveEvent.GetPooled(way))
                    {
                        move.target = field;
                        field.SendEvent(move);
                    }
                    break;
                case PageFieldEvent.Escape:
                    OnEscape?.Invoke();
                    break;
                case PageFieldEvent.Enter:
                    using (KeyDownEvent enter = KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None))
                    {
                        enter.target = field;
                        field.SendEvent(enter);
                    }
                    break;
            }
        }

        private void Look()
        {
            foreach (Twin twin in twins.Values) twin.IsThere = false;
            all.ToList(found);
            foreach (TextField field in found)
            {
                if (!CanBeTapped(field)) continue;
                if (!twins.TryGetValue(field, out Twin twin))
                {
                    twin = new Twin { Id = ++lastId, Text = string.Empty };
                    twins.Add(field, twin);
                }
                twin.IsThere = true;
                Place(field, twin);
            }
            found.Clear();

            foreach (KeyValuePair<TextField, Twin> pair in twins)
            {
                if (!pair.Value.IsThere) gone.Add(pair.Key);
            }
            foreach (TextField field in gone)
            {
                page.Hide(twins[field].Id);
                twins.Remove(field);
            }
            gone.Clear();
        }

        // On the screen, and nothing over it: not a dialog, and not the settings.
        private static bool CanBeTapped(TextField field)
        {
            if (field.panel == null || !field.enabledInHierarchy) return false;
            Rect bound = field.worldBound;
            if (!(bound.width > 1f && bound.height > 1f)) return false;
            VisualElement top = field.panel.Pick(bound.center);
            return top != null && (top == field || field.Contains(top));
        }

        private void Place(TextField field, Twin twin)
        {
            Rect window = app.panel.visualTree.worldBound;
            Rect bound = field.worldBound;
            var place = new Rect((bound.x - window.x) / window.width, (bound.y - window.y) / window.height, bound.width / window.width, bound.height / window.height);
            if (place == twin.Place) return;
            twin.Place = place;
            var letters = field.Q<TextElement>();
            page.Show(twin.Id, KindOf(field), place, (letters ?? (VisualElement)field).resolvedStyle.fontSize / window.height, field.maxLength, field.textEdition.placeholder);
        }

        private PageFieldKind KindOf(TextField field)
        {
            if (field == message) return PageFieldKind.Message;
            if (field.keyboardType == TouchScreenKeyboardType.NumberPad) return PageFieldKind.Number;
            return field.GetFirstAncestorOfType<CodeInput>() != null ? PageFieldKind.Code : PageFieldKind.Text;
        }
    }
}
