using System.Collections.Generic;
using BaseGame.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A QR code to scan with a phone, always dark on light: many cameras cannot read it the other way round.</summary>
    public sealed class QrView : VisualElement
    {
        private const int Corners = 4;
        private const int CornersOfTriangles = 6;

        /// <summary>The dark parts as x, y and length, one for all dark squares next to each other in a row.</summary>
        private readonly List<Vector3Int> bars = new List<Vector3Int>();
        private readonly int squares;

        /// <param name="text">What the phone reads, for example a room link.</param>
        public QrView(string text)
        {
            QrCode code = QrCode.Make(text);
            squares = code.Size + QrCode.Quiet * 2;
            for (int y = 0; y < code.Size; y++)
            {
                for (int x = 0; x < code.Size; x++)
                {
                    if (!code[x, y]) continue;
                    int from = x;
                    while (x + 1 < code.Size && code[x + 1, y]) x++;
                    bars.Add(new Vector3Int(from + QrCode.Quiet, y + QrCode.Quiet, x + 1 - from));
                }
            }
            pickingMode = PickingMode.Ignore;
            AddToClassList("qr");
            generateVisualContent += Draw;
        }

        /// <summary>
        /// Plain triangles, not the painter: its soft edges leave thin light lines between the rows, and then a
        /// camera may not read the code.
        /// </summary>
        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            float square = Mathf.Min(box.width, box.height) / squares;
            if (!(square > 0f)) return;
            MeshWriteData mesh = context.Allocate(bars.Count * Corners, bars.Count * CornersOfTriangles);
            for (int i = 0; i < bars.Count; i++)
            {
                Vector3Int bar = bars[i];
                float left = box.xMin + bar.x * square;
                float right = box.xMin + (bar.x + bar.z) * square;
                float top = box.yMin + bar.y * square;
                float bottom = box.yMin + (bar.y + 1) * square;
                AddCorner(mesh, left, top);
                AddCorner(mesh, right, top);
                AddCorner(mesh, right, bottom);
                AddCorner(mesh, left, bottom);
                int first = i * Corners;
                mesh.SetNextIndex((ushort)first);
                mesh.SetNextIndex((ushort)(first + 1));
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)first);
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)(first + 3));
            }
        }

        private static void AddCorner(MeshWriteData mesh, float x, float y)
        {
            mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = UiPalette.Ink });
        }
    }
}
