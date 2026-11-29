using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using P = BedSlug.Palette;

namespace BedSlug
{
    /// <summary>Forwards the cat's trigger callbacks from a child hitbox to its owner.</summary>
    public class CatTriggerRelay : MonoBehaviour, ICatTrigger
    {
        public System.Action<CatController> Touch;
        public void OnCatEnter(CatController cat) => Touch?.Invoke(cat);
        public void OnCatStay(CatController cat) => Touch?.Invoke(cat);
        public void OnCatExit(CatController cat) { }

        public static CatTriggerRelay Add(Transform parent, string name, Vector2 size, Vector2 offset, System.Action<CatController> touch)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            PropUtil.Trigger(go, size, offset);
            var r = go.AddComponent<CatTriggerRelay>();
            r.Touch = touch;
            return r;
        }
    }

    // ---------------------------------------------------------------------- rideable base
    /// <summary>
    /// Something that moves and has a flat top the cat can stand on. The cat reads <see cref="Velocity"/>
    /// while standing on it and gets carried along.
    /// </summary>
    public abstract class Rideable : MonoBehaviour
    {
        public Vector2 Velocity { get; protected set; }
        protected Rigidbody2D rb;
        protected BoxCollider2D top;
        bool wasRidden;
        float rideTime, rideScore;

        /// <param name="topY">local y of the standing surface</param>
        protected void MakeBody(float topWidth, float topY)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var t = new GameObject("Top");
            t.transform.SetParent(transform, false);
            t.transform.localPosition = new Vector3(0f, topY - 0.1f, 0f);
            top = t.AddComponent<BoxCollider2D>();
            top.size = new Vector2(topWidth, 0.2f);
            top.usedByEffector = true;
            top.sharedMaterial = new PhysicsMaterial2D("ride") { friction = 0f };
            var eff = t.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 150f;
            eff.useSideFriction = false;
        }

        public float TopY => top.transform.position.y + 0.1f;
        public bool IsRiddenBy(CatController cat) => cat != null && cat.Riding == this;

        /// <summary>True when the cat is landing on / standing on top rather than bumping into the side.</summary>
        protected bool CatIsAbove(CatController cat) => IsRiddenBy(cat) || cat.transform.position.y >= TopY - 0.18f;

        /// <summary>Call every frame: gives mischief points for riding.</summary>
        protected void TrackRide(string label, int mountPoints, int perSecond)
        {
            var gm = GameManager.I;
            var cat = gm != null ? gm.Cat : null;
            bool ridden = IsRiddenBy(cat) && gm.State == RunState.Running;
            if (ridden && !wasRidden)
            {
                if (rideTime <= 0f) gm.AddMischief(mountPoints, transform.position + Vector3.up * 1.4f, label);
                rideScore = 0f;
            }
            if (ridden)
            {
                rideTime += Time.deltaTime;
                rideScore += Time.deltaTime;
                if (rideScore >= 1f) { rideScore -= 1f; gm.AddMischief(perSecond, transform.position + Vector3.up * 1.2f, null); }
            }
            else if (rideTime > 0f) rideTime = Mathf.Max(0f, rideTime - Time.deltaTime * 0.25f);   // re-mount bonus comes back after a while
            wasRidden = ridden;
        }
    }

    // ---------------------------------------------------------------------- robot vacuum
    /// <summary>
    /// Drives back and forth. Only hurts if it drives INTO the cat. Land on top to ride it for mischief points.
    /// A docked one sleeps on its charger until the cat jumps on it or swipes it.
    /// </summary>
    public class RobotVacuum : Rideable, IInteractable
    {
        public float speed = 2.2f;
        const float HalfW = 0.65f;
        int dir = 1;
        bool docked;
        float wake = -1f, t;
        SpriteRenderer sr, dockSr;
        ContactFilter2D filter;
        readonly RaycastHit2D[] buf = new RaycastHit2D[4];

        public void Setup(bool startDocked)
        {
            sr = PropUtil.Sprite(gameObject, Art.Vacuum(startDocked ? 2 : 0), 14);
            MakeBody(1.2f, 0.62f);
            CatTriggerRelay.Add(transform, "Bumper", new Vector2(1.4f, 0.45f), new Vector2(0f, 0.24f), Bump);
            filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = ~(1 << 2) };
            docked = startDocked;
            if (docked)
            {
                // leave toward whichever side has more room
                dir = Physics2D.Raycast((Vector2)transform.position + new Vector2(HalfW + 0.05f, 0.3f), Vector2.right, filter, buf, 2.5f) > 0 ? -1 : 1;
                var d = new GameObject("Dock");
                d.transform.SetParent(transform.parent, false);
                d.transform.position = transform.position - new Vector3(dir * 0.75f, 0f, 0f);
                dockSr = PropUtil.Sprite(d, Art.Dock(true), 13);
                dockSr.flipX = dir < 0;
            }
            sr.flipX = dir < 0;
        }

        public bool Interact(CatController cat)
        {
            if (!docked || wake >= 0f) return false;
            Wake();
            return true;
        }

        void Wake()
        {
            wake = 0.6f;
            Sfx.Play(Sound.Beep, 0.6f, 0.05f);
            if (dockSr) dockSr.sprite = Art.Dock(false);
            Fx.I?.Float(transform.position + Vector3.up * 1f, Art.Star, Color.white, Vector2.up, 0.6f, 1.5f);
            GameManager.I?.AddMischief(10, transform.position + Vector3.up * 1.2f, "BEEP BOOP!");
        }

        void Bump(CatController cat)
        {
            if (cat.Dead || docked || wake >= 0f) return;
            if (CatIsAbove(cat)) return;
            float dx = cat.transform.position.x - transform.position.x;
            if (Mathf.Sign(dx) == dir && Mathf.Abs(dx) > 0.15f) cat.Hurt();   // only the front bumper bites
        }

        void FixedUpdate()
        {
            Vector2 pos = rb.position;
            if (docked)
            {
                Velocity = Vector2.zero;
                var cat = GameManager.I != null ? GameManager.I.Cat : null;
                if (wake < 0f && IsRiddenBy(cat)) Wake();
                if (wake >= 0f)
                {
                    wake -= Time.fixedDeltaTime;
                    if (wake < 0f) docked = false;
                }
                return;
            }
            Vector2 ahead = pos + new Vector2(dir * (HalfW + 0.05f), 0.3f);
            bool wall = Physics2D.Raycast(ahead, Vector2.right * dir, filter, buf, 0.1f) > 0;
            bool ground = Physics2D.Raycast(pos + new Vector2(dir * (HalfW + 0.1f), 0.1f), Vector2.down, filter, buf, 0.3f) > 0;
            if (wall || !ground) dir = -dir;
            Velocity = new Vector2(dir * speed, 0f);
            rb.MovePosition(pos + Velocity * Time.fixedDeltaTime);
        }

        void Update()
        {
            t += Time.deltaTime;
            bool asleep = docked && wake < 0f;
            sr.sprite = asleep ? Art.Vacuum(2) : Art.Vacuum((int)(t * 6f) % 2);
            sr.flipX = dir < 0;
            if (asleep && dockSr) dockSr.sprite = Art.Dock(Mathf.Repeat(t, 1.6f) < 0.8f);   // slow "charging" blink
            if (!docked) TrackRide("VACUUM RIDE!", 15, 5);
        }
    }

    // ---------------------------------------------------------------------- drone
    /// <summary>Flies back and forth along a set path. Bumping it from the side or below hurts; land on top to ride.</summary>
    public class Drone : Rideable
    {
        public float speed = 2.5f;
        Vector2 a, b;
        float t, dur;
        SpriteRenderer sr;
        Transform visual;

        public void Setup(Vector2 from, Vector2 to)
        {
            a = from; b = to;
            dur = Mathf.Max(1f, Vector2.Distance(a, b) / speed);
            var v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            visual = v.transform;
            sr = PropUtil.Sprite(v, Art.Drone(0), 14);
            MakeBody(1.0f, 0.28f);
            CatTriggerRelay.Add(transform, "Hitbox", new Vector2(1.45f, 0.55f), new Vector2(0f, -0.02f), Bump);
            t = (a.x + a.y) * 0.13f % dur;
        }

        void Bump(CatController cat)
        {
            if (cat.Dead || CatIsAbove(cat)) return;
            cat.Hurt();
        }

        void FixedUpdate()
        {
            t += Time.fixedDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(t / dur, 1f));
            Vector2 next = Vector2.Lerp(a, b, k);
            Velocity = (next - rb.position) / Time.fixedDeltaTime;
            rb.MovePosition(next);
        }

        void Update()
        {
            sr.sprite = Art.Drone((int)(Time.time * 20f) % 2);
            if (Mathf.Abs(Velocity.x) > 0.1f) sr.flipX = Velocity.x < 0f;
            visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 5f + a.x) * 0.03f, 0f);
            visual.localRotation = Quaternion.Euler(0, 0, -Velocity.x * 2f);
            TrackRide("DRONE RIDE!", 15, 5);
        }
    }

    // ---------------------------------------------------------------------- item restocker
    /// <summary>Boss levels: a knocked-off item pops back onto its shelf after a few seconds, so you can keep trying.</summary>
    public class ItemRespawner : MonoBehaviour
    {
        public float delay = 4f;
        char kind;
        Knockable item;
        float wait;

        public void Setup(char k) { kind = k; Spawn(false); }

        void Spawn(bool poof)
        {
            var go = new GameObject("Knockable");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = transform.position;
            item = go.AddComponent<Knockable>();
            item.Setup(kind);
            if (!poof) return;
            Sfx.Play(Sound.Checkpoint, 0.25f, 0.2f);
            Fx.I?.Burst(transform.position + Vector3.up * 0.4f, 10, new[] { P.Cream, P.Lamp }, 2.5f, 0f, 0.4f);
            StartCoroutine(Pop(go.transform));
        }

        IEnumerator Pop(Transform tr)
        {
            for (float k = 0f; k < 1f && tr != null; k += Time.deltaTime / 0.25f)
            {
                tr.localScale = Vector3.one * Ease.OutBack(k);
                yield return null;
            }
            if (tr != null) tr.localScale = Vector3.one;
        }

        void Update()
        {
            if (item != null) { wait = 0f; return; }
            wait += Time.deltaTime;
            if (wait >= delay) Spawn(true);
        }
    }

    // ---------------------------------------------------------------------- boss
    /// <summary>
    /// The Big Vacuum. Roams the floor, then revs up and tries to SUCK IN the cat (hide behind a couch or a wall!).
    /// Knock something off a shelf onto its canister to stun it, then claw it. When it breaks, dirt goes everywhere.
    /// </summary>
    public class VacuumBoss : MonoBehaviour, IInteractable
    {
        public static VacuumBoss I { get; private set; }

        public int maxHp = 9;
        public int hitsPerStun = 3;
        enum St { Waiting, Roam, Windup, Suck, Stunned, Dying, Dead }
        St st = St.Waiting;
        float stT, flash, suckSound, dustT;
        int hp, dir = -1, stunHits;
        float minX, maxX, floorY;
        Rigidbody2D rb;
        SpriteRenderer sr;
        Transform visual;
        Transform[] stars;
        CatBed bed;

        public bool Defeated => st == St.Dying || st == St.Dead;
        bool Angry => hp <= maxHp / 3;
        Vector2 Nozzle => (Vector2)transform.position + new Vector2(dir * 1.25f, 0.3f);

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        public void Setup()
        {
            hp = maxHp;
            floorY = transform.position.y;
            var v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            visual = v.transform;
            sr = PropUtil.Sprite(v, Art.Boss(0, 0), 16);
            sr.flipX = dir < 0;

            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            CatTriggerRelay.Add(transform, "Head", new Vector2(2.2f, 0.55f), new Vector2(0f, 0.28f), Touch);
            CatTriggerRelay.Add(transform, "Body", new Vector2(1.1f, 2.6f), new Vector2(0f, 1.9f), Touch);

            stars = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var s = new GameObject("Star");
                s.transform.SetParent(transform, false);
                PropUtil.Sprite(s, Art.Star, 17);
                s.SetActive(false);
                stars[i] = s.transform;
            }

            // arena = the floor between the nearest walls (read from the tile map; colliders aren't built yet)
            var lvl = LevelBuilder.I;
            int cx = Mathf.FloorToInt(transform.position.x), cy = Mathf.FloorToInt(transform.position.y);
            int l = cx, r = cx;
            while (l > 0 && !Solid(lvl.At(l - 1, cy))) l--;
            while (r < lvl.Width - 1 && !Solid(lvl.At(r + 1, cy))) r++;
            minX = l + 1.25f;
            maxX = r + 1f - 1.25f;
        }

        static bool Solid(char c) => c == '#' || c == '=' || c == '|';

        /// <summary>The bed stays hidden until the vacuum is beaten.</summary>
        public void HideUntilDefeated(CatBed b)
        {
            bed = b;
            if (bed) bed.gameObject.SetActive(false);
        }

        void SetState(St s) { st = s; stT = 0f; }

        void Touch(CatController cat)
        {
            if (cat.Dead || st == St.Stunned || Defeated || st == St.Waiting) return;
            cat.Hurt();
        }

        /// <summary>A knocked-off object hit something here. Returns true if it bonked the canister.</summary>
        public bool TryHit(Vector2 p)
        {
            if (st != St.Roam && st != St.Windup && st != St.Suck) return false;
            Vector2 d = p - (Vector2)transform.position;
            if (Mathf.Abs(d.x) > 1.0f || d.y < 0.8f || d.y > 3.4f) return false;
            SetState(St.Stunned);
            stunHits = 0;
            Sfx.Play(Sound.Clang, 0.9f, 0.05f);
            Fx.I?.Shake(0.25f);
            Fx.I?.Burst(p, 16, new[] { P.Lamp, Color.white, P.Accent }, 6f, 6f, 0.5f, 1.2f);
            GameManager.I?.AddMischief(20, transform.position + Vector3.up * 4.4f, "BONK! Now CLAW it!");
            return true;
        }

        public bool Interact(CatController cat)
        {
            if (Defeated || st == St.Waiting) return false;
            if (st != St.Stunned)
            {
                Sfx.Play(Sound.Clang, 0.3f, 0.2f);    // clawing it while it's awake does nothing
                return true;
            }
            hp--;
            stunHits++;
            flash = 0.25f;
            Sfx.Play(Sound.Shred, 0.9f, 0.1f);
            Sfx.Play(Sound.Knock, 0.6f, 0.1f);
            Fx.I?.Burst(transform.position + new Vector3(0f, 2f, 0f), 14, new[] { P.Hex("#7a5a3c"), P.Hex("#5a3f28"), P.Hex("#b46bcc") }, 5f, 10f, 0.8f, 1.3f);
            Fx.I?.HitStop(0.08f);
            GameManager.I?.AddMischief(30, transform.position + Vector3.up * 4.4f, null);
            if (hp <= 0) StartCoroutine(Die());
            else if (stunHits >= hitsPerStun)
            {
                SetState(St.Roam);
                Sfx.Play(Sound.Rev, 0.6f, 0.1f);
            }
            return true;
        }

        void FixedUpdate()
        {
            if (st != St.Roam || rb == null) return;
            var cat = GameManager.I != null ? GameManager.I.Cat : null;
            if (cat != null && !cat.Dead)
            {
                float dx = cat.transform.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.6f) dir = dx > 0f ? 1 : -1;
            }
            float speed = Angry ? 2.6f : 1.8f;
            float x = Mathf.Clamp(rb.position.x + dir * speed * Time.fixedDeltaTime, minX, maxX);
            rb.MovePosition(new Vector2(x, floorY));
        }

        void Update()
        {
            var gm = GameManager.I;
            float dt = Time.deltaTime;
            stT += dt;
            flash = Mathf.Max(0f, flash - dt);
            var cat = gm != null ? gm.Cat : null;
            bool running = gm != null && gm.State == RunState.Running;

            int cracks = Mathf.Clamp((maxHp - hp) * 3 / maxHp, 0, 2);
            int mode = st == St.Stunned ? 2 : (st == St.Windup || st == St.Suck) ? 1 : 0;
            if (st == St.Dead) mode = 3;
            sr.sprite = Art.Boss(mode, cracks);
            sr.flipX = dir < 0;
            sr.color = flash > 0f ? new Color(1f, 0.55f, 0.55f) : Color.white;

            float wob = st == St.Windup ? Mathf.Sin(Time.time * 60f) * 0.06f : st == St.Suck ? Mathf.Sin(Time.time * 45f) * 0.03f : 0f;
            visual.localPosition = new Vector3(wob, 0f, 0f);
            visual.localRotation = st == St.Stunned ? Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 6f) * 6f) : Quaternion.identity;
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].gameObject.SetActive(st == St.Stunned);
                float a = Time.time * 4f + i * Mathf.PI * 2f / 3f;
                stars[i].localPosition = new Vector3(Mathf.Cos(a) * 0.9f, 4.3f + Mathf.Sin(a) * 0.25f, 0f);
            }

            if (!running || cat == null || Defeated) return;

            switch (st)
            {
                case St.Waiting:
                    if (cat.transform.position.x > minX - 3.5f && cat.transform.position.x < maxX + 3.5f)
                    {
                        SetState(St.Roam);
                        Sfx.Play(Sound.Rev, 0.8f, 0f);
                        gm.ShowBanner("THE BIG VACUUM", "Hide behind the couch!  Knock things onto it, then claw it!");
                    }
                    break;
                case St.Roam:
                    if (stT > (Angry ? 2.4f : 3.4f)) { SetState(St.Windup); Sfx.Play(Sound.Rev, 0.8f, 0.05f); }
                    break;
                case St.Windup:
                    dir = cat.transform.position.x >= transform.position.x ? 1 : -1;
                    if (stT > 0.9f) { SetState(St.Suck); suckSound = 0f; }
                    break;
                case St.Suck:
                    Suck(cat, dt);
                    if (stT > (Angry ? 3.6f : 3f)) SetState(St.Roam);
                    break;
                case St.Stunned:
                    if (Random.value < dt * 8f)
                        Fx.I?.Burst(transform.position + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.5f, 3.5f), 0f), 3, new[] { P.Lamp, Color.white }, 3f, 4f, 0.3f, 0.8f);
                    if (stT > 4f) { SetState(St.Roam); Sfx.Play(Sound.Rev, 0.6f, 0.1f); }
                    break;
            }
        }

        void Suck(CatController cat, float dt)
        {
            suckSound -= dt;
            if (suckSound <= 0f) { suckSound = 0.55f; Sfx.Play(Sound.Suck, 0.7f, 0.05f); }
            Vector2 n = Nozzle;
            // dust streaming into the nozzle
            dustT -= dt;
            if (dustT <= 0f && Fx.I)
            {
                dustT = 0.03f;
                var from = n + new Vector2(dir * Random.Range(1.5f, 9f), Random.Range(0f, 3f));
                Fx.I.Float(from, Art.Pixel, new Color(0.9f, 0.85f, 0.75f, 0.8f), (n - from).normalized * 9f, 0.4f, 2f);
            }
            if (cat.Dead) return;
            Vector2 c = (Vector2)cat.transform.position + Vector2.up * 0.3f;
            float dx = c.x - n.x;
            if (Mathf.Sign(dx) != dir && Mathf.Abs(dx) > 0.3f) return;     // behind the vacuum: safe
            if (Mathf.Abs(dx) > 16f || !CatExposed(cat, n)) return;
            if (Mathf.Abs(dx) < 0.8f && c.y < floorY + 1.6f)
            {
                Fx.I?.Burst(n, 12, new[] { P.Cream, P.Hex("#7a5a3c") }, 4f, 0f, 0.4f);
                cat.Hurt();     // slurp!
                return;
            }
            float strength = Mathf.Lerp(6.5f, 2.2f, Mathf.Abs(dx) / 16f) * (Angry ? 1.15f : 1f);
            cat.ApplySuction(-dir * strength);
        }

        readonly RaycastHit2D[] losBuf = new RaycastHit2D[8];

        /// <summary>False if a wall or a couch is between the nozzle and the cat.</summary>
        bool CatExposed(CatController cat, Vector2 n)
        {
            Vector2 c = (Vector2)cat.transform.position + Vector2.up * 0.3f;
            float feet = cat.transform.position.y;
            float lo = Mathf.Min(n.x, c.x), hi = Mathf.Max(n.x, c.x);
            foreach (var s in Shreddable.Covers)
            {
                if (s == null) continue;
                // hiding = on the floor behind (or tucked against) a couch, not standing on its seat
                if (feet < s.transform.position.y + 0.55f && s.CoverRight > lo - 0.2f && s.CoverLeft < hi + 0.2f) return false;
            }
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = ~(1 << 2) };
            int hits = Physics2D.Linecast(n + Vector2.up * 0.3f, c, filter, losBuf);
            for (int i = 0; i < hits; i++)
            {
                var col = losBuf[i].collider;
                if (col.usedByEffector || col.attachedRigidbody == rb) continue;   // thin platforms, our own body
                if (col.GetComponentInParent<Rideable>() != null) continue;
                return false;
            }
            return true;
        }

        IEnumerator Die()
        {
            SetState(St.Dying);
            var gm = GameManager.I;
            Sfx.Play(Sound.Rev, 1f, 0f);
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                visual.localPosition = new Vector3(Mathf.Sin(t * 70f) * 0.1f, 0f, 0f);
                visual.localScale = new Vector3(1f + t * 0.08f, 1f + t * 0.05f, 1f);
                if (Random.value < Time.deltaTime * 14f)
                    Fx.I?.Burst(transform.position + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1f, 3.5f), 0f), 4, new[] { P.Lamp, Color.white, P.Accent }, 4f, 6f, 0.3f);
                yield return null;
            }
            visual.localPosition = Vector3.zero;
            visual.localScale = Vector3.one;
            st = St.Dead;
            foreach (var s in stars) s.gameObject.SetActive(false);

            // KABOOM: the canister bursts and dirt goes EVERYWHERE
            Sfx.Play(Sound.Boom, 1f, 0f);
            Sfx.Play(Sound.Crash, 0.9f, 0.1f);
            Fx.I?.Shake(0.6f);
            Fx.I?.HitStop(0.12f);
            Vector2 boom = (Vector2)transform.position + Vector2.up * 2.2f;
            var dirt = new[] { P.Hex("#7a5a3c"), P.Hex("#5a3f28"), P.Hex("#9c7a55"), P.Cream };
            Fx.I?.Burst(boom, 80, dirt, 14f, 12f, 1.6f, 2f);
            Fx.I?.Burst(boom, 30, new[] { P.Hex("#b46bcc"), P.Hex("#3c3f4a"), P.Lamp }, 10f, 16f, 1.2f, 1.6f);
            StartCoroutine(SplatterDirt(boom));
            gm?.AddMischief(500, transform.position + Vector3.up * 4.6f, "MAXIMUM MISCHIEF!");
            yield return new WaitForSeconds(1.3f);

            if (bed)
            {
                bed.gameObject.SetActive(true);
                Sfx.Play(Sound.Checkpoint, 0.8f, 0f);
                Fx.I?.Burst(bed.transform.position + Vector3.up * 0.5f, 24, new[] { P.Lamp, P.Accent, P.Cream }, 5f, 2f, 0.9f, 1.4f);
            }
            gm?.ShowBanner("VACUUM DEFEATED!", "What a mess. Time for a nap in the cozy bed.");
        }

        IEnumerator SplatterDirt(Vector2 from)
        {
            var parent = transform.parent;
            float x0 = minX - 1.2f, x1 = maxX + 1.2f;
            for (int i = 0; i < 90; i++)
            {
                var go = new GameObject("Dirt");
                go.transform.SetParent(parent, false);
                bool onFloor = i % 3 == 0;
                float x = Random.Range(x0, x1);
                float y = onFloor ? floorY + 0.06f : Random.Range(floorY + 0.4f, floorY + 9f);
                go.transform.position = new Vector3(x, y, 0f);
                go.transform.rotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                var r = PropUtil.Sprite(go, Art.DirtSplat(Random.Range(0, 4)), onFloor ? 2 : -50);
                float size = Random.Range(0.9f, 2.2f);
                r.color = new Color(1, 1, 1, onFloor ? 0.95f : 0.85f);
                go.transform.localScale = onFloor ? new Vector3(size * 1.4f, size * 0.35f, 1f) : Vector3.one * size;
                // splats land in a wave spreading out from the boom
                float delay = Mathf.Abs(x - from.x) * 0.012f;
                StartCoroutine(Grow(go.transform, delay));
                if (i % 10 == 0) yield return null;
            }
        }

        static IEnumerator Grow(Transform tr, float delay)
        {
            Vector3 full = tr.localScale;
            tr.localScale = Vector3.zero;
            yield return new WaitForSeconds(delay);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.2f)
            {
                tr.localScale = full * Ease.OutBack(Mathf.Clamp01(k));
                yield return null;
            }
            tr.localScale = full;
        }
    }
}
