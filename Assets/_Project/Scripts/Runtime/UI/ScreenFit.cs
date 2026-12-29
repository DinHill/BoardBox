using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// How the interface fits one window: how big a layout pixel is, and which arrangement to use.
    /// The whole window is always used. Text and buttons keep a readable size, and the arrangement
    /// changes instead. Plain maths, so tests cover every window shape.
    /// </summary>
    public readonly struct ScreenFit
    {
        private const float CompactSide = 600f;
        private const float MinRegularHeight = 760f;
        private const float MaxRegularHeight = 1080f;
        private const float ShortHeight = 960f;
        private static readonly Vector2 CompactLandscape = new Vector2(960f, 540f);
        private static readonly Vector2 CompactUpright = new Vector2(540f, 900f);
        private static readonly Vector2 RegularUpright = new Vector2(800f, 1080f);
        private const float MinRegularWidth = 1280f;
        private const float ChatBesideWidth = 1400f;

        /// <summary>The chat panel at the side, with the space next to it.</summary>
        public const float ChatWidth = 392f;

        /// <param name="window">The window in browser pixels, not real screen pixels.</param>
        /// <param name="interfaceSize">The Interface size setting: 1 is normal.</param>
        public ScreenFit(Vector2 window, float interfaceSize)
        {
            IsCompact = Mathf.Min(window.x, window.y) < CompactSide;
            IsUpright = window.x < window.y;

            if (IsCompact || IsUpright)
            {
                Vector2 smallest = IsCompact ? (IsUpright ? CompactUpright : CompactLandscape) : RegularUpright;
                Scale = Mathf.Min(window.x / smallest.x, window.y / smallest.y);
            }
            else
            {
                float height = Mathf.Clamp(window.y, MinRegularHeight, MaxRegularHeight);
                Scale = Mathf.Min(window.y / height, window.x / MinRegularWidth);
            }
            Scale *= interfaceSize;
            Size = window / Scale;
            IsShort = !IsCompact && !IsUpright && Size.y < ShortHeight;
        }

        /// <summary>Browser pixels per layout pixel.</summary>
        public float Scale { get; }

        /// <summary>The window in layout pixels.</summary>
        public Vector2 Size { get; }

        /// <summary>A phone, or a window as small as one.</summary>
        public bool IsCompact { get; }

        /// <summary>Taller than wide.</summary>
        public bool IsUpright { get; }

        /// <summary>A laptop-height window: wide, but with less room from top to bottom.</summary>
        public bool IsShort { get; }

        /// <summary>The empty edge that no button, card or text may enter.</summary>
        public float Margin => IsCompact ? 14f : IsShort || IsUpright ? 20f : 28f;

        /// <summary>From the edge of the tablecloth to what lies on it, clear of the stitches and the round corners.</summary>
        public float ClothEdge => IsCompact ? 18f : IsShort || IsUpright ? 30f : 48f;

        /// <summary>The top bar's strip, with the space under it.</summary>
        public float BarHeight => IsCompact ? 68f : 80f;

        /// <summary>True when chat slides over the screen, because there is no room for it at the side.</summary>
        public bool IsDrawer => IsCompact || IsUpright || Size.x < ChatBesideWidth;

        // Fit the frame once per window change. A tab's text never participates in sizing.
        public Vector2 GuideSize(Vector2 available)
        {
            if (IsUpright) return Contain(available, new Vector2(720f, 1080f));
            return Contain(available, IsCompact ? new Vector2(960f, 500f) : new Vector2(1080f, 720f));
        }

        public Vector2 SettingsSize(Vector2 available)
        {
            // Keep room for the three interface-size buttons on short landscape screens.
            if (IsCompact && !IsUpright) return Contain(available, new Vector2(720f, 500f));
            return Contain(available, IsCompact ? new Vector2(540f, 756f) : new Vector2(720f, 720f));
        }

        private static Vector2 Contain(Vector2 available, Vector2 frame)
        {
            float scale = Mathf.Min(available.x / frame.x, available.y / frame.y);
            return frame * Mathf.Clamp01(scale);
        }
    }
}
