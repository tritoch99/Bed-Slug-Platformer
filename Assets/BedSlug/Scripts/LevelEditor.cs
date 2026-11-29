using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using P = BedSlug.Palette;

namespace BedSlug
{
    /// <summary>
    /// In-game level editor. Paint tiles and props with the mouse, play-test, save to text files.
    /// Built entirely in code like the rest of the game; created by GameManager.Create() in Editor mode.
    /// </summary>
    public class LevelEditor : MonoBehaviour
    {
        struct Item
        {
            public char C;
            public string Name, Tip;
            public Item(char c, string name, string tip) { C = c; Name = name; Tip = tip; }
        }

        static readonly Item[] Items =
        {
            new('.', "Eraser", "Rubs things out. (Right-click also erases.)"),
            new('#', "Ground", "The floor. Grass outside, wood floor inside."),
            new('=', "Wall", "A solid block. Build walls, ceilings and counters."),
            new('|', "Climb wall", "Bookshelf, fence or tree. Push into it to climb up."),
            new('-', "Platform", "Jump up through it from below. Down + Jump drops through."),
            new('n', "Crawl gap", "A low ceiling. The cat must crouch (Down) to crawl under."),
            new('l', "Table leg", "Just decoration. Put them under platforms to make tables."),
            new('~', "Water", "Splash! Costs a life. Put it in a hole in the ground."),
            new('^', "Spikes", "Cactus, thorns or syringes. Ouch!"),
            new('h', "Hot stove", "Burners turn on and off. Don't stand on it when it glows red!"),
            new('k', "Sprinkler", "Squirts water straight up every few seconds."),
            new('V', "Robot vacuum", "Drives back and forth. Don't let it drive into you, but you can ride on top!"),
            new('Q', "Sleepy vacuum", "Sleeps on its charger. Jump on it or swipe it to wake it up."),
            new('Y', "Drone", "Flies to the nearest path marker and back. Ouch from the side, but you can ride on top!"),
            new('*', "Path marker", "Tells a drone where to fly. Put it in the same row or column as the drone."),
            new('W', "Dog", "Runs back and forth. Swipe it before it gets you and it runs away!"),
            new('N', "Vet tech", "Walks around with a cat carrier. Don't get caught!"),
            new('c', "Caged dog", "Barks every few seconds and spooks the cat away."),
            new('f', "Ceiling fan", "Hang it under a ceiling. Its wind blows the cat UP!"),
            new('C', "Curtain", "Put it at the top. It hangs down. Climb it, swipe to shred it."),
            new('U', "Couch", "Three tiles wide (it grows to the right). Hop on the seat, or swipe it to shreds!"),
            new('A', "Armchair", "Two tiles wide. A comfy seat to shred."),
            new('R', "Toilet paper", "Put it on a wall, 2 tiles above the floor. Swipe to unroll it everywhere!"),
            new('D', "Door", "Two tiles tall. Swipe it to open."),
            new('L', "Lamp", "A cozy floor lamp."),
            new('v', "Vase", "Swipe it off for mischief points!"),
            new('m', "Mug", "Swipe it off for mischief points!"),
            new('b', "Books", "Swipe them off for mischief points!"),
            new('p', "Flowerpot", "Swipe it over for mischief points!"),
            new('g', "Gnome", "Swipe it over for mischief points!"),
            new('T', "Trash can", "Swipe it to tip it over. TRASH DAY!"),
            new('t', "Treat", "A yummy fish treat. Collect them all!"),
            new('F', "Food bowl", "Checkpoint: the cat comes back here after losing a life."),
            new('Z', "Big Vacuum", "BOSS! Put books and vases on a high shelf to knock onto it, and a couch to hide behind. Only one."),
            new('S', "Start", "Where the cat starts. There can only be one."),
            new('B', "Cat bed", "The goal! Reach the cozy bed to win."),
        };

        const string Controls = "Left-click paint   ·   Right-click erase   ·   Shift + drag fills a box   ·   Wheel zoom   ·   WASD / arrows / middle-drag move   ·   Ctrl+Z undo";
        const int MinW = 12, MaxW = 400, MinH = 8, MaxH = 60;

        static Vector3 savedCam = new(float.NaN, 0f, 0f);
        static float savedZoom = 8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { savedCam = new Vector3(float.NaN, 0f, 0f); savedZoom = 8f; }

        LevelData lvl;
        char[,] map;   // [x, y], y up (same as LevelBuilder)
        int W, H;

        Camera cam;
        Transform world;
        SpriteRenderer[,] cells;
        SpriteRenderer cursor, ghost, rectBox;
        char selected = '#';
        readonly List<string[]> undo = new();

        bool stroke, rectMode, strokeRight;
        char strokeChar;
        Vector2Int lastCell, rectStart;
        bool panning;
        Vector2 panMouse;
        Vector3 panCam;

        // UI
        Font font;
        RectTransform canvas, topBar, palettePanel, tipPanel, browserBox;
        InputField titleField;
        Text themeText, sizeText, statusText, tipText;
        float statusTimer, confirmTimer;
        string confirmAction;
        readonly Dictionary<char, Image> paletteBg = new();
        readonly List<(RectTransform rt, int item)> paletteRects = new();
        GameObject browser;
        RectTransform browserList;
        Text browserPage, browserPath;
        int page;
        List<LevelFiles.Entry> entries = new();
        string pendingDelete;

