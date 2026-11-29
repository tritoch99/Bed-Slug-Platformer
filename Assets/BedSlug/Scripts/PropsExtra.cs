using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using P = BedSlug.Palette;

namespace BedSlug
{
    /// <summary>Marker: the cat skids on surfaces with this (stainless exam tables).</summary>
    public class Slippery : MonoBehaviour { }

    // ---------------------------------------------------------------------- ceiling fan
    /// <summary>Hangs under the ceiling. Its updraft lifts the cat and lets it hover just under the blades.</summary>
    public class CeilingFan : MonoBehaviour
    {
        SpriteRenderer sr;
        float t;
        Transform[] streaks;
        float bottom, top;

        /// <param name="bottomY">world y of the floor under the fan (where the wind column starts)</param>
        public void Setup(float bottomY)
        {
            sr = PropUtil.Sprite(gameObject, Art.Fan(0), 9);
            bottom = bottomY;
            top = transform.position.y - 0.9f;     // just below the blades
            float h = Mathf.Max(0.5f, top - bottom);

            var wind = new GameObject("Updraft");
            wind.transform.SetParent(transform, false);
            wind.transform.position = new Vector3(transform.position.x, bottom + h / 2f, 0f);
            PropUtil.Trigger(wind, new Vector2(1.2f, h + 0.6f), Vector2.zero);
            wind.AddComponent<FanWind>().Setup(bottom, top);

            streaks = new Transform[7];
            for (int i = 0; i < streaks.Length; i++)
            {
                var s = new GameObject("Streak");
                s.transform.SetParent(transform, false);
                var r = PropUtil.Sprite(s, Art.WindStreak, 2);
                r.color = new Color(1f, 1f, 1f, 0.5f);
                streaks[i] = s.transform;
            }
            t = transform.position.x * 0.31f;
        }

        void Update()
        {
            t += Time.deltaTime;
            sr.sprite = Art.Fan((int)(t * 18f) % 4);
            float h = top - bottom;
            for (int i = 0; i < streaks.Length; i++)
            {
                float k = Mathf.Repeat(t * 0.6f + i / (float)streaks.Length, 1f);
                float x = Mathf.Sin(i * 2.3f + t * 0.7f) * 0.45f;
                streaks[i].position = new Vector3(transform.position.x + x, bottom + k * h, 0f);
            }
        }
    }

    public class FanWind : MonoBehaviour, ICatTrigger
    {
        float bottom, top;

        public void Setup(float b, float t) { bottom = b; top = t; }

        public void OnCatEnter(CatController cat) { if (!cat.Dead) Sfx.Play(Sound.Whoosh, 0.35f, 0.1f); }
        public void OnCatStay(CatController cat)
        {
            float k = Mathf.Clamp01((cat.transform.position.y - bottom) / Mathf.Max(0.5f, top - 0.6f - bottom));
            // strong lift near the floor, fading to a gentle hover near the blades
            float up = Mathf.Clamp(8f * (0.92f - k) / 0.92f, -3f, 8f);
            cat.ApplyWind(up, 45f);
        }
        public void OnCatExit(CatController cat) { }
    }

    // ---------------------------------------------------------------------- hot stove
    /// <summary>Solid stove. Burners cycle off -> warming (warning glow) -> hot (hurts if you stand on it).</summary>
    public class Stove : MonoBehaviour
    {
        public float offTime = 2.2f, warmTime = 0.8f, hotTime = 1.6f;
        SpriteRenderer sr;
        Hazard hazard;
        Light2D glow;
        float t, steam;
        int heat = -1;

        public void Setup(float phase)
        {
            sr = PropUtil.Sprite(gameObject, Art.Stove(0), 6);
            var solid = gameObject.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1f, 1f);
            solid.offset = new Vector2(0f, 0.5f);
            solid.sharedMaterial = new PhysicsMaterial2D("stove") { friction = 0f };

            var top = new GameObject("Burner");
            top.transform.SetParent(transform, false);
            top.transform.localPosition = new Vector3(0f, 1.12f, 0f);
            PropUtil.Trigger(top, new Vector2(0.8f, 0.3f), Vector2.zero);
            hazard = top.AddComponent<Hazard>();
            hazard.hot = true;

