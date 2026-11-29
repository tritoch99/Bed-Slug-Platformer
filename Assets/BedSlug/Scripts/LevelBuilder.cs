using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using P = BedSlug.Palette;

namespace BedSlug
{
    /// <summary>Builds a level (tilemaps, colliders, props, background) from an ASCII map.</summary>
    public class LevelBuilder : MonoBehaviour
    {
        public static LevelBuilder I { get; private set; }

        public LevelData Data { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public Vector2 StartPosition { get; private set; }
        public int TreatCount { get; private set; }
        public VacuumBoss Boss { get; private set; }

        char[,] map;   // [x, y], y up
        readonly Dictionary<Sprite, Tile> tiles = new();

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        public char At(int x, int y) => (x < 0 || y < 0 || x >= Width || y >= Height) ? '=' : map[x, y];

        public bool IsClimbable(Vector2 world)
        {
            int x = Mathf.FloorToInt(world.x), y = Mathf.FloorToInt(world.y);
            return At(x, y) == '|';
        }

        static bool IsSolid(char c) => c == '#' || c == '=' || c == '|';

        Tile TileFor(Sprite s, bool collide)
        {
            if (!tiles.TryGetValue(s, out var t))
            {
                t = ScriptableObject.CreateInstance<Tile>();
                t.sprite = s;
                t.colliderType = collide ? Tile.ColliderType.Grid : Tile.ColliderType.None;
                tiles[s] = t;
            }
            return t;
        }

        Tilemap MakeTilemap(Transform grid, string name, int order, bool collide)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid, false);
            var tm = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingOrder = order;
            if (collide)
            {
                var body = go.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Static;
                var tc = go.AddComponent<TilemapCollider2D>();
                tc.compositeOperation = Collider2D.CompositeOperation.Merge;
                var comp = go.AddComponent<CompositeCollider2D>();
                comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
                var mat = new PhysicsMaterial2D("level") { friction = 0f };
                comp.sharedMaterial = mat;
            }
            return tm;
        }

