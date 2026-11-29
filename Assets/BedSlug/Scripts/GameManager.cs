using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using P = BedSlug.Palette;

namespace BedSlug
{
    public enum RunState { Ready, Running, Won, Lost }

    public enum PlayMode { Story, Custom, Editor }

    /// <summary>Progress that survives scene reloads. Reset explicitly on a new game.</summary>
    public static class GameSession
    {
        public const int StartLives = 9;   // nine lives, naturally
        public static int Level;
        public static int Lives = StartLives;
        public static int Mischief;
        public static int Treats;
        public static bool ShowTitle = true;
        public static int LivesAtDayStart = StartLives, MischiefAtDayStart, TreatsAtDayStart;

        // Custom levels / level editor
        public static PlayMode Mode = PlayMode.Story;
        public static LevelData CustomLevel;      // the level being played in Custom mode
        public static bool CustomFromEditor;      // after a custom run: back to the editor (true) or to the My Levels list
        public static bool EditorOpenBrowser;     // open the editor with the My Levels list showing
        public static LevelData EditorLevel;      // the editor's work in progress (survives play-tests)
        public static string EditorPath;          // file it was loaded from / saved to (null = never saved)
        public static bool EditorDirty;           // unsaved changes

        public static void ResetCustom()
        {
            Mode = PlayMode.Story; CustomLevel = null; CustomFromEditor = false; EditorOpenBrowser = false;
            EditorLevel = null; EditorPath = null; EditorDirty = false;
        }

        public static void NewGame()
        {
            Level = 0; Lives = StartLives; Mischief = 0; Treats = 0;
            MarkDayStart();
        }

        public static void MarkDayStart()
        {
            LivesAtDayStart = Lives; MischiefAtDayStart = Mischief; TreatsAtDayStart = Treats;
        }

        public static void RestartDay()
        {
            Lives = LivesAtDayStart; Mischief = MischiefAtDayStart; Treats = TreatsAtDayStart;
        }
    }

    /// <summary>The single owner of run state. Builds the level, the cat, the camera and all UI.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public RunState State { get; private set; } = RunState.Ready;
        public bool IsPaused { get; private set; }
        public event System.Action<RunState> StateChanged;

        public float respawnDelay = 1.1f;

        CatController cat;
        public CatController Cat => cat;
        LevelData data;
        bool Custom => GameSession.Mode == PlayMode.Custom;
        LevelBuilder level;
        CameraFollow camFollow;
        Vector2 checkpoint;
        int levelTreats;

        // UI
        Font font;
        RectTransform canvas;
        GameObject hud, title, pause, ended;
        Text livesText, treatsText, mischiefText, goalText, hintText, titlePrompt, pauseItemsText, endTitle, endBody, endPrompt;
        Text[] titleItems;
        int titleIndex;
        static readonly string[] TitleItems = { "Story Mode", "My Levels", "Level Editor" };
        Image fade, flash;
        RectTransform mischiefRect, livesRect;
        float shownMischief;
        int pauseIndex;
        float endInputDelay;
        static readonly string[] PauseItems = { "Resume", "Restart day", "Music", "Sound", "Quit to title" };
        string PauseLabel(int i) => !Custom ? PauseItems[i] : i == 1 ? "Restart level" : i == 4 ? (GameSession.CustomFromEditor ? "Back to editor" : "Back to My Levels") : PauseItems[i];

        // ------------------------------------------------------------------ boot
        // Domain reload may be disabled (Enter Play Mode Options), so reset statics explicitly.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameSession.NewGame();
            GameSession.ResetCustom();
            GameSession.ShowTitle = true;
            I = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            Create();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Create();

        static void Create()
        {
            if (FindAnyObjectByType<GameManager>() != null || FindAnyObjectByType<LevelEditor>() != null) return;
            if (GameSession.Mode == PlayMode.Editor) new GameObject("Level Editor").AddComponent<LevelEditor>();
            else new GameObject("BedSlug Game").AddComponent<GameManager>();
        }

        void Awake()
        {
            I = this;
            Time.timeScale = 1f;
            gameObject.AddComponent<Fx>();

            if (Custom && GameSession.CustomLevel == null) GameSession.ResetCustom();
            if (GameSession.Level < 0 || GameSession.Level >= Levels.All.Length) GameSession.NewGame();
            data = Custom ? GameSession.CustomLevel : Levels.All[GameSession.Level];

            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }

