using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    // The frame is a single painting. Move only the vertices around its props,
    // keeping the curtain, table edge and corners registered to the viewport.
    internal sealed class HomeStage
    {
        private const float Width = 1672f, Height = 941f;
        private const float FrameTime = 1f / 25f;
        private static readonly CustomStyleProperty<Texture2D> Art = new("--stage-art");
        private static readonly Vector2[] Bulbs = {
            new(320, 24), new(389, 50), new(495, 60), new(595, 45), new(656, 21),
            new(1015, 22), new(1083, 47), new(1180, 60), new(1279, 51), new(1359, 25)
        };
        // Coordinates in the source painting. Extra cuts isolate the plants,
        // top of the popcorn bowl and blue pawn from their neighbours.
        private static readonly float[] X = { 0, 14, 40, 72, 95, 110, 126, 141, 155, 190,
            1430, 1458, 1472, 1491, 1512, 1527, 1560, 1590, 1635, 1660, Width };
        private static readonly float[] Y = { 600, 630, 670, 708, 728, 738, 754, 778, 800, 832, 870, 880, 899, Height };
        private static readonly Vector2[] Halo = MakeHalo();
        private readonly VisualElement frame;
        private Texture2D texture;
        private float time, elapsed, bounce, pop, popTime = -6f;
        private float lift;
        private float extraWidth;
        private float extraHeight;

        public HomeStage(VisualElement frame)
        {
            this.frame = frame;
            frame.RegisterCallback<CustomStyleResolvedEvent>(ev =>
            {
                if (ev.customStyle.TryGetValue(Art, out Texture2D image))
                {
                    texture = image;
                    frame.MarkDirtyRepaint();
                }
            });
            frame.generateVisualContent += Draw;
        }

        public void Bounce() => bounce = 0.4f;

        public void Stop()
        {
            lift = bounce = pop = elapsed = time = 0f;
            popTime = -6f;
            frame.MarkDirtyRepaint();
        }

        public void Tick(float dt)
        {
            time += dt;
            bounce = Mathf.Max(0f, bounce - dt);
            elapsed += dt;
            if (elapsed < FrameTime) return;
            // Ease into a repeated tap instead of snapping the pawn to rest.
            lift = Mathf.MoveTowards(lift, 7f * Mathf.Sin(bounce * Mathf.PI / 0.4f), elapsed * 64f);
            popTime += elapsed - elapsed % FrameTime;
            if (popTime >= 0.42f) popTime -= 15f;
            float p = popTime / 0.42f;
            pop = p > 0f && p < 1f ? 9f * 4f * p * (1f - p) : 0f;
            elapsed %= FrameTime;
            frame.MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (texture == null) return;
            var size = frame.contentRect.size;
            var scale = new Vector2(Mathf.Min(size.x / Width, size.y / Height), size.y / Height);
            // Keep the bulbs, tassels, tabletop and props at their painted proportions.
            // Only the plain side curtains between the tassels and leaves can grow taller.
            if (size.y > size.x) scale.y = scale.x;
            extraHeight = Mathf.Max(0f, size.y - Height * scale.y);
            // On wide screens extend only the plain fabric between the strings
            // and the empty table between the props.
            extraWidth = size.x - Width * scale.x;
            // Leave the large transparent middle out of the draw entirely.
            int cols = X.Length, rows = Y.Length;
            const int borderVertices = 28;
            var mesh = context.Allocate(borderVertices + cols * rows, 42 + (cols - 1) * (rows - 1) * 6, texture);
            Strip(mesh, scale, 0, 0, 705, 160, 0);
            Strip(mesh, scale, 705, 0, Width - 705, 160, 4);
            Strip(mesh, scale, Width - 705, 0, Width, 160, 8);
            Strip(mesh, scale, 0, 160, 150, 400, 12);
            Strip(mesh, scale, Width - 150, 160, Width, 400, 16);
            Strip(mesh, scale, 0, 400, 150, 600, 20);
            Strip(mesh, scale, Width - 150, 400, Width, 600, 24);
            float left = 3f * Mathf.Sin(time * 0.93f);
            float right = 3.5f * Mathf.Sin(time * 0.79f);
            for (int row = 0; row < rows; row++)
            {
                float y = Y[row];
                float sway = Mathf.Clamp01((770f - y) / 140f) * Mathf.Clamp01((y - 600f) / 30f);
                for (int col = 0; col < cols; col++)
                {
                    float x = X[col];
                    float dx = x >= 14 && x <= 95 ? left * sway : x >= 1590 && x <= 1660 ? right * sway : 0f;
                    float dy = 0f;
                    if (x >= 110 && x <= 141 && y >= 708 && y <= 738)
                        dy = -pop * (x == 126 ? 1f : 0.45f);
                    if (x >= 1458 && x <= 1527 && y >= 800 && y <= 880)
                        dy = -lift * (x == 1458 || x == 1527 ? 0.35f : 1f);
                    Point(mesh, scale, x, y, dx, dy);
                    if (row + 1 < rows && col + 1 < cols) Quad(mesh, borderVertices + row * cols + col, cols);
                }
            }
            DrawLights(context, scale);
        }

        private void Strip(MeshWriteData mesh, Vector2 scale, float x, float y, float endX, float endY, int start)
        {
            Point(mesh, scale, x, y);
            Point(mesh, scale, endX, y);
            Point(mesh, scale, x, endY);
            Point(mesh, scale, endX, endY);
            Quad(mesh, start, 2);
        }

        private float Offset(float x) => x > Width / 2f ? extraWidth : 0f;

        private void Point(MeshWriteData mesh, Vector2 scale, float x, float y, float dx = 0f, float dy = 0f)
        {
            mesh.SetNextVertex(new Vertex {
                position = new Vector3((x + dx) * scale.x + Offset(x), (y + dy) * scale.y + (y >= 600f ? extraHeight : 0f), Vertex.nearZ),
                uv = new Vector2(x / Width, 1f - y / Height), tint = Color.white
            });
        }

        private static void Quad(MeshWriteData mesh, int start, int stride)
        {
            mesh.SetNextIndex((ushort)start);
            mesh.SetNextIndex((ushort)(start + 1));
            mesh.SetNextIndex((ushort)(start + stride));
            mesh.SetNextIndex((ushort)(start + 1));
            mesh.SetNextIndex((ushort)(start + stride + 1));
            mesh.SetNextIndex((ushort)(start + stride));
        }

        private static Vector2[] MakeHalo()
        {
            var points = new Vector2[12];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * (2f * Mathf.PI / points.Length);
                points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 43f;
            }
            return points;
        }

        private void DrawLights(MeshGenerationContext context, Vector2 scale)
        {
            int sides = Halo.Length;
            var lights = context.Allocate(Bulbs.Length * (sides + 1), Bulbs.Length * sides * 3);
            for (int i = 0; i < Bulbs.Length; i++)
            {
                int start = i * (sides + 1);
                Vector2 center = Bulbs[i] * scale;
                center.x += Offset(Bulbs[i].x);
                byte alpha = (byte)(46f + 30f * Mathf.Sin(time * 1.65f + i * 0.84f));
                lights.SetNextVertex(new Vertex { position = new Vector3(center.x, center.y, Vertex.nearZ),
                    tint = new Color32(255, 198, 97, alpha) });
                for (int j = 0; j < sides; j++)
                {
                    Vector2 edge = center + Halo[j] * scale;
                    lights.SetNextVertex(new Vertex { position = new Vector3(edge.x, edge.y, Vertex.nearZ),
                        tint = new Color32(255, 161, 48, 0) });
                    lights.SetNextIndex((ushort)start);
                    lights.SetNextIndex((ushort)(start + 1 + j));
                    lights.SetNextIndex((ushort)(start + 1 + (j + 1) % sides));
                }
            }
        }
    }
}
