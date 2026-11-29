using UnityEngine;
using UnityEngine.Rendering.Universal;
using P = BedSlug.Palette;

namespace BedSlug
{
    static class PropUtil
    {
        public static SpriteRenderer Sprite(GameObject go, Sprite s, int order)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        public static BoxCollider2D Trigger(GameObject go, Vector2 size, Vector2 offset)
        {
            var b = go.AddComponent<BoxCollider2D>();
            b.isTrigger = true;
            b.size = size;
            b.offset = offset;
            return b;
        }
    }

    // ---------------------------------------------------------------------- curtain
    /// <summary>Climbable until shredded. Swipe it three times to tear it to ribbons.</summary>
    public class Curtain : MonoBehaviour, IInteractable, ICatTrigger
    {
        public const int MaxStage = 3;
        int tiles, stage;
        SpriteRenderer sr;
        BoxCollider2D box;
        float wobble;

        public bool Climbable => stage < MaxStage;
        public float TopY => transform.position.y;
        public float BottomY => transform.position.y - tiles + stage * (6f / PixelCanvas.PPU);

        public void Setup(int lengthTiles)
        {
            tiles = lengthTiles;
            sr = PropUtil.Sprite(gameObject, Art.Curtain(tiles, 0), 8);
            box = PropUtil.Trigger(gameObject, new Vector2(0.7f, tiles), new Vector2(0f, -tiles / 2f));
        }

        public bool Interact(CatController cat)
        {
            if (stage >= MaxStage) return false;
            stage++;
            sr.sprite = Art.Curtain(tiles, stage);
            float len = TopY - BottomY;
            box.size = new Vector2(0.7f, Mathf.Max(0.5f, len));
            box.offset = new Vector2(0f, -len / 2f);
            wobble = 1f;
            Sfx.Play(Sound.Shred, 0.7f, 0.15f);
            Fx.I?.Burst(new Vector2(transform.position.x, Mathf.Clamp(cat.transform.position.y + 0.6f, BottomY, TopY)), 14,
                new[] { P.Fabric, P.FabricDark, P.Cream }, 4f, 6f, 0.9f, 1.4f);
            var gm = GameManager.I;
            if (stage == MaxStage)
            {
                gm?.AddMischief(50, transform.position + Vector3.down * 1.5f, "SHREDDED!");
                Fx.I?.Shake(0.15f);
            }
            else gm?.AddMischief(10, transform.position + Vector3.down * 1.5f, null);
            return true;
        }

