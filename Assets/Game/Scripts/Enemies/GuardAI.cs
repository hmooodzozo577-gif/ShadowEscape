using UnityEngine;

namespace ShadowEscape
{
    // Shadow Guard: patrols its range, notices the player, closes in and strikes (contract: windup .38 s, contact .5 s, recovery .38 s, health 2).
    // The attack clip is 0.88 s long with the strike on frame 25 of 50 (0.5 s).
    public sealed class GuardAI : EnemyBase
    {
        enum State { Patrol, Alert, Chase, Attack, Recover }
        State state = State.Patrol; float stateTime, cooldown, alertSeen = -10f; bool struck; float AttackTime;
        const float SightRange = 6.5f, SightHeight = 2.2f, ReachX = 1.5f, ChaseSpeed = 2.3f;
        const float ContactTime = .5f, AttackLength = .88f;

        protected override void Awake() { MaxHealth = 2; base.Awake(); }
        void Start() { Facing = -1; if (PatrolRight <= PatrolLeft) { PatrolLeft = transform.position.x - 4f; PatrolRight = transform.position.x + 4f; } }

        bool CanSeePlayer()
        {
            if (!PlayerAlive) return false; var d = ToPlayer;
            if (Mathf.Abs(d.y) > SightHeight || Mathf.Abs(d.x) > SightRange) return false;
            return d.x * Facing >= -1.2f; // sees in front, and just behind
        }

        void FixedUpdate()
        {
            if (IsDead) return;
            stateTime += Time.fixedDeltaTime; cooldown -= Time.fixedDeltaTime;
            if (staggerTimer > 0f) { staggerTimer -= Time.fixedDeltaTime; return; }
            var d = ToPlayer; bool sees = CanSeePlayer();
            switch (state)
            {
                case State.Patrol:
                    {
                        float x = transform.position.x;
                        if (x <= PatrolLeft) Face(1); else if (x >= PatrolRight) Face(-1);
                        if (!GroundAhead() || WallAhead() || HazardAhead()) Face(-Facing);
                        SetVx(Facing * PatrolSpeed);
                        if (sees) Enter(State.Alert);
                        break;
                    }
                case State.Alert:
                    SetVx(0f, 40f); Face(d.x >= 0 ? 1 : -1);
                    if (stateTime >= .25f) Enter(State.Chase);
                    break;
                case State.Chase:
                    {
                        Face(d.x >= 0 ? 1 : -1);
                        bool inReach = Mathf.Abs(d.x) < ReachX && Mathf.Abs(d.y) < 1.4f;
                        if (!PlayerAlive || Mathf.Abs(d.x) > SightRange + 3f || Mathf.Abs(d.y) > SightHeight + 1f) { Enter(State.Patrol); break; }
                        if (inReach && cooldown <= 0f) { Enter(State.Attack); break; }
                        bool blocked = !GroundAhead(.5f) || WallAhead() || HazardAhead(.7f);
                        float x = transform.position.x;
                        bool atEdge = (Facing > 0 && x >= PatrolRight + 3f) || (Facing < 0 && x <= PatrolLeft - 3f);
                        SetVx(blocked || atEdge || inReach ? 0f : Facing * ChaseSpeed, 40f);
                        break;
                    }
                case State.Attack:
                    SetVx(0f, 60f); AttackTime = stateTime;
                    if (!struck && AttackTime >= ContactTime) { struck = true; Strike(); }
                    if (AttackTime >= AttackLength) { cooldown = .35f; Enter(State.Chase); }
                    break;
            }
        }
        void Enter(State s)
        {
            state = s; stateTime = 0f; struck = false;
            if (s == State.Alert) Audio.PlayAt("GuardSwing", transform.position, 10f, .02f);
            if (s == State.Attack) Audio.PlayAt("GuardSwing", transform.position);
        }
        void Strike()
        {
            var center = (Vector2)transform.position + new Vector2(Facing * .95f, 1f);
            foreach (var h in Physics2D.OverlapBoxAll(center, new Vector2(1.5f, 1.2f), 0f, Layers.PlayerMask))
            { var p = h.GetComponentInParent<PlayerController>(); if (p != null) p.TakeHit(1, transform.position); }
        }
        protected override void OnHurt(Vector2 source) { base.OnHurt(source); state = State.Chase; stateTime = 0f; struck = false; cooldown = .5f; Face(source.x >= transform.position.x ? 1 : -1); }

        void Update()
        {
            if (UpdateDead() || Rig == null) return;
            Rig.Facing = Facing; float speed = Mathf.Abs(rb.linearVelocity.x);
            if (staggerTimer > 0f) { Rig.Play("stagger", StaggerTime - staggerTimer, .03f); return; }
            switch (state)
            {
                case State.Attack: Rig.Play("attack", stateTime, .05f); break;
                case State.Alert: Rig.Play("alert", stateTime, .04f); break;
                default:
                    if (speed > .3f) Rig.Gait("patrol", speed); else Rig.Play("idle", Time.time, .08f);
                    break;
            }
        }
    }
}
