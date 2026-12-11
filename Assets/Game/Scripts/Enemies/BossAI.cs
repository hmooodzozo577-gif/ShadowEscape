using System;
using UnityEngine;

namespace ShadowEscape
{
    // Castle Guardian. Phase 1 alternates a close sword strike and a ground wave (windup 0.8 s, contact 0.92 s, recovery 0.43 s, clip 1.35 s).
    // At half health it transforms (1.0 s, invulnerable), swaps to the phase 2 parts and adds the slam (leap on frame 38, lands on 92).
    // Health is an ASSUMED value (18): a full 3-hit combo does 4.
    public sealed class BossAI : EnemyBase
    {
        enum State { Dormant, Approach, Strike, Wave, Slam, Transform, Recover }
        public static BossAI Current { get; private set; }
        public bool Engaged { get; private set; } public bool Phase2 { get; private set; }
        public float BossLeft, BossRight; public event Action Engaging, Defeated;
        State state = State.Dormant; float stateT, cooldown = 1f, lastStagger = -10f; bool fired; int attackIndex; Vector2 slamFrom, slamTo;
        const float StrikeRange = 3.0f, HaltRange = 2.6f, Walk = 1.1f, Contact = .92f, ClipLength = 1.35f, Recovery = .43f, TransformLength = 1.0f;
        const float SlamLeap = .38f, SlamLand = .92f;

        protected override Vector2 BodySize { get { return new Vector2(1.2f, 2.6f); } }
        protected override float DeathLinger { get { return 2.6f; } }
        protected override void Awake() { MaxHealth = 18; PatrolSpeed = Walk; base.Awake(); rb.mass = 40f; Current = this; }
        protected override void OnDestroy() { if (Current == this) Current = null; base.OnDestroy(); }

        // For tests and tutorials: true from the start of an attack until just after its contact frame.
        public bool Telegraphing { get { return Engaged && !IsDead && (state == State.Strike || state == State.Wave || state == State.Slam) && stateT < Contact + .15f; } }
        public bool WaveAttack { get { return state == State.Wave; } }
        public bool Approaching { get { return Engaged && !IsDead && state == State.Approach; } }
        public float AttackCooldown { get { return cooldown; } }
        BarGate arenaDoor;
        public void Engage()
        {
            if (Engaged) return; Engaged = true; state = State.Approach; stateT = 0f;
            // the arena door closes behind the player (the arena is open to the bridge on the left) and opens when the Guardian falls
            arenaDoor = LevelBuilder.MakeArenaDoor(transform.parent, new Vector2(BossLeft - 1.4f, transform.position.y)   /* whole 3 u arch on the arena floor (which starts at BossLeft - 3) */); Audio.Play("Locked");
            if (Engaging != null) Engaging();
        }

        void FixedUpdate()
        {
            if (IsDead) return;
            stateT += Time.fixedDeltaTime; cooldown -= Time.fixedDeltaTime;
            if (!Engaged) { SetVx(0f, 40f); if (PlayerAlive && Mathf.Abs(ToPlayer.x) < 10f && Mathf.Abs(ToPlayer.y) < 3f) Engage(); return; }
            if (!PlayerAlive) { SetVx(0f, 40f); return; }
            var d = ToPlayer;
            switch (state)
            {
                case State.Approach:
                    {
                        Face(d.x >= 0 ? 1 : -1);
                        float x = transform.position.x; bool blocked = (Facing > 0 && x >= BossRight) || (Facing < 0 && x <= BossLeft) || !GroundAhead(.9f);
                        bool inRange = Mathf.Abs(d.x) <= StrikeRange && Mathf.Abs(d.y) < 2.2f;
                        SetVx(Mathf.Abs(d.x) > HaltRange && !blocked ? Facing * Walk : 0f, 30f);
                        if (staggerTimer > 0f) { staggerTimer -= Time.fixedDeltaTime; SetVx(0f, 40f); break; }
                        if (cooldown <= 0f && inRange) ChooseAttack();
                        break;
                    }
                case State.Strike: case State.Wave:
                    SetVx(0f, 60f);
                    if (!fired && stateT >= Contact) { fired = true; if (state == State.Strike) DoStrike(); else DoWave(); }
                    if (stateT >= ClipLength) { cooldown = .5f; SetState(State.Approach); }
                    break;
                case State.Slam:
                    {
                        if (stateT < SlamLeap) { SetVx(0f, 60f); slamFrom = transform.position; slamTo = new Vector2(Mathf.Clamp(Player.transform.position.x, BossLeft, BossRight), transform.position.y); }
                        else if (stateT < SlamLand)
                        {
                            float u = (stateT - SlamLeap) / (SlamLand - SlamLeap); var p = Vector2.Lerp(slamFrom, slamTo, u); p.y = slamFrom.y + Mathf.Sin(u * Mathf.PI) * 2.6f;
                            rb.position = p; rb.linearVelocity = Vector2.zero;
                        }
                        if (!fired && stateT >= SlamLand) { fired = true; rb.position = slamTo; DoSlam(); }
                        if (stateT >= ClipLength) { cooldown = .6f; SetState(State.Approach); }
                        break;
                    }
                case State.Transform:
                    SetVx(0f, 60f);
                    if (stateT >= TransformLength) { cooldown = .7f; SetState(State.Approach); }
                    break;
            }
        }

