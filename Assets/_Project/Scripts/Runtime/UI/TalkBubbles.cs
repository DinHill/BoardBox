using System.Collections.Generic;
using BaseGame.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// What people say while the chat panel is closed: a speech bubble next to their portrait, or under the chat button
    /// for somebody without a place on this screen. Bubbles never take a tap, so they are never in the way of a move.
    /// </summary>
    public sealed class TalkBubbles
    {
        private const int MostBubbles = 4;
        private const int MostLetters = 90;
        private const float Shortest = 3f;
        private const float Longest = 7f;
        private const float LetterTime = 0.07f;
        private const float Gap = 6f;

        private readonly VisualElement layer;
        private readonly List<Bubble> bubbles = new List<Bubble>();

        public TalkBubbles(VisualElement layer)
        {
            this.layer = layer;
            for (int i = 0; i < MostBubbles; i++)
            {
                var bubble = new Bubble();
                bubble.RegisterCallback<GeometryChangedEvent>(_ => Put(bubble));
                bubbles.Add(bubble);
                layer.Add(bubble);
            }
        }

        /// <param name="sender">The player ID. A new line replaces the last one of the same person.</param>
        /// <param name="name">Shown over the text. Null next to the person's own portrait.</param>
        /// <param name="emote">A picture instead of text, for example "laugh". Null for text.</param>
        /// <param name="beside">The portrait or button the bubble belongs to.</param>
        public void Say(string sender, string name, string text, string emote, VisualElement beside)
        {
            Bubble bubble = null;
            foreach (Bubble other in bubbles)
            {
                if (other.Sender == sender) bubble = other;
            }
            if (bubble == null)
            {
                // The one that is gone, or else the one that goes first.
                foreach (Bubble other in bubbles)
                {
                    if (bubble == null || other.Left < bubble.Left) bubble = other;
                }
            }
            bubble.Show(sender, name, Shorten(text), emote, TimeFor(text), beside);
            Put(bubble);
        }

        public void Tick(float deltaTime)
        {
            foreach (Bubble bubble in bubbles) bubble.Tick(deltaTime);
        }

        /// <summary>Takes every bubble away, for another screen or when the chat opens.</summary>
        public void Clear()
        {
            foreach (Bubble bubble in bubbles) bubble.Hide();
        }

        /// <summary>How long a line stays, in seconds: longer lines take longer to read.</summary>
        public static float TimeFor(string text) => Mathf.Clamp(Shortest + (text?.Length ?? 0) * LetterTime, Shortest, Longest);

        /// <summary>The start of a long line. The whole line is in the chat.</summary>
        public static string Shorten(string text) => text == null || text.Length <= MostLetters ? text : text.Substring(0, MostLetters - 3).TrimEnd() + "...";

        /// <summary>The top left corner of a bubble: under what it belongs to in the upper half, over it in the lower half.</summary>
        public static Vector2 PlaceFor(Rect beside, Vector2 bubble, Vector2 room)
        {
            float x = Mathf.Clamp(beside.center.x - bubble.x * 0.5f, 0f, Mathf.Max(0f, room.x - bubble.x));
            float y = beside.center.y < room.y * 0.5f ? beside.yMax + Gap : beside.yMin - Gap - bubble.y;
            return new Vector2(x, Mathf.Clamp(y, 0f, Mathf.Max(0f, room.y - bubble.y)));
        }

        private void Put(Bubble bubble)
        {
            if (bubble.Beside == null || float.IsNaN(bubble.layout.width)) return;
            Rect area = layer.contentRect;
            Rect beside = layer.WorldToLocal(bubble.Beside.worldBound);
            beside.position -= area.position;
            Vector2 at = PlaceFor(beside, bubble.layout.size, area.size) + area.position;
            bubble.style.left = at.x;
            bubble.style.top = at.y;
        }

        private sealed class Bubble : VisualElement
        {
            private readonly Label sender = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };

            // Players type this: never read it as markup.
            private readonly Label words = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            private readonly VisualElement picture = new VisualElement { pickingMode = PickingMode.Ignore };
            private string shownEmote;

            public Bubble()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("talk");
                sender.AddToClassList("talk__sender");
                words.AddToClassList("talk__text");
                picture.AddToClassList("talk__emote");
                Add(sender);
                Add(words);
                Add(picture);
            }

            public string Sender { get; private set; }
            public float Left { get; private set; }
            public VisualElement Beside { get; private set; }

            public void Show(string from, string name, string text, string emote, float seconds, VisualElement beside)
            {
                Sender = from;
                Left = seconds;
                Beside = beside;
                sender.text = name;
                sender.style.display = name != null ? DisplayStyle.Flex : DisplayStyle.None;
                words.text = text;
                words.style.display = emote == null ? DisplayStyle.Flex : DisplayStyle.None;
                picture.style.display = emote != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (shownEmote != null) picture.RemoveFromClassList("emote-" + shownEmote);
                shownEmote = emote;
                if (emote != null) picture.AddToClassList("emote-" + emote);
                AddToClassList("talk--open");
            }

            public void Tick(float deltaTime)
            {
                if (Left > 0f && (Left -= deltaTime) <= 0f) Hide();
            }

            public void Hide()
            {
                Left = 0f;
                Sender = null;
                RemoveFromClassList("talk--open");
            }
        }
    }
}
