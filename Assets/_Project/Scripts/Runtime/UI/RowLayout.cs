using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// Works out where everything on the Five in a Row table goes: the paper, the two players, the queue of people who
    /// wait, and the controls. Beside the paper when the space is wide, above and below it when it is not. The tests
    /// check that nothing leaves the space or covers something else.
    /// </summary>
    public sealed class RowLayout
    {
        public const int MaxWaiting = 6;
        private const int WideColumns = 2;

        // Above the paper, up to six people wait beside one plate.
        private const float QueueShare = 0.56f;

        public Rect Board { get; private set; }

        /// <summary>The player at the bottom, which is you when you play.</summary>
        public Rect Near { get; private set; }

        /// <summary>The player at the top.</summary>
        public Rect Far { get; private set; }

        /// <summary>The line that says whose turn it is, and the Place button.</summary>
        public Rect Controls { get; private set; }

        /// <summary>The heading over the people who wait. Empty when nobody does.</summary>
        public Rect QueueTitle { get; private set; }
        public Rect[] Queue { get; } = new Rect[MaxWaiting];
        public float Avatar { get; private set; }
        public float QueueAvatar { get; private set; }

        /// <summary>True when the players are above and below the paper. The queue then has no room for names.</summary>
        public bool IsStacked { get; private set; }

        /// <param name="size">The free space, in layout pixels.</param>
        /// <param name="compact">Use the phone sizes for text and buttons.</param>
        /// <param name="words">The height of the text under a portrait.</param>
        /// <param name="waiting">How many people are in the queue.</param>
        public void Compute(Vector2 size, bool compact, float words, int waiting)
        {
            float gap = compact ? 8f : 16f;
            float column = compact ? 150f : 190f;
            float title = waiting > 0 ? (compact ? 22f : 28f) : 0f;
            float wide = Mathf.Min(size.y, size.x - (column + gap) * 2f);
            float avatar = compact ? 58f : Mathf.Clamp(size.y * 0.07f, 58f, 96f);
            float controls = Mathf.Max(avatar + words, compact ? 96f : 112f);
            float stacked = Mathf.Min(size.x, size.y - (avatar + words) - controls - gap * 2f);
            IsStacked = stacked > wide;
            if (IsStacked) ComputeStacked(size, stacked, avatar, words, controls, gap, title, waiting);
            else ComputeWide(size, wide, words, gap, title, compact);
        }

        private void ComputeWide(Vector2 size, float board, float words, float gap, float title, bool compact)
        {
            Board = new Rect((size.x - board) * 0.5f, (size.y - board) * 0.5f, board, board);
            float column = Mathf.Min(compact ? 220f : 320f, Board.x - gap);
            Avatar = Mathf.Clamp(size.y * 0.13f, 58f, 120f);
            float plate = Avatar + words;
            float left = Board.x - gap - column;
            Near = new Rect(left, size.y - plate, column, plate);
            Far = new Rect(Board.xMax + gap, 0f, column, plate);
            Controls = new Rect(Far.x, plate + gap, column, size.y - plate - gap);
            QueueTitle = new Rect(left, 0f, column, title);
            float width = column / WideColumns;
            float height = (Near.y - gap - title) / (MaxWaiting / WideColumns);
            QueueAvatar = Mathf.Min(compact ? 58f : 84f, height - words - 4f, width - 8f);
            for (int i = 0; i < MaxWaiting; i++)
                Queue[i] = new Rect(left + i % WideColumns * width, title + i / WideColumns * height, width, QueueAvatar + words);
        }

        private void ComputeStacked(Vector2 size, float board, float avatar, float words, float controls, float gap, float title, int waiting)
        {
            Avatar = avatar;
            float plate = avatar + words;
            float top = (size.y - board - plate - controls - gap * 2f) * 0.5f;
            Board = new Rect((size.x - board) * 0.5f, top + plate + gap, board, board);
            float width = Mathf.Min(size.x, Mathf.Max(board, 480f));
            float x = (size.x - width) * 0.5f;
            float half = (width - gap) * 0.5f;
            float queue = (width - gap) * QueueShare;
            Far = new Rect(x + queue + gap, top, width - gap - queue, plate);
            float under = Board.yMax + gap;
            Near = new Rect(x, under + (controls - plate) * 0.5f, half, plate);
            Controls = new Rect(x + width - half, under, half, controls);
            QueueTitle = new Rect(x, top, queue, title);
            float step = Mathf.Min(plate - title + 4f, queue / Mathf.Max(1, waiting));
            QueueAvatar = Mathf.Min(step - 2f, plate - title);
            for (int i = 0; i < MaxWaiting; i++) Queue[i] = new Rect(x + i * step, top + title, step, QueueAvatar);
        }
    }
}
