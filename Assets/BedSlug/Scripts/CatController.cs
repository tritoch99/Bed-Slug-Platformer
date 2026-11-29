using System.Collections.Generic;
using UnityEngine;

namespace BedSlug
{
    public interface IInteractable
    {
        /// <summary>Called when the cat swipes this. Return true if something happened.</summary>
        bool Interact(CatController cat);
    }

    /// <summary>The Bed Slug: walk, run, jump, crouch, pounce, climb walls and curtains, swipe.</summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class CatController : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 4.5f;
        public float runSpeed = 7.5f;
        public float groundAccel = 70f;
        public float airAccel = 40f;
        public float jumpVelocity = 15f;
        public float gravityScale = 3.5f;
        public float fallMultiplier = 1.5f;
        public float jumpCut = 0.5f;
        public float maxFall = 18f;
        public float coyoteTime = 0.1f;
        public float jumpBuffer = 0.12f;

        [Header("Crouch + pounce")]
        public float crawlSpeed = 2.2f;
        public float pounceVelocity = 17.5f;   // fully charged jump (~1 tile higher than normal)
        public float pounceTapTime = 0.25f;    // still for less than this = normal jump / drop through
        public float pounceChargeTime = 0.8f;  // wiggle time after that to reach full power
        static readonly Vector2 StandSize = new(0.9f, 0.6f), StandOffset = new(0f, 0.31f);
        static readonly Vector2 CrouchSize = new(0.9f, 0.34f), CrouchOffset = new(0f, 0.18f);

        [Header("Climbing")]
        public float climbSpeed = 3.6f;
        public Vector2 wallJump = new(6.5f, 13f);
        public Vector2 ledgeVault = new(3.5f, 9.5f);

        [Header("Swipe")]
        public float swipeCooldown = 0.28f;
        public Vector2 swipeBox = new(1.0f, 0.9f);

        public Rigidbody2D Body { get; private set; }
        public BoxCollider2D Box { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool Grounded { get; private set; }
        public bool Climbing => climb != ClimbKind.None;
        public bool Frozen { get; set; }
        public bool Dead { get; private set; }
        public bool Crouching { get; private set; }
        public bool Swiping => swipeTimer > 0f;
        /// <summary>What we're standing on (null in the air).</summary>
        public Collider2D GroundCollider { get; private set; }
        /// <summary>The moving thing we're standing on (robot vacuum, drone), if any.</summary>
        public Rideable Riding { get; private set; }

        enum ClimbKind { None, Wall, Curtain }
        ClimbKind climb;
        int wallSide;
        Curtain curtain;

        Transform visual;
        SpriteRenderer sr;
        Sprite[] idle, walk, run;
        Sprite jumpS, fallS, swipeS, blinkS, crouchS;
        Sprite[] wiggle;

        float coyote, buffer, swipeTimer, swipeCd, controlLock, noClimb, animTime, blinkTimer = 3f, invuln, stepDust;
        Vector2 squash = Vector2.one;
        bool wasGrounded;
        float lastAirVel;

        readonly List<RaycastHit2D> hits = new();
        readonly List<Collider2D> overlaps = new();
        readonly HashSet<Collider2D> dropping = new();
        readonly List<Curtain> touchingCurtains = new();
        ContactFilter2D solidFilter;

        public void Setup()
        {
            Body = GetComponent<Rigidbody2D>();
            Box = GetComponent<BoxCollider2D>();
            gameObject.layer = 2; // Ignore Raycast: keeps our own casts from hitting the cat
            Body.gravityScale = gravityScale;
            Body.freezeRotation = true;
            Body.sleepMode = RigidbodySleepMode2D.NeverSleep;   // keep trigger-stay callbacks (fan updrafts) coming while hovering
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Box.size = StandSize;
            Box.offset = StandOffset;
            Box.edgeRadius = 0.02f;
            var mat = new PhysicsMaterial2D("cat") { friction = 0f, bounciness = 0f };
            Box.sharedMaterial = mat;

            solidFilter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = ~(1 << 2) };

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            sr = visual.gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 20;

            idle = new[] { Art.Cat("idle0", CatFrames.Idle0), Art.Cat("idle1", CatFrames.Idle1) };
            walk = new[] { Art.Cat("walk0", CatFrames.Walk0), Art.Cat("walk1", CatFrames.Walk1), Art.Cat("walk2", CatFrames.Walk2), Art.Cat("walk3", CatFrames.Walk3) };
            run = new[] { Art.Cat("run0", CatFrames.Run0), Art.Cat("run1", CatFrames.Run1) };
            jumpS = Art.Cat("jump", CatFrames.Jump);
            fallS = Art.Cat("fall", CatFrames.Fall);
            swipeS = Art.Cat("swipe", CatFrames.Swipe);
            blinkS = Art.Cat("blink", CatFrames.Blink);
            crouchS = Art.Cat("crouch", CatFrames.Crouch);
            wiggle = new[] { Art.Cat("wiggle0", CatFrames.Wiggle0), Art.Cat("wiggle1", CatFrames.Wiggle1) };
            sr.sprite = idle[0];
        }

