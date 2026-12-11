using System.Collections.Generic;
using ShadowEscape.Rig;
using UnityEngine;

namespace ShadowEscape
{
    // Kinematic platform that ping-pongs between two points. The player is carried (see PlayerController.platformVel).
    public sealed class MovingPlatform : MonoBehaviour
    {
        public Vector2 A, B; public float Speed = 1.6f, Dwell = .5f;
        Rigidbody2D rb; float wait; Vector2 target;
        void Awake() { rb = GetComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.useFullKinematicContacts = true; rb.interpolation = RigidbodyInterpolation2D.Interpolate; }
        // A and B are assigned by the builder after AddComponent, so the first target must be taken here, not in Awake.
        void Start() { rb.position = A; target = B; }
        void FixedUpdate()
        {
            if (wait > 0f) { wait -= Time.fixedDeltaTime; rb.linearVelocity = Vector2.zero; return; }
            Vector2 pos = rb.position, to = target - pos; float step = Speed * Time.fixedDeltaTime;
            if (to.magnitude <= step) { rb.position = target; rb.linearVelocity = Vector2.zero; target = target == B ? A : B; wait = Dwell; }
            else rb.linearVelocity = to.normalized * Speed;
        }
    }

    // Damages the player on contact (spikes). Knock-back comes from PlayerController.TakeHit.
    public sealed class Hazard : MonoBehaviour
    {
        public int Damage = 1;
        void OnTriggerStay2D(Collider2D other) { var p = other.GetComponentInParent<PlayerController>(); if (p != null) p.TakeHit(Damage, transform.position); }
    }

    public sealed class Checkpoint : MonoBehaviour
    {
        bool active; SpriteRenderer r; Sprite on, off;
        void Start() { r = GetComponentInChildren<SpriteRenderer>(); on = Art.Get("checkpoint", 1); off = Art.Get("checkpoint", 0); }
        void OnTriggerEnter2D(Collider2D other)
        {
            if (active || other.GetComponentInParent<PlayerController>() == null) return;
            active = true; var s = GameSession.Current; s.Checkpoint = transform.position; s.HasCheckpoint = true; if (GameFlow.I != null) GameFlow.I.Save();
            if (r != null && on != null) r.sprite = on;
            // basin of the post: 209.5 px above the post pivot (Round 7 checkpoint_*.json)
            var basin = transform.position + new Vector3(0f, 209.5f / 256f, 0f);
            Fx.Spawn("checkpoint_burst", basin, 1, 1f, 310, true); Audio.Play("Checkpoint");
            var flame = new GameObject("flame"); flame.transform.SetParent(transform, true); flame.transform.position = basin;
            flame.AddComponent<SpriteRenderer>().sortingOrder = 31; var a = flame.AddComponent<AnimSprite>(); a.Sheet = "checkpoint_flame_lit";
        }
    }

    // Solid barrier that opens by animation + collider removal. Used for the courtyard bars and the exit door's blocker.
    public sealed class BarGate : MonoBehaviour
    {
        // Sheet and PassableAt may be set right after AddComponent (frames are loaded lazily). PassableAt: share of the opening animation after which the collider is gone.
        public string Sheet = "gate"; public float OpenSeconds = .75f, PassableAt; public bool Open { get; private set; }
        BoxCollider2D solid; SpriteRenderer r; Sprite[] frames; float t = -1f;
        void Awake() { solid = GetComponent<BoxCollider2D>(); r = GetComponentInChildren<SpriteRenderer>(); }
        Sprite[] Frames { get { if (frames == null) frames = Art.Frames(Sheet); return frames; } }
        public void SetOpen(bool open, bool instant = false)
        {
            if (Open == open) return; Open = open;
            if (solid != null && (instant || PassableAt <= 0f || !open)) solid.enabled = !open;
            if (instant) { t = open ? 1f : 0f; Show(t); } else t = 0f;
        }
        void Show(float u) { var f = Frames; if (f == null || r == null) return; int i = Mathf.Clamp(Mathf.RoundToInt((Open ? u : 1f - u) * (f.Length - 1)), 0, f.Length - 1); r.sprite = f[i]; }
        void Update()
        {
            if (t >= 0f && t < 1f) { t = Mathf.Min(1f, t + Time.deltaTime / OpenSeconds); Show(t); if (Open && solid != null && PassableAt > 0f && t >= PassableAt) solid.enabled = false; }
        }
    }

    // Floating "E" bubble above levers and doors (Round 7 interact_prompt_e / interact_prompt_locked, pivot at the tip of the bubble tail).
    public sealed class PromptBubble : MonoBehaviour
    {
        SpriteRenderer r; AnimSprite a; string sheet = "interact_prompt_e";
        public static PromptBubble Create(Transform parent, Vector3 worldPos)
        {
            var go = new GameObject("Prompt"); go.transform.SetParent(parent, true); go.transform.position = worldPos;
            var p = go.AddComponent<PromptBubble>(); p.r = go.AddComponent<SpriteRenderer>(); p.r.sortingOrder = 320; p.a = go.AddComponent<AnimSprite>(); p.a.Sheet = p.sheet; p.r.enabled = false; return p;
        }
        public void Show(bool show, bool locked = false)
        {
            string want = locked ? "interact_prompt_locked" : "interact_prompt_e";
            if (want != sheet) { sheet = want; a.SetSheet(sheet); }
            r.enabled = show;
        }
    }

