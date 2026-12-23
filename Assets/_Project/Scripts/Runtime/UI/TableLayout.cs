using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// Works out where everything on the Last Card table goes, from the free space and the number of
    /// players. Nothing leaves the space or covers something else, at any size: the tests check that.
    /// Reused, so a new layout makes no garbage.
    /// </summary>
    public sealed class TableLayout
    {
        public const int MaxOpponents = 7;
        private const float CardShape = 5f / 7f;
        private const float UprightShape = 1.15f;
        private const int UprightRow = 4;
        private const float LowTable = 640f;

        // How far the fanned hand leans out of its box, as a part of the card height.
        private const float FanRoom = 0.035f;
        private const float FanDrop = 0.03f;
        private const float FanAngle = 3.5f;

        private float gap;

        public float HandCard { get; private set; }
        public float PileCard { get; private set; }
        public float Avatar { get; private set; }
        public float YourAvatar { get; private set; }

        /// <summary>How far a playable card rises.</summary>
        public float Lift { get; private set; }

        /// <summary>True when the buttons sit next to each other, over an upright screen's hand.</summary>
        public bool IsUpright { get; private set; }

        public Rect Deck { get; private set; }
        public Rect Direction { get; private set; }

        /// <summary>The pile with its colour mark.</summary>
        public Rect Pile { get; private set; }
        public Rect Turn { get; private set; }
        public Rect You { get; private set; }
        public Rect Hand { get; private set; }
        public Rect Actions { get; private set; }

        /// <summary>Decorations. Empty when there is no free spot for them.</summary>
        public Rect LeftProp { get; private set; }
        public Rect RightProp { get; private set; }

        public int OpponentCount { get; private set; }
        public Rect[] Opponents { get; } = new Rect[MaxOpponents];

        public static float MarkSize(bool compact) => compact ? 44f : 60f;
        private static float WordsHeight(bool compact) => compact ? 28f : 36f;

        /// <param name="size">The free space, in layout pixels.</param>
        /// <param name="compact">Use the phone sizes for text and buttons.</param>
        public void Compute(Vector2 size, int opponents, bool compact)
        {
            OpponentCount = Mathf.Clamp(opponents, 0, MaxOpponents);
            gap = compact ? 8f : 16f;
            Lift = compact ? 16f : 26f;
            IsUpright = size.x < size.y * UprightShape;
            LeftProp = RightProp = Rect.zero;
            if (IsUpright) ComputeUpright(size, compact);
            else ComputeWide(size, compact);
        }

        /// <summary>Where one card of the hand goes inside <see cref="Hand"/>: its top left corner and its lean in degrees.</summary>
        public Vector2 HandCardAt(int index, int count, out float lean)
        {
            float width = HandCard * CardShape;
            float side = HandCard * FanRoom;
            float room = Hand.width - side * 2f;
            float step = count > 1 ? Mathf.Min(width * 1.05f, (room - width) / (count - 1)) : 0f;
            float half = (count - 1) * 0.5f;
            float along = count > 1 ? (index - half) / half : 0f;
            // Few cards lean less, so three cards do not look like a wide fan.
            float spread = Mathf.Min(1f, count / 7f);
            lean = along * FanAngle * spread;
            return new Vector2(side + (room - width - step * (count - 1)) * 0.5f + step * index,
                Lift + HandCard * (FanRoom + FanDrop * along * along * spread));
        }

        /// <summary>How much of each card shows beside the next one, when a hand has this many.</summary>
        public float HandStrip(int count)
        {
            float width = HandCard * CardShape;
            return count > 1 ? Mathf.Min(width, (Hand.width - HandCard * FanRoom * 2f - width) / (count - 1)) : width;
        }

        private float HandZone => Lift + HandCard * (1f + FanRoom * 2f + FanDrop);

        // Opponents along the top, piles in the middle, and one row at the bottom: you, your hand, the buttons.
        private void ComputeWide(Vector2 size, bool compact)
        {
            float words = WordsHeight(compact);
            float turnHeight = compact ? 44f : size.y < LowTable ? 48f : 60f;
            HandCard = Mathf.Clamp(size.y * (compact ? 0.33f : 0.27f), 100f, 230f);
            Avatar = Mathf.Clamp(size.y * 0.135f, 58f, 112f);
            float plate = Avatar + words;
            float handTop = size.y - HandZone;

            // The turn label goes under the piles, or beside them when there is no height for it.
            float middle = handTop - plate;
            float wanted = HandCard * 1.05f;
            float count = BadgeRoom(compact);
            bool isBeside = middle < wanted * 0.65f + count + turnHeight + gap * 3f;
            float label = isBeside ? 0f : turnHeight + gap;
            PileCard = Mathf.Min(wanted, middle - gap * 2f - count - label);
            float block = PileCard + count + label;
            float top = plate + (middle - block) * 0.5f;
            float half = PlacePiles(size.x * 0.5f, top, compact);

            float side = size.x * 0.5f - half - gap;
            Turn = isBeside
                ? new Rect(Mathf.Max(0f, side - 250f), top + (PileCard - turnHeight) * 0.5f, Mathf.Min(250f, side), turnHeight)
                : new Rect(size.x * 0.5f - Mathf.Min(half, 230f), top + PileCard + count + gap, Mathf.Min(half, 230f) * 2f, turnHeight);

            PlaceArc(size.x, plate, top, handTop, half, compact);
            PlaceBottomRow(size, handTop, words, compact);
            if (!compact && !isBeside) PlaceProps(size, plate, half);
        }

        private void PlaceArc(float width, float plate, float pilesTop, float handTop, float pilesHalf, bool compact)
        {
            if (OpponentCount == 0) return;
            float spacing = Mathf.Min(width / OpponentCount, compact ? 210f : 430f);
            float plateWidth = Mathf.Min(spacing - 6f, compact ? 130f : 190f);
            float middle = (OpponentCount - 1) * 0.5f;
            for (int i = 0; i < OpponentCount; i++)
            {
                float offset = (i - middle) * spacing;
                float y = 0f;
                if (!compact && OpponentCount > 1)
                {
                    // The players at the ends sit lower, round the table. The ones over the piles stay above them.
                    float along = Mathf.Abs(offset) / (middle * spacing);
                    bool isClear = Mathf.Abs(offset) - plateWidth * 0.5f >= pilesHalf + gap;
                    float lowest = (isClear ? handTop : pilesTop) - gap - plate;
                    y = Mathf.Clamp(handTop * (OpponentCount > 3 ? 0.42f : 0.3f) * along * along, 0f, Mathf.Max(0f, lowest));
                }
                Opponents[i] = new Rect(width * 0.5f + offset - plateWidth * 0.5f, y, plateWidth, plate);
            }
        }

        // Kept together in the middle, so nothing you need sits in a corner of a wide screen.
        private void PlaceBottomRow(Vector2 size, float handTop, float words, bool compact)
        {
            float side = compact ? 138f : 200f;
            float room = Mathf.Min(size.x - (side + gap) * 2f, HandCard * CardShape * 8f);
            Hand = new Rect((size.x - room) * 0.5f, handTop, room, HandZone);

            float cardMiddle = handTop + Lift + HandCard * (FanRoom + 0.5f);
            YourAvatar = Mathf.Min(Avatar * 1.2f, HandCard - words);
            float you = YourAvatar + words;
            You = new Rect(Hand.xMin - gap - side, cardMiddle - you * 0.5f, side, you);
            float buttons = ButtonHeight * 2f + gap;
            float top = Mathf.Min(cardMiddle - buttons * 0.5f, size.y - buttons);
            Actions = new Rect(Hand.xMax + gap, top, side, buttons);
        }

        private void PlaceProps(Vector2 size, float plate, float pilesHalf)
        {
            float top = plate;
            if (OpponentCount > 0) top = Opponents[0].yMax;
            float bottom = Mathf.Min(You.yMin, Hand.yMin);
            float width = size.x * 0.5f - pilesHalf - gap;
            float across = Mathf.Min(170f, Mathf.Min(bottom - top - gap * 2f, width - gap * 2f));
            if (across < 110f) return;
            float y = top + (bottom - top - across) * 0.5f;
            float x = Mathf.Clamp(You.center.x - across * 0.5f, 0f, width - across - gap);
            LeftProp = new Rect(x, y, across, across);
            RightProp = new Rect(size.x - x - across, y, across, across);
        }

        // Upright: opponents in rows of four, piles, turn, then you and the buttons over a hand as wide as the screen.
        private void ComputeUpright(Vector2 size, bool compact)
        {
            float words = WordsHeight(compact);
            float turnHeight = compact ? 44f : 60f;
            HandCard = Mathf.Clamp(Mathf.Min(size.y * 0.2f, size.x * 0.34f), 100f, 230f);
            Avatar = Mathf.Clamp(size.y * 0.08f, 58f, 100f);
            float plate = Avatar + words;

            int rows = OpponentCount > UprightRow ? 2 : 1;
            int first = rows == 1 ? OpponentCount : (OpponentCount + 1) / 2;
            float spacing = Mathf.Min(size.x / Mathf.Max(1, first), compact ? 160f : 220f);
            float plateWidth = Mathf.Min(spacing - 2f, compact ? 130f : 190f);
            for (int i = 0; i < OpponentCount; i++)
            {
                int row = i < first ? 0 : 1;
                int inRow = row == 0 ? first : OpponentCount - first;
                float offset = (i - row * first - (inRow - 1) * 0.5f) * spacing;
                Opponents[i] = new Rect(size.x * 0.5f + offset - plateWidth * 0.5f, row * (plate + gap), plateWidth, plate);
            }
            float opponentsEnd = rows * (plate + gap) - gap;

            float handTop = size.y - HandZone;
            Hand = new Rect(0f, handTop, size.x, HandZone);
            YourAvatar = Avatar;
            float rowTop = handTop - gap - plate;
            float side = compact ? 130f : 190f;
            You = new Rect(0f, rowTop, side, plate);
            float actions = Mathf.Min(size.x - side - gap, (compact ? 140f : 190f) * 2f + gap);
            Actions = new Rect(size.x - actions, rowTop + (plate - ButtonHeight) * 0.5f, actions, ButtonHeight);

            float middle = rowTop - opponentsEnd;
            float count = BadgeRoom(compact);
            PileCard = Mathf.Min(HandCard * 1.15f, middle - gap * 3f - count - turnHeight);
            float block = PileCard + count + gap + turnHeight;
            float top = opponentsEnd + (middle - block) * 0.5f;
            float half = PlacePiles(size.x * 0.5f, top, compact);
            half = Mathf.Min(size.x * 0.5f, Mathf.Max(half, 180f));
            Turn = new Rect(size.x * 0.5f - half, top + PileCard + count + gap, half * 2f, turnHeight);
        }

        /// <summary>The height of a button, the same on every screen.</summary>
        public const float ButtonHeight = 64f;

        // The number of cards left hangs half under the deck.
        private static float BadgeRoom(bool compact) => compact ? 12f : 16f;

        // Returns half the width that the deck, the arrows and the pile take up.
        private float PlacePiles(float centre, float top, bool compact)
        {
            float width = PileCard * CardShape;
            float arrows = compact ? 40f : 56f;
            float space = compact ? 24f : 36f;
            float mark = MarkSize(compact) * 0.5f;
            Direction = new Rect(centre - arrows * 0.5f, top + (PileCard - arrows) * 0.5f, arrows, arrows);
            Deck = new Rect(Direction.xMin - space - width, top, width, PileCard);
            Pile = new Rect(Direction.xMax + space, top, width + mark, PileCard);
            return arrows * 0.5f + space + width + mark;
        }
    }
}