        public void SetVisible(bool v) { if (sr) sr.enabled = v; }

        // ------------------------------------------------------------------ update
        void Update()
        {
            var gm = GameManager.I;
            bool playing = gm != null && gm.State == RunState.Running && !gm.IsPaused && !Frozen && !Dead;
            float dt = Time.deltaTime;

            // read input once per frame; FixedUpdate uses the cached values
            inputX = playing ? GameInput.MoveX : 0f;
            runHeld = playing && GameInput.RunHeld;
            if (playing) ReadInput(dt);
            Animate(dt);

            if (invuln > 0f)
            {
                invuln -= dt;
                sr.enabled = invuln <= 0f || Mathf.Repeat(invuln, 0.16f) > 0.06f;
            }

            if (playing && transform.position.y < -4f) Hurt(true);
        }

        void ReadInput(float dt)
        {
            float mx = inputX, my = GameInput.MoveY;
            climbDown = my < 0f;
            coyote -= dt; buffer -= dt; swipeCd -= dt; controlLock -= dt; noClimb -= dt;

            bool nearCurtain = CurrentCurtain() != null;
            bool nearWallClimb = (mx != 0 && WallClimbable((int)Mathf.Sign(mx)));
            if (GameInput.JumpPressed || (GameInput.UpPressed && !nearCurtain && !nearWallClimb && !Climbing)) buffer = jumpBuffer;

            if (GameInput.SwipePressed && swipeCd <= 0f) DoSwipe();

            if (climb == ClimbKind.None)
            {
                // Start climbing?
                if (noClimb <= 0f)
                {
                    if (mx != 0 && WallClimbable((int)Mathf.Sign(mx)) && (!Grounded || my >= 0f))
                        StartClimb(ClimbKind.Wall, (int)Mathf.Sign(mx));
                    else if (my > 0.5f && nearCurtain && controlLock <= 0f)
                        StartClimb(ClimbKind.Curtain, Facing);
                }
            }

            if (climb != ClimbKind.None) { CancelCharge(); SetCrouch(false); ClimbUpdate(mx, my); return; }

            // Facing
            if (mx != 0 && controlLock <= 0f) Facing = (int)Mathf.Sign(mx);

            // Crouch: hold Down on the ground. Stay down while something is right above our head.
            bool wantCrouch = Grounded && my < -0.5f;
            if (wantCrouch) SetCrouch(true);
            else if (Crouching && CanStand()) SetCrouch(false);

            if (Grounded) coyote = coyoteTime;

            // Pounce: crouching and keeping still charges it up (butt wiggle). Press Jump to leap.
            bool wasCharging = charging;
            charging = Crouching && Grounded && mx == 0 && controlLock <= 0f;
            if (charging) { if (!wasCharging) { chargeTime = 0f; chargeReadyPlayed = false; } chargeTime += dt; }
            else chargeTime = 0f;

            if (Crouching && Grounded && buffer > 0f)
            {
                buffer = 0f;
                float p = charging ? ChargeAmount(chargeTime) : 0f;
                bool barelyCharged = !charging || chargeTime < pounceTapTime;
                // On a thin platform, Down + Jump drops through unless the pounce is fully charged.
                if (p < 1f && TryDropThrough()) { }
                else if (!CanStand()) { }                      // no room to leap under a low ceiling
                else
                {
                    CancelCharge();
                    SetCrouch(false);
                    Jump(barelyCharged ? jumpVelocity : Mathf.Lerp(jumpVelocity, pounceVelocity, p));
                    if (!barelyCharged) jumpHeldCut = false;   // a pounce always goes full height
                    if (p >= 1f) { Sfx.Play(Sound.Pounce, 0.7f, 0.03f); Dust(8); }
                }
            }
            else if (buffer > 0f && coyote > 0f && (!Crouching || !Grounded))
            {
                Jump(jumpVelocity);
            }

            // Variable height
            var v = Body.linearVelocity;
            if (!GameInput.JumpHeld && !GameInput.UpHeld && v.y > 0f && !Grounded && jumpHeldCut)
            {
                v.y *= jumpCut;
                jumpHeldCut = false;
            }
            Body.linearVelocity = v;
        }