        public void Build(LevelData data)
        {
            Data = data;
            Height = data.Rows.Length;
            Width = 0;
            foreach (var r in data.Rows) Width = Mathf.Max(Width, r.Length);
            map = new char[Width, Height];
            for (int r = 0; r < Height; r++)
                for (int x = 0; x < Width; x++)
                    map[x, Height - 1 - r] = x < data.Rows[r].Length ? data.Rows[r][x] : '.';

            var theme = data.Theme;
            var grid = new GameObject("Grid").AddComponent<Grid>().transform;
            grid.SetParent(transform, false);
            var solid = MakeTilemap(grid, "Solid", 0, true);
            var climb = MakeTilemap(grid, "Climbable", 0, true);
            var decor = MakeTilemap(grid, "Decor", -2, false);
            var plats = MakeTilemap(grid, "Platforms", 1, false);
            var lows = MakeTilemap(grid, "LowGaps", 1, false);

            var props = new GameObject("Props").transform;
            props.SetParent(transform, false);

            TreatCount = 0;
            Boss = null;
            CatBed bed = null;
            bool bossLevel = false;
            foreach (var r in data.Rows) if (r.IndexOf('Z') >= 0) bossLevel = true;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = map[x, y];
                    var cell = new Vector3Int(x, y, 0);
                    Vector3 basePos = new(x + 0.5f, y, 0f);
                    switch (c)
                    {
                        case '#':
                            solid.SetTile(cell, TileFor(Art.Ground(theme, !IsSolid(At(x, y + 1)) && At(x, y + 1) != '~'), true));
                            break;
                        case '=':
                            solid.SetTile(cell, TileFor(Art.Block(theme), true));
                            break;
                        case '|':
                            climb.SetTile(cell, TileFor(Art.Climb(theme), true));
                            break;
                        case '-':
                            plats.SetTile(cell, TileFor(Art.Platform(theme), false));
                            if (At(x, y - 1) == 'l') decor.SetTile(cell, TileFor(Art.LegTop(theme), false));   // leg reaches up to the plank
                            if (At(x - 1, y) != '-') MakePlatform(props, x, y);
                            break;
                        case 'l':
                            decor.SetTile(cell, TileFor(Art.Leg(theme), false));
                            break;
                        case 'n':
                            lows.SetTile(cell, TileFor(Art.LowGap(theme), false));
                            if (At(x - 1, y) != 'n') MakeLowGap(props, x, y);
                            break;
                        case 'h': Spawn<Stove>(props, "Stove", basePos).Setup(x * 0.55f); break;
                        case 'f':
                            {
                                int by = y - 1;
                                while (by >= 0 && !BlocksWind(At(x, by))) by--;
                                Spawn<CeilingFan>(props, "CeilingFan", new Vector3(x + 0.5f, y + 1f, 0f)).Setup(by + 1f);
                                break;
                            }
                        case 'c': Spawn<CagedDog>(props, "CagedDog", basePos).Setup(x * 7 + y); break;
                        case 'N':
                            Spawn<Patroller>(props, "VetTech", basePos).Setup(new[] { Art.VetTech(0), Art.VetTech(1) }, 2.4f, new Vector2(0.9f, 1.8f));
                            break;
                        case '~':
                            if (At(x - 1, y) != '~') MakeStrip(props, x, y, '~', theme);
                            break;
                        case '^':
                            if (At(x - 1, y) != '^') MakeStrip(props, x, y, '^', theme);
                            break;
                        case 'C': MakeCurtain(props, x, y, theme); break;
                        case 'U': case 'A': Spawn<Shreddable>(props, c == 'U' ? "Couch" : "Armchair", new Vector3(x, y, 0f)).Setup(c, theme); break;
                        case 'R': Spawn<Shreddable>(props, "ToiletPaper", new Vector3(x + 0.5f, y + 0.95f, 0f)).Setup(c, theme); break;
                        case 'D': Spawn<Door>(props, "Door", basePos).Setup(theme); break;
                        case 'v': case 'm': case 'b': case 'p': case 'g': case 'T':
                            if (bossLevel && c != 'T') Spawn<ItemRespawner>(props, "ItemSpot", basePos).Setup(c);   // restocks itself
                            else Spawn<Knockable>(props, "Knockable", basePos).Setup(c);
                            break;
                        case 't':
                            Spawn<Treat>(props, "Treat", basePos + Vector3.up * 0.45f).Setup();
                            TreatCount++;
                            break;
                        case 'F': Spawn<FoodBowl>(props, "FoodBowl", basePos).Setup(); break;
                        case 'B': bed = Spawn<CatBed>(props, "CatBed", new Vector3(x + 1f, y, 0f)); bed.Setup(); break;
                        case 'L': Spawn<Lamp>(props, "Lamp", basePos).Setup(theme); break;
                        case 'k': Spawn<Sprinkler>(props, "Sprinkler", basePos).Setup(x * 0.37f); break;
                        case 'V': Spawn<RobotVacuum>(props, "Vacuum", basePos).Setup(false); break;
                        case 'Q': Spawn<RobotVacuum>(props, "DockedVacuum", basePos).Setup(true); break;
                        case 'Y':
                            {
                                Vector2 from = new(x + 0.5f, y + 0.5f);
                                Spawn<Drone>(props, "Drone", from).Setup(from, DronePathEnd(x, y));
                                break;
                            }
                        case 'Z':
                            Boss = Spawn<VacuumBoss>(props, "BigVacuum", basePos);
                            Boss.Setup();
                            break;
                        case 'W':
                            {
                                var dog = Spawn<Patroller>(props, "Dog", basePos);
                                dog.Setup(new[] { Art.Dog(0), Art.Dog(1) }, 3f, new Vector2(1.4f, 1.0f));
                                dog.scareable = true;
                                break;
                            }
                        case 'S': StartPosition = new Vector2(x + 0.5f, y + 0.05f); break;
                    }
                }
            }

            if (Boss != null) Boss.HideUntilDefeated(bed);
            MakeBounds();
            BuildBackground(theme);
            SetupLighting(theme);
        }

        /// <summary>A drone flies to the nearest '*' marker in its row or column (up to 24 tiles away). No marker: 4 tiles to the right.</summary>
        Vector2 DronePathEnd(int x, int y)
        {
            for (int d = 1; d <= 24; d++)
                foreach (var o in new[] { new Vector2Int(d, 0), new Vector2Int(-d, 0), new Vector2Int(0, d), new Vector2Int(0, -d) })
                {
                    int px = x + o.x, py = y + o.y;
                    if (px >= 0 && py >= 0 && px < Width && py < Height && map[px, py] == '*') return new Vector2(px + 0.5f, py + 0.5f);
                }
            return new Vector2(x + 4.5f, y + 0.5f);
        }

        static bool BlocksWind(char c) => IsSolid(c) || c == 'h' || c == 'c';

        /// <summary>Invisible side walls so the cat can't wander off either end of the map.</summary>
        void MakeBounds()
        {
            var go = new GameObject("Bounds");
            go.transform.SetParent(transform, false);
            foreach (float x in new[] { -0.5f, Width + 0.5f })
            {
                var b = go.AddComponent<BoxCollider2D>();
                b.offset = new Vector2(x, Height / 2f);
                b.size = new Vector2(1f, Height + 40f);
                b.sharedMaterial = new PhysicsMaterial2D("bounds") { friction = 0f };
            }
        }

        /// <summary>A run of 'n' cells: solid in the top half, open below so a crouching cat fits under.</summary>
        void MakeLowGap(Transform parent, int x, int y)
        {
            int n = 0;
            while (At(x + n, y) == 'n') n++;
            var go = new GameObject("LowGap");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x + n / 2f, y + 0.75f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(n, 0.5f);
            box.sharedMaterial = new PhysicsMaterial2D("low") { friction = 0f };
        }

        static T Spawn<T>(Transform parent, string name, Vector3 pos) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.AddComponent<T>();
        }

        void MakePlatform(Transform parent, int x, int y)
        {
            int n = 0;
            while (At(x + n, y) == '-') n++;
            var go = new GameObject("OneWay");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x + n / 2f, y + 0.875f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(n, 0.25f);
            box.usedByEffector = true;
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
            eff.useSideFriction = false;
            box.sharedMaterial = new PhysicsMaterial2D("plat") { friction = 0f };
            if (Data.Theme == LevelTheme.Clinic) go.AddComponent<Slippery>();   // stainless exam tables
        }

        void MakeStrip(Transform parent, int x, int y, char kind, LevelTheme theme)
        {
            int n = 0;
            while (At(x + n, y) == kind) n++;
            var go = new GameObject(kind == '~' ? "Water" : "Spikes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x + n / 2f, y + 0.5f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = kind == '~' ? Art.Water(theme) : Art.Spikes(theme);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(n, 1f);
            sr.sortingOrder = kind == '~' ? 25 : 4;
            if (kind == '~') sr.color = new Color(1, 1, 1, 0.92f);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = kind == '~' ? new Vector2(n - 0.1f, 0.6f) : new Vector2(n - 0.35f, 0.55f);
            box.offset = new Vector2(0f, kind == '~' ? -0.2f : -0.2f);
            go.AddComponent<Hazard>().water = kind == '~';
        }

        void MakeCurtain(Transform parent, int x, int y, LevelTheme theme)
        {
            int len = 1;
            while (len < 8 && y - len >= 0 && (At(x, y - len) == '.' || At(x, y - len) == 't')) len++;
            var cur = Spawn<Curtain>(parent, "Curtain", new Vector3(x + 0.5f, y + 1f, 0f));
            cur.Setup(len);

            // a window behind each pair of curtains
            for (int dx = 2; dx <= 4; dx++)
            {
                if (At(x + dx, y) != 'C') continue;
                int w = dx + 1, h = Mathf.Min(len, 5);
                var win = new GameObject("Window");
                win.transform.SetParent(parent, false);
                win.transform.position = new Vector3(x + w / 2f, y + 1f - h / 2f - 0.2f, 0f);
                var sr = win.AddComponent<SpriteRenderer>();
                sr.sprite = Art.Window(w, h, theme);
                sr.sortingOrder = -10;
                break;
            }
        }

        void BuildBackground(LevelTheme theme)
        {
            var cam = Camera.main;
            var bg = new GameObject("Background").transform;
            bg.SetParent(transform, false);

            if (theme == LevelTheme.Outdoor)
            {
                cam.backgroundColor = P.Sky;
                // sky gradient follows the camera
                var sky = new GameObject("Sky").AddComponent<SpriteRenderer>();
                sky.sprite = Art.SkyGradient;
                sky.sortingOrder = -100;
                sky.transform.SetParent(bg, false);
                sky.gameObject.AddComponent<Parallax>().Setup(1f, 1f, new Vector2(0f, 0f), true);

                AddParallaxLayer(bg, Art.Clouds, -90, 0.9f, 10f, 2f);
                AddParallaxLayer(bg, Art.Hills(0), -80, 0.75f, 2f, 4f);
                AddParallaxLayer(bg, Art.Hills(1), -70, 0.5f, 1.5f, 4f);
            }
            else
            {
                cam.backgroundColor = theme == LevelTheme.Night ? P.NightWallDark : theme == LevelTheme.Clinic ? P.Hex("#b7dbd0") : P.WallpaperDark;
                var wall = new GameObject("Wallpaper").AddComponent<SpriteRenderer>();
                wall.transform.SetParent(bg, false);
                wall.sprite = Art.Wallpaper(theme);
                wall.drawMode = SpriteDrawMode.Tiled;
                wall.size = new Vector2(Width + 40, Height + 10);
                wall.transform.position = new Vector3(Width / 2f, Height / 2f, 0f);
                wall.sortingOrder = -100;
                if (theme == LevelTheme.Night) wall.color = new Color(0.85f, 0.85f, 1f);

                var wains = new GameObject("Wainscot").AddComponent<SpriteRenderer>();
                wains.transform.SetParent(bg, false);
                wains.sprite = Art.Wainscot(theme);
                wains.drawMode = SpriteDrawMode.Tiled;
                wains.size = new Vector2(Width, 2f);
                wains.transform.position = new Vector3(Width / 2f, 3f, 0f);
                wains.sortingOrder = -90;
            }
        }

        void AddParallaxLayer(Transform parent, Sprite s, int order, float factor, float y, float height)
        {
            var sr = new GameObject("Layer" + order).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = s;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(Width * 2f + 60f, s.rect.height / PixelCanvas.PPU);
            sr.sortingOrder = order;
            sr.transform.position = new Vector3(Width / 2f, y + sr.size.y / 2f, 0f);
            sr.gameObject.AddComponent<Parallax>().Setup(factor, 0.15f, new Vector2(Width / 2f, y + sr.size.y / 2f), false);
        }

        void SetupLighting(LevelTheme theme)
        {
            Light2D global = null;
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Exclude))
                if (l.lightType == Light2D.LightType.Global) { global = l; break; }
            if (global == null)
            {
                global = new GameObject("Global Light 2D").AddComponent<Light2D>();
                global.lightType = Light2D.LightType.Global;
            }
            switch (theme)
            {
                case LevelTheme.Outdoor: global.color = P.Hex("#fffaf0"); global.intensity = 1.05f; break;
                case LevelTheme.Night: global.color = P.Hex("#8f9ad0"); global.intensity = 0.6f; break;
                case LevelTheme.Clinic: global.color = P.Hex("#f4fbff"); global.intensity = 1.05f; break;
                default: global.color = P.Hex("#fff1dc"); global.intensity = 1f; break;
            }
        }
    }

    /// <summary>Moves a background layer at a fraction of the camera's motion.</summary>
    public class Parallax : MonoBehaviour
    {
        float factorX, factorY;
        Vector2 anchor;
        bool fillView;
        Camera cam;

        public void Setup(float fx, float fy, Vector2 anchorPos, bool fill)
        {
            factorX = fx; factorY = fy; anchor = anchorPos; fillView = fill;
            cam = Camera.main;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            if (fillView)
            {
                float h = cam.orthographicSize * 2f, w = h * cam.aspect;
                transform.position = new Vector3(c.x, c.y, 0f);
                var s = GetComponent<SpriteRenderer>().sprite;
                transform.localScale = new Vector3(w / (s.rect.width / PixelCanvas.PPU) * 1.05f, h / (s.rect.height / PixelCanvas.PPU) * 1.05f, 1f);
                return;
            }
            transform.position = new Vector3(anchor.x + (c.x - anchor.x) * factorX, anchor.y + (c.y - anchor.y) * factorY, 0f);
        }
    }
}
