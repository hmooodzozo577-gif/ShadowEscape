using UnityEngine;

namespace ShadowEscape
{
    // Shadow Archer: stands on its ledge, turns to the player, draws (0.6 s) and releases an arrow on clip frame 30; then recovers.
    public sealed class ArcherAI : EnemyBase
    {
        const float Range = 12f, Height = 5f, ShootLength = 1.08f, Release = .6f, Cooldown = 2.2f;
        float shootT = -1f, cooldown = 1.2f; bool fired;
        protected override void Awake() { MaxHealth = 2; base.Awake(); }

        void FixedUpdate()
        {
            if (IsDead) return;
            cooldown -= Time.fixedDeltaTime;
            if (staggerTimer > 0f) { staggerTimer -= Time.fixedDeltaTime; shootT = -1f; SetVx(0f, 40f); return; }
            var d = ToPlayer; bool inRange = PlayerAlive && Mathf.Abs(d.x) < Range && Mathf.Abs(d.y) < Height;
            SetVx(0f, 40f);
            if (shootT < 0f)
            {
                if (inRange) { Face(d.x >= 0 ? 1 : -1); if (cooldown <= 0f) { shootT = 0f; fired = false; Audio.PlayAt("ArcherDraw", transform.position); } }
                return;
            }
            shootT += Time.fixedDeltaTime;
            if (!fired && shootT >= Release)
            {
                fired = true; Audio.PlayAt("ArrowShot", transform.position);
                var from = (Vector2)transform.position + new Vector2(Facing * .8f, 1.15f);
                var to = PlayerAlive ? (Vector2)Player.transform.position + Vector2.up * 1f : from + new Vector2(Facing, 0f);
                var dir = (to - from); dir.x = Mathf.Abs(dir.x) < .5f ? Facing * .5f : dir.x;
                float angle = Mathf.Clamp(Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg, -35f, 35f);
                Arrow.Spawn(from, Facing, angle);
            }
            if (shootT >= ShootLength) { shootT = -1f; cooldown = Cooldown; }
        }
        void Update()
        {
            if (UpdateDead() || Rig == null) return;
            Rig.Facing = Facing;
            if (staggerTimer > 0f) { Rig.Play("stagger", StaggerTime - staggerTimer, .03f); return; }
            if (shootT >= 0f) { Rig.Play("shoot", shootT, .05f); return; }
            Rig.Play("idle", Time.time, .08f);
        }
    }

    public sealed class Arrow : MonoBehaviour
    {
        public const float Speed = 8f; Vector2 dir; float life = 3f; bool done;
        public static Arrow Spawn(Vector2 position, int facing, float angleDeg)
        {
            var go = new GameObject("Arrow"); go.transform.position = position;
            var a = go.AddComponent<Arrow>(); a.dir = new Vector2(facing * Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad) * 1f);
            float rot = Mathf.Atan2(a.dir.y, a.dir.x) * Mathf.Rad2Deg; go.transform.rotation = Quaternion.Euler(0, 0, rot);
            var r = go.AddComponent<SpriteRenderer>(); r.sortingOrder = Enemies.FxOrder - 20; var an = go.AddComponent<AnimSprite>(); an.Sheet = "fx_arrow_body"; an.Fps = 12f; an.Loop = true;
            go.transform.localScale = new Vector3(.9f, .9f, 1f);
            return a;
        }
        void Update()
        {
            if (done) return; float step = Speed * Time.deltaTime; var pos = (Vector2)transform.position;
            var wall = Physics2D.Raycast(pos, dir, step + .1f, Layers.GroundMask);
            if (wall.collider != null && !wall.collider.isTrigger && wall.collider.GetComponent<PlatformEffector2D>() == null) { Impact(wall.point); return; }
            transform.position = pos + dir * step; life -= Time.deltaTime; if (life <= 0f) { Destroy(gameObject); return; }
            var tip = (Vector2)transform.position + dir * .45f;
            var hit = Physics2D.OverlapCircle(tip, .22f, Layers.PlayerMask);
            if (hit != null) { var p = hit.GetComponentInParent<PlayerController>(); if (p != null && p.TakeHit(1, transform.position - (Vector3)dir)) { Audio.PlayAt("ArrowHit", transform.position); Impact(tip); } else if (p != null && !p.IsDead) { /* invulnerable: pass through */ } }
        }
        void Impact(Vector2 where) { done = true; Fx.Spawn("fx_arrow_hit", where, dir.x >= 0 ? 1 : -1, .6f); Destroy(gameObject); }
    }
}
