using ShadowEscape.Rig;
using UnityEngine;

namespace ShadowEscape
{
    // Builds a level at runtime from a LevelDef: colliders first (from numbers), art placed on top of them.
    public sealed class LevelRoot : MonoBehaviour
    {
        public LevelDef Def; public PlayerController Player; public CameraRig Camera; public ExitDoor Exit; public BarGate Bars;
        public System.Action LevelComplete;
    }

    public static class LevelBuilder
    {
        public static LevelRoot Build(LevelDef d, System.Action onComplete)
        {
            var root = new GameObject("Level " + d.Id).AddComponent<LevelRoot>(); root.Def = d; root.LevelComplete = onComplete;
            Physics2D.IgnoreLayerCollision(Layers.Player, Layers.Enemy, true); BossDefeated = false;
            int seed = 11;
            foreach (var g in d.Ground) Ground(root.transform, d, g[0], g[1], g[2], g[3], seed++);
            foreach (var l in d.Ledges) Ledge(root.transform, d, l[0], l[1], l[2], seed++);
            Pits(root.transform, d);
            foreach (var p in d.Platforms) MovingPlatform(root.transform, d, p);
            foreach (var s in d.Spikes) Spikes(root.transform, d, s[0], s[1], s[2]);
            foreach (var c in d.Checkpoints) Checkpoint(root.transform, c);
            foreach (var c in d.Coins) Coin(root.transform, c);
            if (d.HasKey) Key(root.transform, d);
            if (d.HasLever) Lever(root, d);
            Exit(root, d);
            Physics2D.SyncTransforms(); foreach (var p in d.Props) Prop(root.transform, p, d);
            Background(d);
            foreach (var e in d.Enemies) Enemies.Spawn(root.transform, e);
            return root;
        }

