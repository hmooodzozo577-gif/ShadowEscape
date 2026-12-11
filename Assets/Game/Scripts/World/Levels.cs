using UnityEngine;

namespace ShadowEscape
{
    // Level data. The numbers follow the routes verified in the previous builds (Reference/LEVEL_ROUTES.md), re-expressed for the new code.
    // Jump budget for the 0.65 x 1.5 body: walk jump 2.5 u, run jump 4.3 u, apex 2.6 u, air dash +2.5 u.
    public static class Levels
    {
        public static LevelDef ById(string id)
        {
            switch (id) { case "dungeon": return Dungeon(); case "courtyard": return Courtyard(); case "tower": return Tower(); }
            Debug.LogError("Unknown level " + id); return Dungeon();
        }

        // Ruined courtyard: wider pits, a lever at x=43 that raises the bars at x=58, the courtyard key behind them, exit at x=109.
        public static LevelDef Courtyard()
        {
            var d = new LevelDef { Id = "courtyard", Theme = "Courtyard", DisplayKey = "level.courtyard", Music = "Courtyard", Start = new Vector2(2f, .05f), Bounds = new Rect(-1f, -6f, 117f, 18f) };
            d.G(-3f, 18f, 0f).G(26f, 72f, 0f).G(82f, 116f, 0f).G(-3f, -1f, 12f, 20f).G(102f, 106f, 1.04f, 1.04f);
            d.Platform(20.3f, 0f, 23.7f, 0f).Platform(74.3f, 0f, 79.7f, 0f, 4.6f);
            d.Spike(33f, 0f).Spike(34f, 0f).Spike(90f, 0f).Spike(91f, 0f).Spike(96f, 0f);
            d.Check(16f, 0f).Check(40f, 0f).Check(70f, 0f).Check(86f, 0f);
            d.HasLever = true; d.LeverPos = new Vector2(43f, 0f); d.BarsPos = new Vector2(58f, 0f); d.BarsHeight = 4f;
            d.HasKey = true; d.KeyKind = Pickup.Kind.CourtyardKey; d.KeyPos = new Vector2(62f, .75f);
            d.ExitPos = new Vector2(109f, 0f); d.ExitRequires = "courtyard";
            foreach (var c in new[] { new Vector2(6f, 1.1f), new Vector2(9f, 1.1f), new Vector2(13f, 1.1f), new Vector2(22f, 1.2f), new Vector2(29f, 1.1f), new Vector2(36f, 1.1f), new Vector2(46f, 1.1f), new Vector2(52f, 1.1f), new Vector2(64f, 1.1f), new Vector2(68f, 1.1f), new Vector2(77f, 1.2f), new Vector2(86f, 1.1f), new Vector2(94f, 1.1f), new Vector2(98f, 1.1f), new Vector2(104f, 2.3f) }) d.Coins.Add(c);
            d.Enemy("guard", 10f, 0f, 5f, 16f).Enemy("guard", 32f, 0f, 28f, 41f).Enemy("guard", 50f, 0f, 45f, 56f).Enemy("bat", 46f, 3.4f).Enemy("guard", 88f, 0f, 84f, 96f).Enemy("archer", 104.2f, 1.04f, 0f, 0f, -1).Enemy("guard", 99f, 0f, 96.5f, 101f);
            foreach (var x in new[] { 4f, 29f, 47f, 66f, 85f, 100f }) d.Prop("courtyard_dead_tree_v" + (1 + (int)(x % 3)), x, 0f, -25);
            foreach (var x in new[] { 12f, 38f, 54f, 74.2f, 93f, 112f }) d.Prop("courtyard_fence_post_v" + (1 + (int)(x % 3)), x, 0f, -12);
            foreach (var x in new[] { 7f, 20f, 35f, 49f, 69f, 88f, 108f }) d.Prop("courtyard_grass_tuft_v" + (1 + (int)(x % 3)), x, 0f, 6);
            d.Prop("courtyard_fallen_column", 27.5f, 0f, -10).Prop("statue_v1", 18f, 0f, -22).Prop("statue_v2", 61f, 0f, -22).Prop("crate_v1", 56.5f, 0f, -8);
            foreach (var x in new[] { 15f, 45f, 83f, 107f }) d.Prop("wall_torch_bracket_v2", x, 2.4f, -15, "flame_wall_torch");
            return d;
        }

