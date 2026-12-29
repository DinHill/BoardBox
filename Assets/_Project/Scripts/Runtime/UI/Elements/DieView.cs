using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A six-sided die. While it rolls it hops and shows quick random faces, and it always lands on the number it is
    /// given. While <see cref="IsWaiting"/> it nods, to say that it can be thrown.
    /// </summary>
    [UxmlElement]
    public sealed partial class DieView : VisualElement
    {
        private const int FacesPerRoll = 9;
        private const float Turns = 540f;
        private const float HopHeight = 0.5f;
        private const int NodFrameMs = 33;

        private readonly IVisualElementScheduledItem nod;
        private int value = 6;
        private bool isWaiting;
        private bool selected;

        public bool Selected
        {
            get => selected;
            set { if (selected == value) return; selected = value; MarkDirtyRepaint(); }
        }

        public DieView()
        {
            AddToClassList("die");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            nod = schedule.Execute(Nod).Every(NodFrameMs);
            nod.Pause();
        }

        /// <summary>The number on top, 1 to 6.</summary>
        public int Value
        {
            get => value;
            set { if (this.value == value) return; this.value = value; MarkDirtyRepaint(); }
        }

        /// <summary>True while it is this player's turn to throw it.</summary>
        public bool IsWaiting
        {
            get => isWaiting;
            set
            {
                if (isWaiting == value && nod.isActive == (value && !UiMotion.Reduced)) return;
                isWaiting = value;
                Rest();
                if (isWaiting && !UiMotion.Reduced) nod.Resume();
                else nod.Pause();
                MarkDirtyRepaint();
            }
        }

        /// <summary>One throw, with a second die for Billion Street. Keep the result readable before instant moves.</summary>
        public void QueueRoll(Timeline timeline, int result, System.Action tumble, System.Action tap,
            DieView partner = null, int other = 0)
        {
            if (UiMotion.Reduced)
            {
                timeline.Wait(0.3f, t =>
                {
                    Shake(t, result);
                    partner?.Shake(t, other);
                });
                timeline.Then(tap);
                timeline.Wait(0.5f);
                return;
            }
            timeline.Then(tumble);
            timeline.Add(0.9f, t =>
            {
                ShowRoll(t, result);
                partner?.ShowRoll(t, other, true);
            });
        }

        private void Shake(float amount, int result)
        {
            IsWaiting = false;
            if (amount >= 1f)
            {
                ShowRoll(1f, result);
                return;
            }
            style.translate = new Translate(2f * Mathf.Sin(amount * 4f * Mathf.PI) * (1f - amount), 0f);
        }

        /// <param name="amount">How far the roll is, from 0 to 1.</param>
        /// <param name="result">The number it lands on.</param>
        /// <param name="second">The second die turns the other way and touches down 24 ms earlier.</param>
        public void ShowRoll(float amount, int result, bool second = false)
        {
            IsWaiting = false;
            if (second) amount += 0.024f / 0.9f * Mathf.Clamp01(amount * 2.2f);
            if (amount >= 1f)
            {
                Value = result;
                Rest();
                return;
            }
            // For the eyes only: the real number was rolled by the rules.
            int face = (int)(amount * FacesPerRoll);
            Value = amount > 0.82f ? result : (result + face * 5 + face / 2) % 6 + 1;
            // Three hops, each one lower than the last.
            float left = 1f - amount;
            // Parabolic arcs get shorter after each impact. No first-frame jump on slow phones.
            float start = amount < 0.5f ? 0f : amount < 0.8f ? 0.5f : 0.8f;
            float duration = start == 0f ? 0.5f : start == 0.5f ? 0.3f : 0.2f;
            float phase = Mathf.Clamp01((amount - start) / duration);
            float relativeHeight = duration * duration / (0.5f * 0.5f);
            float hop = 4f * phase * (1f - phase) * relativeHeight;
            style.rotate = new Rotate((second ? -1f : 1f) * left * left * Turns);
            style.translate = new Translate(0f, -hop * HopHeight * Mathf.Max(1f, contentRect.height));
            // Compress briefly at the two impacts, then settle square on the table.
            float hit = Mathf.Max(0f, 1f - Mathf.Abs(amount - 0.5f) / 0.065f)
                + Mathf.Max(0f, 1f - Mathf.Abs(amount - 0.8f) / 0.05f) * 0.55f;
            float size = 1f + hop * 0.16f;
            style.scale = new Scale(new Vector2(size + hit * 0.07f, size - hit * 0.09f));
        }

        /// <summary>Lies still, for a new game.</summary>
        public void Reset()
        {
            IsWaiting = Selected = false;
            Rest();
        }

        private void Rest()
        {
            style.rotate = new Rotate(0f);
            style.translate = new Translate(0f, 0f);
            style.scale = new Scale(Vector2.one);
        }

        private void Nod()
        {
            if (UiMotion.Reduced)
            {
                nod.Pause();
                Rest();
                return;
            }
            float wave = Mathf.Sin(Time.unscaledTime * 4f);
            style.rotate = new Rotate(wave * 5f);
            style.scale = new Scale(Vector2.one * (1.02f + 0.02f * wave));
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            float size = Mathf.Min(box.width, box.height);
            if (size <= 1f) return;
            Painter2D painter = context.painter2D;
            box = new Rect(box.center.x - size * 0.5f, box.center.y - size * 0.5f, size, size);
            float side = size * 0.1f;
            var top = new Rect(box.x, box.y, size, size - side);
            float round = size * 0.22f;
            Paint.RoundedBox(painter, new Rect(box.x + size * 0.02f, box.y + side * 1.6f, size * 0.98f, size - side * 0.8f), round, new Color(0.08f, 0.03f, 0.1f, 0.28f));
            if (selected) Paint.RoundedBox(painter, new Rect(box.x - 4f, box.y - 4f, size + 8f, size + 8f), round + 4f, UiPalette.Gold);
            else if (isWaiting) Paint.RoundedBox(painter, new Rect(box.x - size * 0.045f, box.y - size * 0.045f, size * 1.09f, size * 1.09f), round * 1.2f, UiPalette.Gold);
            Paint.RoundedBox(painter, new Rect(box.x, box.y + side, size, size - side), round, UiPalette.CreamEdge);
            Paint.RoundedBox(painter, top, round, UiPalette.Cream);
            float inset = size * 0.06f;
            Paint.RoundedBox(painter, new Rect(top.x + inset, top.y + inset, top.width - inset * 2f, top.height - inset * 2f), round * 0.85f, UiPalette.CreamLight);

            // One and four are red, as on the dice in Vietnam.
            bool isRed = value is 1 or 4;
            float dot = size * (value == 1 ? 0.14f : 0.085f);
            float step = size * 0.24f;
            void Dot(float x, float y)
            {
                Vector2 at = top.center + new Vector2(x, y) * step;
                Paint.Disc(painter, at + new Vector2(0f, dot * 0.16f), dot, UiPalette.CreamEdge);
                Paint.Disc(painter, at, dot, isRed ? UiPalette.Danger : UiPalette.Ink);
            }
            if (value % 2 == 1) Dot(0f, 0f);
            if (value >= 2) { Dot(-1f, -1f); Dot(1f, 1f); }
            if (value >= 4) { Dot(1f, -1f); Dot(-1f, 1f); }
            if (value == 6) { Dot(-1f, 0f); Dot(1f, 0f); }
        }
    }
}