            level = new GameObject("Level").AddComponent<LevelBuilder>();
            level.Build(data);

            var catGo = new GameObject("BedSlug");
            catGo.transform.position = level.StartPosition;
            catGo.AddComponent<Rigidbody2D>();
            catGo.AddComponent<BoxCollider2D>();
            cat = catGo.AddComponent<CatController>();
            cat.Setup();
            checkpoint = level.StartPosition;

            if (!cam.TryGetComponent(out camFollow)) camFollow = cam.gameObject.AddComponent<CameraFollow>();
            camFollow.Target = cat.transform;
            camFollow.SnapTo(cat.transform.position);

            Sfx.SetAmbient(data.Theme);
            BuildUI();
            shownMischief = GameSession.Mischief;
            RefreshHud(true);

            if (GameSession.ShowTitle && !Custom) ShowTitle();
            else StartCoroutine(BeginDay());
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ flow
        void SetState(RunState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }

        void ShowTitle()
        {
            SetState(RunState.Ready);
            title.SetActive(true);
            hud.SetActive(false);
            camFollow.TitlePan = true;
            cat.SetVisible(false);
            StartCoroutine(Ease.Tween(0.6f, t => fade.color = WithA(P.Ink, 1f - t), Ease.OutCubic));
        }

        IEnumerator BeginDay()
        {
            SetState(RunState.Ready);
            hud.SetActive(true);
            title.SetActive(false);
            cat.SetVisible(true);
            camFollow.TitlePan = false;
            yield return Ease.Tween(0.4f, t => fade.color = WithA(P.Ink, 1f - t), Ease.OutCubic);
            GameSession.MarkDayStart();
            StartRun();
            yield return Banner(data.Title, level.Boss != null ? "Something big is humming in the next room..." : "Find the cozy cat bed", 1.8f);
        }

        public void StartRun()
        {
            SetState(RunState.Running);
            Sfx.Play(Sound.Meow, 0.5f, 0.02f);
            if (GameSession.Level == 0 && !Custom) StartCoroutine(ShowHint());
        }

        IEnumerator StartFromTitle()
        {
            Sfx.Play(Sound.Click);
            title.SetActive(false);
            yield return Ease.Tween(0.3f, t => fade.color = WithA(P.Ink, t), Ease.OutCubic);
            camFollow.TitlePan = false;
            camFollow.SnapTo(cat.transform.position);
            GameSession.ShowTitle = false;
            yield return BeginDay();
        }

        public void OnCatHurt()
        {
            GameSession.Lives--;
            RefreshHud(false);
            Pop(livesRect);
            if (GameSession.Lives <= 0) StartCoroutine(LoseRoutine());
            else StartCoroutine(RespawnRoutine());
        }

        IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDelay * 0.6f);
            yield return Ease.Tween(0.25f, t => fade.color = WithA(P.Ink, t * 0.85f), Ease.OutCubic);
            cat.Respawn(checkpoint);
            camFollow.SnapTo(checkpoint);
            yield return Ease.Tween(0.3f, t => fade.color = WithA(P.Ink, 0.85f * (1f - t)), Ease.OutCubic);
        }

        IEnumerator LoseRoutine()
        {
            yield return new WaitForSeconds(respawnDelay);
            SetState(RunState.Lost);
            Sfx.Play(Sound.Lose, 0.8f, 0f);
            if (Custom)
                ShowEnded("OUT OF LIVES", $"The Bed Slug used all nine lives on \"{data.Title}\".",
                    $"ENTER  try again      ESC  {BackLabel}");
            else
                ShowEnded("OUT OF LIVES",
                    $"The Bed Slug used all nine lives.\nMischief: {GameSession.Mischief}    Treats: {GameSession.Treats}",
                    "ENTER  try again from Day 1      ESC  title");
        }

        public void ReachBed(CatBed bed)
        {
            SetState(RunState.Won);
            StartCoroutine(WinRoutine(bed));
        }

        IEnumerator WinRoutine(CatBed bed)
        {
            Sfx.Play(Sound.Win, 0.8f, 0f);
            Sfx.Play(Sound.Purr, 0.6f, 0f);
            Sfx.Duck(0.4f);
            StartCoroutine(Ease.Tween(0.1f, t => flash.color = WithA(P.Accent, 0.6f * (1f - t)), Ease.OutCubic));
            Fx.I?.Burst(bed.transform.position + Vector3.up * 0.8f, 40, new[] { P.Accent, P.Lamp, P.Pink, P.Cream }, 7f, 6f, 1.2f, 1.5f);
            camFollow.Target = bed.transform;
            yield return new WaitForSeconds(1.2f);
            bool last = GameSession.Level >= Levels.All.Length - 1;
            int dayMischief = GameSession.Mischief - GameSession.MischiefAtDayStart;
            int dayTreats = GameSession.Treats - GameSession.TreatsAtDayStart;
            if (Custom)
                ShowEnded("NAP TIME",
                    $"You beat \"{data.Title}\"!\nMischief: {dayMischief}    Treats: {dayTreats}/{level.TreatCount}",
                    $"ENTER  play again      ESC  {BackLabel}");
            else if (last)
                ShowEnded("SWEET DREAMS",
                    $"Five days of glorious havoc. The Bed Slug dreams of tomorrow.\nTotal mischief: {GameSession.Mischief}    Treats: {GameSession.Treats}    Lives left: {GameSession.Lives}",
                    "ENTER  play again      ESC  title");
            else
                ShowEnded("NAP TIME",
                    $"Day {GameSession.Level + 1} complete!\nMischief today: {dayMischief}    Treats: {dayTreats}/{level.TreatCount}",
                    $"ENTER  wake up for Day {GameSession.Level + 2}");
        }

        void ShowEnded(string head, string body, string prompt)
        {
            ended.SetActive(true);
            endTitle.text = head;
            endBody.text = body;
            endPrompt.text = prompt;
            endInputDelay = 0.8f;
            var rt = endTitle.rectTransform;
            StartCoroutine(Ease.Tween(0.35f, t => rt.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, t), Ease.OutBack));
            var bg = ended.GetComponent<Image>();
            StartCoroutine(Ease.Tween(0.3f, t => bg.color = WithA(P.Ink, 0.7f * t), Ease.OutCubic));
        }

        string BackLabel => GameSession.CustomFromEditor ? "back to editor" : "back to My Levels";

        /// <summary>Leave a custom level run: back to the editor or the My Levels list.</summary>
        void ExitCustom()
        {
            Sfx.Play(Sound.Click);
            Sfx.Duck(1f);
            Time.timeScale = 1f;
            GameSession.Mode = PlayMode.Editor;
            GameSession.EditorOpenBrowser = !GameSession.CustomFromEditor;
            StartCoroutine(Reload());
        }

        void Continue()
        {
            Sfx.Play(Sound.Click);
            Sfx.Duck(1f);
            if (Custom)
            {
                GameSession.NewGame();
                StartCoroutine(Reload());
                return;
            }
            if (State == RunState.Lost)
            {
                GameSession.NewGame();
                GameSession.ShowTitle = false;
            }
            else if (GameSession.Level >= Levels.All.Length - 1)
            {
                GameSession.NewGame();
                GameSession.ShowTitle = false;
            }
            else
            {
                GameSession.Level++;
                GameSession.ShowTitle = false;
            }
            StartCoroutine(Reload());
        }

        IEnumerator Reload()
        {
            yield return Ease.Tween(0.3f, t => fade.color = WithA(P.Ink, t), Ease.OutCubic);
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void QuitToTitle()
        {
            GameSession.NewGame();
            GameSession.ResetCustom();
            GameSession.ShowTitle = true;
            StartCoroutine(Reload());
        }

        // ------------------------------------------------------------------ scoring
        public void AddMischief(int points, Vector3 at, string label)
        {
            if (State != RunState.Running) return;
            GameSession.Mischief += points;
            Pop(mischiefRect);
            FloatText(at, label != null ? $"{label} +{points}" : $"+{points}", label != null ? P.Accent : P.Cream, label != null ? 1.3f : 1f);
        }

        public void AddTreat(Vector3 at)
        {
            GameSession.Treats++;
            levelTreats++;
            GameSession.Mischief += 10;
            Pop(mischiefRect);
            RefreshHud(false);
            FloatText(at, "+10", P.Lamp, 0.9f);
        }

        public void SetCheckpoint(Vector2 pos, bool announce)
        {
            checkpoint = pos;
            if (announce) FloatText(pos + Vector2.up * 1.4f, "Checkpoint! Nom nom", P.Mint, 1.1f);
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // animate numbers instead of snapping
            shownMischief = Mathf.MoveTowards(shownMischief, GameSession.Mischief, Mathf.Max(60f, Mathf.Abs(GameSession.Mischief - shownMischief) * 6f) * dt);
            mischiefText.text = $"MISCHIEF  {Mathf.RoundToInt(shownMischief)}";

            switch (State)
            {
                case RunState.Ready:
                    if (title.activeSelf)
                    {
                        titlePrompt.color = WithA(P.Cream, 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f)));
                        TitleMenuUpdate();
                    }
                    break;
                case RunState.Running:
                    if (IsPaused) PauseMenuUpdate();
                    else if (GameInput.PausePressed) SetPaused(true);
                    break;
                case RunState.Won:
                case RunState.Lost:
                    if (ended.activeSelf)
                    {
                        endInputDelay -= dt;
                        endPrompt.color = WithA(P.Cream, 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f)));
                        if (endInputDelay <= 0f)
                        {
                            if (Custom && GameInput.BackPressed) ExitCustom();
                            else if (GameInput.BackPressed && (State == RunState.Lost || GameSession.Level >= Levels.All.Length - 1)) QuitToTitle();
                            else if (GameInput.ConfirmPressed) Continue();
                        }
                    }
                    break;
            }
        }

        void TitleMenuUpdate()
        {
            if (GameInput.MenuUp) { titleIndex = (titleIndex + TitleItems.Length - 1) % TitleItems.Length; Sfx.Play(Sound.Click); }
            if (GameInput.MenuDown) { titleIndex = (titleIndex + 1) % TitleItems.Length; Sfx.Play(Sound.Click); }
            bool chosen = GameInput.ConfirmPressed;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                for (int i = 0; i < titleItems.Length; i++)
                {
                    if (!RectTransformUtility.RectangleContainsScreenPoint(titleItems[i].rectTransform, mp, null)) continue;
                    if (mouse.delta.ReadValue().sqrMagnitude > 0.01f && titleIndex != i) { titleIndex = i; Sfx.Play(Sound.Click); }
                    if (mouse.leftButton.wasPressedThisFrame) { titleIndex = i; chosen = true; }
                }
            }
            for (int i = 0; i < titleItems.Length; i++)
            {
                bool sel = i == titleIndex;
                titleItems[i].text = sel ? $">  {TitleItems[i]}  <" : TitleItems[i];
                titleItems[i].color = sel ? P.Accent : P.Cream;
            }
            if (!chosen) return;
            switch (titleIndex)
            {
                case 0: StartCoroutine(StartFromTitle()); break;
                case 1:
                case 2:
                    Sfx.Play(Sound.Click);
                    GameSession.NewGame();
                    GameSession.ResetCustom();
                    GameSession.Mode = PlayMode.Editor;
                    GameSession.EditorOpenBrowser = titleIndex == 1;
                    GameSession.ShowTitle = false;
                    State = RunState.Lost;   // ignore further title input while fading out
                    StartCoroutine(Reload());
                    break;
            }
        }

        void SetPaused(bool p)
        {
            IsPaused = p;
            pause.SetActive(p);
            Time.timeScale = p ? 0f : 1f;
            Sfx.Duck(p ? 0.5f : 1f);
            Sfx.Play(Sound.Click);
            pauseIndex = 0;
            RefreshPause();
        }

        void PauseMenuUpdate()
        {
            if (GameInput.PausePressed && !GameInput.ConfirmPressed) { SetPaused(false); return; }
            if (GameInput.MenuUp) { pauseIndex = (pauseIndex + PauseItems.Length - 1) % PauseItems.Length; Sfx.Play(Sound.Click); }
            if (GameInput.MenuDown) { pauseIndex = (pauseIndex + 1) % PauseItems.Length; Sfx.Play(Sound.Click); }
            float dx = GameInput.MenuX;
            if (dx != 0)
            {
                if (pauseIndex == 2) Sfx.MusicVolume = Mathf.Clamp01(Mathf.Round((Sfx.MusicVolume + dx * 0.1f) * 10f) / 10f);
                if (pauseIndex == 3) Sfx.SfxVolume = Mathf.Clamp01(Mathf.Round((Sfx.SfxVolume + dx * 0.1f) * 10f) / 10f);
                Sfx.Play(Sound.Click);
            }
            if (GameInput.ConfirmPressed)
            {
                switch (pauseIndex)
                {
                    case 0: SetPaused(false); break;
                    case 1:
                        GameSession.RestartDay();
                        GameSession.ShowTitle = false;
                        Time.timeScale = 1f;
                        StartCoroutine(Reload());
                        break;
                    case 4:
                        Time.timeScale = 1f;
                        if (Custom) ExitCustom();
                        else QuitToTitle();
                        break;
                }
            }
            RefreshPause();
        }

        void RefreshPause()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < PauseItems.Length; i++)
            {
                string label = PauseLabel(i);
                if (i == 2) label += "   " + Bar(Sfx.MusicVolume);
                if (i == 3) label += "   " + Bar(Sfx.SfxVolume);
                sb.AppendLine(i == pauseIndex ? $"<color=#{ColorUtility.ToHtmlStringRGB(P.Accent)}>>  {label}  <</color>" : label);
            }
            pauseItemsText.text = sb.ToString();
        }

        static string Bar(float v)
        {
            int n = Mathf.RoundToInt(v * 10f);
            return "[" + new string('|', n) + new string('.', 10 - n) + "]";
        }

        void RefreshHud(bool instant)
        {
            livesText.text = $"x {GameSession.Lives}";
            treatsText.text = $"{levelTreats}/{level.TreatCount}";
            goalText.text = $"{data.Title}  -  find the cozy bed";
            if (instant) shownMischief = GameSession.Mischief;
        }

        // ------------------------------------------------------------------ UI construction
        static Color WithA(Color c, float a) { c.a = a; return c; }

        void BuildUI()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("UI");
            cgo.transform.SetParent(transform, false);
            var c = cgo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 100;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvas = (RectTransform)cgo.transform;

            // HUD
            hud = Panel(canvas, "HUD", Color.clear);
            var bar = Panel(hud.transform, "TopBar", WithA(P.Ink, 0.55f));
            Anchor(bar.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -84), Vector2.zero);
            var paw = Icon(hud.transform, Art.Paw, new Vector2(56, 56));
            Anchor(paw, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -70), new Vector2(80, -14));
            livesText = Label(hud.transform, "x 9", 44, TextAnchor.MiddleLeft, P.Cream);
            Anchor(livesText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(92, -80), new Vector2(260, -4));
            livesRect = livesText.rectTransform;
            var fish = Icon(hud.transform, Art.Treat, new Vector2(60, 40));
            Anchor(fish, new Vector2(0, 1), new Vector2(0, 1), new Vector2(230, -62), new Vector2(290, -22));
            treatsText = Label(hud.transform, "0/0", 40, TextAnchor.MiddleLeft, P.Cream);
            Anchor(treatsText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(300, -80), new Vector2(480, -4));
            goalText = Label(hud.transform, "", 30, TextAnchor.MiddleCenter, WithA(P.Cream, 0.85f));
            Anchor(goalText.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-520, -80), new Vector2(520, -4));
            mischiefText = Label(hud.transform, "MISCHIEF 0", 44, TextAnchor.MiddleRight, P.Accent);
            Anchor(mischiefText.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-560, -80), new Vector2(-28, -4));
            mischiefRect = mischiefText.rectTransform;
            mischiefRect.pivot = new Vector2(1f, 0.5f);
            hintText = Label(hud.transform, "", 30, TextAnchor.MiddleCenter, P.Cream);
            Anchor(hintText.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 24), new Vector2(0, 130));
            hintText.color = WithA(P.Cream, 0f);

            // Title
            title = Panel(canvas, "Title", WithA(P.Ink, 0.35f));
            var name = Label(title.transform, "BED SLUG", 190, TextAnchor.MiddleCenter, P.Accent);
            Anchor(name.transform, new Vector2(0, 0.6f), new Vector2(1, 0.6f), new Vector2(0, -130), new Vector2(0, 130));
            var shadow = name.GetComponent<Shadow>(); shadow.effectDistance = new Vector2(8, -8);
            var sub = Label(title.transform, "a cozy tale of an orange tabby and his daily havoc", 38, TextAnchor.MiddleCenter, WithA(P.Cream, 0.85f));
            Anchor(sub.transform, new Vector2(0, 0.6f), new Vector2(1, 0.6f), new Vector2(0, -190), new Vector2(0, -120));
            titleItems = new Text[TitleItems.Length];
            for (int i = 0; i < TitleItems.Length; i++)
            {
                titleItems[i] = Label(title.transform, TitleItems[i], 50, TextAnchor.MiddleCenter, P.Cream);
                float y = 0.36f - i * 0.075f;
                Anchor(titleItems[i].transform, new Vector2(0.5f, y), new Vector2(0.5f, y), new Vector2(-300, -36), new Vector2(300, 36));
            }
            titlePrompt = Label(title.transform, "UP/DOWN choose    ENTER start    or click", 26, TextAnchor.MiddleCenter, P.Cream);
            Anchor(titlePrompt.transform, new Vector2(0, 0.12f), new Vector2(1, 0.12f), new Vector2(0, -30), new Vector2(0, 30));
            var controls = Label(title.transform,
                "Move  A/D or arrows     Run  Shift     Jump  Space     Swipe  X / J     Crouch  S / Down     Pounce  crouch, keep still, then Jump\n" +
                "Climb  push into shelves, fences, trees   ·   Up on curtains     Pause  Esc",
                24, TextAnchor.MiddleCenter, WithA(P.Cream, 0.6f));
            Anchor(controls.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 20), new Vector2(0, 100));

            // Pause
            pause = Panel(canvas, "Pause", WithA(P.Ink, 0.9f));
            var ph = Label(pause.transform, "PAUSED", 110, TextAnchor.MiddleCenter, P.Accent);
            Anchor(ph.transform, new Vector2(0, 0.7f), new Vector2(1, 0.7f), new Vector2(0, -80), new Vector2(0, 80));
            pauseItemsText = Label(pause.transform, "", 48, TextAnchor.UpperCenter, P.Cream);
            pauseItemsText.lineSpacing = 1.2f;
            Anchor(pauseItemsText.transform, new Vector2(0, 0.15f), new Vector2(1, 0.58f), Vector2.zero, Vector2.zero);
            var pk = Label(pause.transform, "UP/DOWN choose    LEFT/RIGHT adjust    ENTER select    ESC resume", 26, TextAnchor.MiddleCenter, WithA(P.Cream, 0.6f));
            Anchor(pk.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 30), new Vector2(0, 90));
            pause.SetActive(false);

            // Ended
            ended = Panel(canvas, "Ended", WithA(P.Ink, 0f));
            endTitle = Label(ended.transform, "", 150, TextAnchor.MiddleCenter, P.Accent);
            Anchor(endTitle.transform, new Vector2(0, 0.62f), new Vector2(1, 0.62f), new Vector2(0, -110), new Vector2(0, 110));
            endTitle.GetComponent<Shadow>().effectDistance = new Vector2(7, -7);
            endBody = Label(ended.transform, "", 40, TextAnchor.MiddleCenter, P.Cream);
            endBody.lineSpacing = 1.3f;
            Anchor(endBody.transform, new Vector2(0, 0.35f), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
            endPrompt = Label(ended.transform, "", 36, TextAnchor.MiddleCenter, P.Cream);
            Anchor(endPrompt.transform, new Vector2(0, 0.2f), new Vector2(1, 0.2f), new Vector2(0, -40), new Vector2(0, 40));
            ended.SetActive(false);

            // Flash + fade overlays (topmost)
            flash = Panel(canvas, "Flash", WithA(P.Accent, 0f)).GetComponent<Image>();
            flash.raycastTarget = false;
            fade = Panel(canvas, "Fade", WithA(P.Ink, 1f)).GetComponent<Image>();
            fade.raycastTarget = false;
        }

        GameObject Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            Anchor(go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return go;
        }

        Text Label(Transform parent, string text, int size, TextAnchor align, Color color)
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
            sh.effectColor = WithA(P.Ink, 0.85f);
            sh.effectDistance = new Vector2(3, -3);
            return t;
        }

        Transform Icon(Transform parent, Sprite s, Vector2 size)
        {
            var go = new GameObject("Icon", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = s;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return go.transform;
        }

        static void Anchor(Transform t, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            var rt = (RectTransform)t;
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        // ------------------------------------------------------------------ moments
        public void ShowBanner(string head, string sub) => StartCoroutine(Banner(head, sub, 2.2f));

        IEnumerator Banner(string head, string sub, float hold)
        {
            var b = Label(canvas, head, 96, TextAnchor.MiddleCenter, P.Accent);
            Anchor(b.transform, new Vector2(0, 0.62f), new Vector2(1, 0.62f), new Vector2(0, -70), new Vector2(0, 70));
            var s = Label(canvas, sub, 40, TextAnchor.MiddleCenter, P.Cream);
            Anchor(s.transform, new Vector2(0, 0.62f), new Vector2(1, 0.62f), new Vector2(0, -130), new Vector2(0, -70));
            b.transform.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1);
            s.transform.SetSiblingIndex(b.transform.GetSiblingIndex() + 1);
            yield return Ease.Tween(0.35f, t => b.rectTransform.localScale = Vector3.one * t, Ease.OutBack);
            yield return new WaitForSecondsRealtime(hold);
            yield return Ease.Tween(0.3f, t =>
            {
                b.color = WithA(P.Accent, 1f - t);
                s.color = WithA(P.Cream, 1f - t);
            }, Ease.OutCubic);
            Destroy(b.gameObject);
            Destroy(s.gameObject);
        }

        IEnumerator ShowHint()
        {
            string[] hints =
            {
                "Shift to run    Space to jump    X or J to swipe",
                "Swipe curtains, couches, doors and anything on a table. Mischief!",
                "Hold Down to crouch and crawl under low gaps.",
                "Crouch and keep still: the cat wiggles. When it flashes, Jump to POUNCE higher!",
                "Push into a bookshelf to climb it.  Press Up on a curtain to climb that too.",
                "Ceiling fans blow you up!  Hot stoves: wait for the burners to cool.",
                "Robot vacuums only bite from the front. Jump on top for a ride!",
            };
            yield return new WaitForSeconds(2.5f);
            foreach (var h in hints)
            {
                hintText.text = h;
                yield return Ease.Tween(0.3f, t => hintText.color = WithA(P.Cream, t), Ease.OutCubic);
                yield return new WaitForSeconds(3.5f);
                yield return Ease.Tween(0.3f, t => hintText.color = WithA(P.Cream, 1f - t), Ease.OutCubic);
            }
        }

        void Pop(RectTransform rt)
        {
            if (rt == null) return;
            StartCoroutine(Ease.Tween(0.15f, t => rt.localScale = Vector3.one * Mathf.LerpUnclamped(1.25f, 1f, t), Ease.OutBack));
        }

        void FloatText(Vector3 world, string text, Color color, float scale)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var t = Label(canvas, text, Mathf.RoundToInt(34 * scale), TextAnchor.MiddleCenter, color);
            t.transform.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(600, 60);
            StartCoroutine(FloatRoutine(t, world, color));
        }

        IEnumerator FloatRoutine(Text t, Vector3 world, Color color)
        {
            var cam = Camera.main;
            float life = 0.9f;
            for (float e = 0; e < life; e += Time.unscaledDeltaTime)
            {
                if (t == null || cam == null) yield break;
                Vector3 w = world + Vector3.up * (0.9f * Ease.OutCubic(e / life));
                Vector2 screen = cam.WorldToScreenPoint(w);
                t.rectTransform.anchoredPosition = screen / canvas.localScale.x;
                t.color = WithA(color, 1f - Mathf.Clamp01((e / life - 0.6f) / 0.4f));
                t.rectTransform.localScale = Vector3.one * (e < 0.12f ? Mathf.Lerp(0.6f, 1f, Ease.OutBack(e / 0.12f)) : 1f);
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }
    }
}
