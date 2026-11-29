using UnityEngine;
using P = BedSlug.Palette;

namespace BedSlug
{
    /// <summary>Sprites for the newer props: crawl gaps, fans, stoves, trash cans, the vet clinic crew, editor bits.</summary>
    public static partial class Art
    {
        // ---------------------------------------------------------------- crawl gap
        /// <summary>Top half of a tile (couch skirt, deck board, steel bench). The bottom half is the gap.</summary>
        public static Sprite LowGap(LevelTheme t) => Cached($"lowgap_{t}", () =>
        {
            var c = new PixelCanvas(16, 16);
            switch (t)
            {
                case LevelTheme.Outdoor:
                    c.Rect(0, 8, 16, 8, P.Wood);
                    c.Rect(0, 12, 16, 1, P.WoodDark); c.Rect(0, 8, 16, 1, P.WoodDark);
                    c.Rect(0, 15, 16, 1, P.WoodLight);
                    c.Set(2, 10, P.WoodDark); c.Set(13, 14, P.WoodDark);
                    break;
                case LevelTheme.Clinic:
                    c.Rect(0, 8, 16, 8, P.Hex("#eef3f5"));
                    c.Rect(0, 8, 16, 1, P.Hex("#8fa2ab")); c.Rect(0, 15, 16, 1, P.Hex("#8fa2ab"));
                    c.Rect(0, 11, 16, 1, P.Hex("#c3d0d6"));
                    break;
                default:
                    // couch skirt with a fringe
                    Color fab = t == LevelTheme.Night ? P.Hex("#6b6aa0") : P.Fabric;
                    Color dark = t == LevelTheme.Night ? P.Hex("#4e4d7a") : P.FabricDark;
                    c.Rect(0, 10, 16, 6, fab);
                    c.Rect(0, 15, 16, 1, Shade(fab, 1.15f));
                    c.Rect(0, 10, 16, 1, dark);
                    for (int x = 0; x < 16; x += 2) { c.Set(x, 9, dark); c.Set(x, 8, dark); }
                    break;
            }
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- ceiling fan
        public static Sprite Fan(int frame) => Cached($"fan_{frame}", () =>
        {
            var c = new PixelCanvas(36, 14);
            Color metal = P.Hex("#7a6a5c"), wood = P.WoodLight;
            c.Rect(17, 8, 2, 6, metal);                  // down-rod
            c.Rect(14, 4, 8, 4, metal);                  // motor
            c.Rect(15, 7, 6, 1, Shade(metal, 1.25f));
            int[] spans = { 17, 11, 3, 11 };             // blades seen edge-on while spinning
            int s = spans[frame % 4];
            c.Rect(18 - s, 5, s * 2, 2, wood);
            c.Rect(18 - s, 6, s * 2, 1, Shade(wood, 1.15f));
            c.Ellipse(18, 2.5f, 3, 2.5f, P.Lamp);         // light globe
            c.Outline(P.Outline);
            return c.ToSprite(new Vector2(0.5f, 1f));
        });

        public static Sprite WindStreak => Cached("windstreak", () =>
        {
            var c = new PixelCanvas(1, 6);
            for (int y = 0; y < 6; y++) c.Set(0, y, new Color(1f, 1f, 1f, 0.15f + 0.12f * y));
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- stove
        /// <summary>heat 0 = off, 1 = warming (orange), 2 = hot (red).</summary>
        public static Sprite Stove(int heat) => Cached($"stove_{heat}", () =>
        {
            var c = new PixelCanvas(16, 16);
            Color enamel = P.Hex("#f2efe8"), shade = P.Hex("#cfc8bb");
            c.Rect(0, 0, 16, 13, enamel);
            c.Rect(0, 0, 16, 1, shade);
            c.Rect(2, 2, 12, 6, P.Hex("#3c3f4a"));          // oven window
            c.Rect(3, 6, 10, 1, P.Hex("#5a5f70"));
            c.Rect(2, 9, 12, 1, shade);                      // handle
            for (int i = 0; i < 4; i++) c.Set(2 + i * 4, 11, P.Hex("#3c3f4a"));   // knobs
            c.Rect(0, 13, 16, 3, P.Hex("#3c3f4a"));          // cooktop
            Color coil = heat switch { 2 => P.Danger, 1 => P.Accent, _ => P.Hex("#6b6f7d") };
            c.Rect(2, 14, 5, 1, coil); c.Rect(9, 14, 5, 1, coil);
            c.Rect(2, 15, 5, 1, heat == 2 ? P.Hex("#ff9d6e") : Shade(coil, 1.1f));
            c.Rect(9, 15, 5, 1, heat == 2 ? P.Hex("#ff9d6e") : Shade(coil, 1.1f));
            return c.ToSprite(Bottom);
        });

        // ---------------------------------------------------------------- trash can
        public static Sprite TrashCan => Cached("trashcan", () =>
        {
            var c = new PixelCanvas(13, 17);
            Color metal = P.Hex("#9aa0ad"), dark = P.Hex("#6f7480"), lite = P.Hex("#c4c9d2");
            c.Rect(2, 0, 9, 13, metal);
            for (int x = 3; x < 11; x += 2) c.Rect(x, 1, 1, 11, dark);
            c.Rect(3, 1, 1, 11, lite);
            c.Rect(1, 13, 11, 2, lite);                       // lid
            c.Rect(5, 15, 3, 1, dark);                        // handle
            c.Outline(P.Outline);
            return c.ToSprite(Bottom);
        });

        // ---------------------------------------------------------------- vet clinic crew
        public static Sprite VetTech(int frame) => Cached($"vettech_{frame}", () =>
        {
            var c = new PixelCanvas(20, 30);
            Color scrubs = P.Hex("#3fa79a"), scrubsDark = P.Hex("#2d7d73"), skin = P.Hex("#f1c19a"), hair = P.Hex("#5a3a28");
            int a = frame == 0 ? 0 : 1;
            c.Rect(5 + a, 0, 3, 10, scrubsDark); c.Rect(10 - a, 0, 3, 10, scrubsDark);   // legs
            c.Rect(5 + a, 0, 3, 1, P.Cream); c.Rect(10 - a, 0, 3, 1, P.Cream);           // clogs
            c.Rect(4, 9, 10, 11, scrubs);                                                  // top
            c.Rect(6, 17, 3, 2, scrubsDark);                                               // pocket
            c.Rect(5, 20, 8, 7, skin);                                                     // head
            c.Rect(4, 25, 10, 4, hair); c.Rect(4, 21, 2, 5, hair);
            c.Set(10, 23, P.Ink); c.Rect(9, 21, 3, 1, P.Hex("#c4643c"));                   // eye + grin
            // cat carrier held out in front (door facing the cat!)
            c.Rect(11, 10, 9, 7, P.Hex("#b9a6d9"));
            c.Rect(12, 17, 6, 1, P.Hex("#8f7ab8"));
            c.Rect(13, 11, 6, 5, P.Ink);
            for (int y = 11; y < 16; y += 2) c.Rect(13, y, 6, 1, P.Hex("#d8d0e8"));
            c.Rect(12, 14, 2, 2, skin);                                                    // hand
            c.Outline(P.Outline);
            return c.ToSprite(Bottom);
        });

        public static Sprite CagedDog(int frame) => Cached($"cagedog_{frame}", () =>
        {
            var c = new PixelCanvas(22, 16);
            Color fur = frame >= 2 ? P.Hex("#d9c3a0") : P.Hex("#8f6a4c");
            bool bark = frame % 2 == 1;
            c.Rect(0, 0, 22, 16, P.Hex("#2f2a33"));                    // shadowy inside
            c.Rect(1, 1, 20, 1, P.Hex("#c9b48a"));                      // bedding
            // dog face
            c.Ellipse(11, 7, 6, 5, fur);
            c.Rect(4, 7, 2, 6, Shade(fur, 0.75f)); c.Rect(16, 7, 2, 6, Shade(fur, 0.75f));   // ears
            c.Set(9, 8, P.Ink); c.Set(13, 8, P.Ink);
            c.Rect(10, 5, 3, 2, P.Ink);                                 // nose
            if (bark) { c.Rect(9, 2, 5, 3, P.Hex("#7a2b2b")); c.Rect(10, 2, 3, 1, P.Pink); }
            // bars
            for (int x = 0; x < 22; x += 3) c.Rect(x, 0, 1, 16, P.Hex("#9aa0ad"));
            c.Rect(0, 15, 22, 1, P.Hex("#c4c9d2")); c.Rect(0, 0, 22, 1, P.Hex("#6f7480"));
            c.Outline(P.Outline);
            return c.ToSprite(Bottom);
        });

        public static Sprite Bark => Cached("bark", () =>
        {
            var c = new PixelCanvas(9, 9);
            // three little "noise" lines fanning out
            for (int i = 0; i < 4; i++) { c.Set(1 + i, 7 - i / 2, Color.white); c.Set(1 + i, 4, Color.white); c.Set(1 + i, 1 + i / 2, Color.white); }
            c.Rect(6, 3, 2, 4, Color.white);
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- shreddable furniture
        static Color SofaColor(LevelTheme t) => t switch
        {
            LevelTheme.Night => P.Hex("#6b6aa0"),
            LevelTheme.Clinic => P.Hex("#3fa79a"),      // vinyl waiting-room seats
            LevelTheme.Outdoor => P.Hex("#d9a35b"),     // patio cushions
            _ => P.Fabric,
        };

        /// <summary>A couch (3 tiles) or armchair (2 tiles). stage 0..3 = how shredded it is. Pivot: bottom-left corner.</summary>
        public static Sprite Sofa(bool couch, LevelTheme t, int stage) => Cached($"sofa_{couch}_{t}_{stage}", () =>
        {
            int w = couch ? 48 : 30, h = 24;
            var c = new PixelCanvas(w, h);
            Color fab = SofaColor(t), dark = Shade(fab, 0.72f), lite = Shade(fab, 1.15f);
            Color leg = t == LevelTheme.Clinic ? P.Hex("#9aa0ad") : P.WoodDark;
            Color stuff = P.Hex("#fbf6ea"), hole = Shade(fab, 0.45f);
            int sag = stage >= 3 ? 2 : stage >= 2 ? 1 : 0;   // cushions go flat as the stuffing comes out

            c.Rect(3, 0, 3, 3, leg); c.Rect(w - 6, 0, 3, 3, leg);           // legs
            c.Rect(1, 3, w - 2, 6, dark);                                    // base
            c.Rect(5, 12, w - 10, 10 - sag, fab);                           // backrest
            int n = couch ? 3 : 1, cw = (w - 12) / n;
            for (int i = 0; i < n; i++)
            {
                int x0 = 6 + i * cw;
                c.Rect(x0, 13, cw - 1, 8 - sag, lite);                       // back cushions
                c.Rect(x0, 8, cw - 1, 4 - sag / 2, lite);                    // seat cushions
                c.Rect(x0, 8, cw - 1, 1, dark);
            }
            c.Rect(0, 3, 6, 13, fab); c.Rect(w - 6, 3, 6, 13, fab);         // arms
            c.Rect(0, 15, 6, 2, lite); c.Rect(w - 6, 15, 6, 2, lite);

            // claw damage: the same spots every time, more of them per stage
            int[,] tears = { { 9, 16 }, { 30, 10 }, { 2, 9 }, { 38, 18 }, { 20, 15 }, { 44, 6 }, { 14, 9 }, { 25, 19 }, { 3, 13 }, { 34, 14 }, { 11, 4 }, { 41, 11 } };
            int count = stage == 0 ? 0 : stage == 1 ? 3 : stage == 2 ? 7 : 12;
            for (int i = 0; i < count; i++)
            {
                int tx = tears[i, 0] * w / 48, ty = tears[i, 1];
                for (int k = 0; k < 3; k++) c.Rect(tx + k, ty - k, 1, 3, hole);   // three claw slashes
                c.Set(tx + 1, ty + 1, stuff); c.Set(tx + 2, ty, stuff); c.Set(tx + 3, ty - 1, stuff);
            }
            if (stage >= 2)
            {
                c.Rect(w - 4, 1, 2, 4, fab); c.Set(w - 3, 0, dark);           // ribbon hanging off the arm
                c.Rect(2, 2, 2, 3, fab);
            }
            if (stage >= 3)
            {
                // stuffing tufts poking out the top
                for (int i = 0; i < n * 2; i++)
                {
                    int tx = 8 + i * (w - 16) / (n * 2);
                    c.Ellipse(tx + 2, 21 - sag, 2.5f, 1.8f, stuff);
                }
            }
            c.Outline(P.Outline);
            return c.ToSprite(Vector2.zero);
        });

        /// <summary>Toilet paper on a wall holder. stage 0..3 = how far it's been unrolled. Pivot: top-centre.</summary>
        public static Sprite ToiletPaper(int stage) => Cached($"tp_{stage}", () =>
        {
            var c = new PixelCanvas(12, 48);
            Color paper = P.Hex("#fbf8f1"), shade = P.Hex("#ddd6c8"), metal = P.Hex("#9aa0ad");
            int top = 47;
            c.Rect(0, top - 2, 12, 2, metal);                     // holder bar
            c.Rect(0, top - 5, 1, 5, metal); c.Rect(11, top - 5, 1, 5, metal);
            int r = stage >= 3 ? 1 : 3 - stage / 2;              // roll gets thinner
            c.Ellipse(6, top - 6, r + 1.5f, r + 1.5f, paper);
            c.Set(6, top - 6, shade);
            int[] tail = { 4, 14, 26, 44 };                       // ribbon length in pixels
            int len = tail[Mathf.Clamp(stage, 0, 3)];
            for (int y = 0; y < len; y++)
            {
                int y0 = top - 7 - y;
                if (y0 < 0) break;
                int wob = (int)(Mathf.Sin(y * 0.5f) * 1.2f);
                c.Rect(6 + r - 1 + wob, y0, 3, 1, (y / 4) % 2 == 0 ? paper : shade);
            }
            if (stage >= 3) { c.Rect(2, 0, 9, 2, paper); c.Rect(4, 2, 5, 1, shade); }   // pile on the floor
            c.Outline(P.Outline);
            return c.ToSprite(new Vector2(0.5f, 1f));
        });

        // ---------------------------------------------------------------- robot vacuum dock, drone
        public static Sprite Dock(bool lit) => Cached($"dock_{lit}", () =>
        {
            var c = new PixelCanvas(28, 14);
            Color plastic = P.Hex("#e9e6df"), dark = P.Hex("#9aa0ad");
            c.Rect(0, 0, 28, 2, dark);                       // floor pad
            c.Rect(2, 2, 6, 11, plastic);                     // back tower (left)
            c.Rect(2, 2, 6, 1, dark);
            c.Rect(4, 9, 2, 2, lit ? P.Mint : P.Hex("#3a7a5a"));   // charge light
            c.Rect(8, 2, 2, 1, P.Lamp); c.Rect(8, 5, 2, 1, P.Lamp);     // contacts
            c.Outline(P.Outline);
            return c.ToSprite(new Vector2(5f / 28f, 0f));
        });

        public static Sprite Drone(int frame) => Cached($"drone_{frame}", () =>
        {
            var c = new PixelCanvas(26, 12);
            Color body = P.Hex("#3c3f4a"), lite = P.Hex("#5a5f70"), arm = P.Hex("#9aa0ad");
            c.Rect(2, 7, 22, 1, arm);                        // arms
            c.Rect(1, 8, 3, 2, arm); c.Rect(22, 8, 3, 2, arm);   // motors
            int s = frame % 2 == 0 ? 6 : 2;                    // spinning rotors
            c.Rect(2 - s / 2 + 1, 11, s, 1, P.Hex("#c4c9d2")); c.Rect(23 - s / 2, 11, s, 1, P.Hex("#c4c9d2"));
            c.Rect(7, 2, 12, 6, body);                         // body (flat top: rideable!)
            c.Rect(7, 7, 12, 1, lite);
            c.Rect(9, 0, 8, 2, lite);                          // camera pod
            c.Set(12, 1, P.Danger); c.Set(13, 1, P.Danger);
            c.Rect(8, 4, 2, 1, frame % 2 == 0 ? P.Danger : P.Lamp);
            c.Outline(P.Outline);
            return c.ToSprite(new Vector2(0.5f, 0.5f));
        });

        // ---------------------------------------------------------------- boss: the upright vacuum
        /// <summary>mode 0 roam, 1 sucking, 2 stunned, 3 wrecked. cracks 0..2. Faces right. Pivot: bottom-centre.</summary>
        public static Sprite Boss(int mode, int cracks) => Cached($"boss_{mode}_{cracks}", () =>
        {
            var c = new PixelCanvas(44, 66);
            Color shell = P.Hex("#8e3fa8"), shellDark = P.Hex("#5f2a73"), shellLite = P.Hex("#b46bcc");
            Color grey = P.Hex("#3c3f4a"), greyLite = P.Hex("#5a5f70"), metal = P.Hex("#c4c9d2");
            Color glass = new(0.75f, 0.92f, 1f, 0.55f), dirt = P.Hex("#7a5a3c"), dirtDark = P.Hex("#5a3f28");
            if (mode == 3)
            {
                // wreck: a squashed floor head, a bent handle and a blown-out canister ring
                c.Rect(6, 0, 34, 7, grey); c.Rect(6, 6, 34, 1, greyLite);
                c.Rect(14, 7, 16, 6, shellDark);
                for (int i = 0; i < 14; i++) c.Rect(18 + i, 13 + i / 2, 3, 2, metal);
                c.Rect(13, 13, 3, 3, dirt); c.Rect(28, 12, 4, 2, dirt);
                c.Outline(P.Outline);
                return c.ToSprite(new Vector2(0.5f, 0f));
            }
            int shake = mode == 1 ? 1 : 0;
            // floor head with the nozzle facing right
            c.Rect(4, 0, 38, 9, grey);
            c.Rect(4, 8, 38, 1, greyLite);
            c.Rect(6, 3, 34, 2, shell);
            for (int x = 6; x < 40; x += 2) c.Set(x, 0, P.Hex("#2a2c33"));         // bristles
            c.Rect(39, 1, 3, 6, mode == 1 ? P.Hex("#ff9d6e") : P.Ink);               // mouth
            c.Ellipse(8, 4, 4, 4, P.Ink); c.Ellipse(8, 4, 1.6f, 1.6f, metal);        // wheel
            // body
            c.Rect(12 + shake, 9, 18, 37, shell);
            c.Rect(12 + shake, 9, 2, 37, shellLite);
            c.Rect(28 + shake, 9, 2, 37, shellDark);
            // clear canister full of dirt
            int cx = 14 + shake;
            c.Rect(cx, 15, 14, 24, glass);
            int fill = 9 + cracks * 2;
            c.Rect(cx, 15, 14, fill, dirt);
            for (int i = 0; i < 6; i++) c.Set(cx + (i * 5) % 14, 15 + (i * 3) % fill, dirtDark);
            c.Rect(cx, 38, 14, 1, Color.white);
            c.Rect(cx + 2, 18 + fill, 1, 12 - fill / 2, new Color(1, 1, 1, 0.8f));   // glass glint
            // cracks in the canister as it takes damage
            if (cracks >= 1) { for (int i = 0; i < 6; i++) c.Set(cx + 3 + i, 33 - i, P.Ink); c.Set(cx + 4, 34, P.Ink); }
            if (cracks >= 2) { for (int i = 0; i < 7; i++) c.Set(cx + 11 - i / 2, 30 - i, P.Ink); for (int i = 0; i < 4; i++) c.Set(cx + 7 + i, 22 + i, P.Ink); }
            // motor head with angry eyes
            c.Rect(11 + shake, 40, 20, 8, shellDark);
            c.Rect(11 + shake, 47, 20, 1, shell);
            if (mode == 2)
            {
                // dizzy X eyes
                foreach (int ex in new[] { 19, 25 })
                    for (int i = 0; i < 3; i++) { c.Set(ex + shake + i, 42 + i, Color.white); c.Set(ex + shake + 2 - i, 42 + i, Color.white); }
            }
            else
            {
                Color eye = mode == 1 ? P.Danger : P.Lamp;
                c.Rect(19 + shake, 42, 3, 3, eye); c.Rect(25 + shake, 42, 3, 3, eye);
                c.Rect(18 + shake, 45, 5, 1, P.Ink); c.Rect(24 + shake, 45, 5, 1, P.Ink);   // brows
                c.Set(22 + shake, 46, P.Ink); c.Set(24 + shake, 46, P.Ink);
            }
            // handle
            c.Rect(19, 48, 4, 13, metal);
            c.Rect(13, 60, 16, 5, grey);
            c.Rect(13, 64, 16, 1, greyLite);
            c.Outline(P.Outline);
            return c.ToSprite(new Vector2(0.5f, 0f));
        });

        public static Sprite DirtSplat(int v) => Cached($"dirt_{v}", () =>
        {
            var c = new PixelCanvas(14, 12);
            Color d = v % 2 == 0 ? P.Hex("#7a5a3c") : P.Hex("#5a3f28");
            var r = new System.Random(v * 31 + 7);
            c.Ellipse(7, 6, 4 + v % 2, 3, d);
            for (int i = 0; i < 7; i++) c.Ellipse(r.Next(1, 13), r.Next(1, 11), 1.2f + (float)r.NextDouble(), 1.2f, d);
            return c.ToSprite(Center);
        });

        public static Sprite Star => Cached("star", () =>
        {
            var c = new PixelCanvas(7, 7);
            c.Rect(3, 0, 1, 7, P.Lamp); c.Rect(0, 3, 7, 1, P.Lamp); c.Rect(2, 2, 3, 3, P.Lamp);
            c.Set(3, 3, Color.white);
            return c.ToSprite(Center);
        });

        /// <summary>Editor only: a table leg plus the bit that reaches up into the platform's cell.</summary>
        public static Sprite LegTall(LevelTheme t) => Cached($"legtall_{t}", () =>
        {
            var c = new PixelCanvas(16, 29);
            bool steel = t == LevelTheme.Clinic;
            c.Rect(6, 0, 4, 29, steel ? P.Hex("#7d8f97") : P.WoodDark);
            c.Rect(7, 0, 2, 29, steel ? P.Hex("#c3d0d6") : P.Wood);
            return c.ToSprite(new Vector2(0.5f, 0f));
        });

        /// <summary>Drone path marker. Only shown in the editor.</summary>
        public static Sprite PathMarker => Cached("pathmarker", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Ellipse(7.5f, 7.5f, 4.5f, 4.5f, P.Accent);
            c.Ellipse(7.5f, 7.5f, 2f, 2f, Color.white);
            c.Outline(P.Outline);
            return c.ToSprite(Center);
        });

        // ---------------------------------------------------------------- editor
        public static Sprite GridCell => Cached("gridcell", () =>
        {
            var c = new PixelCanvas(16, 16);
            var line = new Color(0f, 0f, 0f, 0.18f);
            c.Rect(0, 0, 16, 1, line); c.Rect(0, 0, 1, 16, line);
            return c.ToTiledSprite();
        });

        public static Sprite CellCursor => Cached("cellcursor", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Frame(0, 0, 16, 16, Color.white);
            c.Frame(1, 1, 14, 14, new Color(1f, 1f, 1f, 0.4f));
            return c.ToSprite(Center);
        });

        public static Sprite Eraser => Cached("eraser", () =>
        {
            var c = new PixelCanvas(16, 12);
            for (int i = 0; i < 10; i++) c.Rect(2 + i, 1 + i / 2, 5, 4, i < 4 ? P.Pink : P.Water);
            c.Outline(P.Outline);
            return c.ToSprite(Bottom);
        });

        public static Sprite StartMarker => Cached("startmarker", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Rect(3, 0, 1, 15, P.Outline);
            for (int i = 0; i < 6; i++) c.Rect(4, 8 + i / 2, 9 - i, 1, P.Mint);
            for (int i = 0; i < 6; i++) c.Rect(4, 14 - i / 2, 9 - i, 1, P.Mint);
            return c.ToSprite(Bottom);
        });
    }
}