        bool jumpHeldCut;
        bool charging, chargeReadyPlayed;
        float chargeTime;
        float inputX;
        bool climbDown;
        bool runHeld;

        float ChargeAmount(float held) => Mathf.Clamp01((held - pounceTapTime) / pounceChargeTime);
        public float Charge => charging ? ChargeAmount(chargeTime) : 0f;

        void CancelCharge() { charging = false; chargeTime = 0f; }

        void SetCrouch(bool on)
        {
            if (on == Crouching) return;
            Crouching = on;
            Box.size = on ? CrouchSize : StandSize;
            Box.offset = on ? CrouchOffset : StandOffset;
            if (on) squash = new Vector2(1.1f, 0.9f);
        }

        bool CanStand()
        {
            Vector2 center = (Vector2)transform.position + StandOffset + Vector2.up * 0.02f;
            overlaps.Clear();
            Physics2D.OverlapBox(center, new Vector2(StandSize.x * 0.9f, StandSize.y * 0.94f), 0f, solidFilter, overlaps);
            foreach (var c in overlaps)
                if (c != null && !c.usedByEffector && c != Box) return false;
            return true;
        }

        // ------------------------------------------------------------------ outside forces
        Vector2 windTarget;      // set by wind zones every physics step we're inside one
        float windStrength;
        bool slippery;

        /// <summary>Called from a wind zone's trigger each physics step: ease our vertical speed toward <paramref name="upSpeed"/>.</summary>
        public void ApplyWind(float upSpeed, float strength)
        {
            if (Climbing || Dead) return;
            windTarget = new Vector2(0f, Mathf.Max(windTarget.y, upSpeed));
            windStrength = Mathf.Max(windStrength, strength);
        }

        /// <summary>Spooked (e.g. by a barking dog): hop away, no damage.</summary>
        float suction, suctionAt = -1f;

        /// <summary>Call every frame from a vacuum's suck attack: drags the cat sideways (it can try to run against it).</summary>
        public void ApplySuction(float vx)
        {
            if (Dead || Frozen) return;
            suction = vx;
            suctionAt = Time.time;
        }

        public void Startle(int dir)
        {
            if (Dead || Frozen || invuln > 0f) return;
            StopClimb();
            CancelCharge();
            SetCrouch(false);
            Facing = -dir;
            Body.linearVelocity = new Vector2(dir * 6f, 8f);
            controlLock = 0.3f;
            noClimb = 0.3f;
            squash = new Vector2(0.7f, 1.35f);
            Sfx.Play(Sound.Hurt, 0.4f, 0.1f);
        }

