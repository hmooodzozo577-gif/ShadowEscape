using ShadowEscape.Rig;
using UnityEngine;

namespace ShadowEscape
{
    // Spawns actors from their prefabs (Assets/Game/Resources/Prefabs/PF_*.prefab, made by ProjectSetup.EnsurePrefabs) and sets the
    // per-level values from the level data. Actors sort in bands: enemies 120+, player 200+, effects 300.
    public static class Enemies
    {
        public const int EnemyBase = 120, PlayerBase = 200, FxOrder = 300;
        public static readonly string[] PrefabNames = { "PF_Player", "PF_ShadowGuard", "PF_ShadowArcher", "PF_WraithBat", "PF_CastleGuardian", "PF_Coin" };

        static GameObject FromPrefab(string prefab, Transform parent, Vector3 position, string name)
        {
            var src = Resources.Load<GameObject>("Prefabs/" + prefab);
            if (src == null) { Debug.LogError("Missing prefab " + prefab + " (run ProjectSetup.EnsurePrefabs)"); return null; }
            var go = Object.Instantiate(src, position, Quaternion.identity, parent); go.name = name; return go;
        }

        public static GameObject Spawn(Transform parent, EnemySpawn e)
        {
            var pos = new Vector3(e.X, e.Y, 0f); string name = e.Type + " @" + e.X;
            switch (e.Type)
            {
                case "guard":
                    { var go = FromPrefab("PF_ShadowGuard", parent, pos, name); var ai = go.GetComponent<GuardAI>(); ai.PatrolLeft = e.Left; ai.PatrolRight = e.Right; ai.Facing = e.Facing; ai.Rig.Facing = e.Facing; return go; }
                case "archer":
                    { var go = FromPrefab("PF_ShadowArcher", parent, pos, name); var ai = go.GetComponent<ArcherAI>(); ai.Facing = e.Facing; ai.Rig.Facing = e.Facing; return go; }
                case "bat":
                    return FromPrefab("PF_WraithBat", parent, pos, name);
                case "boss":
                    { var go = FromPrefab("PF_CastleGuardian", parent, pos, name); var ai = go.GetComponent<BossAI>(); ai.BossLeft = e.Left; ai.BossRight = e.Right; ai.Facing = e.Facing; ai.Rig.Facing = e.Facing; return go; }
            }
            Debug.LogWarning("Unknown enemy type " + e.Type); return null;
        }

        public static GameObject SpawnPlayer(Vector2 position) { return FromPrefab("PF_Player", null, position, "Player"); }
        public static GameObject SpawnCoin(Transform parent, Vector2 position) { return FromPrefab("PF_Coin", parent, position, "Coin"); }

#if UNITY_EDITOR
        // Used by the editor tool that writes the prefab assets: the same construction the game used before prefabs existed.
        public static RigView AddRig(GameObject go, string character, int sortingBase, float armScale = 1f)
        {
            var rg = new GameObject("Rig"); rg.transform.SetParent(go.transform, false);
            var rig = rg.AddComponent<RigView>(); rig.Character = character; rig.SortingBase = sortingBase; rig.ArmScale = armScale; return rig;
        }
#endif
    }
}
