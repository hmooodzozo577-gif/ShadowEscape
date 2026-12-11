using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShadowEscape.EditorTools
{
    // Project-level configuration (layers, player settings) and import rules for game art. Run: -executeMethod ShadowEscape.EditorTools.ProjectSetup.Run
    public static class ProjectSetup
    {
        public static void Run()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            string[] names = { "Ground", "Player", "Enemy", "Trigger" };
            for (int i = 0; i < names.Length; i++) layers.GetArrayElementAtIndex(8 + i).stringValue = names[i];
            tags.ApplyModifiedProperties();
            PlayerSettings.productName = "Shadow Escape";
            PlayerSettings.companyName = "Mohammed Ziyad";
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            Physics2D.gravity = new Vector2(0, -26.487f);
            EnsurePrefabs(); EnsureScenes();
            Debug.Log("PROJECT_SETUP_DONE");
        }

        // The five interconnected game scenes (in Build Settings order). Each holds a SceneRoot; GameFlow loads them with SceneManager.
        public static readonly string[] GameScenes = { "MainMenu", "Level01_Dungeon", "Level02_Courtyard", "Level03_Tower", "EndScreen" };
        public static void EnsureScenes()
        {
            Directory.CreateDirectory("Assets/Game/Scenes");
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            for (int i = 0; i < GameScenes.Length; i++)
            {
                string path = "Assets/Game/Scenes/" + GameScenes[i] + ".unity";
                if (!File.Exists(path))
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    var root = new GameObject("SceneRoot").AddComponent<SceneRoot>();
                    root.Role = i == 0 ? "menu" : i == 4 ? "end" : "level"; root.LevelIndex = i >= 1 && i <= 3 ? i - 1 : -1;
                    EditorSceneManager.SaveScene(scene, path);
                }
                list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
            if (File.Exists("Assets/Game/Scenes/Main.unity")) AssetDatabase.DeleteAsset("Assets/Game/Scenes/Main.unity");
        }

        // PF_ prefabs (naming rule from the design report). Actors carry their controller and a Rig child; the controllers add colliders at runtime.
        public static void EnsurePrefabs()
        {
            Directory.CreateDirectory("Assets/Game/Resources/Prefabs");
            void Save(GameObject go, string name) { PrefabUtility.SaveAsPrefabAsset(go, "Assets/Game/Resources/Prefabs/" + name + ".prefab"); Object.DestroyImmediate(go); }
            { var go = new GameObject("Player"); go.AddComponent<Rigidbody2D>(); var pc = go.AddComponent<PlayerController>(); pc.Rig = Enemies.AddRig(go, "Wanderer", Enemies.PlayerBase); Save(go, "PF_Player"); }
            { var go = new GameObject("ShadowGuard"); go.AddComponent<Rigidbody2D>(); var ai = go.AddComponent<GuardAI>(); ai.Rig = Enemies.AddRig(go, "Guard", Enemies.EnemyBase); Save(go, "PF_ShadowGuard"); }
            { var go = new GameObject("ShadowArcher"); go.AddComponent<Rigidbody2D>(); var ai = go.AddComponent<ArcherAI>(); ai.Rig = Enemies.AddRig(go, "Archer", Enemies.EnemyBase); Save(go, "PF_ShadowArcher"); }
            { var go = new GameObject("WraithBat"); go.AddComponent<BatAI>(); Save(go, "PF_WraithBat"); }
            { var go = new GameObject("CastleGuardian"); go.AddComponent<Rigidbody2D>(); var ai = go.AddComponent<BossAI>(); ai.Rig = Enemies.AddRig(go, "Guardian", Enemies.EnemyBase, .74f); Save(go, "PF_CastleGuardian"); }
            {
                var go = new GameObject("Coin"); var t = go.AddComponent<CircleCollider2D>(); t.isTrigger = true; t.radius = .3f; t.offset = new Vector2(0f, .25f);
                go.AddComponent<SpriteRenderer>().sortingOrder = 30; var a = go.AddComponent<AnimSprite>(); a.Sheet = "coin"; a.Fps = 12f; go.AddComponent<Pickup>().What = Pickup.Kind.Coin;
                var g = new GameObject("glint"); g.transform.SetParent(go.transform, false); g.AddComponent<SpriteRenderer>().sortingOrder = 31; var ga = g.AddComponent<AnimSprite>(); ga.Sheet = "glint_coin"; ga.Additive = true;
                Save(go, "PF_Coin");
            }
            AssetDatabase.SaveAssets();
        }

        // Level views: -executeMethod ShadowEscape.EditorTools.ProjectSetup.LevelShots (reads Logs/level.args: "<id> <mode> <x,x,x>")
        public static void LevelShots()
        {
            Run();
            var args = System.IO.File.ReadAllText("Logs/level.args").Trim().Split(' ');
            Directory.CreateDirectory("Assets/Game/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("LevelHarness"); var h = go.AddComponent<LevelHarness>(); h.LevelId = args[0]; h.Mode = args[1];
            var spots = new System.Collections.Generic.List<float>(); if (args.Length > 2) foreach (var s in args[2].Split(',')) spots.Add(float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)); h.Spots = spots.ToArray();
            EditorSceneManager.SaveScene(scene, "Assets/Game/Scenes/LevelHarness.unity");
            EditorApplication.EnterPlaymode();
        }

        // Windows player: Builds/ShadowEscape/ShadowEscape.exe. The Main scene is empty; GameFlow starts itself (RuntimeInitializeOnLoadMethod).
        public static void BuildWindows()
        {
            Run();
            Directory.CreateDirectory("Assets/Game/Scenes");
            EnsureScenes();
            Directory.CreateDirectory("Builds/ShadowEscape");
            var opts = new BuildPlayerOptions { scenes = System.Array.ConvertAll(GameScenes, n => "Assets/Game/Scenes/" + n + ".unity"), locationPathName = "Builds/ShadowEscape/ShadowEscape.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None };
            var report = BuildPipeline.BuildPlayer(opts);
            File.WriteAllText("Logs/windows-build.txt", report.summary.result + " " + report.summary.totalSize + " bytes, errors=" + report.summary.totalErrors + ", warnings=" + report.summary.totalWarnings);
            Debug.Log("WINDOWS_BUILD " + report.summary.result);
        }

        // Real-game harness: -executeMethod ...ProjectSetup.Playthrough (reads Logs/play.args: "<mode>")
        public static void Playthrough()
        {
            Run();
            string mode = System.IO.File.ReadAllText("Logs/play.args").Trim();
            Directory.CreateDirectory("Assets/Game/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("PlaythroughHarness"); var h = go.AddComponent<PlaythroughHarness>(); h.Mode = mode;
            EditorSceneManager.SaveScene(scene, "Assets/Game/Scenes/Playthrough.unity");
            EditorApplication.EnterPlaymode();
        }

        // Builds the smoke scene (an empty scene with the harness) and enters play mode; the harness exits the editor when finished.
        public static void Smoke()
        {
            Run();
            Directory.CreateDirectory("Assets/Game/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Smoke"); go.AddComponent<SmokeHarness>();
            EditorSceneManager.SaveScene(scene, "Assets/Game/Scenes/Smoke.unity");
            EditorApplication.EnterPlaymode();
        }
    }

    // Uncompressed, clamped, bilinear art. Rig parts and sprite sheets must never be compressed (the pack is authored for exact pixels).
    public sealed class ArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Game/Resources/")) return;
            var imp = (TextureImporter)assetImporter;
            imp.textureType = TextureImporterType.Default; // sprites are cut at runtime (Art.cs) with the pivots from each asset's JSON
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.filterMode = FilterMode.Bilinear; imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed; imp.maxTextureSize = 8192; imp.npotScale = TextureImporterNPOTScale.None;
            imp.isReadable = false;
        }
    }
}

