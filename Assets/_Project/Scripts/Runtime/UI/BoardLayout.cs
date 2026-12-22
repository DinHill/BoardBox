using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// Works out where everything on a board game's table goes: a square board, a plate at each of its corners,
    /// and two places for controls. Beside the board when the space is wide, above and below it when it is not.
    /// Nothing leaves the space or covers something else, at any size: the tests check that.
    /// </summary>
    public sealed class BoardLayout
    {
        public const int Corners = 4;
        public const int BottomLeft = 0;
        public const int TopLeft = 1;
        public const int TopRight = 2;
        public const int BottomRight = 3;

        // Upright, the left controls get a little more than half: four horses need it.
        private const float LeftShare = 0.55f;

        public Rect Board { get; private set; }

        /// <summary>The plates, clockwise from the bottom left corner, which is yours.</summary>
        public Rect[] Plates { get; } = new Rect[Corners];

        /// <summary>The place for controls on the left, for example the horse bar.</summary>
        public Rect Left { get; private set; }

        /// <summary>The place for controls on the right, for example the Roll button.</summary>
        public Rect Right { get; private set; }
        public float Avatar { get; private set; }

        /// <summary>True when the controls are in a row under the board.</summary>
        public bool IsStacked { get; private set; }

        /// <param name="size">The free space, in layout pixels.</param>
        /// <param name="compact">Use the phone sizes for text and buttons.</param>
        /// <param name="words">The height of the text under a portrait.</param>
        public void Compute(Vector2 size, bool compact, float words)
        {
            float gap = compact ? 8f : 16f;
            float column = compact ? 150f : 190f;
            float wide = Mathf.Min(size.y, size.x - (column + gap) * 2f);

            float rowAvatar = compact ? 58f : Mathf.Clamp(size.y * 0.07f, 58f, 96f);
            float controls = compact ? 92f : 104f;
            float stacked = Mathf.Min(size.x, size.y - (rowAvatar + words + gap) * 2f - controls - gap);

            IsStacked = stacked > wide;
            if (IsStacked) ComputeStacked(size, stacked, rowAvatar, words, controls, gap, compact);
            else ComputeWide(size, wide, words, gap, compact);
        }

        private void ComputeWide(Vector2 size, float board, float words, float gap, bool compact)
        {
            Board = new Rect((size.x - board) * 0.5f, (size.y - board) * 0.5f, board, board);
            float column = Mathf.Min(compact ? 220f : 320f, Board.x - gap);
            Avatar = Mathf.Clamp(size.y * 0.13f, 58f, 120f);
            float plate = Avatar + words;
            float left = Board.x - gap - column;
            float right = Board.xMax + gap;
            float bottom = size.y - plate;
            Plates[BottomLeft] = new Rect(left, bottom, column, plate);
            Plates[TopLeft] = new Rect(left, 0f, column, plate);
            Plates[TopRight] = new Rect(right, 0f, column, plate);
            Plates[BottomRight] = new Rect(right, bottom, column, plate);
            float room = bottom - plate - gap * 2f;
            Left = new Rect(left, plate + gap, column, room);
            Right = new Rect(right, plate + gap, column, room);
        }

        private void ComputeStacked(Vector2 size, float board, float avatar, float words, float controls, float gap, bool compact)
        {
            Avatar = avatar;
            float plate = avatar + words;
            float block = board + (plate + gap) * 2f + controls + gap;
            float top = (size.y - block) * 0.5f;
            Board = new Rect((size.x - board) * 0.5f, top + plate + gap, board, board);
            // Over a small board the plates may be wider than it.
            float width = Mathf.Min(size.x, Mathf.Max(board, compact ? 480f : 640f));
            float x = (size.x - width) * 0.5f;
            float half = Mathf.Min(compact ? 230f : 300f, (width - gap) * 0.5f);
            float under = Board.yMax + gap;
            Plates[TopLeft] = new Rect(x, top, half, plate);
            Plates[TopRight] = new Rect(x + width - half, top, half, plate);
            Plates[BottomLeft] = new Rect(x, under, half, plate);
            Plates[BottomRight] = new Rect(x + width - half, under, half, plate);
            float row = under + plate + gap;
            float left = (width - gap) * LeftShare;
            Left = new Rect(x, row, left, controls);
            Right = new Rect(x + left + gap, row, width - gap - left, controls);
        }
    }
}
