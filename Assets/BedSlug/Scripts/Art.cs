using System.Collections.Generic;
using UnityEngine;
using P = BedSlug.Palette;

namespace BedSlug
{
    /// <summary>All sprites are painted in code here and cached for the session.</summary>
    public static partial class Art
    {
        static readonly Dictionary<string, Sprite> cache = new();
        static readonly Vector2 Bottom = new(0.5f, 0f);
        static readonly Vector2 Center = new(0.5f, 0.5f);

        static Sprite Cached(string key, System.Func<Sprite> make)
        {
            if (!cache.TryGetValue(key, out var s) || s == null) cache[key] = s = make();
            return s;
        }

        static float Noise(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        static Color Shade(Color c, float f) => new(c.r * f, c.g * f, c.b * f, c.a);

        // ---------------------------------------------------------------- cat
        static Dictionary<char, Color> catPal;
        static Dictionary<char, Color> CatPal => catPal ??= new Dictionary<char, Color>
        {
            ['K'] = P.Outline, ['O'] = P.Hex("#e8852c"), ['o'] = P.Hex("#b8561c"), ['L'] = P.Hex("#f6d7a7"),
            ['W'] = P.Hex("#fffaf0"), ['P'] = P.Pink, ['E'] = P.Mint, ['e'] = P.Hex("#141414"),
        };

        public static Sprite Cat(string name, string[] rows) => Cached("cat_" + name, () =>
        {
            var c = new PixelCanvas(rows[0].Length, rows.Length);
            c.Grid(rows, CatPal);
            return c.ToSprite(Bottom);
        });

        // ---------------------------------------------------------------- tiles
        public static Sprite Ground(LevelTheme t, bool top) => Cached($"ground_{t}_{top}", () =>
        {
            var c = new PixelCanvas(16, 16);
            switch (t)
            {
                case LevelTheme.Outdoor:
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                            c.Set(x, y, Noise(x, y, 3) > 0.82f ? P.DirtDark : P.Dirt);
                    c.Set(4, 6, P.Stone); c.Set(5, 6, P.Stone); c.Set(11, 10, P.Stone);
                    if (top)
                    {
                        c.Rect(0, 12, 16, 4, P.Grass);
                        for (int x = 0; x < 16; x++)
                        {
                            if (Noise(x, 0, 5) > 0.5f) c.Set(x, 11, P.GrassDark);
                            if (Noise(x, 1, 5) > 0.6f) c.Set(x, 15, P.GrassDark);
                        }
                    }
                    break;
                case LevelTheme.Clinic:
                    // checkered linoleum
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                            c.Set(x, y, ((x / 8 + y / 8) % 2 == 0) ? P.Hex("#e4ecef") : P.Hex("#c3d0d6"));
                    if (top) { c.Rect(0, 15, 16, 1, P.Hex("#f7fbfc")); c.Rect(0, 14, 16, 1, P.Hex("#9fb0b8")); }
                    break;
                default:
                    bool night = t == LevelTheme.Night;
                    Color a = night ? P.Hex("#7a5a52") : P.WoodLight, b = night ? P.Hex("#5e443f") : P.Wood;
                    for (int y = 0; y < 16; y++)
                    {
                        int plank = y / 4;
                        int seam = (plank % 2 == 0) ? 5 : 12;
                        for (int x = 0; x < 16; x++)
                        {
                            Color col = Noise(x / 3, y, 7 + plank) > 0.5f ? a : Shade(a, 0.94f);
                            if (y % 4 == 0 || x == seam) col = b;
                            c.Set(x, y, col);
                        }
                    }
                    if (top) { c.Rect(0, 15, 16, 1, Shade(a, 1.12f)); }
                    break;
            }
            return c.ToSprite(Center);
        });

        public static Sprite Block(LevelTheme t) => Cached($"block_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            if (t == LevelTheme.Outdoor)
            {
                c.Rect(0, 0, 16, 16, P.StoneDark);
                for (int row = 0; row < 2; row++)
                {
                    int off = row % 2 == 0 ? 0 : 8;
                    for (int bx = -8; bx < 16; bx += 16)
                    {
                        int x0 = bx + off + 1;
                        for (int y = row * 8 + 1; y < row * 8 + 7; y++)
                            for (int x = x0; x < x0 + 14; x++)
                                c.Set(x, y, Noise(x, y, 11) > 0.85f ? Shade(P.Stone, 0.92f) : P.Stone);
                    }
                }
            }
            else if (t == LevelTheme.Clinic)
            {
                // white cabinet panel
                c.Rect(0, 0, 16, 16, P.Hex("#8fa2ab"));
                c.Rect(1, 1, 14, 14, P.Hex("#eef3f5"));
                c.Rect(2, 2, 12, 12, P.Hex("#dde6ea"));
                c.Rect(2, 13, 12, 1, Color.white);
                c.Rect(7, 9, 2, 2, P.Hex("#8fa2ab"));
            }
            else
            {
                bool night = t == LevelTheme.Night;
                Color face = night ? P.Hex("#6b5a73") : P.Wood, dark = night ? P.Hex("#4c3f55") : P.WoodDark,
                      lite = night ? P.Hex("#86729a") : P.WoodLight;
                c.Rect(0, 0, 16, 16, dark);
                c.Rect(1, 1, 14, 14, face);
                c.Rect(3, 3, 10, 10, Shade(face, 0.9f));
                c.Rect(3, 12, 10, 1, lite);
                c.Rect(3, 3, 1, 10, lite);
            }
            return c.ToSprite(Center);
        });

