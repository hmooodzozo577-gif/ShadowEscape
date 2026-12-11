using System.Collections.Generic;
using UnityEngine;

namespace ShadowEscape
{
    // Plain data describing a level. Geometry (colliders) comes only from these numbers, never from art pixels.
    // Coordinates: x right, y up, floor tops measured in world units; the player stands with feet at y.
    public sealed class EnemySpawn { public string Type; public float X, Y, Left, Right; public int Facing = -1; }
    public sealed class PropDef { public string Name; public float X, Y; public int Order = -20; public float Scale = 1f; public bool Flip; public string Flame; }
    public sealed class LevelDef
    {
        public string Id, Theme, DisplayKey, Music;
        public Vector2 Start; public Rect Bounds; public float KillY = -9f, FloorY = 0f;
        public readonly List<float[]> Ground = new List<float[]>();     // x0, x1, top, depth
        public readonly List<float[]> Ledges = new List<float[]>();     // x0, x1, top (one-way)
        public readonly List<float[]> Platforms = new List<float[]>();  // ax, ay(top), bx, by(top), width
        public readonly List<float[]> Spikes = new List<float[]>();     // x, y, width
        public readonly List<Vector2> Coins = new List<Vector2>(), Checkpoints = new List<Vector2>();
        public readonly List<EnemySpawn> Enemies = new List<EnemySpawn>();
        public readonly List<PropDef> Props = new List<PropDef>();
        public bool HasKey; public Vector2 KeyPos; public Pickup.Kind KeyKind;
        public bool HasLever; public Vector2 LeverPos, BarsPos; public float BarsHeight = 4f;
        public bool HasBoss; public Vector2 BossPos; public float BossLeft, BossRight;
        public Vector2 ExitPos; public string ExitRequires = ""; // "dungeon", "courtyard", "all"
        public float VerticalParallax = -1f;

        public LevelDef G(float x0, float x1, float top, float depth = 4f) { Ground.Add(new[] { x0, x1, top, depth }); return this; }
        public LevelDef Ledge(float x0, float x1, float top) { Ledges.Add(new[] { x0, x1, top }); return this; }
        public LevelDef Platform(float ax, float ay, float bx, float by, float width = 4.4f) { Platforms.Add(new[] { ax, ay, bx, by, width }); return this; }
        public LevelDef Spike(float x, float y, float width = 1f) { Spikes.Add(new[] { x, y, width }); return this; }
        public LevelDef Coin(float x, float y) { Coins.Add(new Vector2(x, y)); return this; }
        public LevelDef Check(float x, float y) { Checkpoints.Add(new Vector2(x, y)); return this; }
        public LevelDef Enemy(string type, float x, float y, float left = 0f, float right = 0f, int facing = -1) { Enemies.Add(new EnemySpawn { Type = type, X = x, Y = y, Left = left, Right = right, Facing = facing }); return this; }
        public LevelDef Prop(string name, float x, float y, int order = -20, string flame = null, float scale = 1f) { Props.Add(new PropDef { Name = name, X = x, Y = y, Order = order, Flame = flame, Scale = scale }); return this; }
    }
}
