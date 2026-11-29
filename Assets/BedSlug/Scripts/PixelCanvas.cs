using System.Collections.Generic;
using UnityEngine;

namespace BedSlug
{
    /// <summary>Tiny pixel canvas used to paint all sprites in code. (0,0) is bottom-left.</summary>
    public class PixelCanvas
    {
        public const int PPU = 16;
        public readonly int W, H;
        readonly Color32[] px;

        public PixelCanvas(int w, int h)
        {
            W = w; H = h;
            px = new Color32[w * h];
        }

        public void Set(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            px[y * W + x] = c;
        }

        public Color Get(int x, int y) => (x < 0 || y < 0 || x >= W || y >= H) ? Color.clear : (Color)px[y * W + x];

        public void Rect(int x0, int y0, int w, int h, Color c)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    Set(x, y, c);
        }

        public void Frame(int x0, int y0, int w, int h, Color c)
        {
            for (int x = x0; x < x0 + w; x++) { Set(x, y0, c); Set(x, y0 + h - 1, c); }
            for (int y = y0; y < y0 + h; y++) { Set(x0, y, c); Set(x0 + w - 1, y, c); }
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1f) Set(x, y, c);
                }
        }

        /// <summary>Draw a dark outline around every opaque pixel cluster (into clear pixels).</summary>
        public void Outline(Color c)
        {
            var copy = (Color32[])px.Clone();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (copy[y * W + x].a > 0) continue;
                    bool n = false;
                    for (int k = 0; k < 4 && !n; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx >= 0 && ny >= 0 && nx < W && ny < H && copy[ny * W + nx].a > 0) n = true;
                    }
                    if (n) px[y * W + x] = c;
                }
        }

        /// <summary>Paint a char grid (top row first) at (x0,y0) = bottom-left.</summary>
        public void Grid(string[] rows, Dictionary<char, Color> pal, int x0 = 0, int y0 = 0)
        {
            int h = rows.Length;
            for (int r = 0; r < h; r++)
                for (int i = 0; i < rows[r].Length; i++)
                    if (pal.TryGetValue(rows[r][i], out var c))
                        Set(x0 + i, y0 + (h - 1 - r), c);
        }

        public Sprite ToSprite(Vector2 pivot, SpriteMeshType mesh = SpriteMeshType.FullRect)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, W, H), pivot, PPU, 0, mesh);
        }

        public Sprite ToTiledSprite()
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU, 0, SpriteMeshType.FullRect);
        }
    }
}