        void Jump(float vel)
        {
            var v = Body.linearVelocity;
            v.y = vel;
            Body.linearVelocity = v;
            buffer = 0; coyote = 0;
            jumpHeldCut = true;
            squash = new Vector2(0.8f, 1.25f);
            Sfx.Play(Sound.Jump, 0.6f);
            Dust(4);
        }

        void FixedUpdate()
        {
            CheckGround();
            var gm = GameManager.I;
            bool playing = gm != null && gm.State == RunState.Running && !Frozen && !Dead;

            if (climb != ClimbKind.None) return;

            var v = Body.linearVelocity;
            float target = 0f;
            float speed = Crouching ? crawlSpeed : runHeld ? runSpeed : walkSpeed;
            if (charging) speed = 0f;
            if (playing && controlLock <= 0f) target = inputX * speed;
            if (playing && controlLock > 0f) target = v.x;
            if (playing && Time.time - suctionAt < 0.06f) target += suction;
            float accel = Grounded ? (slippery ? groundAccel * 0.12f : groundAccel) : airAccel;
            // standing on something that moves: walk relative to it, and get carried along
            Vector2 carry = Riding != null ? Riding.Velocity : Vector2.zero;
            v.x = Mathf.MoveTowards(v.x - carry.x, target, accel * Time.fixedDeltaTime) + carry.x;
            if (Riding != null && v.y <= carry.y + 0.05f) v.y = carry.y;

            Body.gravityScale = v.y < 0f ? gravityScale * fallMultiplier : gravityScale;
            if (windStrength > 0f)
            {
                // the zone fights gravity and eases us toward its lift speed
                Body.gravityScale = 0f;
                v.y = Mathf.MoveTowards(v.y, windTarget.y, windStrength * Time.fixedDeltaTime);
                windStrength = 0f;
                windTarget = Vector2.zero;
            }
            if (v.y < -maxFall) v.y = -maxFall;
            if (Dead && !Frozen) v.x *= 0.9f;
            Body.linearVelocity = v;
            if (!Grounded) lastAirVel = v.y;
        }

        void CheckGround()
        {
            Vector2 center = (Vector2)transform.position + Box.offset;
            Vector2 size = new(Box.size.x * 0.92f, Box.size.y * 0.5f);
            Vector2 origin = center + Vector2.down * (Box.size.y * 0.25f);
            hits.Clear();
            Physics2D.BoxCast(origin, size, 0f, Vector2.down, solidFilter, hits, 0.08f);
            float feet = transform.position.y;
            bool g = false;
            slippery = false;
            Collider2D ground = null;
            foreach (var h in hits)
            {
                if (h.collider == null || dropping.Contains(h.collider)) continue;
                if (h.normal.y < 0.6f) continue;
                if (h.collider.usedByEffector && feet < h.collider.bounds.max.y - 0.08f) continue;
                g = true;
                ground = h.collider;
                slippery = h.collider.GetComponent<Slippery>() != null;
                break;
            }
            var rider = ground != null ? ground.GetComponentInParent<Rideable>() : null;
            float carryY = rider != null ? rider.Velocity.y : 0f;
            g &= Body.linearVelocity.y <= 0.05f + Mathf.Max(0f, carryY);
            Grounded = g;
            GroundCollider = g ? ground : null;
            Riding = g ? rider : null;

            if (Grounded && !wasGrounded)
            {
                float impact = Mathf.Clamp01(-lastAirVel / maxFall);
                squash = new Vector2(1f + 0.3f * impact, 1f - 0.3f * impact);
                if (impact > 0.3f) { Sfx.Play(Sound.Land, 0.4f + impact * 0.4f); Dust(3 + (int)(impact * 6)); }
                if (climb == ClimbKind.Wall && climbDown) StopClimb();
            }
            wasGrounded = Grounded;
        }

        // ------------------------------------------------------------------ climbing
        bool WallClimbable(int side)
        {
            var lvl = LevelBuilder.I;
            if (lvl == null) return false;
            float x = transform.position.x + side * (Box.size.x * 0.5f + 0.12f);
            float y = transform.position.y + Box.offset.y;
            return lvl.IsClimbable(new Vector2(x, y));
        }