        public static Sprite Climb(LevelTheme t) => Cached($"climb_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            if (t == LevelTheme.Outdoor)
            {
                // fence slats / bark
                c.Rect(0, 0, 16, 16, P.WoodDark);
                for (int s = 0; s < 2; s++)
                {
                    c.Rect(s * 8 + 1, 0, 6, 16, P.WoodLight);
                    c.Rect(s * 8 + 1, 0, 1, 16, Shade(P.WoodLight, 1.1f));
                    c.Set(s * 8 + 4, 5, P.Wood); c.Set(s * 8 + 4, 11, P.Wood);
                }
                c.Rect(0, 3, 16, 2, P.Wood); c.Rect(0, 11, 16, 2, P.Wood);
            }
            else if (t == LevelTheme.Clinic)
            {
                // supply shelf: bottles and boxes
                Color frame = P.Hex("#8fa2ab");
                c.Rect(0, 0, 16, 16, frame);
                Color[] items = { P.Hex("#f4f8fa"), P.Water, P.Mint, P.Pink, P.Hex("#f4f8fa"), P.Lamp };
                for (int shelf = 0; shelf < 2; shelf++)
                {
                    int y0 = shelf * 8 + 2;
                    c.Rect(1, y0 - 1, 14, 1, P.Hex("#c3d0d6"));
                    int x = 1, i = shelf * 2;
                    while (x < 15)
                    {
                        int w = 3 + (int)(Noise(x, shelf, 23) * 2);
                        int h = 3 + (int)(Noise(x, shelf, 24) * 3);
                        c.Rect(x, y0, Mathf.Min(w - 1, 15 - x), h, items[(i++) % items.Length]);
                        x += w;
                    }
                }
            }
            else
            {
                // bookshelf with colourful spines (cats love these)
                Color frame = t == LevelTheme.Night ? P.Hex("#4c3f55") : P.WoodDark;
                c.Rect(0, 0, 16, 16, frame);
                Color[] books = { P.Danger, P.Fabric, P.Accent, P.Water, P.Cream, P.Pink, P.Mint };
                for (int shelf = 0; shelf < 2; shelf++)
                {
                    int y0 = shelf * 8 + 2;
                    c.Rect(1, y0 - 1, 14, 1, Shade(frame, 1.3f));
                    int x = 1, i = shelf * 3;
                    while (x < 15)
                    {
                        int w = 2 + (int)(Noise(x, shelf, 21) * 2);
                        int h = 4 + (int)(Noise(x, shelf, 22) * 3);
                        c.Rect(x, y0, Mathf.Min(w, 15 - x), h, books[(i++) % books.Length]);
                        x += w;
                    }
                }
            }
            return c.ToSprite(Center);
        });

