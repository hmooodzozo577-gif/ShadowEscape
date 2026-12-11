using System;
using UnityEngine;

namespace ShadowEscape
{
    // Run state that survives respawns and is saved: hearts, coins, the three required items, checkpoint.
    public sealed class GameSession
    {
        public const int MaxHearts = 3;
        public static GameSession Current = new GameSession();

        public int Hearts = MaxHearts, Coins, Level;
        public bool DungeonKey, CourtyardKey, TowerSeal, LeverPulled;
        public Vector2 Checkpoint; public bool HasCheckpoint;
        public bool Lost;
        public int Score { get { return Coins * 10; } }
        public event Action Changed;

        public void Notify() { if (Changed != null) Changed(); }
        public void Reset() { Hearts = MaxHearts; Coins = 0; Level = 0; DungeonKey = CourtyardKey = TowerSeal = LeverPulled = false; HasCheckpoint = false; Lost = false; Notify(); }
        public void FullHeal() { Hearts = MaxHearts; Lost = false; Notify(); }
        public int KeyCount { get { return (DungeonKey ? 1 : 0) + (CourtyardKey ? 1 : 0) + (TowerSeal ? 1 : 0); } }
    }
}