        bool WallClimbableAbove(int side)
        {
            var lvl = LevelBuilder.I;
            float x = transform.position.x + side * (Box.size.x * 0.5f + 0.12f);
            return lvl.IsClimbable(new Vector2(x, transform.position.y + 0.15f)) ||
                   lvl.IsClimbable(new Vector2(x, transform.position.y + Box.size.y + 0.05f));
        }

        Curtain CurrentCurtain()
        {
            Curtain best = null;
            float bestD = 999f;
            foreach (var c in touchingCurtains)
            {
                if (c == null || !c.Climbable) continue;
                float d = Mathf.Abs(c.transform.position.x - transform.position.x);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        public void TouchCurtain(Curtain c, bool touching)
        {
            if (touching) { if (!touchingCurtains.Contains(c)) touchingCurtains.Add(c); }
            else touchingCurtains.Remove(c);
        }

        void StartClimb(ClimbKind kind, int side)
        {
            climb = kind;
            wallSide = side;
            Facing = side;
            curtain = kind == ClimbKind.Curtain ? CurrentCurtain() : null;
            Body.gravityScale = 0f;
            Body.linearVelocity = Vector2.zero;
            jumpHeldCut = false;
        }

        void StopClimb()
        {
            climb = ClimbKind.None;
            curtain = null;
            Body.gravityScale = gravityScale;
        }

        void ClimbUpdate(float mx, float my)
        {
            if (climb == ClimbKind.Wall)
            {
                if (buffer > 0f)
                {
                    // wall jump away (or straight up-and-over if pushing into the wall)
                    StopClimb();
                    noClimb = 0.22f;
                    controlLock = 0.14f;
                    Facing = -wallSide;
                    Body.linearVelocity = new Vector2(-wallSide * wallJump.x, wallJump.y);
                    buffer = 0;
                    jumpHeldCut = true;
                    squash = new Vector2(0.8f, 1.25f);
                    Sfx.Play(Sound.Jump, 0.6f);
                    return;
                }
                if (mx != 0 && (int)Mathf.Sign(mx) == -wallSide) { StopClimb(); noClimb = 0.2f; return; }
                if (!WallClimbableAbove(wallSide))
                {
                    // reached the top: vault onto it
                    StopClimb();
                    noClimb = 0.3f;
                    Body.linearVelocity = new Vector2(wallSide * ledgeVault.x, ledgeVault.y);
                    controlLock = 0.18f;
                    squash = new Vector2(0.85f, 1.2f);
                    return;
                }
                if (Grounded && my < 0f) { StopClimb(); return; }
                // pushing into the wall climbs up too; Down climbs down
                float climbInput = my != 0f ? my : (mx != 0f && (int)Mathf.Sign(mx) == wallSide ? 1f : 0f);
                Body.linearVelocity = new Vector2(wallSide * 0.5f, climbInput * climbSpeed);
            }
            else
            {
                if (curtain == null || !curtain.Climbable || Mathf.Abs(curtain.transform.position.x - transform.position.x) > 1f) { StopClimb(); return; }
                if (buffer > 0f || (mx != 0 && my <= 0f && Grounded))
                {
                    bool jumped = buffer > 0f;
                    StopClimb();
                    noClimb = 0.25f;
                    controlLock = 0.1f;
                    if (jumped)
                    {
                        int dir = mx != 0 ? (int)Mathf.Sign(mx) : Facing;
                        Facing = dir;
                        Body.linearVelocity = new Vector2(dir * 5f, jumpVelocity * 0.8f);
                        buffer = 0; jumpHeldCut = true;
                        Sfx.Play(Sound.Jump, 0.6f);
                    }
                    return;
                }
                if (mx != 0) Facing = (int)Mathf.Sign(mx);
                float top = curtain.TopY - 0.75f, bottom = curtain.BottomY;
                float vy = my * climbSpeed * 0.85f;
                float y = transform.position.y;
                if (y >= top && vy > 0) vy = 0;
                if (y <= bottom - 0.3f && vy < 0) { StopClimb(); return; }
                float vx = (curtain.transform.position.x - transform.position.x) * 12f;
                Body.linearVelocity = new Vector2(vx, vy);
            }
        }

        bool TryDropThrough()
        {
            Vector2 center = (Vector2)transform.position + Box.offset;
            hits.Clear();
            Physics2D.BoxCast(center, Box.size * 0.9f, 0f, Vector2.down, solidFilter, hits, 0.3f);
            foreach (var h in hits)
            {
                if (h.collider != null && h.collider.usedByEffector)
                {
                    var col = h.collider;
                    Physics2D.IgnoreCollision(Box, col, true);
                    dropping.Add(col);
                    StartCoroutine(Restore(col));
                    return true;
                }
            }
            return false;
        }

        System.Collections.IEnumerator Restore(Collider2D col)
        {
            yield return new WaitForSeconds(0.35f);
            if (col != null) Physics2D.IgnoreCollision(Box, col, false);
            dropping.Remove(col);
        }

        // ------------------------------------------------------------------ swipe
        void DoSwipe()
        {
            swipeCd = swipeCooldown;
            swipeTimer = 0.2f;
            Vector2 center = (Vector2)transform.position + new Vector2(Facing * 0.7f, 0.45f);
            if (climb != ClimbKind.None) center = (Vector2)transform.position + new Vector2(0f, 1.0f);
            overlaps.Clear();
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = ~(1 << 2) };
            Physics2D.OverlapBox(center, swipeBox, 0f, filter, overlaps);
            bool hitSomething = false;
            var done = new HashSet<IInteractable>();
            foreach (var c in overlaps)
            {
                var it = c.GetComponentInParent<IInteractable>();
                if (it != null && done.Add(it) && it.Interact(this)) hitSomething = true;
            }
            Sfx.Play(Sound.Swipe, 0.5f, 0.12f);
            // negative size mirrors the (vertically symmetric) arc to face left
            if (Fx.I) Fx.I.Float(center, Art.Swipe, new Color(1, 1, 1, 0.9f), new Vector2(Facing * 1.5f, 0), 0.15f, Facing);
            if (hitSomething) Fx.I?.HitStop(0.05f);
        }

        // ------------------------------------------------------------------ damage
        public void Hurt(bool fell = false)
        {
            if (Dead || invuln > 0f || Frozen) return;
            var gm = GameManager.I;
            if (gm == null || gm.State != RunState.Running) return;
            Dead = true;
            animTime = 0f;
            StopClimb();
            CancelCharge();
            SetCrouch(false);
            Sfx.Play(fell ? Sound.Meow : Sound.Hurt, 0.8f, 0.03f);
            Fx.I?.Shake(0.35f);
            Fx.I?.HitStop(0.07f);
            if (!fell) Body.linearVelocity = new Vector2(-Facing * 3f, 9f);
            Box.enabled = !fell;
            Box.isTrigger = true; // fall through things while tumbling
            gm.OnCatHurt();
        }

        public void Respawn(Vector2 at)
        {
            transform.position = at;
            Body.linearVelocity = Vector2.zero;
            Box.enabled = true;
            Box.isTrigger = false;
            Dead = false;
            invuln = 1.5f;
            visual.localRotation = Quaternion.identity;
            sr.enabled = true;
            squash = new Vector2(0.7f, 1.3f);
        }

        // ------------------------------------------------------------------ animation
        void Animate(float dt)
        {
            animTime += dt;
            swipeTimer -= dt;
            Sprite s;
            float rot = 0f;
            Vector3 offset = Vector3.zero;
            float tint = 0f;

            if (Dead)
            {
                s = fallS;
                rot = Mathf.Sin(animTime * 20f) * 25f + 180f * Mathf.Clamp01(animTime);
            }
            else if (climb != ClimbKind.None)
            {
                bool moving = Mathf.Abs(Body.linearVelocity.y) > 0.1f;
                s = moving ? walk[(int)(animTime * 10f) % walk.Length] : idle[0];
                if (swipeTimer > 0f) s = swipeS;
                rot = 90f * Facing;
                // the sprite pivots on its feet, so push them out to the collider's edge where the wall is
                offset = climb == ClimbKind.Wall ? new Vector3(Facing * (StandSize.x * 0.5f + 0.02f), 0.62f, 0f) : new Vector3(Facing * 0.42f, 0.62f, 0f);
            }
            else if (charging)
            {
                float p = Charge;
                // butt wiggle: faster as it charges, then a ready flash
                float rate = Mathf.Lerp(6f, 18f, p);
                s = chargeTime < pounceTapTime ? crouchS : wiggle[(int)(animTime * rate) % 2];
                if (p >= 1f)
                {
                    if (!chargeReadyPlayed) { chargeReadyPlayed = true; Sfx.Play(Sound.Treat, 0.35f, 0f); squash = new Vector2(1.15f, 0.85f); }
                    tint = Mathf.Repeat(animTime * 6f, 1f) < 0.5f ? 1f : 0f;
                }
            }
            else if (Crouching)
            {
                bool moving = Mathf.Abs(Body.linearVelocity.x) > 0.3f;
                s = moving ? wiggle[(int)(animTime * 8f) % 2] : crouchS;
                if (swipeTimer > 0f) s = crouchS;
            }
            else if (swipeTimer > 0f) s = swipeS;
            else if (!Grounded) s = Body.linearVelocity.y > 0.5f ? jumpS : fallS;
            else
            {
                float speed = Mathf.Abs(Body.linearVelocity.x);
                if (speed > 0.3f)
                {
                    if (speed > walkSpeed + 0.5f) s = run[(int)(animTime * 11f) % run.Length];
                    else s = walk[(int)(animTime * (5f + speed * 1.2f)) % walk.Length];
                    stepDust -= dt;
                    if (speed > walkSpeed + 0.5f && stepDust <= 0f) { stepDust = 0.15f; Dust(1); }
                }
                else
                {
                    blinkTimer -= dt;
                    if (blinkTimer < 0.12f) s = blinkS;
                    else s = idle[(int)(animTime / 0.7f) % 2];
                    if (blinkTimer < 0f) blinkTimer = Random.Range(2f, 5f);
                    // breathing bob
                    offset.y = 0f;
                    squash.y += Mathf.Sin(animTime * Mathf.PI) * 0.0015f;
                }
            }

            if (!Dead && animTime > 1000f) animTime = 0f;
            sr.sprite = s;
            sr.color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.55f), tint);
            squash = Vector2.Lerp(squash, Vector2.one, 1f - Mathf.Exp(-14f * dt));
            visual.localScale = new Vector3(squash.x * Facing, squash.y, 1f);
            visual.localRotation = Quaternion.Euler(0, 0, rot);
            visual.localPosition = offset;
        }

        void Dust(int n)
        {
            if (Fx.I == null) return;
            Fx.I.Burst((Vector2)transform.position + Vector2.up * 0.05f, n,
                new[] { new Color(1f, 0.97f, 0.9f, 0.7f), new Color(0.9f, 0.85f, 0.75f, 0.6f) }, 2.2f, 2f, 0.35f, 1.2f);
        }

        public void ResetAnimClock() { animTime = 0f; }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.TryGetComponent<ICatTrigger>(out var t)) t.OnCatEnter(this);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (other.TryGetComponent<ICatTrigger>(out var t)) t.OnCatStay(this);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (other.TryGetComponent<ICatTrigger>(out var t)) t.OnCatExit(this);
        }
    }

    public interface ICatTrigger
    {
        void OnCatEnter(CatController cat);
        void OnCatStay(CatController cat);
        void OnCatExit(CatController cat);
    }
}
