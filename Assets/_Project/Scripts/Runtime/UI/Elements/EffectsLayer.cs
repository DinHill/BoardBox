using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Short effects over a table: paper bursts and flying coins, all in one drawing. It rests when nothing moves,
    /// and with Reduce motion on it shows nothing.
    /// </summary>
    public sealed class EffectsLayer : VisualElement
    {
        private const int FrameMs = 16;
        private const int MostAtOnce = 8;
        private const int Pieces = 14;
        private const float BurstSeconds = 0.65f;
        private const float CoinGap = 0.045f;

        private readonly List<Burst> bursts = new List<Burst>(MostAtOnce);
        private readonly List<CoinRun> coins = new List<CoinRun>(MostAtOnce);
        private readonly IVisualElementScheduledItem frames;

        public EffectsLayer()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("table__layer");
            generateVisualContent += Draw;
            frames = schedule.Execute(NextFrame).Every(FrameMs);
            frames.Pause();
        }

        /// <summary>Paper flies out of a point.</summary>
        /// <param name="at">In this layer's own space. See <see cref="CentreOf"/>.</param>
        /// <param name="second">The other colour of the paper.</param>
        public void Pop(Vector2 at, float radius, Color first, Color second)
        {
            if (UiMotion.Reduced || bursts.Count >= MostAtOnce) return;
            bursts.Add(new Burst { At = at, Radius = radius, First = first, Second = second, Start = Time.unscaledTime });
            frames.Resume();
        }

        /// <summary>Coins fly from one place to another.</summary>
        /// <param name="seconds">From the first coin leaving to the last one landing.</param>
        public void Pay(Vector2 from, Vector2 to, int count, float size, float seconds)
        {
            if (UiMotion.Reduced || coins.Count >= MostAtOnce) return;
            coins.Add(new CoinRun { From = from, To = to, Count = count, Size = size, Seconds = seconds, Start = Time.unscaledTime });
            frames.Resume();
        }

        /// <summary>The middle of another element, in this layer's space.</summary>
        public Vector2 CentreOf(VisualElement element) => this.WorldToLocal(element.worldBound.center);

        public void Stop()
        {
            bursts.Clear();
            coins.Clear();
            frames.Pause();
            MarkDirtyRepaint();
        }

        private void NextFrame()
        {
            if (UiMotion.Reduced)
            {
                Stop();
                return;
            }
            float now = Time.unscaledTime;
            bursts.RemoveAll(burst => now - burst.Start > BurstSeconds);
            coins.RemoveAll(run => now - run.Start > run.Seconds);
            if (bursts.Count == 0 && coins.Count == 0) frames.Pause();
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            float now = Time.unscaledTime;
            foreach (Burst burst in bursts) DrawBurst(painter, burst, Mathf.Clamp01((now - burst.Start) / BurstSeconds));
            foreach (CoinRun run in coins) DrawCoins(painter, run, now - run.Start);
        }

        private static void DrawBurst(Painter2D painter, Burst burst, float amount)
        {
            float far = 1f - (1f - amount) * (1f - amount) * (1f - amount);
            float left = 1f - amount;
            Color ring = burst.First;
            ring.a = left * 0.7f;
            if (left > 0.02f) Paint.Ring(painter, burst.At, burst.Radius * (0.35f + 0.65f * far), burst.Radius * 0.14f * left, ring);
            for (int i = 0; i < Pieces; i++)
            {
                float angle = (i + 0.5f * (i % 3)) * Mathf.PI * 2f / Pieces;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float reach = burst.Radius * (i % 2 == 0 ? 1.15f : 0.85f);
                Vector2 at = burst.At + way * reach * (0.3f + 0.7f * far) + new Vector2(0f, burst.Radius * 0.35f * amount * amount);
                float size = burst.Radius * (i % 2 == 0 ? 0.12f : 0.09f) * left;
                if (size < 0.5f) continue;
                Color colour = i % 2 == 0 ? burst.First : burst.Second;
                float turn = angle + amount * (i % 2 == 0 ? 6f : -5f);
                Vector2 x = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * size;
                Vector2 y = new Vector2(-x.y, x.x) * (0.18f + 0.55f * Mathf.Abs(Mathf.Cos(turn * 1.7f)));
                Paint.Shape(painter, colour, at - x - y, at + x - y, at + x + y, at - x + y);
            }
        }

        private static void DrawCoins(Painter2D painter, CoinRun run, float time)
        {
            float flight = Mathf.Max(0.1f, run.Seconds - (run.Count - 1) * CoinGap);
            Vector2 way = run.To - run.From;
            var side = new Vector2(-way.y, way.x).normalized;
            for (int i = 0; i < run.Count; i++)
            {
                float amount = (time - i * CoinGap) / flight;
                if (amount <= 0f || amount >= 1f) continue;
                float eased = amount * amount * (3f - 2f * amount);
                float bow = Mathf.Sin(amount * Mathf.PI) * run.Size * (1.2f + 0.9f * (i % 3));
                Vector2 at = Vector2.Lerp(run.From, run.To, eased) + side * bow * (i % 2 == 0 ? 1f : -1f);
                float lift = Mathf.Sin(amount * Mathf.PI);
                float size = run.Size * (0.75f + 0.42f * lift);
                Paint.Disc(painter, at + Vector2.up * size * 0.28f * lift, size * 0.46f, new Color(0f, 0f, 0f, 0.22f));
                Coin(painter, at, size);
            }
        }

        /// <summary>One gold coin with a star on it.</summary>
        public static void Coin(Painter2D painter, Vector2 at, float size)
        {
            float radius = size * 0.5f;
            Paint.Disc(painter, at + new Vector2(0f, radius * 0.14f), radius, UiPalette.GoldDark);
            Paint.Disc(painter, at, radius, UiPalette.Gold);
            Paint.Ring(painter, at, radius * 0.76f, radius * 0.12f, UiPalette.GoldDark);
            Paint.Star(painter, at, radius * 0.5f, UiPalette.Cream);
        }

        private struct Burst
        {
            public Vector2 At;
            public float Radius;
            public Color First;
            public Color Second;
            public float Start;
        }

        private struct CoinRun
        {
            public Vector2 From;
            public Vector2 To;
            public int Count;
            public float Size;
            public float Seconds;
            public float Start;
        }
    }
}