        // ------------------------------------------------------------------ boot
        void Awake()
        {
            Time.timeScale = 1f;
            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.orthographic = true;
            EnsureLight();
            EnsureEventSystem();

            lvl = GameSession.EditorLevel != null ? GameSession.EditorLevel.Clone() : LevelFiles.NewLevel();
            LoadMap(lvl);
            BuildUI();
            RebuildWorld();

            if (!float.IsNaN(savedCam.x)) { cam.transform.position = savedCam; cam.orthographicSize = savedZoom; }
            else FrameCamera();

            Sfx.SetAmbient(lvl.Theme);
            if (GameSession.EditorOpenBrowser) OpenBrowser();
            GameSession.EditorOpenBrowser = false;
        }

        void EnsureLight()
        {
            Light2D global = null;
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Exclude))
                if (l.lightType == Light2D.LightType.Global) { global = l; break; }
            if (global == null)
            {
                global = new GameObject("Global Light 2D").AddComponent<Light2D>();
                global.lightType = Light2D.LightType.Global;
            }
            global.color = Color.white;
            global.intensity = 1f;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();   // assigns its default UI actions on enable
        }

        // ------------------------------------------------------------------ map data
        void LoadMap(LevelData d)
        {
            H = Mathf.Max(1, d.Rows.Length);
            W = 1;
            foreach (var r in d.Rows) W = Mathf.Max(W, r.Length);
            map = new char[W, H];
            for (int r = 0; r < H; r++)
                for (int x = 0; x < W; x++)
                    map[x, H - 1 - r] = x < d.Rows[r].Length ? d.Rows[r][x] : '.';
        }

        string[] Rows()
        {
            var rows = new string[H];
            var buf = new char[W];
            for (int r = 0; r < H; r++)
            {
                for (int x = 0; x < W; x++) buf[x] = map[x, H - 1 - r];
                rows[r] = new string(buf);
            }
            return rows;
        }

        void Sync()
        {
            lvl.Rows = Rows();
            GameSession.EditorLevel = lvl.Clone();
        }

        void MarkDirty()
        {
            GameSession.EditorDirty = true;
            Sync();
        }

        char At(int x, int y) => (x < 0 || y < 0 || x >= W || y >= H) ? '=' : map[x, y];
        static bool IsSolid(char c) => c == '#' || c == '=' || c == '|';

        int Count(char c)
        {
            int n = 0;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (map[x, y] == c) n++;
            return n;
        }

        // ------------------------------------------------------------------ world visuals
        void RebuildWorld()
        {
            if (world != null) Destroy(world.gameObject);
            world = new GameObject("EditorWorld").transform;
            var theme = lvl.Theme;

            cam.backgroundColor = theme switch
            {
                LevelTheme.Outdoor => P.Sky,
                LevelTheme.Night => P.NightWallDark,
                LevelTheme.Clinic => P.Hex("#b7dbd0"),
                _ => P.WallpaperDark,
            };
            if (theme != LevelTheme.Outdoor)
            {
                var bg = NewSprite("Wallpaper", Art.Wallpaper(theme), -100);
                bg.drawMode = SpriteDrawMode.Tiled;
                bg.size = new Vector2(W, H);
                bg.transform.position = new Vector3(W / 2f, H / 2f, 0f);
                if (theme == LevelTheme.Night) bg.color = new Color(0.85f, 0.85f, 1f);
            }

            var grid = NewSprite("Grid", Art.GridCell, 40);
            grid.drawMode = SpriteDrawMode.Tiled;
            grid.size = new Vector2(W, H);
            grid.transform.position = new Vector3(W / 2f, H / 2f, 0f);

            // border around the playable area
            Color edge = new(P.Accent.r, P.Accent.g, P.Accent.b, 0.9f);
            float t = 0.08f;
            Edge(new Vector2(W / 2f, -t / 2f), new Vector2(W + 2 * t, t), edge);
            Edge(new Vector2(W / 2f, H + t / 2f), new Vector2(W + 2 * t, t), edge);
            Edge(new Vector2(-t / 2f, H / 2f), new Vector2(t, H), edge);
            Edge(new Vector2(W + t / 2f, H / 2f), new Vector2(t, H), edge);

            cursor = NewSprite("Cursor", Art.CellCursor, 60);
            ghost = NewSprite("Ghost", Icon(selected), 59);
            ghost.color = new Color(1f, 1f, 1f, 0.55f);
            rectBox = NewSprite("RectBox", Art.Pixel, 58);
            rectBox.color = new Color(1f, 1f, 1f, 0.25f);
            rectBox.enabled = false;

            cells = new SpriteRenderer[W, H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    RefreshCell(x, y);
        }

        SpriteRenderer NewSprite(string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        void Edge(Vector2 pos, Vector2 size, Color c)
        {
            var sr = NewSprite("Edge", Art.Pixel, 41);
            sr.transform.position = pos;
            sr.transform.localScale = new Vector3(size.x / Art.Pixel.bounds.size.x, size.y / Art.Pixel.bounds.size.y, 1f);
            sr.color = c;
        }

        void RefreshCell(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            char c = map[x, y];
            var sr = cells[x, y];
            if (c == '.' || !IsKnown(c))
            {
                if (sr) sr.enabled = false;
                return;
            }
            if (!sr)
            {
                sr = NewSprite("Cell", null, 0);
                cells[x, y] = sr;
            }
            sr.enabled = true;
            sr.flipX = false;
            var theme = lvl.Theme;
            Sprite s;
            int order = 5;
            switch (c)
            {
                case '#': s = Art.Ground(theme, !IsSolid(At(x, y + 1)) && At(x, y + 1) != '~'); order = 0; break;
                case '=': s = Art.Block(theme); order = 0; break;
                case '|': s = Art.Climb(theme); order = 0; break;
                case '-': s = Art.Platform(theme); order = 1; break;
                case 'l': s = At(x, y + 1) == '-' ? Art.LegTall(theme) : Art.Leg(theme); order = -2; break;
                case 'C':
                    {
                        int len = 1;
                        while (len < 8 && y - len >= 0 && (At(x, y - len) == '.' || At(x, y - len) == 't')) len++;
                        s = Art.Curtain(len, 0);
                        order = 8;
                        break;
                    }
                case 'S': s = Icon(c); order = 20; break;
                default: s = Icon(c); break;
            }
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.transform.position = PlaceFor(c, s, x, y);
        }

        static Vector3 PlaceFor(char c, Sprite s, int x, int y)
        {
            if (c == 'B') return new Vector3(x + 1f, y, 0f);
            if (c == 'U' || c == 'A') return new Vector3(x, y, 0f);        // grows to the right from its cell
            if (c == 't') return new Vector3(x + 0.5f, y + 0.45f, 0f);
            float pivotY = s ? s.pivot.y / s.rect.height : 0f;
            return new Vector3(x + 0.5f, y + pivotY, 0f);   // bottom pivot sits on the cell floor, top pivot hangs from its ceiling
        }

        static bool IsKnown(char c)
        {
            foreach (var it in Items) if (it.C == c) return true;
            return false;
        }

        Sprite Icon(char c)
        {
            var t = lvl != null ? lvl.Theme : LevelTheme.Indoor;
            return c switch
            {
                '.' => Art.Eraser,
                '#' => Art.Ground(t, true),
                '=' => Art.Block(t),
                '|' => Art.Climb(t),
                '-' => Art.Platform(t),
                'n' => Art.LowGap(t),
                'l' => Art.Leg(t),
                '~' => Art.Water(t),
                '^' => Art.Spikes(t),
                'h' => Art.Stove(2),
                'k' => Art.Sprinkler,
                'V' => Art.Vacuum(0),
                'Q' => Art.Vacuum(2),
                'Y' => Art.Drone(0),
                '*' => Art.PathMarker,
                'Z' => Art.Boss(0, 0),
                'W' => Art.Dog(0),
                'N' => Art.VetTech(0),
                'c' => Art.CagedDog(0),
                'f' => Art.Fan(0),
                'C' => Art.Curtain(1, 0),
                'D' => Art.Door(false, t),
                'L' => Art.LampSprite,
                'v' or 'm' or 'b' or 'p' or 'g' => Art.Knockable(c),
                'T' => Art.TrashCan,
                'U' => Art.Sofa(true, t, 0),
                'A' => Art.Sofa(false, t, 0),
                'R' => Art.ToiletPaper(0),
                't' => Art.Treat,
                'F' => Art.Bowl(false),
                'S' => Art.Cat("idle0", CatFrames.Idle0),
                'B' => Art.Bed(false),
                _ => Art.Pixel,
            };
        }

        // ------------------------------------------------------------------ editing
        void PushUndo()
        {
            undo.Add(Rows());
            if (undo.Count > 60) undo.RemoveAt(0);
        }

        void Undo()
        {
            if (undo.Count == 0) { Status("Nothing to undo"); return; }
            var rows = undo[^1];
            undo.RemoveAt(undo.Count - 1);
            lvl.Rows = rows;
            LoadMap(lvl);
            RebuildWorld();
            RefreshSize();
            MarkDirty();
            Sfx.Play(Sound.Click);
        }

        void Paint(int x, int y, char c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || map[x, y] == c) return;
            if (c == 'S' || c == 'Z')
            {
                // only one start, only one boss
                for (int yy = 0; yy < H; yy++)
                    for (int xx = 0; xx < W; xx++)
                        if (map[xx, yy] == c) { map[xx, yy] = '.'; RefreshAround(xx, yy); }
            }
            map[x, y] = c;
            RefreshAround(x, y);
        }

        void RefreshAround(int x, int y)
        {
            RefreshCell(x, y);
            RefreshCell(x, y - 1);   // ground tile below may gain or lose its grassy top
            for (int dy = 1; dy <= 8; dy++) if (At(x, y + dy) == 'C') RefreshCell(x, y + dy);   // curtains hang down to here
        }

        void PaintLine(Vector2Int a, Vector2Int b, char c)
        {
            int steps = Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
            for (int i = 0; i <= steps; i++)
            {
                float k = steps == 0 ? 0f : i / (float)steps;
                Paint(Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, k)), Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, k)), c);
            }
        }

        void FillRect(Vector2Int a, Vector2Int b, char c)
        {
            if (c == 'S' || c == 'Z') { Paint(b.x, b.y, c); return; }
            for (int y = Mathf.Min(a.y, b.y); y <= Mathf.Max(a.y, b.y); y++)
                for (int x = Mathf.Min(a.x, b.x); x <= Mathf.Max(a.x, b.x); x++)
                    Paint(x, y, c);
        }

        void Resize(int dw, int dh)
        {
            int nw = Mathf.Clamp(W + dw, MinW, MaxW), nh = Mathf.Clamp(H + dh, MinH, MaxH);
            if (nw == W && nh == H) return;
            PushUndo();
            var n = new char[nw, nh];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) n[x, y] = '.';

            bool rightWall = true, ceiling = true;
            for (int y = 0; y < H; y++) if (map[W - 1, y] != '=' && map[W - 1, y] != '#') rightWall = false;
            for (int x = 0; x < W; x++) if (map[x, H - 1] != '=') ceiling = false;

            int keepW = Mathf.Min(W, nw) - (rightWall ? 1 : 0);
            int keepH = Mathf.Min(H, nh) - (ceiling ? 1 : 0);
            for (int y = 0; y < keepH; y++)
                for (int x = 0; x < keepW; x++)
                    n[x, y] = map[x, y];

            // new columns: extend the ground, keep the right wall at the edge
            for (int x = keepW; x < nw; x++)
                for (int y = 0; y < keepH; y++)
                {
                    char edge = map[Mathf.Min(W - 1, keepW - 1 >= 0 ? (rightWall ? W - 2 : W - 1) : 0), y];
                    n[x, y] = edge == '#' ? '#' : '.';
                }
            if (rightWall) for (int y = 0; y < keepH; y++) n[nw - 1, y] = map[W - 1, y] == '#' ? '#' : '=';
            // new rows: keep the left/right walls going up, ceiling stays on top
            for (int y = keepH; y < nh; y++)
            {
                if (map[0, Mathf.Min(H - 1, keepH - 1)] == '=') n[0, y] = '=';
                if (rightWall || map[W - 1, Mathf.Min(H - 1, keepH - 1)] == '=') n[nw - 1, y] = '=';
            }
            if (ceiling) for (int x = 0; x < nw; x++) n[x, nh - 1] = '=';

            map = n; W = nw; H = nh;
            lvl.Rows = Rows();
            RebuildWorld();
            RefreshSize();
            MarkDirty();
            Sfx.Play(Sound.Click);
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            float dt = Time.unscaledDeltaTime;

            if (statusTimer > 0f)
            {
                statusTimer -= dt;
                statusText.color = new Color(P.Cream.r, P.Cream.g, P.Cream.b, Mathf.Clamp01(statusTimer * 2f));
            }
            if (confirmTimer > 0f) { confirmTimer -= dt; if (confirmTimer <= 0f) confirmAction = null; }

            if (browser.activeSelf)
            {
                cursor.enabled = ghost.enabled = false;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) CloseBrowser();
                return;
            }
            if (mouse == null) return;

            bool typing = titleField.isFocused;
            Vector2 mp = mouse.position.ReadValue();
            bool overUI = Over(topBar, mp) || Over(palettePanel, mp) || Over(tipPanel, mp);

            // palette hover tips
            string tip = null;
            foreach (var (rt, i) in paletteRects)
                if (Over(rt, mp)) { tip = $"{Items[i].Name}:  {Items[i].Tip}"; break; }
            tipText.text = tip ?? $"{ItemFor(selected).Name}:  {ItemFor(selected).Tip}\n<size=18>{Controls}</size>";

            // camera: zoom around the cursor, pan with keys or middle-drag
            float scroll = mouse.scroll.ReadValue().y;
            if (!overUI && Mathf.Abs(scroll) > 0.01f)
            {
                Vector3 before = cam.ScreenToWorldPoint(mp);
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * (scroll > 0 ? 0.87f : 1.15f), 3f, 40f);
                Vector3 after = cam.ScreenToWorldPoint(mp);
                cam.transform.position += before - after;
            }
            if (!typing && kb != null)
            {
                Vector2 mv = Vector2.zero;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1;
                if (!(kb.ctrlKey.isPressed)) cam.transform.position += (Vector3)(mv * cam.orthographicSize * 1.6f * dt);
            }
            if (mouse.middleButton.wasPressedThisFrame && !overUI) { panning = true; panMouse = mp; panCam = cam.transform.position; }
            if (panning)
            {
                if (!mouse.middleButton.isPressed) panning = false;
                else
                {
                    float unitsPerPixel = cam.orthographicSize * 2f / Screen.height;
                    cam.transform.position = panCam - (Vector3)((mp - panMouse) * unitsPerPixel);
                }
            }
            ClampCamera();
            savedCam = cam.transform.position;
            savedZoom = cam.orthographicSize;

            // cell under the mouse
            Vector3 wp = cam.ScreenToWorldPoint(mp);
            var cell = new Vector2Int(Mathf.FloorToInt(wp.x), Mathf.FloorToInt(wp.y));
            bool inside = cell.x >= 0 && cell.y >= 0 && cell.x < W && cell.y < H;
            bool showCursor = inside && !overUI && !panning;
            cursor.enabled = showCursor;
            ghost.enabled = showCursor && selected != '.';
            if (showCursor)
            {
                cursor.transform.position = new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                cursor.color = mouse.rightButton.isPressed || selected == '.' ? P.Danger : Color.white;
                ghost.sprite = selected == 'C' ? Art.Curtain(1, 0) : Icon(selected);
                ghost.flipX = false;
                ghost.transform.position = PlaceFor(selected, ghost.sprite, cell.x, cell.y);
            }

            // painting
            bool shift = kb != null && kb.shiftKey.isPressed;
            if (!stroke && !overUI && inside && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            {
                if (typing) EventSystem.current?.SetSelectedGameObject(null);
                PushUndo();
                stroke = true;
                strokeRight = mouse.rightButton.wasPressedThisFrame;
                strokeChar = strokeRight ? '.' : selected;
                rectMode = shift;
                rectStart = lastCell = cell;
                if (!rectMode) { Paint(cell.x, cell.y, strokeChar); Sfx.Play(Sound.Click, 0.4f, 0.2f); }
            }
            if (stroke)
            {
                bool held = strokeRight ? mouse.rightButton.isPressed : mouse.leftButton.isPressed;
                var clamped = new Vector2Int(Mathf.Clamp(cell.x, 0, W - 1), Mathf.Clamp(cell.y, 0, H - 1));
                if (rectMode)
                {
                    var a = rectStart; var b = clamped;
                    rectBox.enabled = true;
                    rectBox.color = strokeChar == '.' ? new Color(1f, 0.4f, 0.4f, 0.3f) : new Color(1f, 1f, 1f, 0.25f);
                    float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x) + 1, y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y) + 1;
                    rectBox.transform.position = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, 0f);
                    rectBox.transform.localScale = new Vector3((x1 - x0) / Art.Pixel.bounds.size.x, (y1 - y0) / Art.Pixel.bounds.size.y, 1f);
                }
                else if (held && inside && cell != lastCell)
                {
                    PaintLine(lastCell, cell, strokeChar);
                    lastCell = cell;
                }
                if (!held)
                {
                    if (rectMode) { FillRect(rectStart, clamped, strokeChar); Sfx.Play(Sound.Knock, 0.4f); }
                    rectBox.enabled = false;
                    stroke = false;
                    rectMode = false;
                    MarkDirty();
                }
            }

            // shortcuts
            if (!typing && kb != null)
            {
                bool ctrl = kb.ctrlKey.isPressed;
                if (ctrl && kb.zKey.wasPressedThisFrame) Undo();
                if (ctrl && kb.sKey.wasPressedThisFrame) Save();
                if (kb.f5Key.wasPressedThisFrame) Play();
            }
        }

        static bool Over(RectTransform rt, Vector2 mp) => rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, mp, null);

        static Item ItemFor(char c)
        {
            foreach (var it in Items) if (it.C == c) return it;
            return Items[0];
        }

        void ClampCamera()
        {
            var p = cam.transform.position;
            p.x = Mathf.Clamp(p.x, -4f, W + 4f);
            p.y = Mathf.Clamp(p.y, -6f, H + 4f);
            p.z = -10f;
            cam.transform.position = p;
        }

        void FrameCamera()
        {
            Vector2 focus = new(W / 2f, H / 2f);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (map[x, y] == 'S') focus = new Vector2(x + 0.5f, y + 2f);
            cam.orthographicSize = Mathf.Clamp(H * 0.55f + 2f, 6f, 14f);
            cam.transform.position = new Vector3(focus.x, Mathf.Max(focus.y, cam.orthographicSize - 3f), -10f);
            ClampCamera();
        }

        void Status(string msg, float time = 3f)
        {
            statusText.text = msg;
            statusTimer = time;
        }

        /// <summary>Destructive buttons need a second click within a few seconds when there are unsaved changes.</summary>
        bool Confirm(string action, string warning)
        {
            if (!GameSession.EditorDirty || confirmAction == action) { confirmAction = null; return true; }
            confirmAction = action;
            confirmTimer = 3f;
            Status(warning, 3f);
            Sfx.Play(Sound.Knock);
            return false;
        }

        // ------------------------------------------------------------------ commands
        void NewLevel()
        {
            if (!Confirm("new", "You have unsaved changes!  Click New again to start over anyway.")) return;
            SetLevel(LevelFiles.NewLevel(), null);
            Status("Fresh new level. Have fun!");
        }

        void SetLevel(LevelData d, string path)
        {
            lvl = d;
            GameSession.EditorPath = path;
            undo.Clear();
            LoadMap(lvl);
            titleField.SetTextWithoutNotify(lvl.Title);
            themeText.text = lvl.Theme.ToString();
            RefreshSize();
            RebuildWorld();
            FrameCamera();
            Sync();
            GameSession.EditorDirty = false;
            Sfx.SetAmbient(lvl.Theme);
            Sfx.Play(Sound.Click);
        }

        void Save()
        {
            Sync();
            try
            {
                GameSession.EditorPath = LevelFiles.Save(lvl, GameSession.EditorPath);
                GameSession.EditorDirty = false;
                Status($"Saved!  ({System.IO.Path.GetFileName(GameSession.EditorPath)})");
                Sfx.Play(Sound.Checkpoint, 0.6f, 0f);
            }
            catch (System.Exception e)
            {
                Status("Couldn't save: " + e.Message, 5f);
            }
        }

        void Play()
        {
            if (Count('S') == 0) { Status("Put a Start (the cat) somewhere first!"); Sfx.Play(Sound.Knock); return; }
            if (Count('B') == 0) { Status("Add a Cat Bed so the cat has somewhere to go!"); Sfx.Play(Sound.Knock); return; }
            Sync();
            StartLevel(lvl.Clone(), true);
        }

        void StartLevel(LevelData d, bool fromEditor)
        {
            Sfx.Play(Sound.Click);
            GameSession.NewGame();
            GameSession.CustomLevel = d;
            GameSession.CustomFromEditor = fromEditor;
            GameSession.Mode = PlayMode.Custom;
            GameSession.ShowTitle = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void Exit()
        {
            if (!Confirm("exit", "You have unsaved changes!  Click Exit again to leave without saving.")) return;
            Sfx.Play(Sound.Click);
            GameSession.NewGame();
            GameSession.ResetCustom();
            GameSession.ShowTitle = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void CycleTheme(int dir)
        {
            int n = System.Enum.GetValues(typeof(LevelTheme)).Length;
            lvl.Theme = (LevelTheme)(((int)lvl.Theme + dir + n) % n);
            themeText.text = lvl.Theme.ToString();
            RebuildWorld();
            RefreshPaletteIcons();
            Sfx.SetAmbient(lvl.Theme);
            Sfx.Play(Sound.Click);
            MarkDirty();
        }

        void Select(char c)
        {
            selected = c;
            foreach (var kv in paletteBg) kv.Value.color = kv.Key == c ? P.Accent : new Color(1f, 1f, 1f, 0.12f);
            if (ghost) ghost.sprite = Icon(c);
            Sfx.Play(Sound.Click, 0.5f);
        }

        void RefreshSize() { if (sizeText) sizeText.text = $"{W} x {H}"; }

        // ------------------------------------------------------------------ browser (My Levels)
        void OpenBrowser()
        {
            browser.SetActive(true);
            entries = LevelFiles.ListCustom();
            foreach (var s in Levels.All) entries.Add(new LevelFiles.Entry { Path = null, Data = s });
            browserPath.text = "Saved in:  " + LevelFiles.Folder;
            page = 0;
            pendingDelete = null;
            FillBrowser();
        }

        void CloseBrowser()
        {
            browser.SetActive(false);
            Sfx.Play(Sound.Click);
        }

        const int PerPage = 7;

        void FillBrowser()
        {
            for (int i = browserList.childCount - 1; i >= 0; i--) Destroy(browserList.GetChild(i).gameObject);
            int pages = Mathf.Max(1, (entries.Count + PerPage - 1) / PerPage);
            page = Mathf.Clamp(page, 0, pages - 1);
            browserPage.text = $"Page {page + 1} / {pages}";
            for (int i = page * PerPage; i < Mathf.Min(entries.Count, (page + 1) * PerPage); i++)
            {
                var e = entries[i];
                var row = Row(browserList, 74);
                bool story = e.Path == null;
                var name = Txt(row, (story ? "<color=#f08a2e>Story:</color>  " : "") + e.Data.Title, 32, TextAnchor.MiddleLeft, P.Cream);
                Layout(name.gameObject, -1, 74, 1f);
                int w = e.Data.Rows.Length > 0 ? e.Data.Rows[0].Length : 0;
                var info = Txt(row, $"{e.Data.Theme}  {w}x{e.Data.Rows.Length}", 22, TextAnchor.MiddleRight, new Color(P.Cream.r, P.Cream.g, P.Cream.b, 0.6f));
                Layout(info.gameObject, 200, 74);
                Btn(row, "Play", () => StartLevel(e.Data.Clone(), false), 120, P.Mint);
                Btn(row, story ? "Copy" : "Edit", () => EditEntry(e), 120, P.Water);
                if (!story)
                {
                    bool sure = pendingDelete == e.Path;
                    Btn(row, sure ? "Sure?" : "Delete", () => DeleteEntry(e), 120, P.Danger);
                }
                else
                {
                    var spacer = new GameObject("Spacer", typeof(RectTransform));
                    spacer.transform.SetParent(row, false);
                    Layout(spacer, 120, 60);
                }
            }
        }

        void EditEntry(LevelFiles.Entry e)
        {
            if (!Confirm("edit", "You have unsaved changes!  Click again to open this level anyway.")) return;
            var d = e.Data.Clone();
            if (e.Path == null) d.Title += " (my copy)";
            SetLevel(d, e.Path);
            if (e.Path == null) GameSession.EditorDirty = true;
            browser.SetActive(false);
            Status(e.Path == null ? "This is your own copy. Change anything you like, then Save!" : $"Opened \"{d.Title}\"");
        }

        void DeleteEntry(LevelFiles.Entry e)
        {
            if (pendingDelete != e.Path) { pendingDelete = e.Path; FillBrowser(); Sfx.Play(Sound.Knock); return; }
            LevelFiles.Delete(e.Path);
            if (GameSession.EditorPath == e.Path) GameSession.EditorPath = null;
            entries.Remove(e);
            pendingDelete = null;
            Sfx.Play(Sound.Crash, 0.5f);
            FillBrowser();
        }

        // ------------------------------------------------------------------ UI construction
        void BuildUI()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("EditorUI");
            cgo.transform.SetParent(transform, false);
            var c = cgo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 100;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            canvas = (RectTransform)cgo.transform;

            // top bar
            topBar = PanelRT(canvas, "TopBar", new Color(P.Ink.r, P.Ink.g, P.Ink.b, 0.85f));
            Anchor(topBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -78), Vector2.zero);
            var h = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(12, 12, 9, 9);
            h.spacing = 8;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            Btn(topBar, "New", NewLevel, 90);
            Btn(topBar, "My Levels", OpenBrowser, 150);
            Btn(topBar, "Save", Save, 90);
            Btn(topBar, "Undo", Undo, 90);
            titleField = Field(topBar, lvl.Title, 380);
            titleField.onValueChanged.AddListener(v => { lvl.Title = string.IsNullOrWhiteSpace(v) ? "My Level" : v.Trim(); MarkDirty(); });
            Btn(topBar, "<", () => CycleTheme(-1), 44);
            themeText = Txt(topBar, lvl.Theme.ToString(), 30, TextAnchor.MiddleCenter, P.Cream);
            Layout(themeText.gameObject, 120, 60);
            Btn(topBar, ">", () => CycleTheme(1), 44);
            var wl = Txt(topBar, "Size", 26, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.7f));
            Layout(wl.gameObject, 60, 60);
            Btn(topBar, "W-", () => Resize(-5, 0), 60);
            Btn(topBar, "W+", () => Resize(5, 0), 60);
            sizeText = Txt(topBar, "", 28, TextAnchor.MiddleCenter, P.Cream);
            Layout(sizeText.gameObject, 120, 60);
            Btn(topBar, "H-", () => Resize(0, -1), 60);
            Btn(topBar, "H+", () => Resize(0, 1), 60);
            var flex = new GameObject("Flex", typeof(RectTransform));
            flex.transform.SetParent(topBar, false);
            Layout(flex, 0, 60, 1f);
            Btn(topBar, "PLAY", Play, 150, P.Mint);
            Btn(topBar, "Exit", Exit, 90, P.Danger);
            RefreshSize();

            statusText = Txt(canvas, "", 34, TextAnchor.MiddleCenter, P.Cream);
            Anchor(statusText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -140), new Vector2(0, -84));

            // palette
            palettePanel = PanelRT(canvas, "Palette", new Color(P.Ink.r, P.Ink.g, P.Ink.b, 0.85f));
            Anchor(palettePanel, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 226));
            var g = palettePanel.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(98, 102);
            g.spacing = new Vector2(6, 6);
            g.padding = new RectOffset(8, 8, 8, 8);
            g.childAlignment = TextAnchor.MiddleCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 18;
            for (int i = 0; i < Items.Length; i++) PaletteButton(i);

            tipPanel = PanelRT(canvas, "Tip", new Color(P.Ink.r, P.Ink.g, P.Ink.b, 0.7f));
            Anchor(tipPanel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 226), new Vector2(0, 300));
            tipText = Txt(tipPanel, "", 26, TextAnchor.MiddleCenter, P.Cream);
            tipText.lineSpacing = 1.1f;
            Anchor(tipText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildBrowser();
            Select(selected);
        }

        void PaletteButton(int i)
        {
            var it = Items[i];
            var go = new GameObject(it.Name, typeof(RectTransform));
            go.transform.SetParent(palettePanel, false);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.12f);
            var b = go.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            char ch = it.C;
            b.onClick.AddListener(() => { Select(ch); EventSystem.current?.SetSelectedGameObject(null); });
            paletteBg[ch] = bg;
            paletteRects.Add(((RectTransform)go.transform, i));

            var icon = new GameObject("Icon", typeof(RectTransform));
            icon.transform.SetParent(go.transform, false);
            var img = icon.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.sprite = PaletteIcon(ch);
            Anchor((RectTransform)icon.transform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(14, 30), new Vector2(-14, -6));

            var label = Txt(go.transform, it.Name, 17, TextAnchor.LowerCenter, P.Cream);
            Anchor(label.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 2), new Vector2(0, 30));
        }

        Sprite PaletteIcon(char c) => c == 'C' ? Art.Curtain(2, 0) : c == 'n' ? Art.LowGap(lvl.Theme) : Icon(c);

        void RefreshPaletteIcons()
        {
            foreach (var (rt, i) in paletteRects)
            {
                var img = rt.Find("Icon").GetComponent<Image>();
                img.sprite = PaletteIcon(Items[i].C);
            }
        }

        void BuildBrowser()
        {
            browser = PanelRT(canvas, "Browser", new Color(P.Ink.r, P.Ink.g, P.Ink.b, 0.8f)).gameObject;
            browser.GetComponent<Image>().raycastTarget = true;   // block clicks to the editor behind
            browserBox = PanelRT(browser.transform, "Box", new Color(0.18f, 0.12f, 0.16f, 0.97f));
            Anchor(browserBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-640, -450), new Vector2(640, 450));

            var head = Txt(browserBox, "MY LEVELS", 64, TextAnchor.MiddleCenter, P.Accent);
            Anchor(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -100), new Vector2(0, -16));
            browserPath = Txt(browserBox, "", 20, TextAnchor.MiddleCenter, new Color(P.Cream.r, P.Cream.g, P.Cream.b, 0.55f));
            Anchor(browserPath.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -136), new Vector2(-20, -100));

            var listGo = new GameObject("List", typeof(RectTransform));
            listGo.transform.SetParent(browserBox, false);
            browserList = (RectTransform)listGo.transform;
            Anchor(browserList, new Vector2(0, 0), new Vector2(1, 1), new Vector2(30, 190), new Vector2(-30, -150));
            var v = listGo.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            var pager = Row(browserBox, 60);
            Anchor(pager, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-300, 110), new Vector2(300, 170));
            pager.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Btn(pager, "< Prev", () => { page--; FillBrowser(); Sfx.Play(Sound.Click); }, 150);
            browserPage = Txt(pager, "", 28, TextAnchor.MiddleCenter, P.Cream);
            Layout(browserPage.gameObject, 220, 60);
            Btn(pager, "Next >", () => { page++; FillBrowser(); Sfx.Play(Sound.Click); }, 150);

            var bottom = Row(browserBox, 70);
            Anchor(bottom, new Vector2(0, 0), new Vector2(1, 0), new Vector2(30, 24), new Vector2(-30, 94));
            bottom.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Btn(bottom, "New level", () => { if (Confirm("new", "You have unsaved changes!  Click again to start over anyway.")) { SetLevel(LevelFiles.NewLevel(), null); browser.SetActive(false); } }, 220, P.Mint);
            Btn(bottom, "Open folder", () => Application.OpenURL(new System.Uri(LevelFiles.Folder).AbsoluteUri), 220);
            Btn(bottom, "Back to editor", CloseBrowser, 260, P.Water);
            Btn(bottom, "Title screen", Exit, 220, P.Danger);
            browser.SetActive(false);
        }

        // ------------------------------------------------------------------ UI helpers
        RectTransform PanelRT(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            Anchor((RectTransform)go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return (RectTransform)go.transform;
        }

        RectTransform Row(Transform parent, float height)
        {
            var go = new GameObject("Row", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            Layout(go, -1, height);
            return (RectTransform)go.transform;
        }

        static void Layout(GameObject go, float width, float height, float flex = 0f)
        {
            if (!go.TryGetComponent<LayoutElement>(out var le)) le = go.AddComponent<LayoutElement>();
            if (width >= 0) le.preferredWidth = width;
            le.preferredHeight = height;
            le.flexibleWidth = flex;
        }

        Text Txt(Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(P.Ink.r, P.Ink.g, P.Ink.b, 0.85f);
            sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        Button Btn(Transform parent, string label, System.Action onClick, float width, Color? tint = null)
        {
            var go = new GameObject(label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            Color baseCol = tint ?? new Color(1f, 1f, 1f, 0.9f);
            img.color = new Color(baseCol.r * 0.55f + 0.1f, baseCol.g * 0.55f + 0.1f, baseCol.b * 0.55f + 0.1f, 1f);
            var b = go.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = b.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.colorMultiplier = 1.4f;
            b.colors = colors;
            b.onClick.AddListener(() => { EventSystem.current?.SetSelectedGameObject(null); onClick(); });
            var t = Txt(go.transform, label, 26, TextAnchor.MiddleCenter, P.Cream);
            Anchor(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Layout(go, width, 60);
            return b;
        }

        InputField Field(Transform parent, string value, float width)
        {
            var go = new GameObject("Title", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.92f);
            var f = go.AddComponent<InputField>();
            var text = Txt(go.transform, "", 28, TextAnchor.MiddleLeft, P.Ink);
            text.GetComponent<Shadow>().enabled = false;
            text.supportRichText = false;
            Anchor(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 4), new Vector2(-12, -4));
            var ph = Txt(go.transform, "Name your level...", 28, TextAnchor.MiddleLeft, new Color(0.3f, 0.3f, 0.3f, 0.6f));
            ph.GetComponent<Shadow>().enabled = false;
            ph.fontStyle = FontStyle.Italic;
            Anchor(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 4), new Vector2(-12, -4));
            f.textComponent = text;
            f.placeholder = ph;
            f.characterLimit = 40;
            f.navigation = new Navigation { mode = Navigation.Mode.None };
            f.SetTextWithoutNotify(value);
            Layout(go, width, 60);
            return f;
        }

        static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }
    }
}
