using UnityEngine;

namespace BedSlug
{
    // ART BIBLE
    // 1. Style: cozy 16px pixel art, chunky dark-brown outlines, warm and slightly mischievous.
    // 2. Palette: the fixed colours below. The cat's orange is the hero; the world stays muted so he pops.
    // 3. Mood: daytime interiors are honey and cream, the yard is soft green, bedtime is dusky blue with warm lamps.
    public static class Palette
    {
        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static readonly Color Outline   = Hex("#3b2416");
        public static readonly Color Ink       = Hex("#22161e");   // darkest value: scrims, text shadow
        public static readonly Color Cream     = Hex("#f6e7c8");   // light neutral: UI text
        public static readonly Color Accent    = Hex("#f08a2e");   // cat orange: titles, highlights
        public static readonly Color AccentDark= Hex("#b8561c");
        public static readonly Color Pink      = Hex("#e88a9a");
        public static readonly Color Mint      = Hex("#7ccf5a");
        public static readonly Color Water     = Hex("#5aa9d6");
        public static readonly Color WaterDeep = Hex("#3a78b0");
        public static readonly Color Danger    = Hex("#d9534f");

        // Wood / furniture
        public static readonly Color WoodLight = Hex("#c98b52");
        public static readonly Color Wood      = Hex("#a0663a");
        public static readonly Color WoodDark  = Hex("#6e4127");

        // Indoor
        public static readonly Color Wallpaper     = Hex("#e9d3a6");
        public static readonly Color WallpaperDark = Hex("#d9bd88");
        public static readonly Color Wainscot      = Hex("#b9895d");
        public static readonly Color Fabric        = Hex("#7d9e8c");   // curtains, couch
        public static readonly Color FabricDark    = Hex("#5c7a6a");

        // Outdoor
        public static readonly Color Sky       = Hex("#9fd3e8");
        public static readonly Color SkyLow    = Hex("#e8f3df");
        public static readonly Color Grass     = Hex("#6db35a");
        public static readonly Color GrassDark = Hex("#4a8a45");
        public static readonly Color Dirt      = Hex("#8a5c3c");
        public static readonly Color DirtDark  = Hex("#6a432c");
        public static readonly Color Stone     = Hex("#a59a8c");
        public static readonly Color StoneDark = Hex("#7b7166");
        public static readonly Color Leaf      = Hex("#3f7d4a");

        // Night
        public static readonly Color NightWall     = Hex("#55607f");
        public static readonly Color NightWallDark = Hex("#434c69");
        public static readonly Color Lamp          = Hex("#ffd27a");
    }
}