    public sealed class Lever : MonoBehaviour
    {
        public BarGate Target; bool near, pulled; SpriteRenderer r; Sprite[] frames; float t = -1f; PromptBubble prompt;
        void Start() { r = GetComponentInChildren<SpriteRenderer>(); frames = Art.Frames("lever"); prompt = PromptBubble.Create(transform, transform.position + new Vector3(0f, 2.2f, 0f)); if (GameSession.Current.LeverPulled) { Pull(true); } }
        void OnTriggerEnter2D(Collider2D o) { if (o.GetComponentInParent<PlayerController>() != null) near = true; }
        void OnTriggerExit2D(Collider2D o) { if (o.GetComponentInParent<PlayerController>() != null) near = false; }
        void Update()
        {
            GameInput.Tick();   // read this frame's keys before checking E (otherwise the press can be cleared before this Update runs)
            if (prompt != null) prompt.Show(near && !pulled);
            if (near && !pulled && GameInput.InteractPressed) { GameInput.InteractPressed = false; Pull(false); var p = PlayerController.Instance; if (p != null) p.Interacted(); }
            if (t >= 0f && t < 1f && frames != null) { t = Mathf.Min(1f, t + Time.deltaTime / .45f); r.sprite = frames[Mathf.RoundToInt(t * (frames.Length - 1))]; }
        }
        void Pull(bool instant)
        {
            pulled = true; GameSession.Current.LeverPulled = true; if (Target != null) Target.SetOpen(true, instant); if (!instant) Hud.Toast("msg.bars.open");
            if (instant) { if (frames != null) r.sprite = frames[frames.Length - 1]; } else { t = 0f; Audio.Play("Lever"); }
        }
    }

    // Level exit. Closed until the level's requirement is met; touching it with Interact (or walking in) completes the level.
    public sealed class ExitDoor : MonoBehaviour
    {
        public System.Func<bool> Unlocked; public System.Action OnEnter; public string LockedKey = "msg.door.notyet"; public string Sheet = "final_door"; public float PromptHeight = 3.5f; bool near, opened; SpriteRenderer r; Sprite[] frames; float t = -1f; float lockedMsgAt = -10f;
        public static string LockedHint = "";
        PromptBubble prompt;
        void Start() { r = GetComponentInChildren<SpriteRenderer>(); frames = Art.Frames(Sheet); prompt = PromptBubble.Create(transform, transform.position + new Vector3(0f, PromptHeight, 0f)); }
        void OnTriggerEnter2D(Collider2D o) { if (o.GetComponentInParent<PlayerController>() != null) near = true; }
        void OnTriggerExit2D(Collider2D o) { if (o.GetComponentInParent<PlayerController>() != null) near = false; }
        void Update()
        {
            GameInput.Tick();   // same as Lever: make sure this frame's E press is visible here
            bool ok = Unlocked == null || Unlocked();
            if (prompt != null) prompt.Show(near && !opened, !ok);
            if (near && GameInput.InteractPressed)
            {
                GameInput.InteractPressed = false; var p = PlayerController.Instance; if (p != null) p.Interacted();
                if (ok && !opened) { opened = true; t = 0f; Audio.Play("Door"); }
                else if (!ok) { Audio.Play("Locked"); lockedMsgAt = Time.time; Hud.Toast(LockedKey); }
            }
            if (opened && t >= 0f && t < 1f && frames != null)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / .45f); r.sprite = frames[Mathf.RoundToInt(t * (frames.Length - 1))];
                if (t >= 1f && OnEnter != null) { var cb = OnEnter; OnEnter = null; cb(); }
            }
        }
    }

    // Draws a ground rectangle from the pack tiles; the collider belongs to the owner and is never derived from art.
    public static class TileDraw
    {
        public static void Ground(Transform parent, string theme, float left, float right, float top, float depth, int seed, bool wall = false)
        {
            var rng = new System.Random(seed); float width = right - left; if (width <= .05f) return;
            string[] floor = theme == "Courtyard" ? new[] { "courtyard_tile_cobble_v1", "courtyard_tile_cobble_v2", "courtyard_tile_cobble_v3" }
                : theme == "Tower" ? new[] { "tower_tile_stone_v1", "tower_tile_stone_v2", "tower_tile_stone_v3" }
                : wall ? new[] { "dungeon_tile_wall_v1", "dungeon_tile_wall_v2", "dungeon_tile_wall_v3" } : new[] { "dungeon_tile_floor_v1", "dungeon_tile_floor_v2", "dungeon_tile_floor_v3" };
            float topH = theme == "Courtyard" ? 1f : .5f;
            string[] topNames = theme == "Courtyard" ? new[] { "courtyard_tile_grass_edge_v1", "courtyard_tile_grass_edge_v2", "courtyard_tile_grass_edge_v3" }
                : theme == "Tower" ? new[] { "tower_tile_stair_step" } : new[] { "dungeon_tile_ledge_m" };
            for (float x = left; x < right - .001f; x += 1f)
            {
                float w = Mathf.Min(1f, right - x);
                Art.Add(parent, topNames[rng.Next(topNames.Length)], new Vector3(x + w * .5f, top - topH, 0), 4, w, 1f);
                for (float y = top - topH - 1f; y > top - depth - .999f; y -= 1f) Art.Add(parent, floor[rng.Next(floor.Length)], new Vector3(x + w * .5f, y, 0), 2, w, 1f);
            }
        }
    }
}
