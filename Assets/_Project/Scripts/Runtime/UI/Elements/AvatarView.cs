using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A round portrait with a cream outline and a ring in the seat colour. The ring pulses gold while
    /// the player speaks, and an outer gold ring empties during their turn (red near the end).
    /// </summary>
    [UxmlElement]
    public sealed partial class AvatarView : VisualElement
    {
        private const float LowTime = 0.25f;
        private const int EmoteMs = 2000;

        private readonly VisualElement picture;
        private readonly VisualElement emote;
        private readonly IVisualElementScheduledItem pulse;
        private readonly IVisualElementScheduledItem hideEmote;
        private string avatar;
        private string shownEmote;
        private int seat = -1;
        private float timer = -1f;
        private bool speaking;

        public AvatarView()
        {
            AddToClassList("avatar");
            pickingMode = PickingMode.Ignore;
            picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("avatar__picture");
            Add(picture);
            emote = new VisualElement { pickingMode = PickingMode.Ignore };
            emote.AddToClassList("avatar__emote");
            Add(emote);
            generateVisualContent += Draw;
            pulse = schedule.Execute(MarkDirtyRepaint).Every(33);
            pulse.Pause();
            hideEmote = schedule.Execute(() => emote.RemoveFromClassList("avatar__emote--open"));
            hideEmote.Pause();
        }

        /// <summary>Pops an emote above the portrait for 2 seconds, for example "laugh".</summary>
        public void ShowEmote(string picture)
        {
            if (shownEmote != null) emote.RemoveFromClassList("emote-" + shownEmote);
            shownEmote = picture;
            emote.AddToClassList("emote-" + picture);
            emote.AddToClassList("avatar__emote--open");
            hideEmote.ExecuteLater(EmoteMs);
        }

        /// <summary>The animal, for example "fox". Null shows an empty circle.</summary>
        public string Avatar
        {
            get => avatar;
            set
            {
                if (avatar == value) return;
                if (avatar != null) picture.RemoveFromClassList("avatar-" + avatar);
                avatar = value;
                if (avatar != null) picture.AddToClassList("avatar-" + avatar);
            }
        }

        /// <summary>Seat 0 to 7 for the ring colour, or -1 for no ring.</summary>
        public int Seat
        {
            get => seat;
            set { if (seat == value) return; seat = value; MarkDirtyRepaint(); }
        }

        /// <summary>Turn time left from 1 to 0, or -1 when it is not this player's turn.</summary>
        public float Timer
        {
            get => timer;
            set { if (Mathf.Approximately(timer, value)) return; timer = value; MarkDirtyRepaint(); }
        }

        public bool Speaking
        {
            get => speaking;
            set
            {
                if (speaking == value) return;
                speaking = value;
                if (speaking) pulse.Resume(); else pulse.Pause();
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float size = Mathf.Min(rect.width, rect.height);
            if (size <= 1f) return;

            Painter2D painter = context.painter2D;
            Vector2 centre = rect.center;
            float line = Mathf.Max(3f, size * 0.055f);
            float outer = size * 0.5f;

            // Cream outline, so the seat colour never sits straight on the tablecloth.
            Disc(painter, centre, outer - line, UiPalette.Cream);

            if (seat >= 0)
            {
                Color ring = UiPalette.Seat(seat);
                float width = line;
                if (speaking)
                {
                    float wave = UiMotion.Reduced ? 1f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                    ring = UiPalette.Gold;
                    width = line * (1.2f + 0.8f * wave);
                }
                Ring(painter, centre, outer - line * 2.2f, width, ring, 1f);
            }

            if (timer < 0f) return;
            Ring(painter, centre, outer - line * 0.5f, line, UiPalette.Plate, 1f);
            Ring(painter, centre, outer - line * 0.5f, line, timer < LowTime ? UiPalette.Danger : UiPalette.Gold, timer);
        }

        private static void Disc(Painter2D painter, Vector2 centre, float radius, Color colour)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            painter.Arc(centre, radius, 0f, 360f);
            painter.Fill();
        }

        private static void Ring(Painter2D painter, Vector2 centre, float radius, float width, Color colour, float amount)
        {
            if (amount <= 0f) return;
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(centre, radius, -90f, -90f + 360f * Mathf.Clamp01(amount));
            painter.Stroke();
        }
    }
}