        public static Sprite Platform(LevelTheme t) => Cached($"plat_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            if (t == LevelTheme.Outdoor)
            {
                c.Rect(0, 11, 16, 4, P.Wood);
                c.Rect(0, 14, 16, 1, P.WoodLight);
                c.Rect(0, 11, 16, 1, P.WoodDark);
                c.Set(3, 15, P.Leaf); c.Set(4, 15, P.Leaf); c.Set(11, 15, P.Leaf); c.Set(12, 10, P.Leaf);
            }
            else if (t == LevelTheme.Clinic)
            {
                // stainless exam table (slippery!)
                c.Rect(0, 12, 16, 4, P.Hex("#b7c4ca"));
                c.Rect(0, 12, 16, 1, P.Hex("#7d8f97"));
                c.Rect(0, 15, 16, 1, Color.white);
                c.Set(3, 14, Color.white); c.Set(4, 14, Color.white); c.Set(11, 14, Color.white);
            }
            else
            {
                Color top = t == LevelTheme.Night ? P.Hex("#86729a") : P.WoodLight;
                c.Rect(0, 12, 16, 4, top);
                c.Rect(0, 12, 16, 1, P.WoodDark);
                c.Rect(0, 15, 16, 1, Shade(top, 1.12f));
            }
            return c.ToSprite(Center);
        });

        public static Sprite Leg(LevelTheme t) => Cached($"leg_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            bool steel = t == LevelTheme.Clinic;
            c.Rect(6, 0, 4, 16, steel ? P.Hex("#7d8f97") : P.WoodDark);
            c.Rect(7, 0, 2, 16, steel ? P.Hex("#c3d0d6") : P.Wood);
            return c.ToSprite(Center);
        });

        /// <summary>The top part of a table leg, drawn in the platform's own cell so the leg reaches up to the plank.</summary>
        public static Sprite LegTop(LevelTheme t) => Cached($"legtop_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            bool steel = t == LevelTheme.Clinic;
            c.Rect(6, 0, 4, 13, steel ? P.Hex("#7d8f97") : P.WoodDark);
            c.Rect(7, 0, 2, 13, steel ? P.Hex("#c3d0d6") : P.Wood);
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- hazards
        public static Sprite Water(LevelTheme t) => Cached($"water_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Rect(0, 0, 16, 12, P.WaterDeep);
            c.Rect(0, 6, 16, 6, P.Water);
            for (int x = 0; x < 16; x++)
            {
                int wave = (x % 8 < 4) ? 12 : 11;
                c.Set(x, wave, P.Hex("#bfe6f5"));
            }
            c.Set(3, 8, P.Hex("#bfe6f5")); c.Set(10, 4, P.Hex("#8cc8e8"));
            return c.ToSprite(Center);
        });

        public static Sprite Spikes(LevelTheme t) => Cached($"spikes_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            if (t == LevelTheme.Outdoor)
            {
                // thorny rose bush
                c.Ellipse(8, 5, 8, 6, P.Leaf);
                c.Ellipse(8, 6, 6, 4, P.GrassDark);
                c.Set(4, 9, P.Danger); c.Set(5, 9, P.Danger); c.Set(11, 8, P.Danger); c.Set(8, 10, P.Pink);
                for (int i = 0; i < 6; i++) c.Set(2 + i * 2, 11 - (i % 2), P.Cream);
                c.Outline(P.Outline);
            }
            else if (t == LevelTheme.Clinic)
            {
                // tray of pokey syringes
                c.Rect(1, 0, 14, 3, P.Hex("#b7c4ca"));
                c.Rect(1, 2, 14, 1, Color.white);
                for (int i = 0; i < 4; i++)
                {
                    int x = 2 + i * 3;
                    int h = 6 + (i % 2) * 2;
                    c.Rect(x, 3, 2, h, P.Hex("#eef6fb"));
                    c.Rect(x, 4, 2, 2, P.Water);
                    c.Rect(x, 3 + h, 2, 1, P.Pink);
                }
                c.Outline(P.Outline);
                for (int i = 0; i < 4; i++) c.Set(2 + i * 3, 4 + 6 + (i % 2) * 2 + 1, P.Hex("#9aa0ad"));
            }
            else
            {
                // potted cactus
                c.Rect(4, 0, 8, 4, P.Hex("#c4643c"));
                c.Rect(3, 3, 10, 1, P.Hex("#d97a4f"));
                c.Rect(6, 4, 4, 9, P.Hex("#4f9a5a"));
                c.Rect(3, 7, 3, 2, P.Hex("#4f9a5a")); c.Rect(3, 8, 1, 3, P.Hex("#4f9a5a"));
                c.Rect(10, 6, 3, 2, P.Hex("#4f9a5a")); c.Rect(12, 7, 1, 3, P.Hex("#4f9a5a"));
                c.Outline(P.Outline);
                for (int y = 5; y < 13; y += 2) { c.Set(5, y, P.Cream); c.Set(10, y + 1, P.Cream); }
                c.Set(8, 14, P.Pink);
            }
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- props
        public static Sprite Curtain(int tiles, int stage) => Cached($"curtain_{tiles}_{stage}", () =>
        {
            int h = tiles * 16;
            var c = new PixelCanvas(16, h + 3);
            // rod
            c.Rect(0, h, 16, 2, P.WoodDark); c.Rect(0, h + 2, 16, 1, P.Wood);
            int cut = stage * 6;   // bottom gets ragged and shorter (6px per stage, matches Curtain.BottomY)
            for (int y = 0; y < h; y++)
                for (int x = 1; x < 15; x++)
                {
                    if (y < cut + (int)(Noise(x, 0, 31 + stage) * 3 * stage)) continue;
                    float fold = Mathf.Sin(x * 1.3f);
                    Color col = fold > 0.4f ? P.Fabric : fold < -0.4f ? P.FabricDark : Shade(P.Fabric, 0.92f);
                    if ((y / 6 + x / 4) % 5 == 0 && (x + y) % 3 == 0) col = Shade(P.Cream, 0.95f);
                    c.Set(x, y, col);
                }
            // tears
            for (int i = 0; i < stage * 6; i++)
            {
                int tx = 2 + (int)(Noise(i, stage, 41) * 11), ty = cut + (int)(Noise(i, stage, 42) * (h - cut - 4));
                for (int k = 0; k < 4; k++) c.Set(tx + (k % 2), ty + k, Color.clear);
            }
            return c.ToSprite(new Vector2(0.5f, 1f));
        });

        public static Sprite Window(int wTiles, int hTiles, LevelTheme t) => Cached($"window_{wTiles}_{hTiles}_{t}", () =>
        {
            int w = wTiles * 16, h = hTiles * 16;
            var c = new PixelCanvas(w, h);
            bool night = t == LevelTheme.Night;
            for (int y = 0; y < h; y++)
            {
                Color sky = Color.Lerp(night ? P.Hex("#2b3358") : P.SkyLow, night ? P.Hex("#1a1f3b") : P.Sky, y / (float)h);
                c.Rect(0, y, w, 1, sky);
            }
            if (night) { c.Ellipse(w * 0.7f, h * 0.75f, 4, 4, P.Cream); c.Set(5, h - 6, P.Cream); c.Set(w - 9, h - 14, P.Cream); }
            else { c.Ellipse(w * 0.3f, h * 0.2f, w * 0.35f, h * 0.18f, P.Hex("#a8d49a")); }
            c.Frame(0, 0, w, h, P.WoodLight);
            c.Frame(1, 1, w - 2, h - 2, P.WoodLight);
            c.Rect(w / 2 - 1, 0, 2, h, P.WoodLight);
            c.Rect(0, h / 2, w, 2, P.WoodLight);
            return c.ToSprite(Center);
        });

        public static Sprite Door(bool open, LevelTheme t) => Cached($"door_{open}_{t}", () =>
        {
            var c = new PixelCanvas(16, 32);
            Color wood = t == LevelTheme.Outdoor ? P.Wood : P.WoodLight;
            c.Rect(0, 0, 16, 32, P.WoodDark);   // frame
            if (open)
            {
                c.Rect(2, 0, 12, 30, P.Ink);
                c.Rect(2, 0, 3, 30, wood);          // door swung inward, seen edge-on
                c.Rect(4, 0, 1, 30, P.Wood);
            }
            else
            {
                c.Rect(2, 0, 12, 30, wood);
                c.Frame(4, 17, 8, 10, P.Wood);
                c.Frame(4, 3, 8, 11, P.Wood);
                c.Rect(11, 14, 2, 2, P.Lamp);
            }
            return c.ToSprite(Bottom);
        });

        public static Sprite Knockable(char kind) => Cached($"knock_{kind}", () =>
        {
            PixelCanvas c;
            switch (kind)
            {
                case 'v':   // vase with flowers
                    c = new PixelCanvas(12, 16);
                    c.Ellipse(6, 4, 4.5f, 4, P.Water);
                    c.Rect(4, 7, 4, 3, P.Water);
                    c.Rect(3, 9, 6, 1, P.WaterDeep);
                    c.Rect(5, 10, 1, 3, P.GrassDark); c.Rect(7, 10, 1, 2, P.GrassDark);
                    c.Rect(4, 13, 3, 2, P.Pink); c.Rect(7, 12, 2, 2, P.Lamp);
                    c.Outline(P.Outline);
                    c.Set(4, 3, P.Cream);
                    break;
                case 'm':   // mug
                    c = new PixelCanvas(11, 9);
                    c.Rect(1, 1, 7, 7, P.Cream);
                    c.Rect(1, 6, 7, 1, P.Danger);
                    c.Frame(7, 2, 3, 4, P.Cream);
                    c.Outline(P.Outline);
                    c.Rect(2, 7, 5, 1, P.WoodDark);
                    break;
                case 'b':   // stack of books
                    c = new PixelCanvas(14, 10);
                    c.Rect(1, 1, 12, 3, P.Danger); c.Rect(2, 4, 10, 2, P.Fabric); c.Rect(1, 6, 11, 3, P.Accent);
                    c.Outline(P.Outline);
                    c.Rect(11, 2, 1, 1, P.Cream); c.Rect(10, 7, 1, 1, P.Cream);
                    break;
                case 'g':   // garden gnome
                    c = new PixelCanvas(12, 18);
                    c.Rect(3, 1, 6, 6, P.Water);
                    c.Rect(3, 7, 6, 3, P.Cream);          // beard
                    c.Rect(4, 10, 4, 2, P.Hex("#f1c19a")); // face
                    for (int i = 0; i < 5; i++) c.Rect(3 + i / 2, 12 + i, 6 - i, 1, P.Danger);
                    c.Outline(P.Outline);
                    break;
                default:    // 'p' flower pot
                    c = new PixelCanvas(12, 14);
                    c.Rect(2, 1, 8, 6, P.Hex("#c4643c"));
                    c.Rect(1, 6, 10, 2, P.Hex("#d97a4f"));
                    c.Ellipse(6, 10.5f, 4.5f, 3.5f, P.Leaf);
                    c.Set(4, 11, P.Pink); c.Set(7, 12, P.Lamp); c.Set(8, 9, P.Pink);
                    c.Outline(P.Outline);
                    break;
            }
            return c.ToSprite(Bottom);
        });

        public static Sprite Treat => Cached("treat", () =>
        {
            var c = new PixelCanvas(13, 8);
            c.Ellipse(5, 4, 4.5f, 2.6f, P.Hex("#9fc6d8"));
            c.Rect(9, 2, 1, 4, P.Hex("#9fc6d8")); c.Rect(10, 1, 2, 2, P.Hex("#9fc6d8")); c.Rect(10, 5, 2, 2, P.Hex("#9fc6d8"));
            c.Outline(P.Outline);
            c.Set(3, 4, P.Outline); c.Set(5, 3, P.Cream); c.Set(6, 4, P.Cream);
            return c.ToSprite(Center);
        });

        public static Sprite Bowl(bool full) => Cached($"bowl_{full}", () =>
        {
            var c = new PixelCanvas(16, 8);
            c.Rect(2, 1, 12, 4, P.Danger);
            c.Rect(1, 4, 14, 2, P.Hex("#e8746f"));
            if (full) { c.Rect(3, 6, 10, 1, P.WoodLight); c.Set(5, 7, P.Wood); c.Set(9, 7, P.WoodLight); }
            c.Outline(P.Outline);
            c.Rect(5, 2, 6, 1, P.Cream);
            return c.ToSprite(Bottom);
        });

        public static Sprite Bed(bool occupied) => Cached($"bed_{occupied}", () =>
        {
            var c = new PixelCanvas(34, 16);
            c.Ellipse(17, 5, 16, 5, P.Hex("#9d6fc4"));
            c.Ellipse(17, 6, 12, 3.2f, P.Hex("#f3e1ff"));
            c.Rect(3, 6, 28, 3, P.Hex("#9d6fc4"));
            c.Ellipse(17, 8, 12, 2.4f, P.Hex("#f3e1ff"));
            if (occupied)
            {
                var cat = new PixelCanvas(20, 11);
                cat.Grid(CatFrames.Sleep, CatPal);
                for (int y = 0; y < 11; y++)
                    for (int x = 0; x < 20; x++)
                    {
                        var col = cat.Get(x, y);
                        if (col.a > 0) c.Set(7 + x, 4 + y, col);
                    }
            }
            c.Outline(P.Outline);
            c.Set(6, 4, P.Cream); c.Set(27, 3, P.Hex("#7a52a0"));
            return c.ToSprite(Bottom);
        });

        public static Sprite Vacuum(int frame) => Cached($"vac_{frame}", () =>
        {
            var c = new PixelCanvas(24, 10);
            c.Ellipse(12, 5, 11, 4.5f, P.Hex("#3c3f4a"));
            c.Ellipse(12, 6, 9, 2.8f, P.Hex("#5a5f70"));
            c.Rect(2, 1, 20, 1, P.Ink);
            c.Rect(10, 8, 4, 1, frame == 0 ? P.Danger : frame == 1 ? P.Lamp : P.Hex("#3a7a5a"));
            c.Outline(P.Outline);
            c.Set(20, 4, P.Cream);
            return c.ToSprite(Bottom);
        });

        public static Sprite Dog(int frame) => Cached($"dog_{frame}", () =>
        {
            var c = new PixelCanvas(26, 18);
            Color fur = P.Hex("#8f6a4c"), furDark = P.Hex("#6b4c36");
            c.Rect(5, 5, 14, 7, fur);                 // body
            c.Rect(17, 8, 7, 7, fur);                 // head
            c.Rect(23, 9, 2, 3, furDark);             // snout
            c.Rect(17, 11, 2, 5, furDark);            // ear
            int a = frame == 0 ? 0 : 2;
            c.Rect(6 + a, 0, 2, 5, fur); c.Rect(10 - a, 0, 2, 5, fur);
            c.Rect(14 + a, 0, 2, 5, fur); c.Rect(17 - a, 0, 2, 5, fur);
            c.Rect(2, 10 + (frame == 0 ? 1 : 2), 3, 2, fur);   // wagging tail
            c.Rect(17, 6, 7, 1, P.Danger);           // collar
            c.Outline(P.Outline);
            c.Set(21, 12, P.Ink); c.Set(25, 11, P.Ink);
            if (frame == 1) { c.Set(23, 7, P.Pink); c.Set(24, 7, P.Pink); }
            return c.ToSprite(Bottom);
        });

        public static Sprite Sprinkler => Cached("sprinkler", () =>
        {
            var c = new PixelCanvas(10, 6);
            c.Rect(2, 0, 6, 3, P.Hex("#5a5f70"));
            c.Rect(4, 3, 2, 2, P.Hex("#9aa0ad"));
            c.Outline(P.Outline);
            return c.ToSprite(Bottom);
        });

        public static Sprite Jet => Cached("jet", () =>
        {
            var c = new PixelCanvas(8, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 1; x < 7; x++)
                    c.Set(x, y, Noise(x, y, 51) > 0.45f ? new Color(0.75f, 0.9f, 1f, 0.85f) : new Color(0.45f, 0.7f, 0.95f, 0.75f));
            return c.ToTiledSprite();
        });

        public static Sprite LampSprite => Cached("lamp", () =>
        {
            var c = new PixelCanvas(14, 40);
            c.Rect(3, 0, 8, 2, P.WoodDark);
            c.Rect(6, 2, 2, 28, P.WoodDark);
            for (int i = 0; i < 9; i++) c.Rect(1 + i / 3, 30 + i, 12 - 2 * (i / 3), 1, P.Lamp);
            c.Outline(P.Outline);
            return c.ToSprite(Bottom);
        });

        // ---------------------------------------------------------------- fx + ui
        public static Sprite Pixel => Cached("pixel", () =>
        {
            var c = new PixelCanvas(2, 2);
            c.Rect(0, 0, 2, 2, Color.white);
            return c.ToSprite(Center);
        });

        public static Sprite Swipe => Cached("swipe", () =>
        {
            var c = new PixelCanvas(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = x - 2, dy = y - 8, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 9.5f && d < 12.5f && dx > 0) c.Set(x, y, new Color(1, 1, 1, Mathf.Clamp01((d - 9.5f) / 3f) * 0.9f + 0.1f));
                }
            return c.ToSprite(Center);
        });

        public static Sprite Zzz => Cached("zzz", () =>
        {
            var c = new PixelCanvas(6, 6);
            c.Rect(0, 5, 6, 1, Color.white); c.Rect(0, 0, 6, 1, Color.white);
            for (int i = 0; i < 4; i++) c.Set(4 - i, 1 + i, Color.white);
            return c.ToSprite(Center);
        });

        public static Sprite Paw => Cached("paw", () =>
        {
            var c = new PixelCanvas(11, 11);
            c.Ellipse(5.5f, 3.5f, 3.5f, 3f, P.Accent);
            c.Ellipse(1.8f, 7.2f, 1.4f, 1.6f, P.Accent); c.Ellipse(4.3f, 9f, 1.4f, 1.6f, P.Accent);
            c.Ellipse(6.8f, 9f, 1.4f, 1.6f, P.Accent); c.Ellipse(9.2f, 7.2f, 1.4f, 1.6f, P.Accent);
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- backgrounds
        public static Sprite Wallpaper(LevelTheme t) => Cached($"wall_{t}", () =>
        {
            var c = new PixelCanvas(32, 32);
            if (t == LevelTheme.Clinic)
            {
                // mint wall tiles with a little paw-and-cross motif
                c.Rect(0, 0, 32, 32, P.Hex("#cfe9e1"));
                for (int i = 0; i < 32; i += 8) { c.Rect(i, 0, 1, 32, P.Hex("#b7dbd0")); c.Rect(0, i, 32, 1, P.Hex("#b7dbd0")); }
                c.Rect(19, 20, 5, 1, P.Hex("#9ccfc0")); c.Rect(21, 18, 1, 5, P.Hex("#9ccfc0"));
                c.Set(5, 5, P.Hex("#9ccfc0")); c.Set(4, 7, P.Hex("#9ccfc0")); c.Set(6, 7, P.Hex("#9ccfc0"));
                return c.ToTiledSprite();
            }
            bool night = t == LevelTheme.Night;
            Color a = night ? P.NightWall : P.Wallpaper, b = night ? P.NightWallDark : P.WallpaperDark;
            c.Rect(0, 0, 32, 32, a);
            for (int x = 0; x < 32; x += 8) c.Rect(x, 0, 2, 32, b);
            // tiny paw-print motif
            c.Set(5, 8, b); c.Set(4, 10, b); c.Set(6, 10, b);
            c.Set(21, 24, b); c.Set(20, 26, b); c.Set(22, 26, b);
            return c.ToTiledSprite();
        });

        public static Sprite Wainscot(LevelTheme t) => Cached($"wains_{t}", () =>
        {
            var c = new PixelCanvas(16, 32);
            bool night = t == LevelTheme.Night, clinic = t == LevelTheme.Clinic;
            Color a = night ? P.Hex("#3e3a52") : clinic ? P.Hex("#f2f6f7") : P.Wainscot,
                  d = night ? P.Hex("#2f2c40") : clinic ? P.Hex("#9fb0b8") : P.WoodDark;
            c.Rect(0, 0, 16, 32, a);
            c.Rect(0, 30, 16, 2, d);
            c.Frame(2, 3, 12, 24, d);
            return c.ToTiledSprite();
        });

        public static Sprite SkyGradient => Cached("sky", () =>
        {
            var c = new PixelCanvas(4, 64);
            for (int y = 0; y < 64; y++) c.Rect(0, y, 4, 1, Color.Lerp(P.SkyLow, P.Sky, y / 63f));
            return c.ToSprite(Center);
        });

        public static Sprite Hills(int layer) => Cached($"hills_{layer}", () =>
        {
            var c = new PixelCanvas(128, 64);
            Color col = layer == 0 ? P.Hex("#b5dcc4") : P.Hex("#8fc495");
            for (int x = 0; x < 128; x++)
            {
                float t = x / 128f * Mathf.PI * 2f;
                int h = layer == 0
                    ? (int)(28 + 8 * Mathf.Sin(t) + 4 * Mathf.Sin(t * 3 + 1))
                    : (int)(18 + 5 * Mathf.Sin(t * 2 + 2) + 3 * Mathf.Sin(t * 5));
                c.Rect(x, 0, 1, h, col);
            }
            if (layer == 1)
            {
                // a few round trees and a neighbour's house
                for (int i = 0; i < 4; i++)
                {
                    int tx = 12 + i * 31;
                    c.Rect(tx, 18, 2, 10, P.WoodDark);
                    c.Ellipse(tx + 1, 32, 8, 7, P.Leaf);
                }
                c.Rect(70, 16, 20, 14, P.Cream); c.Rect(78, 16, 4, 7, P.WoodDark);
                for (int i = 0; i < 8; i++) c.Rect(68 + i, 30 + i, 24 - 2 * i, 1, P.Danger);
            }
            return c.ToTiledSprite();
        });

        public static Sprite Clouds => Cached("clouds", () =>
        {
            var c = new PixelCanvas(128, 32);
            c.Ellipse(20, 16, 12, 5, Color.white); c.Ellipse(28, 19, 8, 5, Color.white);
            c.Ellipse(84, 12, 14, 4, Color.white); c.Ellipse(92, 15, 7, 4, Color.white);
            return c.ToTiledSprite();
        });
    }
}
