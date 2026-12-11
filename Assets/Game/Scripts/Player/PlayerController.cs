using System;
using ShadowEscape.Rig;
using UnityEngine;

namespace ShadowEscape
{
    // The Wanderer: movement, jump, air dash, three-hit combo, damage. Numbers come from the measured motion contract
    // (Reference/Motion_Contract_Refinement.json). Animation is a pure function of the state below; RigView is the only presentation owner.
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerController : MonoBehaviour, IDamageable
    {
        public const float Walk = 2.8f, Run = 4.8f, Accel = 38f, Decel = 52f, JumpV = 12f, Gravity = 26.487f;
        public const float DashSpeed = 14f, DashTime = .18f;
        public const float HurtLock = .2f, Invulnerable = 1.2f;
        public static readonly Vector2 Knockback = new Vector2(4f, 5f);
        public static readonly Vector2 StrikeCenter = new Vector2(.8f, .95f), StrikeSize = new Vector2(1.3f, .8f);
        static readonly int[] ComboDamage = { 1, 1, 2 };

        public static PlayerController Instance { get; private set; }
        public RigView Rig; public int Facing = 1;
        public bool Grounded { get; private set; } public bool Dashing { get; private set; } public bool Attacking { get; private set; }
        public int ComboStep { get; private set; } public float AttackElapsed { get; private set; }
        public bool Dead { get; private set; }
        public bool IsDead { get { return Dead; } }
        public Vector2 Velocity { get { return rb.linearVelocity; } }
        public event Action<string> Sound;          // hook for audio: "Jump", "Land", "Sword", "Hurt", "Dash", "Death"
        public event Action<Vector2> StruckEnemy; public Vector2 LastHitFrom;

        Rigidbody2D rb; CapsuleCollider2D col;
        float coyote, jumpBuffer, dashTimer, hurtTimer, invulnTimer, landTimer, interactTimer, comboGap, deadAt, dashStart, stopTimer, startTimer, fallSpeed;
        bool jumpUsed, dashUsed, queuedAttack, struck, wasMoving, jumpHeldPrev, handOver; string startClip = "start", stopClip = "stop";
        RigClip[] attackClips = new RigClip[3]; float[] strikeTime = { .12f, .14f, .2f }; float[] attackDuration = { .4f, .44f, .6f };

        void Awake()
        {
            Instance = this;
            Physics2D.gravity = new Vector2(0f, -Gravity);
            gameObject.layer = Layers.Player;
            rb = GetComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Dynamic; rb.freezeRotation = true; rb.gravityScale = 1f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Discrete;   // continuous froze the player against walls when a step began slightly overlapping rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            col = GetComponent<CapsuleCollider2D>(); if (col == null) col = gameObject.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Vertical; col.size = new Vector2(.65f, 1.5f); col.offset = new Vector2(0f, .75f);
            col.sharedMaterial = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
        }
        void Start()
        {
            if (Rig == null) Rig = GetComponentInChildren<RigView>();
            if (Rig != null && Rig.Data != null)
                for (int i = 0; i < 3; i++)
                {
                    attackClips[i] = Rig.Data.Clip("attack" + (i + 1));
                    if (attackClips[i] != null) { attackDuration[i] = attackClips[i].Duration; float t = attackClips[i].EventTime("strike"); if (t >= 0) strikeTime[i] = t; }
                }
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void Raise(string s) { if (Sound != null) Sound(s); }

        // ---------------------------------------------------------------- input latching
        void Update()
        {
            GameInput.Tick();
            if (GameInput.JumpPressed) jumpBuffer = .1f;
            UpdateAnimation();
        }

        // ---------------------------------------------------------------- simulation
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            GameInput.Tick();
            bool jumpPressed = GameInput.JumpPressed, attackPressed = GameInput.AttackPressed;
            float move = GameInput.Move; bool runKey = GameInput.Run, jumpHeld = GameInput.JumpHeld;
            GameInput.ClearPresses();
            if (jumpPressed) jumpBuffer = .1f; else jumpBuffer = Mathf.Max(0f, jumpBuffer - dt);

            var v = rb.linearVelocity;
            bool was = Grounded; Grounded = CheckGround(v.y);
            if (Grounded && !was) { landTimer = .15f; dashUsed = false; jumpUsed = false; if (fallSpeed < -4f) Raise("Land"); fallSpeed = 0f; }
            if (!Grounded) fallSpeed = Mathf.Min(fallSpeed, v.y);
            coyote = Grounded ? .1f : Mathf.Max(0f, coyote - dt);
            invulnTimer = Mathf.Max(0f, invulnTimer - dt); landTimer = Mathf.Max(0f, landTimer - dt);
            interactTimer = Mathf.Max(0f, interactTimer - dt); hurtTimer = Mathf.Max(0f, hurtTimer - dt); comboGap = Mathf.Max(0f, comboGap - dt);

            if (Dead) { v.x = Mathf.MoveTowards(v.x, 0f, Decel * dt); rb.linearVelocity = v; return; }
            if (hurtTimer > 0f) { rb.linearVelocity = v; return; }

            // dash
            if (Dashing)
            {
                dashTimer -= dt; v = new Vector2(Facing * DashSpeed, 0f); rb.gravityScale = 0f;
                if (dashTimer <= 0f) { Dashing = false; rb.gravityScale = 1f; v = new Vector2(Facing * Run, 0f); }
                rb.linearVelocity = v; return;
            }
            rb.gravityScale = 1f;

            // attack state machine
            if (attackPressed && !Dashing)
            {
                if (!Attacking) { StartAttack(comboGap > 0f && ComboStep < 2 ? ComboStep + 1 : 0); }
                else queuedAttack = true;
            }
            if (Attacking) TickAttack(dt);

            // horizontal (worked out relative to the platform we stand on, so a moving platform carries the player)
            float pv = PlatformVx(); v.x -= pv;
            float target = 0f;
            if (!(Attacking && Grounded)) target = move * (runKey ? Run : Walk);
            if (Mathf.Abs(move) > .1f && !Attacking) Facing = move > 0 ? 1 : -1;
            bool speeding = Mathf.Abs(target) > .01f && (v.x == 0f || Mathf.Sign(target) == Mathf.Sign(v.x)) && Mathf.Abs(target) > Mathf.Abs(v.x);
            v.x = Mathf.MoveTowards(v.x, target, (speeding ? Accel : Decel) * dt);

            // jump (first press) and air dash (a press in the air once the jump is used, once per landing)
            if (jumpBuffer > 0f && coyote > 0f && !jumpUsed && !Attacking) { v.y = JumpV; jumpUsed = true; coyote = 0f; jumpBuffer = 0f; Raise("Jump"); }
            else if (jumpPressed && !Grounded && !dashUsed && !Attacking) { StartDash(); jumpUsed = true; v = new Vector2(Facing * DashSpeed, 0f); }
            if (jumpHeldPrev && !jumpHeld && v.y > 4f && !Grounded) v.y *= .55f; // short hop when the key is released early
            jumpHeldPrev = jumpHeld;

            if (!Grounded && v.y < -22f) v.y = -22f;
            v.x += pv; rb.linearVelocity = v;
        }

        Collider2D groundCol;
        bool CheckGround(float vy)
        {
            if (vy > .1f) { groundCol = null; return false; }
            var hit = Physics2D.OverlapBox((Vector2)transform.position + new Vector2(0f, -.04f), new Vector2(.5f, .1f), 0f, Layers.GroundMask);
            groundCol = hit; return hit != null;
        }
        // Horizontal velocity of the kinematic platform we stand on (the player is carried by it).
        float PlatformVx()
        {
            if (!Grounded || groundCol == null) return 0f; var b = groundCol.attachedRigidbody;
            return b != null && b.bodyType == RigidbodyType2D.Kinematic ? b.linearVelocity.x : 0f;
        }

        void StartDash() { Dashing = true; dashUsed = true; dashTimer = DashTime; dashStart = Time.time; Raise("Dash"); }

        void StartAttack(int step)
        {
            ComboStep = step; Attacking = true; AttackElapsed = 0f; queuedAttack = false; struck = false;
            if (Mathf.Abs(GameInput.Move) > .1f) Facing = GameInput.Move > 0 ? 1 : -1;
            Raise("Sword");
        }
        void TickAttack(float dt)
        {
            AttackElapsed += dt;
            if (!struck && AttackElapsed >= strikeTime[ComboStep]) { struck = true; Strike(); }
            if (AttackElapsed >= attackDuration[ComboStep])
            {
                int step = ComboStep; Attacking = false; comboGap = .3f;
                if (queuedAttack && step < 2) StartAttack(step + 1);
                else if (step >= 2) ComboStep = 0;
            }
        }
        void Strike()
        {
            var center = (Vector2)transform.position + new Vector2(StrikeCenter.x * Facing, StrikeCenter.y);
            var hits = Physics2D.OverlapBoxAll(center, StrikeSize, 0f, Layers.EnemyMask);
            foreach (var h in hits)
            {
                var d = h.GetComponentInParent<IDamageable>();
                if (d != null && !d.IsDead && d.TakeHit(ComboDamage[ComboStep], transform.position)) { if (StruckEnemy != null) StruckEnemy(h.bounds.center); }
            }
        }

        // ---------------------------------------------------------------- damage / life
        public bool TakeHit(int damage, Vector2 source)
        {
            if (Dead || invulnTimer > 0f) return false; LastHitFrom = source;
            var s = GameSession.Current; s.Hearts = Mathf.Max(0, s.Hearts - damage); s.Notify();
            Attacking = false; Dashing = false; rb.gravityScale = 1f;
            if (s.Hearts <= 0) { Die(); return true; }
            hurtTimer = HurtLock; invulnTimer = Invulnerable;
            float dir = transform.position.x >= source.x ? 1f : -1f;
            rb.linearVelocity = new Vector2(Knockback.x * dir, Knockback.y);
            if (Rig != null) Rig.Flash(.25f);
            Raise("Hurt"); return true;
        }
        public void Die() { if (Dead) return; Dead = true; deadAt = Time.time; GameSession.Current.Lost = true; GameSession.Current.Notify(); Raise("Death"); }
        public void Respawn(Vector2 position)
        {
            Dead = false; Attacking = false; Dashing = false; hurtTimer = 0f; invulnTimer = 1.2f; rb.gravityScale = 1f;
            transform.position = position; rb.linearVelocity = Vector2.zero; GameSession.Current.Lost = false;
        }
        public string DebugState()
        {
            var list = new System.Collections.Generic.List<Collider2D>(); col.GetContacts(list);
            var names = new System.Text.StringBuilder(); foreach (var c in list) names.Append(c.name).Append(c.bounds.center.ToString("F1")).Append(' ');
            return "asleep=" + rb.IsSleeping() + " gscale=" + rb.gravityScale + " dashing=" + Dashing + " attacking=" + Attacking + " hurtT=" + hurtTimer.ToString("F2") + " invul=" + invulnTimer.ToString("F2") + " jumpUsed=" + jumpUsed + " dashUsed=" + dashUsed + " contacts=" + names;
        }
        public void Interacted() { interactTimer = .5f; }
        public bool Invulnerable_ { get { return invulnTimer > 0f; } }

        // ---------------------------------------------------------------- presentation (explicit state -> clip)
        void UpdateAnimation()
        {
            if (Rig == null) return;
            Rig.Facing = Facing;
            var v = rb.linearVelocity; float speed = Mathf.Abs(v.x);
            if (Dead) { Rig.Play("death", Time.time - deadAt, .03f); return; }
            if (hurtTimer > 0f) { Rig.Play("hurt", HurtLock - hurtTimer, .02f); return; }
            if (Attacking) { Rig.Play("attack" + (ComboStep + 1), AttackElapsed, .03f); return; }
            if (Dashing) { Rig.Play("airdash", Time.time - dashStart, .03f); return; }
            if (!Grounded) { Rig.Play(v.y > 1.2f ? "jump_rise" : v.y < -1.2f ? "jump_fall" : "jump_apex", Time.time, .06f); return; }
            if (interactTimer > 0f) { Rig.Play("interact", .5f - interactTimer, .05f); return; }
            if (landTimer > 0f) { Rig.Play("land", .15f - landTimer, .04f); return; }
            bool moving = speed > .25f && (Mathf.Abs(GameInput.Move) > .1f || speed > 1f);
            // Round 8: run_start hands over to run frame 6; run_stop / run_stop_b are chosen by which foot is in front (run frames 0-4 / 5-9)
            if (moving && !wasMoving && speed < 2.2f) { startClip = GameInput.Run && Rig.HasClip("run_start") ? "run_start" : "start"; startTimer = Rig.ClipDuration(startClip); handOver = startClip == "run_start"; }
            if (!moving && wasMoving && speed > 1.2f)
            {
                if (Rig.CurrentClip == "run" && Rig.HasClip("run_stop")) stopClip = Mathf.Repeat(Rig.CurrentFrame, 10f) < 5f ? "run_stop" : "run_stop_b"; else stopClip = "stop";
                stopTimer = Rig.ClipDuration(stopClip);
            }
            wasMoving = moving;
            if (startTimer > 0f && moving) { float d = Rig.ClipDuration(startClip); Rig.Play(startClip, d - startTimer, .05f); startTimer -= Time.deltaTime; return; }
            startTimer = 0f;
            if (moving) { bool run = speed > 3.7f; Rig.Gait(run ? "run" : "walk", speed, .06f, run && handOver ? 6f : -1f); handOver = false; stopTimer = 0f; return; }
            if (stopTimer > 0f) { float d = Rig.ClipDuration(stopClip); Rig.Play(stopClip, d - stopTimer, .04f); stopTimer -= Time.deltaTime; return; }
            Rig.Play("idle", Time.time, .08f);
        }
    }
}
