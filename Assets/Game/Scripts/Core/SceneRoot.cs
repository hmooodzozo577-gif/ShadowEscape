using UnityEngine;

namespace ShadowEscape
{
    // Marks what a Unity scene is for. The game has five interconnected scenes:
    // MainMenu -> Level01_Dungeon -> Level02_Courtyard -> Level03_Tower -> EndScreen (and back to MainMenu).
    // GameFlow (persistent across scenes) loads them with SceneManager and builds each level's content after the load.
    public sealed class SceneRoot : MonoBehaviour
    {
        public string Role = "menu";   // "menu", "level" or "end"
        public int LevelIndex = -1;    // 0..2 for the level scenes
    }
}
