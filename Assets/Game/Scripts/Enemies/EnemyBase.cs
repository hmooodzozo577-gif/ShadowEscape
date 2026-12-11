using ShadowEscape.Rig;
using UnityEngine;

namespace ShadowEscape
{
    // Shared body for walking enemies: health, hit reaction, death, ledge-safe walking, line of sight. Subclasses decide behaviour.
    // The RigView is driven only through Play/Gait here, so each enemy has exactly one presentation owner.
    [RequireComponent(typeof(Rigidbody2D))]
    public abstract class EnemyBase : MonoBehaviour, IDamageable
    {
        public int MaxHealth = 2; public float PatrolLeft, PatrolRight; public float PatrolSpeed = 1.6f;
        public RigView Rig; public int Facing = -1;
        public int Health { get; protected set; }
        public bool IsDead { get; protected set; }
        protected Rigidbody2D rb; protected CapsuleCollider2D col;
        protected float staggerTimer, deadAt, flashUntil; protected const float StaggerTime = .3f;
        public static readonly System.Collections.Generic.List<EnemyBase> All = new System.Collections.Generic.List<EnemyBase>();
        public event System.Action<EnemyBase> Died;

        protected virtual Vector2 BodySize { get { return new Vector2(.65f, 1.5f); } }
        protected virtual void Awake()
        {
            gameObject.layer = Layers.Enemy; Health = MaxHealth;
            rb = GetComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Dynamic; rb.freezeRotation = true; rb.gravityScale = 1f; rb.mass = 5f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Discrete; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            col = gameObject.AddComponent<CapsuleCollider2D>(); col.direction = CapsuleDirection2D.Vertical; col.size = BodySize; col.offset = new Vector2(0f, BodySize.y * .5f);
            col.sharedMaterial = new PhysicsMaterial2D("EnemyNoFriction") { friction = 0f, bounciness = 0f };
            All.Add(this);
        }
        protected virtual void OnDestroy() { All.Remove(this); }

        protected PlayerController Player { get { return PlayerController.Instance; } }
        protected Vector2 ToPlayer { get { var p = Player; return p == null ? Vector2.zero : (Vector2)(p.transform.position - transform.position); } }
        protected bool PlayerAlive { get { var p = Player; return p != null && !p.IsDead; } }
        protected bool Grounded() { return Physics2D.OverlapBox((Vector2)transform.position + new Vector2(0f, -.04f), new Vector2(BodySize.x * .8f, .1f), 0f, Layers.GroundMask) != null; }
        protected bool GroundAhead(float distance = .55f)
        {
            var origin = (Vector2)transform.position + new Vector2(Facing * distance, .3f);
            return Physics2D.Raycast(origin, Vector2.down, 1.1f, Layers.GroundMask).collider != null;
        }
        // Spikes ahead: guards turn back instead of walking over them unhurt.
        protected bool HazardAhead(float distance = .8f)
        {
            foreach (var c in Physics2D.OverlapBoxAll((Vector2)transform.position + new Vector2(Facing * distance, .25f), new Vector2(.7f, .5f), 0f))
                if (c.GetComponent<Hazard>() != null) return true;
            return false;
        }
        protected bool WallAhead() { return Physics2D.Raycast((Vector2)transform.position + new Vector2(0f, .6f), Vector2.right * Facing, BodySize.x * .5f + .15f, Layers.GroundMask).collider != null; }
        protected void SetVx(float vx, float accel = 30f) { var v = rb.linearVelocity; v.x = Mathf.MoveTowards(v.x, vx, accel * Time.fixedDeltaTime); rb.linearVelocity = v; }
        protected void Face(int dir) { if (dir != 0) Facing = dir > 0 ? 1 : -1; }

        public virtual bool TakeHit(int damage, Vector2 source)
        {
            if (IsDead) return false;
            Health -= damage; flashUntil = Time.time + .15f; if (Rig != null) Rig.Flash(.15f);
            Audio.PlayAt("Hit", transform.position);
            Fx.Spawn("fx_spark_m", transform.position + Vector3.up, source.x < transform.position.x ? 1 : -1, 1f);
            if (Health <= 0) { Die(); return true; }
            OnHurt(source); return true;
        }
        protected virtual void OnHurt(Vector2 source)
        {
            staggerTimer = StaggerTime; float dir = transform.position.x >= source.x ? 1f : -1f;
            rb.linearVelocity = new Vector2(dir * 3.2f, 2.2f);
        }
        protected virtual void Die()
        {
            IsDead = true; deadAt = Time.time; col.enabled = false; rb.linearVelocity = Vector2.zero; rb.simulated = true; rb.bodyType = RigidbodyType2D.Kinematic;
            Fx.Spawn("fx_enemy_death", transform.position + Vector3.up * .7f, Facing, 1f);
            Audio.PlayAt("DeathVoice", transform.position);
            if (Died != null) Died(this);
        }
        protected virtual float DeathLinger { get { return 1.6f; } }
        protected virtual string DeathClip { get { return "death"; } }
        protected bool UpdateDead()
        {
            if (!IsDead) return false;
            if (Rig != null) { Rig.Facing = Facing; Rig.Play(DeathClip, Time.time - deadAt, .03f); }
            if (Time.time - deadAt > DeathLinger) Destroy(gameObject);
            return true;
        }
    }
}