            glow = new GameObject("Glow").AddComponent<Light2D>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            glow.lightType = Light2D.LightType.Point;
            glow.color = P.Hex("#ff7a3d");
            glow.pointLightOuterRadius = 1.8f;
            glow.pointLightInnerRadius = 0.1f;
            t = phase;
        }

        void Update()
        {
            t += Time.deltaTime;
            float cycle = offTime + warmTime + hotTime;
            float c = Mathf.Repeat(t, cycle);
            int h = c < offTime ? 0 : c < offTime + warmTime ? 1 : 2;
            if (h != heat)
            {
                heat = h;
                sr.sprite = Art.Stove(h);
                hazard.enabled = h == 2;
            }
            glow.intensity = h == 2 ? 0.9f + Mathf.Sin(t * 20f) * 0.1f : h == 1 ? 0.35f : 0f;
            if (h == 2 && Fx.I != null)
            {
                steam -= Time.deltaTime;
                if (steam <= 0f)
                {
                    steam = 0.12f;
                    var p = transform.position + new Vector3(Random.Range(-0.35f, 0.35f), 1.05f, 0f);
                    Fx.I.Float(p, Art.WindStreak, new Color(1f, 0.6f, 0.3f, 0.8f), new Vector2(0f, 1.2f), 0.5f, 1.5f);
                }
            }
        }
    }

    // ---------------------------------------------------------------------- caged dog
    /// <summary>A dog in a kennel. Every few seconds it barks; a cat close by gets spooked and hops away.</summary>
    public class CagedDog : MonoBehaviour
    {
        public float radius = 2.2f;
        SpriteRenderer sr;
        float t, next, barkShow;
        int coat;

        public void Setup(int seed)
        {
            coat = (seed % 2) * 2;
            sr = PropUtil.Sprite(gameObject, Art.CagedDog(coat), 5);
            var solid = gameObject.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1.3f, 0.98f);
            solid.offset = new Vector2(0f, 0.49f);
            solid.sharedMaterial = new PhysicsMaterial2D("cage") { friction = 0f };
            next = 1.5f + (seed % 5) * 0.45f;
        }

        void Update()
        {
            var gm = GameManager.I;
            t += Time.deltaTime;
            barkShow -= Time.deltaTime;
            sr.sprite = Art.CagedDog(coat + (barkShow > 0f ? 1 : 0));
            transform.localRotation = barkShow > 0f ? Quaternion.Euler(0, 0, Mathf.Sin(t * 60f) * 2f) : Quaternion.identity;
            if (gm == null || gm.State != RunState.Running || t < next) return;
            t = 0f;
            next = Random.Range(2.4f, 3.6f);
            barkShow = 0.4f;
            var cat = gm.Cat;
            float camDist = Camera.main ? Mathf.Abs(Camera.main.transform.position.x - transform.position.x) : 0f;
            if (camDist < 14f) Sfx.Play(Sound.Bark, 0.55f, 0.1f);
            if (Fx.I)
            {
                Fx.I.Float(transform.position + new Vector3(0.9f, 0.7f, 0f), Art.Bark, P.Cream, new Vector2(1.2f, 0.6f), 0.4f, 1f);
                Fx.I.Float(transform.position + new Vector3(-0.9f, 0.7f, 0f), Art.Bark, P.Cream, new Vector2(-1.2f, 0.6f), 0.4f, -1f);
            }
            if (cat == null || cat.Dead) return;
            Vector2 d = cat.transform.position - transform.position;
            if (Mathf.Abs(d.x) < radius && d.y > -0.6f && d.y < 2.4f)
                cat.Startle(d.x >= 0f ? 1 : -1);
        }
    }

    // ---------------------------------------------------------------------- shreddables
    /// <summary>
    /// Furniture the cat can claw to bits, like the curtains: couch ('U'), armchair ('A'), toilet paper ('R').
    /// Swipe it three times. The couch and armchair also have a seat you can hop onto.
    /// </summary>
    public class Shreddable : MonoBehaviour, IInteractable
    {
        public const int MaxStage = 3;
        char kind;
        int stage;
        LevelTheme theme;
        SpriteRenderer sr;
        Transform visual;
        float wobble;

        public static float WidthOf(char k) => k == 'U' ? 3f : k == 'A' ? 30f / 16f : 0.75f;

        /// <summary>Couches and armchairs you can hide behind (the boss vacuum can't suck you out from behind one).</summary>
        public static readonly List<Shreddable> Covers = new();
        public float CoverLeft => transform.position.x + 0.1f;
        public float CoverRight => transform.position.x + WidthOf(kind) - 0.1f;
        void OnDestroy() => Covers.Remove(this);

        Sprite SpriteFor(int st) => kind == 'R' ? Art.ToiletPaper(st) : Art.Sofa(kind == 'U', theme, st);

        /// <summary>Couch/armchair: transform sits on the bottom-left corner of its cell. Toilet paper: top-centre of its cell.</summary>
        public void Setup(char k, LevelTheme th)
        {
            kind = k; theme = th;
            var v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            visual = v.transform;
            sr = PropUtil.Sprite(v, SpriteFor(0), kind == 'R' ? 7 : 3);

            if (kind == 'R')
            {
                PropUtil.Trigger(gameObject, new Vector2(0.8f, 1.2f), new Vector2(0f, -0.6f));
                return;
            }
            float w = WidthOf(kind);
            PropUtil.Trigger(gameObject, new Vector2(w, 1.3f), new Vector2(w / 2f, 0.65f));
            Covers.Add(this);

            // seat cushion: a thin one-way platform, so you can jump up on it or walk right past
            var seat = new GameObject("Seat");
            seat.transform.SetParent(transform, false);
            seat.transform.localPosition = new Vector3(w / 2f, 0.65f, 0f);
            var box = seat.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w - 0.4f, 0.2f);
            box.usedByEffector = true;
            box.sharedMaterial = new PhysicsMaterial2D("seat") { friction = 0f };
            var eff = seat.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
            eff.useSideFriction = false;
        }

        public bool Interact(CatController cat)
        {
            if (stage >= MaxStage) return false;
            stage++;
            sr.sprite = SpriteFor(stage);
            wobble = 1f;
            Sfx.Play(Sound.Shred, kind == 'R' ? 0.5f : 0.75f, 0.15f);

            Vector2 at = kind == 'R'
                ? (Vector2)transform.position + new Vector2(0f, -0.5f - stage * 0.4f)
                : new Vector2(Mathf.Clamp(cat.transform.position.x + cat.Facing * 0.6f, transform.position.x + 0.3f, transform.position.x + WidthOf(kind) - 0.3f),
                              transform.position.y + 0.8f);
            var stuffing = P.Hex("#fbf6ea");
            var colors = kind == 'R' ? new[] { stuffing, Color.white, P.Hex("#ddd6c8") } : new[] { stuffing, stuffing, P.Fabric, P.Cream };
            Fx.I?.Burst(at, kind == 'R' ? 10 : 16, colors, 4f, kind == 'R' ? 3f : 5f, 1.0f, 1.5f);

            var gm = GameManager.I;
            Vector3 label = new(at.x, at.y + 1f, 0f);
            if (stage == MaxStage)
            {
                switch (kind)
                {
                    case 'U': gm?.AddMischief(60, label, "COUCH RUINED!"); break;
                    case 'A': gm?.AddMischief(40, label, "SHREDDED!"); break;
                    default: gm?.AddMischief(30, label, "TP'D!"); break;
                }
                Fx.I?.Shake(kind == 'R' ? 0.06f : 0.15f);
            }
            else gm?.AddMischief(10, label, null);
            return true;
        }

        void Update()
        {
            if (wobble <= 0f) return;
            wobble = Mathf.MoveTowards(wobble, 0f, Time.deltaTime * 3f);
            float s = Mathf.Sin(Time.time * 40f) * 0.06f * wobble;
            if (kind == 'R') visual.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 25f) * 6f * wobble);
            else visual.localScale = new Vector3(1f + s, 1f - s, 1f);
        }
    }
}