        // Guardian Tower: climb the one-way ledges, take the seal from the side spur, cross the bridge and fight the Castle Guardian.
        public static LevelDef Tower()
        {
            var d = new LevelDef { Id = "tower", Theme = "Tower", DisplayKey = "level.tower", Music = "Tower", Start = new Vector2(2f, .05f), Bounds = new Rect(-1f, -6f, 69f, 40f), VerticalParallax = .5f };
            d.G(-3f, 37f, 0f).G(-3f, -1f, 40f, 44f).G(36f, 68f, 23f, 23f).G(68f, 70f, 46f, 50f);
            // climbing ledges rise 1.8 u each (was 2.0: the first hops were too tight for a 2.6 u jump apex)
            for (int i = 0; i < 10; i++) d.Ledge(3f + 2.4f * i, 5f + 2.4f * i, 1.8f * (i + 1));
            d.Ledge(9f, 11.5f, 12f);                                 // side spur holding the seal (ledge 5 is at 10.8)
            d.Ledge(28.4f, 30.6f, 19.5f).Ledge(32.2f, 34.4f, 21.2f);  // bridge to the arena (top ledge 18.0, arena 23)
            d.Check(1.5f, 0f).Check(13.6f, 9f).Check(40.5f, 23f);   // arena checkpoint past the arena door (37.6), so a respawn is never inside the closed door
            d.HasKey = true; d.KeyKind = Pickup.Kind.TowerSeal; d.KeyPos = new Vector2(10.2f, 12.65f);
            d.ExitPos = new Vector2(62f, 23f); d.ExitRequires = "all";
            d.HasBoss = true; d.BossPos = new Vector2(52f, 23f); d.BossLeft = 39f; d.BossRight = 64f;
            d.Enemy("guard", 9f, 0f, 4f, 16f).Enemy("archer", 21f, 14.4f, 0f, 0f, -1).Enemy("bat", 16f, 13.5f).Enemy("guard", 22f, 0f, 18f, 30f).Enemy("boss", 52f, 23f, 39f, 64f);
            // coins sit 1 u above walkable tops (the old ones were inside the ledges)
            foreach (var c in new[] { new Vector2(6f, 1.1f), new Vector2(14f, 1.1f), new Vector2(6.4f, 4.6f), new Vector2(11.2f, 8.2f), new Vector2(16f, 11.8f), new Vector2(23.2f, 17.2f), new Vector2(25.6f, 19f), new Vector2(29.5f, 20.5f), new Vector2(33.3f, 22.2f), new Vector2(42f, 24.1f) }) d.Coins.Add(c);
            foreach (var y in new[] { 4f, 11f, 18f, 26f }) d.Prop("wall_torch_bracket_v1", -1.6f, y, -15, "flame_wall_torch");   // on the tower's left wall
            d.Prop("banner_v2", 69f, 26f, -16).Prop("candle_v1", 44f, 23f, -8).Prop("statue_v3", 40f, 23f, -22).Prop("statue_v1", 64.8f, 23f, -22).Prop("column_v1", 2f, 0f, -18).Prop("skull_v2", 6f, 0f, -8);
            return d;
        }
        public static LevelDef Dungeon()
        {
            var d = new LevelDef { Id = "dungeon", Theme = "Dungeon", DisplayKey = "level.dungeon", Music = "Dungeon", Start = new Vector2(2f, .05f), Bounds = new Rect(-1f, -6f, 91f, 18f) };
            d.G(-3f, 22f, 0f).G(30f, 58f, 0f).G(66f, 91f, 0f);
            d.G(-3f, -1f, 12f, 20f);                       // left wall
            d.G(44f, 46f, 1f, 1f).G(48f, 50f, 2f, 2f).G(52f, 56f, 3f, 3f); // stepped blocks up to the key ledge
            d.Platform(24.4f, 0f, 27.6f, 0f).Platform(60.4f, 0f, 63.6f, 0f);
            d.Spike(38.5f, 0f).Spike(39.5f, 0f).Spike(72f, 0f).Spike(73f, 0f);
            d.Check(20f, 0f).Check(34f, 0f).Check(68f, 0f);
            d.HasKey = true; d.KeyKind = Pickup.Kind.DungeonKey; d.KeyPos = new Vector2(53.6f, 3.65f);
            d.ExitPos = new Vector2(86f, 0f); d.ExitRequires = "dungeon";
            foreach (var c in new[] { new Vector2(6f, 1.1f), new Vector2(8f, 1.1f), new Vector2(10f, 1.1f), new Vector2(15f, 1.1f), new Vector2(26f, 1.2f), new Vector2(32f, 1.1f), new Vector2(39f, 2.1f), new Vector2(45f, 2.1f), new Vector2(49f, 3.1f), new Vector2(62f, 1.2f), new Vector2(70f, 1.1f), new Vector2(76f, 1.1f), new Vector2(80f, 1.1f) }) d.Coins.Add(c);
            d.Enemy("guard", 14f, 0f, 8f, 20f).Enemy("guard", 36f, 0f, 31f, 42f).Enemy("archer", 55.2f, 3f, 52.5f, 56f, -1).Enemy("guard", 72f, 0f, 68f, 80f);
            // decoration (standing on the floor or hung on the back wall)
            foreach (var x in new[] { 6f, 18f, 34f, 47f, 70f, 82f }) d.Prop("wall_torch_bracket_v1", x, 2.3f, -15, "flame_wall_torch");
            d.Prop("banner_v1", 12f, 2.6f, -16).Prop("banner_v2", 42f, 2.6f, -16).Prop("banner_v3", 76f, 2.6f, -16);
            d.Prop("column_v1", 3f, 0f, -18).Prop("column_v2", 56.8f, 0f, -18);
            d.Prop("crate_v1", 10f, 0f, -8).Prop("crate_v2", 11.2f, 0f, -8).Prop("skull_v1", 17f, 0f, -8).Prop("candle_v1", 41.5f, 0f, -8).Prop("rubble_v1", 33f, 0f, -8).Prop("crate_v3", 69f, 0f, -8);
            return d;
        }
    }
}