        // Zero friction everywhere: movement is velocity-driven, so friction would only make the player cling to walls.
        public static readonly PhysicsMaterial2D Slippery = new PhysicsMaterial2D("NoFrictionGround") { friction = 0f, bounciness = 0f };
        static GameObject Solid(Transform parent, string name, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name); go.layer = Layers.Ground; go.transform.SetParent(parent, false); go.transform.position = center;
            var b = go.AddComponent<BoxCollider2D>(); b.size = size; b.sharedMaterial = Slippery; return go;
        }
        static void Ground(Transform parent, LevelDef d, float x0, float x1, float top, float depth, int seed)
        {
            var go = Solid(parent, "Ground " + x0 + "-" + x1, new Vector2((x0 + x1) * .5f, top - depth * .5f), new Vector2(x1 - x0, depth));
            bool wall = depth > top + .1f && top > 4f;
            TileDraw.Ground(go.transform, d.Theme, x0, x1, top, depth, seed, wall);
        }
        // Gaps between floor segments get the pack's pit walls (2 u tiles down to the ground depth) and an animated pit bottom, so a fall shows a pit, not a void.
        static void Pits(Transform parent, LevelDef d)
        {
            string depth = d.Theme.ToLower() + "_pit_depth", bottom = d.Theme.ToLower() + "_pit_bottom_anim";
            if (!Art.Has(depth)) return;
            var floors = d.Ground.FindAll(g => Mathf.Abs(g[2] - d.FloorY) < .01f && g[3] >= 3f); floors.Sort((a, b) => a[0].CompareTo(b[0]));
            for (int i = 0; i + 1 < floors.Count; i++)
            {
                float x0 = floors[i][1], x1 = floors[i + 1][0]; if (x1 - x0 < .5f) continue;
                for (float x = x0; x < x1 - .001f; x += 1f)
                {
                    float w = Mathf.Min(1f, x1 - x);
                    Art.Add(parent, depth, new Vector3(x + w * .5f, d.FloorY - 2f, 0f), 1, w, 1f); Art.Add(parent, depth, new Vector3(x + w * .5f, d.FloorY - 4f, 0f), 1, w, 1f);
                    var b = Art.Add(parent, bottom, new Vector3(x + w * .5f, d.FloorY - 5f, 0f), 1, w, 1f); if (b != null) { var a = b.gameObject.AddComponent<AnimSprite>(); a.Sheet = bottom; }
                }
            }
        }
        static void Ledge(Transform parent, LevelDef d, float x0, float x1, float top, int seed)
        {
            var go = Solid(parent, "Ledge " + x0 + "-" + x1, new Vector2((x0 + x1) * .5f, top - .15f), new Vector2(x1 - x0, .3f));
            var effector = go.AddComponent<PlatformEffector2D>(); go.GetComponent<BoxCollider2D>().usedByEffector = true; effector.surfaceArc = 170f; effector.useOneWay = true; effector.useSideFriction = false;
            TileDraw.Ground(go.transform, "Tower", x0, x1, top, .5f, seed);
        }
        static void MovingPlatform(Transform parent, LevelDef d, float[] p)
        {
            float width = p[4]; var go = new GameObject("Moving platform"); go.layer = Layers.Ground; go.transform.SetParent(parent, false); go.transform.position = new Vector3(p[0], p[1] - .225f, 0f);
            var rb = go.AddComponent<Rigidbody2D>(); var box = go.AddComponent<BoxCollider2D>(); box.size = new Vector2(width, .45f); box.sharedMaterial = Slippery;
            var mp = go.AddComponent<global::ShadowEscape.MovingPlatform>(); mp.A = new Vector2(p[0], p[1] - .225f); mp.B = new Vector2(p[2], p[3] - .225f);
            string name = "moving_platform_v" + (1 + (int)(p[0] % 3));
            var r = Art.Add(go.transform, name, go.transform.position + new Vector3(0f, -.30f, 0f), 6, width / 2.5f, .8f); // slab hangs just below the walkable top
            var links = go.AddComponent<ChainLinks>(); links.Width = width; links.Top = 14f;
        }
        static void Spikes(Transform parent, LevelDef d, float x, float y, float width)
        {
            var go = new GameObject("Spikes"); go.transform.SetParent(parent, false); go.transform.position = new Vector3(x, y, 0f);
            var t = go.AddComponent<BoxCollider2D>(); t.isTrigger = true; t.size = new Vector2(width * .8f, .35f); t.offset = new Vector2(0f, .17f); go.AddComponent<Hazard>();
            Art.Add(go.transform, "spikes_v" + (1 + (int)(Mathf.Abs(x) % 3)), new Vector3(x, y - .02f, 0f), 5, width, 1f);
        }
        static void Checkpoint(Transform parent, Vector2 pos)
        {
            var go = new GameObject("Checkpoint"); go.transform.SetParent(parent, false); go.transform.position = pos;
            var t = go.AddComponent<BoxCollider2D>(); t.isTrigger = true; t.size = new Vector2(1.6f, 2.4f); t.offset = new Vector2(0f, 1.2f);
            Art.Add(go.transform, "checkpoint", pos, 8); go.AddComponent<global::ShadowEscape.Checkpoint>();
        }
        static void Coin(Transform parent, Vector2 pos)
        {
            Enemies.SpawnCoin(parent, pos);   // PF_Coin: trigger, spinning coin sheet, Pickup (10 points) and the additive glint
        }
        // additive sparkle loop on pickups (Round 7 glint_*; same cell and pivot as the pickup)
        static void Glint(Transform parent, string sheet, Vector3 pos)
        {
            var g = new GameObject("glint"); g.transform.SetParent(parent, true); g.transform.position = pos; g.AddComponent<SpriteRenderer>().sortingOrder = 31;
            var a = g.AddComponent<AnimSprite>(); a.Sheet = sheet; a.Additive = true; a.Loop = true;
        }
        static void Key(Transform parent, LevelDef d)
        {
            string sheet = d.KeyKind == Pickup.Kind.TowerSeal ? "seal_tower" : d.KeyKind == Pickup.Kind.CourtyardKey ? "key_courtyard" : "key_dungeon";
            var go = new GameObject("Key"); go.transform.SetParent(parent, false); go.transform.position = d.KeyPos;
            var t = go.AddComponent<CircleCollider2D>(); t.isTrigger = true; t.radius = .5f; t.offset = new Vector2(0f, .3f);
            var r = go.AddComponent<SpriteRenderer>(); r.sprite = Art.Get(sheet); r.sortingOrder = 30; go.AddComponent<Bob>();
            go.AddComponent<Pickup>().What = d.KeyKind; Glint(go.transform, d.KeyKind == Pickup.Kind.TowerSeal ? "glint_seal" : "glint_key", d.KeyPos);
        }
        // Solid bars (portcullis art) that can be opened: the courtyard barrier and the boss arena door.
        public static BarGate MakeBars(Transform parent, Vector2 position, float height)
        {
            var barGo = new GameObject("Bars"); barGo.layer = Layers.Ground; if (parent != null) barGo.transform.SetParent(parent, false); barGo.transform.position = position;
            var solid = barGo.AddComponent<BoxCollider2D>(); solid.size = new Vector2(1f, height); solid.offset = new Vector2(0f, height * .5f); solid.sharedMaterial = Slippery;
            Art.Add(barGo.transform, "gate", position, 7, 1f, height / Art.Size("gate").y);
            return barGo.AddComponent<BarGate>();
        }
        // Boss arena door (Round 7 art, 3 x 7 u, opening 2.3 u wide; frame 3 of the opening sheet leaves a passable gap, so the collider goes at 3/7 of the animation).
        public static BarGate MakeArenaDoor(Transform parent, Vector2 position)
        {
            var go = new GameObject("Arena door"); go.layer = Layers.Ground; if (parent != null) go.transform.SetParent(parent, false); go.transform.position = position;
            var solid = go.AddComponent<BoxCollider2D>(); solid.size = new Vector2(2.3f, 7f); solid.offset = new Vector2(0f, 3.5f); solid.sharedMaterial = Slippery;
            Art.Add(go.transform, "arena_door_opening", position, 7);
            var gate = go.AddComponent<BarGate>(); gate.Sheet = "arena_door_opening"; gate.OpenSeconds = .8f; gate.PassableAt = 3f / 7f; return gate;
        }
        static void Lever(LevelRoot root, LevelDef d)
        {
            var bars = MakeBars(root.transform, d.BarsPos, d.BarsHeight); root.Bars = bars; if (GameSession.Current.LeverPulled) bars.SetOpen(true, true);
            var go = new GameObject("Lever"); go.transform.SetParent(root.transform, false); go.transform.position = d.LeverPos;
            var t = go.AddComponent<BoxCollider2D>(); t.isTrigger = true; t.size = new Vector2(2f, 2f); t.offset = new Vector2(0f, 1f);
            // the pack lever is small: scaled up and given a glint
            Art.Add(go.transform, "lever", d.LeverPos, 8, 1.7f, 1.7f); Glint(go.transform, "glint_key", d.LeverPos + new Vector2(0f, .9f));
            go.AddComponent<global::ShadowEscape.Lever>().Target = bars;
        }
        static void Exit(LevelRoot root, LevelDef d)
        {
            var go = new GameObject("Exit door"); go.transform.SetParent(root.transform, false); go.transform.position = d.ExitPos;
            var t = go.AddComponent<BoxCollider2D>(); t.isTrigger = true; t.size = new Vector2(2.4f, 3f); t.offset = new Vector2(0f, 1.5f);
            // exits use the Round 7 arched portcullis (final_door is cut off at the top in its sheet); scaled to 2 x 4.6 u
            Art.Add(go.transform, "arena_door_opening", d.ExitPos, 6, .65f, .65f); var door = go.AddComponent<ExitDoor>(); door.Sheet = "arena_door_opening"; door.PromptHeight = 4.9f; root.Exit = door;
            string need = d.ExitRequires; door.LockedKey = need == "dungeon" ? "msg.key.dungeon" : need == "courtyard" ? "msg.key.courtyard" : need == "all" ? "msg.boss.needs" : "msg.door.notyet";
            door.Unlocked = () => { var s = GameSession.Current; return need == "dungeon" ? s.DungeonKey : need == "courtyard" ? s.CourtyardKey : need == "all" ? (s.DungeonKey && s.CourtyardKey && s.TowerSeal && BossDefeated) : true; };
            door.OnEnter = () => { if (root.LevelComplete != null) root.LevelComplete(); };
        }
        public static bool BossDefeated;
        static void Prop(Transform parent, PropDef p, LevelDef d)
        {
            if (!Art.Has(p.Name)) return;
            // Torches and banners must hang on something in the play plane: outside the Tower (where they sit on real walls) each one gets
            // a stone column standing on the floor, and is mounted on that column.
            bool wallThing = p.Name.Contains("torch") || p.Name.StartsWith("banner");
            if (wallThing && d.Theme != "Tower")
            {
                // cast from high above: the first surface must be the plain floor (a cast starting inside a step block hit the block and
                // left a column floating half inside it)
                var floor = Physics2D.Raycast(new Vector2(p.X, d.FloorY + 12f), Vector2.down, 13f, Layers.GroundMask);
                if (floor.collider == null || Mathf.Abs(floor.point.y - d.FloorY) > .05f) return;   // over a pit or a raised block: no column, no torch
                Art.Add(parent, (int)p.X % 2 == 0 ? "column_v1" : "column_v2", new Vector3(p.X, floor.point.y, 0f), -19);
                p.Y = floor.point.y + (p.Name.StartsWith("banner") ? 1.1f : 1.9f);
            }
            var r = Art.Add(parent, p.Name, new Vector3(p.X, p.Y, 0f), p.Order, p.Scale, p.Scale);
            var info = Art.Info(p.Name); if (r != null && info != null && info.frames > 1) { var a = r.gameObject.AddComponent<AnimSprite>(); a.Sheet = p.Name; a.Fps = info.fps > 0 ? info.fps : 8f; }
            if (p.Flame != null) { var f = new GameObject("flame"); f.transform.SetParent(parent, false); f.transform.position = new Vector3(p.X, p.Y + .5f, 0f); f.AddComponent<SpriteRenderer>().sortingOrder = p.Order + 1; var a = f.AddComponent<AnimSprite>(); a.Sheet = p.Flame; }
        }
        static void Background(LevelDef d)
        {
            var cam = Camera.main; if (cam == null) return;
            var par = cam.gameObject.GetComponent<Parallax>(); if (par == null) par = cam.gameObject.AddComponent<Parallax>();
            par.Build(d.Theme, d.FloorY, d.VerticalParallax);
        }
    }

    public sealed class Bob : MonoBehaviour { Vector3 start; void Start() { start = transform.position; } void Update() { transform.position = start + new Vector3(0f, Mathf.Sin(Time.time * 2.4f) * .08f, 0f); } }

    // Chain links from a moving platform's eyelets up beyond the top of the screen (they hang from the ceiling), so no rail ends float in the air.
    public sealed class ChainLinks : MonoBehaviour
    {
        public float Width = 4.4f, Top = 14f; Transform[,] links; Sprite sprite; const float Step = .55f;
        void Start()
        {
            sprite = Art.Get("chain_link"); if (sprite == null) return; int n = Mathf.CeilToInt(Top / Step); links = new Transform[2, n];
            for (int c = 0; c < 2; c++) for (int i = 0; i < n; i++)
            { var go = new GameObject("link"); go.transform.SetParent(transform, true); var r = go.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sortingOrder = -6; links[c, i] = go.transform; }
        }
        void LateUpdate()
        {
            if (links == null) return; int n = links.GetLength(1);
            for (int c = 0; c < 2; c++) for (int i = 0; i < n; i++) links[c, i].position = new Vector3(transform.position.x + (c == 0 ? -1 : 1) * Width * .39f, transform.position.y + .2f + i * Step, 0f);
        }
    }

    // Far / mid / near backdrop layers. Layer shift on screen = camera travel * rate (far moves little, near more than the world).
    public sealed class Parallax : MonoBehaviour
    {
        // Only far and mid: the near layer (beams on chains in front of the player) read as floating platforms and was removed.
        // Layers are anchored to the floor vertically (no vertical drift, so no black band opens under them when the camera rises),
        // stacked upwards in the Tower, and darkened/cooled so the walkable stone stands out from the backdrop.
        Transform[] roots = new Transform[2]; float[] widths = new float[2]; float[] rates = { .08f, .22f }; int[] orders = { -90, -70 };
        static readonly Color[] tints = { new Color(.42f, .47f, .6f), new Color(.55f, .6f, .72f) };
        Vector3 origin; float floorY;
        public void Build(string theme, float floor, float verticalRate)
        {
            foreach (var r in roots) if (r != null) Destroy(r.gameObject);
            origin = transform.position; floorY = floor;
            string[] names = { theme.ToLower() + "_layer_0_far", theme.ToLower() + "_layer_1_mid" };
            if (theme == "Tower" && Art.Has("tower_layer_1_mid_r5")) names[1] = "tower_layer_1_mid_r5";
            int stack = theme == "Tower" ? 3 : 1;
            for (int layer = 0; layer < 2; layer++)
            {
                var sprite = Art.Get(names[layer]); if (sprite == null) continue;
                float width = sprite.rect.width / sprite.pixelsPerUnit, height = sprite.rect.height / sprite.pixelsPerUnit; widths[layer] = width;
                var root = new GameObject("Parallax " + names[layer]).transform; root.SetParent(transform, false); roots[layer] = root;
                for (int k = 0; k < stack; k++) for (int i = -2; i <= 2; i++)
                {
                    var go = new GameObject("tile"); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(i * width, k * height, 10);
                    var r = go.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sortingOrder = orders[layer]; r.color = tints[layer];
                }
            }
        }
        // The layer roots are children of the camera, not of this component: without this, each level change left the previous
        // level's backdrop on the camera, so levels 2 and 3 showed two backdrops on top of each other.
        void OnDestroy() { foreach (var r in roots) if (r != null) Destroy(r.gameObject); }
        void LateUpdate()
        {
            for (int i = 0; i < 2; i++)
            {
                if (roots[i] == null) continue; var travel = transform.position - origin; float w = widths[i];
                float x = -Mathf.Repeat(travel.x * rates[i] + w * .5f, w) + w * .5f;
                roots[i].localPosition = new Vector3(x, floorY - transform.position.y, 0f);   // bottom edge stays on the floor line
            }
        }
    }
}