        void SetState(State s) { state = s; stateT = 0f; fired = false; }
        void ChooseAttack()
        {
            attackIndex++;
            if (Phase2 && attackIndex % 3 == 0) { SetState(State.Slam); Audio.PlayAt("BossCharge", transform.position, 30f); return; }
            if (attackIndex % 2 == 1) { SetState(State.Strike); Audio.PlayAt("BossCharge", transform.position, 30f); }
            else { SetState(State.Wave); Audio.PlayAt("BossCharge", transform.position, 30f); }
        }
        void DoStrike()
        {
            Audio.PlayAt("BossSwing", transform.position, 30f); // the swing itself is the visual; the old slash effect floated above the sword
            var c = (Vector2)transform.position + new Vector2(Facing * 1.8f, 1.2f);
            foreach (var h in Physics2D.OverlapBoxAll(c, new Vector2(2.6f, 1.8f), 0f, Layers.PlayerMask)) { var p = h.GetComponentInParent<PlayerController>(); if (p != null) p.TakeHit(1, transform.position); }
        }
        void DoWave() { Audio.PlayAt("BossWave", transform.position, 30f); GroundWave.Spawn(transform.position + new Vector3(Facing * 1.2f, 0f, 0f), Facing, Phase2); }
        void DoSlam()
        {
            Audio.PlayAt("BossWave", transform.position, 30f); Fx.Spawn("fx_boss_wave_debris", transform.position, Facing, 1.2f);
            var p = Player; if (p != null && Mathf.Abs(p.transform.position.x - transform.position.x) < 1.8f && p.transform.position.y - transform.position.y < 1.4f) p.TakeHit(1, transform.position);
            GroundWave.Spawn(transform.position + Vector3.left * 1.0f, -1, true); GroundWave.Spawn(transform.position + Vector3.right * 1.0f, 1, true);
        }

        public override bool TakeHit(int damage, Vector2 source)
        {
            if (IsDead) return false;
            if (!Engaged) { Engage(); return false; }
            if (state == State.Transform) return false;
            Health -= damage; flashUntil = Time.time + .15f; if (Rig != null) Rig.Flash(.15f);
            Audio.PlayAt("BossHurt", transform.position, 30f); Fx.Spawn("fx_spark_l", transform.position + Vector3.up * 1.6f, source.x < transform.position.x ? 1 : -1, 1f);
            if (Health <= 0) { Die(); return true; }
            if (!Phase2 && Health * 2 <= MaxHealth) { Phase2 = true; if (Rig != null) Rig.Phase2 = true; SetState(State.Transform); Audio.PlayAt("BossTransform", transform.position, 40f); Fx.Spawn("fx_boss_p2_burst", transform.position, 1, 1f); return true; }
            if ((state == State.Approach) && Time.time - lastStagger > 2.2f) { lastStagger = Time.time; staggerTimer = .6f; }
            return true;
        }
        protected override void Die()
        {
            base.Die(); LevelBuilder.BossDefeated = true; if (arenaDoor != null) arenaDoor.SetOpen(true); Fx.Spawn("fx_boss_death", transform.position, 1, 1f); Audio.PlayAt("Death", transform.position, 40f);
            if (Defeated != null) Defeated();
        }

        void Update()
        {
            if (UpdateDead() || Rig == null) return;
            Rig.Facing = Facing; Rig.Phase2 = Phase2;
            switch (state)
            {
                case State.Strike: Rig.Play("strike", stateT, .06f); return;
                case State.Wave: Rig.Play("wave", stateT, .06f); return;
                case State.Slam: Rig.Play("slam_p2", stateT, .06f); return;
                case State.Transform: Rig.Play("transform_p2", stateT, .06f); return;
            }
            if (staggerTimer > 0f) { Rig.Play("stagger", .6f - staggerTimer, .05f); return; }
            float speed = Mathf.Abs(rb.linearVelocity.x);
            if (speed > .2f) Rig.Gait("walk", speed); else Rig.Play("idle", Time.time, .1f);
        }
    }

    public sealed class GroundWave : MonoBehaviour
    {
        int dir; float life = 2.6f, speed = 6.5f; bool hit;
        public static GroundWave Spawn(Vector3 position, int facing, bool phase2)
        {
            var go = new GameObject("Ground wave"); go.transform.position = position; var w = go.AddComponent<GroundWave>(); w.dir = facing; w.speed = phase2 ? 7.5f : 6.5f;
            var r = go.AddComponent<SpriteRenderer>(); r.sortingOrder = Enemies.EnemyBase + 60; var a = go.AddComponent<AnimSprite>(); a.Sheet = "fx_boss_wave"; a.Fps = 16f; a.Loop = true;
            go.transform.localScale = new Vector3(facing >= 0 ? .8f : -.8f, .8f, 1f); return w;
        }
        void Update()
        {
            float step = speed * Time.deltaTime; var pos = (Vector2)transform.position;
            if (Physics2D.Raycast(pos + Vector2.up * .5f, Vector2.right * dir, step + .5f, Layers.GroundMask).collider != null) { Destroy(gameObject); return; }
            transform.position = pos + Vector2.right * dir * step; life -= Time.deltaTime; if (life <= 0f) { Destroy(gameObject); return; }
            if (hit) return; var p = PlayerController.Instance; if (p == null || p.IsDead) return;
            var d = (Vector2)p.transform.position - (Vector2)transform.position;
            if (Mathf.Abs(d.x) < .8f && d.y > -.3f && d.y < .85f) hit = p.TakeHit(1, transform.position);
        }
    }
}
