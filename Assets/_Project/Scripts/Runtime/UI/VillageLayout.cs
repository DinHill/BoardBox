using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// Works out where everything on the Full Moon screen goes: the players on both sides of the village, or over it on
    /// an upright screen. Nothing leaves the space or covers something else: the tests check that.
    /// </summary>
    public sealed class VillageLayout
    {
        public const int MaxPlayers = 8;
        private const float UprightShape = 1.15f;
        private const int Columns = 2;
        private const int Rows = 2;

        public float Avatar { get; private set; }
        public bool IsUpright { get; private set; }
        public int PlayerCount { get; private set; }
        public Rect[] Players { get; } = new Rect[MaxPlayers];

        /// <summary>The picture of the village, with the text and buttons on it.</summary>
        public Rect Village { get; private set; }

        /// <summary>The height of a name and of the line under it.</summary>
        public static float WordsHeight(bool compact) => compact ? 45f : 58f;

        public void Compute(Vector2 size, int players, bool compact)
        {
            PlayerCount = Mathf.Clamp(players, 0, MaxPlayers);
            IsUpright = size.x < size.y * UprightShape;
            float gap = compact ? 8f : 16f;
            float words = WordsHeight(compact);
            float widest = compact ? 130f : 190f;
            int first = (PlayerCount + 1) / 2;
            if (IsUpright)
            {
                Avatar = Mathf.Clamp(size.y * 0.085f, 52f, 104f);
                float plate = Avatar + words;
                float spacing = size.x / Mathf.Max(1, first);
                for (int i = 0; i < PlayerCount; i++)
                {
                    int row = i < first ? 0 : 1;
                    int inRow = row == 0 ? first : PlayerCount - first;
                    float middle = size.x * 0.5f + (i - row * first - (inRow - 1) * 0.5f) * spacing;
                    float width = Mathf.Min(spacing - 4f, widest);
                    Players[i] = new Rect(middle - width * 0.5f, row * (plate + gap), width, plate);
                }
                float top = Rows * (plate + gap);
                Village = new Rect(0f, top, size.x, size.y - top);
                return;
            }

            float centre = Mathf.Clamp(size.x * 0.46f, 360f, 900f);
            float across = Mathf.Min((size.x - centre - gap * 2f) / (Columns * 2), widest);
            float down = size.y / Rows;
            Avatar = Mathf.Clamp(Mathf.Min(down - words - gap, across - 8f), 44f, 124f);
            float height = Avatar + words;
            for (int i = 0; i < PlayerCount; i++)
            {
                bool isLeft = i < first;
                int place = isLeft ? i : i - first;
                int inBlock = isLeft ? first : PlayerCount - first;
                int row = place / Columns;
                int inRow = Mathf.Min(Columns, inBlock - row * Columns);
                float block = isLeft ? 0f : size.x - across * Columns;
                float x = block + (place % Columns + (Columns - inRow) * 0.5f) * across;
                // One row alone sits in the middle of the height.
                float y = inBlock <= Columns ? (size.y - height) * 0.5f : row * down + (down - height) * 0.5f;
                Players[i] = new Rect(x + 2f, y, across - 4f, height);
            }
            float side = across * Columns + gap;
            Village = new Rect(side, 0f, size.x - side * 2f, size.y);
        }
    }
}
