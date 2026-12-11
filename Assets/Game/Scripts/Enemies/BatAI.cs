using UnityEngine;

namespace ShadowEscape
{
    // Wraith Bat: hovers around its home point, winds up (0.4 s), swoops at where the player was, then retreats. One sword hit kills it.
    // Sheets: bat_hover (6), bat_swoop_windup (4), bat_swoop (3), bat_retreat (4), bat_death (6); pivot at the body centre; drawn facing +x.
    public sealed class BatAI : MonoBehaviour, IDamageable
    {
        enum State { Hover, Windup, Swoop, Retreat, Dead }
        public Vector2 Home; public int Health = 1; public bool IsDead { get { return state == State.Dead; } }
        State state = State.Hover; float t, cooldown = 1.2f; Vector2 target, swoopDir; SpriteRenderer r; AnimSprite anim; int facing = -1; float deadAt; bool hitDone;
        const float Sight = 7.5f, SightDown = 5f, SwoopSpeed = 8f, RetreatSpeed = 4.5f, SwoopMax = 1.1f;

        void Start()
        {
            gameObject.layer = Layers.Enemy; Home = transform.position;
            var rb = gameObject.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            var c = gameObject.AddComponent<CircleCollider2D>(); c.radius = .38f;
            r = gameObject.AddComponent<SpriteRenderer>(); r.sortingOrder = Enemies.EnemyBase + 20; anim = gameObject.AddComponent<AnimSprite>(); anim.Sheet = "bat_hover"; anim.Fps = 12f;
        }
        void SetState(State s, string sheet, bool loop)
        {
            state = s; t = 0f; anim.Loop = loop; anim.SetSheet(sheet); anim.Fps = Art.Info(sheet).fps;
        }
        public bool TakeHit(int damage, Vector2 source)
        {
            if (IsDead) return false;
            Health -= damage; Audio.PlayAt("Hit", transform.position); Fx.Spawn("fx_spark_s", transform.position, 1, 1f);
            if (Health <= 0)
            {
                state = State.Dead; deadAt = Time.time; GetComponent<Collider2D>().enabled = false; anim.Loop = false; anim.SetSheet("bat_death"); Audio.PlayAt("DeathVoice", transform.position);
                Fx.Spawn("fx_enemy_death", transform.position, 1, .8f);
            }
            return true;
        }
        void Update()
        {
            var p = PlayerController.Instance; t += Time.deltaTime;
            if (state == State.Dead) { if (Time.time - deadAt > 1.4f) Destroy(gameObject); return; }
            var pos = (Vector2)transform.position; cooldown -= Time.deltaTime;
            bool see = p != null && !p.IsDead && Mathf.Abs(p.transform.position.x - pos.x) < Sight && p.transform.position.y + 1f - pos.y > -SightDown && p.transform.position.y + 1f - pos.y < 3f;
            switch (state)
            {
                case State.Hover:
                    transform.position = Home + new Vector2(Mathf.Sin(Time.time * .9f) * 1.2f, Mathf.Sin(Time.time * 2f) * .25f); pos = transform.position;
                    if (p != null) facing = p.transform.position.x >= pos.x ? 1 : -1;
                    if (see && cooldown <= 0f) { SetState(State.Windup, "bat_swoop_windup", false); Audio.PlayAt("BatSwoop", pos); }
                    if (Time.frameCount % 40 == 0) Audio.PlayAt("BatFlap", pos, 9f);
                    break;
                case State.Windup:
                    if (p != null) { target = (Vector2)p.transform.position + Vector2.up * 1f; facing = target.x >= pos.x ? 1 : -1; }
                    if (t >= .4f) { swoopDir = (target - pos).normalized; hitDone = false; SetState(State.Swoop, "bat_swoop", true); }
                    break;
                case State.Swoop:
                    transform.position = pos + swoopDir * SwoopSpeed * Time.deltaTime;
                    if (!hitDone && p != null && Physics2D.OverlapCircle(transform.position, .45f, Layers.PlayerMask) != null) { hitDone = p.TakeHit(1, pos) || hitDone; }
                    if (t >= SwoopMax || Physics2D.OverlapCircle(transform.position, .3f, Layers.GroundMask) != null) SetState(State.Retreat, "bat_retreat", true);
                    break;
                case State.Retreat:
                    transform.position = Vector2.MoveTowards(pos, Home, RetreatSpeed * Time.deltaTime);
                    if (Vector2.Distance(transform.position, Home) < .1f) { cooldown = 2.2f; SetState(State.Hover, "bat_hover", true); }
                    break;
            }
            transform.localScale = new Vector3(facing >= 0 ? 1 : -1, 1, 1);
        }
    }
}