        void Update()
        {
            if (wobble > 0f)
            {
                wobble = Mathf.MoveTowards(wobble, 0f, Time.deltaTime * 2.5f);
                transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 30f) * 4f * wobble);
            }
        }

        public void OnCatEnter(CatController cat) => cat.TouchCurtain(this, true);
        public void OnCatStay(CatController cat) => cat.TouchCurtain(this, true);
        public void OnCatExit(CatController cat) => cat.TouchCurtain(this, false);
    }

    // ---------------------------------------------------------------------- door
    public class Door : MonoBehaviour, IInteractable
    {
        bool open;
        SpriteRenderer sr;
        BoxCollider2D solid;
        LevelTheme theme;

        public void Setup(LevelTheme t)
        {
            theme = t;
            sr = PropUtil.Sprite(gameObject, Art.Door(false, t), 5);
            solid = gameObject.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1f, 2f);
            solid.offset = new Vector2(0f, 1f);
        }

        public bool Interact(CatController cat)
        {
            if (open) return false;
            open = true;
            sr.sprite = Art.Door(true, theme);
            solid.isTrigger = true;   // stays swipeable, no longer blocks
            Sfx.Play(Sound.Door, 0.8f, 0.02f);
            Fx.I?.Burst(transform.position + Vector3.up, 8, new[] { P.WoodLight, P.Cream }, 3f, 4f, 0.5f);
            GameManager.I?.AddMischief(5, transform.position + Vector3.up * 2.2f, "Door opened!");
            return true;
        }
    }

    // ---------------------------------------------------------------------- knockable
    /// <summary>Vases, mugs, books, pots, gnomes. Swipe to send them flying. Trash cans tip over and spill.</summary>
    public class Knockable : MonoBehaviour, IInteractable
    {
        bool knocked, broken, trash;
        float tipTo, tip;
        Vector3 basePos;
        float knockedAt;
        Rigidbody2D rb;
        BoxCollider2D box;
        Color[] shards;

        public void Setup(char kind)
        {
            trash = kind == 'T';
            basePos = transform.position;
            var sr = PropUtil.Sprite(gameObject, trash ? Art.TrashCan : Art.Knockable(kind), 12);
            var size = sr.sprite.bounds.size;
            box = PropUtil.Trigger(gameObject, new Vector2(size.x * 0.9f, size.y * 0.9f), new Vector2(0f, size.y / 2f));
            shards = kind switch
            {
                'v' => new[] { P.Water, P.WaterDeep, P.Pink, P.Lamp },
                'm' => new[] { P.Cream, P.Danger, P.WoodDark },
                'b' => new[] { P.Danger, P.Fabric, P.Accent, P.Cream },
                'g' => new[] { P.Danger, P.Water, P.Cream },
                _ => new[] { P.Hex("#c4643c"), P.Leaf, P.DirtDark },
            };
        }

        public bool Interact(CatController cat)
        {
            if (knocked) return false;
            knocked = true;
            knockedAt = Time.time;
            if (trash)
            {
                // too heavy to fly: it tips over and spills everywhere
                tipTo = -cat.Facing * 90f;
                Sfx.Play(Sound.Clang, 0.7f, 0.08f);
                Fx.I?.Burst(transform.position + new Vector3(cat.Facing * 0.5f, 0.4f, 0f), 22,
                    new[] { P.Hex("#9fc6d8"), P.Lamp, P.Leaf, P.Cream, P.WoodLight, P.Pink }, 5f, 14f, 1.4f, 1.3f);
                Fx.I?.Shake(0.15f);
                GameManager.I?.AddMischief(30, transform.position + Vector3.up * 1.1f, "TRASH DAY!");
                return true;
            }
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.5f;
            box.isTrigger = false;
            Physics2D.IgnoreCollision(box, cat.Box, true);
            // tumble straight through thin shelves and tables instead of landing on them
            foreach (var col in Physics2D.OverlapCircleAll(transform.position, 14f))
                if (col.usedByEffector) Physics2D.IgnoreCollision(box, col, true);
            rb.linearVelocity = new Vector2(cat.Facing * Random.Range(4f, 6f), Random.Range(3.5f, 5f));
            rb.angularVelocity = -cat.Facing * Random.Range(400f, 700f);
            Sfx.Play(Sound.Knock, 0.7f, 0.1f);
            GameManager.I?.AddMischief(10, transform.position + Vector3.up * 0.8f, null);
            return true;
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (!knocked || broken) return;
            if (Time.time - knockedAt < 0.15f) return;
            if (c.relativeVelocity.magnitude < 2.5f && Time.time - knockedAt < 1.5f) return;
            Break();
        }

        void Update()
        {
            if (trash)
            {
                if (knocked && tip != tipTo)
                {
                    tip = Mathf.MoveTowards(tip, tipTo, 520f * Time.deltaTime);
                    transform.localRotation = Quaternion.Euler(0, 0, tip);
                    transform.position = basePos + Vector3.up * (0.38f * Mathf.Abs(tip) / 90f);   // lie on its side, not in the floor
                }
                return;
            }
            if (knocked && !broken && rb != null && VacuumBoss.I != null && VacuumBoss.I.TryHit(transform.position)) { Break(); return; }
            if (knocked && !broken && (Time.time - knockedAt > 3f || transform.position.y < -5f)) Break();
        }

        void Break()
        {
            broken = true;
            Sfx.Play(Sound.Crash, 0.8f, 0.1f);
            Fx.I?.Burst(transform.position + Vector3.up * 0.3f, 18, shards, 5f, 14f, 0.8f, 1.2f);
            Fx.I?.Shake(0.2f);
            GameManager.I?.AddMischief(25, transform.position + Vector3.up * 0.8f, "CRASH!");
            Destroy(gameObject);
        }
    }

    // ---------------------------------------------------------------------- treat
    public class Treat : MonoBehaviour, ICatTrigger
    {
        Vector3 basePos;
        float phase;

        public void Setup()
        {
            PropUtil.Sprite(gameObject, Art.Treat, 15);
            PropUtil.Trigger(gameObject, new Vector2(0.7f, 0.6f), Vector2.zero);
            basePos = transform.position;
            phase = basePos.x * 0.7f;
        }

        void Update()
        {
            transform.position = basePos + Vector3.up * Mathf.Sin(Time.time * 3f + phase) * 0.08f;
        }

        public void OnCatEnter(CatController cat)
        {
            if (cat.Dead) return;
            Sfx.Play(Sound.Treat, 0.6f, 0.08f);
            Fx.I?.Burst(transform.position, 10, new[] { P.Lamp, P.Cream, P.Accent }, 3f, 0f, 0.5f);
            GameManager.I?.AddTreat(transform.position);
            Destroy(gameObject);
        }
        public void OnCatStay(CatController cat) { }
        public void OnCatExit(CatController cat) { }
    }

    // ---------------------------------------------------------------------- checkpoint
    public class FoodBowl : MonoBehaviour, ICatTrigger
    {
        bool active;
        SpriteRenderer sr;

        public void Setup()
        {
            sr = PropUtil.Sprite(gameObject, Art.Bowl(false), 6);
            PropUtil.Trigger(gameObject, new Vector2(1f, 1f), new Vector2(0f, 0.5f));
        }

        public void OnCatEnter(CatController cat)
        {
            if (active || cat.Dead) return;
            active = true;
            sr.sprite = Art.Bowl(true);
            Sfx.Play(Sound.Checkpoint, 0.7f, 0f);
            Fx.I?.Burst(transform.position + Vector3.up * 0.4f, 16, new[] { P.Lamp, P.Accent, P.Cream }, 4f, 3f, 0.7f);
            GameManager.I?.SetCheckpoint(transform.position + Vector3.up * 0.1f, true);
        }
        public void OnCatStay(CatController cat) { }
        public void OnCatExit(CatController cat) { }
    }

    // ---------------------------------------------------------------------- cat bed (goal)
    public class CatBed : MonoBehaviour, ICatTrigger
    {
        SpriteRenderer sr;
        bool taken;
        float zzz;

        public void Setup()
        {
            sr = PropUtil.Sprite(gameObject, Art.Bed(false), 9);
            PropUtil.Trigger(gameObject, new Vector2(1.6f, 0.9f), new Vector2(0f, 0.45f));
            var glow = new GameObject("BedGlow").AddComponent<Light2D>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0, 0.5f, 0);
            glow.lightType = Light2D.LightType.Point;
            glow.color = P.Lamp;
            glow.intensity = 0.6f;
            glow.pointLightOuterRadius = 3f;
            glow.pointLightInnerRadius = 0.2f;
        }

        public void OnCatEnter(CatController cat)
        {
            if (taken || cat.Dead) return;
            var gm = GameManager.I;
            if (gm == null || gm.State != RunState.Running) return;
            taken = true;
            sr.sprite = Art.Bed(true);
            cat.Frozen = true;
            cat.SetVisible(false);
            cat.Body.linearVelocity = Vector2.zero;
            cat.Body.bodyType = RigidbodyType2D.Kinematic;
            gm.ReachBed(this);
        }

        void Update()
        {
            if (!taken || Fx.I == null) return;
            zzz -= Time.unscaledDeltaTime;
            if (zzz <= 0f)
            {
                zzz = 0.7f;
                Fx.I.Float(transform.position + new Vector3(0.6f, 1f, 0f), Art.Zzz, P.Cream, new Vector2(0.4f, 0.8f), 1.6f, 1.2f);
            }
        }

        public void OnCatStay(CatController cat) { }
        public void OnCatExit(CatController cat) { }
    }

    // ---------------------------------------------------------------------- hazards
    public class Hazard : MonoBehaviour, ICatTrigger
    {
        public bool water, hot;
        public void OnCatEnter(CatController cat) { Hit(cat); }
        public void OnCatStay(CatController cat) { Hit(cat); }
        public void OnCatExit(CatController cat) { }

        void Hit(CatController cat)
        {
            if (!enabled || cat.Dead) return;
            if (water)
            {
                Sfx.Play(Sound.Splash, 0.7f);
                Fx.I?.Burst(cat.transform.position, 14, new[] { P.Water, P.Cream, P.WaterDeep }, 5f, 12f, 0.7f, 1.2f);
            }
            if (hot)
            {
                Sfx.Play(Sound.Sizzle, 0.7f);
                Fx.I?.Burst(cat.transform.position, 14, new[] { P.Danger, P.Accent, P.Lamp }, 4f, -3f, 0.6f, 1.2f);
            }
            cat.Hurt();
        }
    }

    /// <summary>Dog or vet tech: walks back and forth, turns at walls and ledges.
    /// A scareable one (the dog) runs off if the cat swipes it first.</summary>
    public class Patroller : MonoBehaviour, ICatTrigger, IInteractable
    {
        public float speed = 2f;
        public bool scareable;
        bool fleeing;
        float fleeT, hopY, hopV, baseY;
        int dir = -1;
        Sprite[] frames;
        SpriteRenderer sr;
        Rigidbody2D rb;
        float halfW, t;
        ContactFilter2D filter;
        readonly RaycastHit2D[] buf = new RaycastHit2D[4];

        public void Setup(Sprite[] f, float spd, Vector2 colliderSize)
        {
            frames = f; speed = spd;
            sr = PropUtil.Sprite(gameObject, f[0], 14);
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            PropUtil.Trigger(gameObject, colliderSize, new Vector2(0f, colliderSize.y / 2f));
            halfW = colliderSize.x / 2f;
            filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = ~(1 << 2) };
        }

        public bool Interact(CatController cat)
        {
            if (!scareable || fleeing || cat.Dead) return false;
            Scare(cat);
            return true;
        }

        void Scare(CatController cat)
        {
            fleeing = true;
            fleeT = 0f;
            dir = transform.position.x >= cat.transform.position.x ? 1 : -1;
            baseY = rb.position.y;
            hopY = 0f;
            hopV = 8f;
            Sfx.Play(Sound.Bark, 0.5f, 0.3f);
            Sfx.Play(Sound.Hurt, 0.3f, 0.2f);
            Fx.I?.Burst(transform.position + Vector3.up * 0.6f, 10, new[] { P.Cream, P.Lamp }, 4f, 4f, 0.4f);
            GameManager.I?.AddMischief(25, transform.position + Vector3.up * 1.6f, "SCRAM!");
        }

        void FixedUpdate()
        {
            Vector2 pos = rb.position;
            if (fleeing)
            {
                // bound away in big scared hops, then vanish
                fleeT += Time.fixedDeltaTime;
                hopV -= 30f * Time.fixedDeltaTime;
                hopY += hopV * Time.fixedDeltaTime;
                if (hopY <= 0f) { hopY = 0f; hopV = 6.5f; }
                bool blocked = Physics2D.Raycast(pos + new Vector2(dir * (halfW + 0.05f), 0.3f + hopY), Vector2.right * dir, filter, buf, 0.15f) > 0;
                float nx = blocked ? pos.x : pos.x + dir * speed * 1.9f * Time.fixedDeltaTime;
                rb.MovePosition(new Vector2(nx, baseY + hopY));
                return;
            }
            Vector2 ahead = pos + new Vector2(dir * (halfW + 0.05f), 0.3f);
            bool wall = Physics2D.Raycast(ahead, Vector2.right * dir, filter, buf, 0.1f) > 0;
            bool ground = Physics2D.Raycast(pos + new Vector2(dir * (halfW + 0.1f), 0.1f), Vector2.down, filter, buf, 0.3f) > 0;
            if (wall || !ground) dir = -dir;
            rb.MovePosition(pos + Vector2.right * dir * speed * Time.fixedDeltaTime);
        }

        void Update()
        {
            t += Time.deltaTime;
            sr.sprite = frames[(int)(t * (fleeing ? 14f : 6f)) % frames.Length];
            sr.flipX = dir < 0;
            if (fleeing && fleeT > 2.6f)
            {
                float a = 1f - (fleeT - 2.6f) / 0.5f;
                sr.color = new Color(1f, 1f, 1f, a);
                if (a <= 0f) Destroy(gameObject);
            }
        }

        void Touched(CatController cat)
        {
            if (cat.Dead || fleeing) return;
            // a swipe that lands as you meet counts for the cat
            float dx = transform.position.x - cat.transform.position.x;
            if (scareable && cat.Swiping && Mathf.Sign(dx) == cat.Facing) { Scare(cat); return; }
            cat.Hurt();
        }

        public void OnCatEnter(CatController cat) => Touched(cat);
        public void OnCatStay(CatController cat) => Touched(cat);
        public void OnCatExit(CatController cat) { }
    }

    public class Sprinkler : MonoBehaviour
    {
        public float onTime = 1.4f, offTime = 1.6f, height = 3.5f;
        SpriteRenderer jet;
        BoxCollider2D jetBox;
        Hazard hazard;
        float t;

        public void Setup(float phase)
        {
            PropUtil.Sprite(gameObject, Art.Sprinkler, 7);
            var j = new GameObject("Jet");
            j.transform.SetParent(transform, false);
            jet = PropUtil.Sprite(j, Art.Jet, 13);
            jet.drawMode = SpriteDrawMode.Tiled;
            jet.size = new Vector2(0.5f, height);
            j.transform.localPosition = new Vector3(0f, 0.3f + height / 2f, 0f);
            jetBox = PropUtil.Trigger(j, new Vector2(0.4f, height), Vector2.zero);
            hazard = j.AddComponent<Hazard>();
            hazard.water = true;
            t = phase;
        }

        void Update()
        {
            t += Time.deltaTime;
            float cycle = onTime + offTime;
            float c = Mathf.Repeat(t, cycle);
            bool on = c < onTime;
            bool warn = !on && c > cycle - 0.45f;
            float h = on ? height : warn ? 0.6f : 0f;
            jet.enabled = h > 0f;
            jet.size = new Vector2(0.5f, Mathf.Max(0.01f, h + Mathf.Sin(t * 30f) * 0.1f));
            jet.transform.localPosition = new Vector3(0f, 0.3f + h / 2f, 0f);
            jetBox.enabled = on;
            hazard.enabled = on;
        }
    }

    public class Lamp : MonoBehaviour
    {
        Light2D light2D;
        float baseIntensity;

        public void Setup(LevelTheme theme)
        {
            PropUtil.Sprite(gameObject, Art.LampSprite, 3);
            light2D = new GameObject("LampLight").AddComponent<Light2D>();
            light2D.transform.SetParent(transform, false);
            light2D.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            light2D.lightType = Light2D.LightType.Point;
            light2D.color = P.Lamp;
            baseIntensity = theme == LevelTheme.Night ? 1.1f : 0.35f;
            light2D.intensity = baseIntensity;
            light2D.pointLightOuterRadius = theme == LevelTheme.Night ? 6f : 4f;
            light2D.pointLightInnerRadius = 0.5f;
        }

        void Update()
        {
            light2D.intensity = baseIntensity * (1f + Mathf.Sin(Time.time * 2.1f + transform.position.x) * 0.03f);
        }
    }
}
