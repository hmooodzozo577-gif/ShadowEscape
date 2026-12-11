using UnityEngine;

namespace ShadowEscape
{
    // Collectible: coin (10 points), the dungeon/courtyard key, the tower seal.
    public sealed class Pickup : MonoBehaviour
    {
        public enum Kind { Coin, DungeonKey, CourtyardKey, TowerSeal }
        public Kind What; bool taken;
        void OnTriggerEnter2D(Collider2D other)
        {
            if (taken || other.GetComponentInParent<PlayerController>() == null) return;
            taken = true; var s = GameSession.Current;
            switch (What) { case Kind.Coin: s.Coins++; break; case Kind.DungeonKey: s.DungeonKey = true; break; case Kind.CourtyardKey: s.CourtyardKey = true; break; case Kind.TowerSeal: s.TowerSeal = true; break; }
            s.Notify();
            Fx.Spawn(What == Kind.Coin ? "fx_coin_pickup" : "fx_key_pickup", transform.position, 1, 1f);
            Audio.Play(What == Kind.Coin ? "Coin" : "Key");
            Destroy(gameObject);
        }
    }
}
