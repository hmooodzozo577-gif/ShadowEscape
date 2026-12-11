using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShadowEscape
{
    [Serializable] public sealed class SaveData { public int level; public int coins, hearts; public bool dungeonKey, courtyardKey, towerSeal, lever, hasCheckpoint; public float cx, cy; }

    // Game state machine: menu, story stills, loading, playing, pause, defeat, victory. Owns the camera, level, player, HUD and menus.
    public sealed class GameFlow : MonoBehaviour
    {
        public enum Mode { Menu, Story, Loading, Playing, Paused, Defeat, Victory }
        public static GameFlow I { get; private set; }
        public Mode State { get; private set; }
        public static readonly string[] Ids = { "dungeon", "courtyard", "tower" };
        public LevelRoot Level { get; private set; } public PlayerController Player { get; private set; }
        Camera cam; CameraRig camRig; Hud hud; Menus menus; float deadSince = -1f; bool bossMusic; Coroutine bossRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isPlaying) return;
            if (FindFirstObjectByType<SmokeHarness>() != null || FindFirstObjectByType<LevelHarness>() != null) return;
            if (I != null) return;
            var go = new GameObject("GameFlow"); DontDestroyOnLoad(go); go.AddComponent<GameFlow>();
        }

        void Awake()
        {
            I = this; Loc.Init(); Application.targetFrameRate = 120; QualitySettings.vSyncCount = 1;
#if !UNITY_EDITOR
            // fill the whole screen at the desktop resolution (a fixed 1920x1080 window can overflow a smaller or scaled display)
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
#endif
            var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera"; DontDestroyOnLoad(cgo); cam = cgo.AddComponent<Camera>(); camRig = cgo.AddComponent<CameraRig>(); cgo.AddComponent<AudioListener>();
            hud = Hud.Create(); hud.SetVisible(false);
            menus = Menus.Create();
            menus.HasSave = () => PlayerPrefs.HasKey("save");
            menus.OnNew = () => StartCoroutine(NewGame()); menus.OnContinue = () => StartCoroutine(ContinueGame());
            menus.OnQuit = Quit; menus.OnResume = () => SetPaused(false); menus.OnRetry = Retry; menus.OnToMenu = () => StartCoroutine(ToMenu()); menus.OnAgain = () => StartCoroutine(ToMenu());
            StartCoroutine(ToMenu());
        }

        void Quit()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- flows
        public static readonly string[] LevelScenes = { "Level01_Dungeon", "Level02_Courtyard", "Level03_Tower" };
        public const string MenuScene = "MainMenu", EndScene = "EndScreen";
        static IEnumerator LoadScene(string name)
        {
            if (SceneManager.GetActiveScene().name == name) yield break;
            var op = SceneManager.LoadSceneAsync(name); while (op != null && !op.isDone) yield return null;
        }

        IEnumerator ToMenu()
        {
            Time.timeScale = 1f; ClearLevel(); yield return LoadScene(MenuScene); hud.SetVisible(false); State = Mode.Menu; menus.ShowMain(); Audio.Music("Menu"); Audio.Ambience(null); cam.transform.position = new Vector3(0, 0, -10f);
            yield break;
        }
        IEnumerator NewGame()
        {
            // the intro stills were removed at the user's request: New Game goes straight to the first loading card
            GameSession.Current.Reset(); PlayerPrefs.DeleteKey("save");
            yield return LoadLevel(0, false);
        }
        IEnumerator ContinueGame()
        {
            var json = PlayerPrefs.GetString("save", ""); if (string.IsNullOrEmpty(json)) yield break;
            var d = JsonUtility.FromJson<SaveData>(json); var s = GameSession.Current; s.Reset();
            s.Level = d.level; s.Coins = d.coins; s.Hearts = Mathf.Max(1, d.hearts); s.DungeonKey = d.dungeonKey; s.CourtyardKey = d.courtyardKey; s.TowerSeal = d.towerSeal; s.LeverPulled = d.lever; s.HasCheckpoint = d.hasCheckpoint; s.Checkpoint = new Vector2(d.cx, d.cy);
            yield return LoadLevel(d.level, true);
        }
        public void Save()
        {
            var s = GameSession.Current; var d = new SaveData { level = s.Level, coins = s.Coins, hearts = s.Hearts, dungeonKey = s.DungeonKey, courtyardKey = s.CourtyardKey, towerSeal = s.TowerSeal, lever = s.LeverPulled, hasCheckpoint = s.HasCheckpoint, cx = s.Checkpoint.x, cy = s.Checkpoint.y };
            PlayerPrefs.SetString("save", JsonUtility.ToJson(d)); PlayerPrefs.Save();
        }

        void ClearLevel()
        {
            if (Level != null) Destroy(Level.gameObject); if (Player != null) Destroy(Player.gameObject);
            foreach (var e in new System.Collections.Generic.List<EnemyBase>(EnemyBase.All)) if (e != null) Destroy(e.gameObject);
            Level = null; Player = null; bossMusic = false;
            var par = cam.GetComponent<Parallax>(); if (par != null) Destroy(par);
        }

        public IEnumerator LoadLevel(int index, bool fromSave)
        {
            State = Mode.Loading; Time.timeScale = 1f; ClearLevel(); hud.SetVisible(false);
            string[] cards = { "loading_card_dungeon", "loading_card_courtyard", "loading_card_tower" };
            var s = GameSession.Current;
            if (!fromSave) { s.Level = index; s.HasCheckpoint = false; s.LeverPulled = false; s.Hearts = GameSession.MaxHearts; s.Lost = false; s.Notify(); }
            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime) { menus.ShowLoading(cards[index], Mathf.Clamp01(t / 1.0f)); yield return null; }
            yield return LoadScene(LevelScenes[index]);   // each level is its own Unity scene; its content is built into it below
            var def = Levels.ById(Ids[index]);
            var par = cam.GetComponent<Parallax>(); if (par != null) Destroy(par);
            cam.transform.position = new Vector3(def.Start.x + 5f, def.Start.y + 1.6f, -10f);
            Level = LevelBuilder.Build(def, OnLevelComplete);
            Vector2 spawn = s.HasCheckpoint ? s.Checkpoint : def.Start;
            var pgo = Enemies.SpawnPlayer(spawn + Vector2.up * .05f); Player = pgo.GetComponent<PlayerController>(); Level.Player = Player;
            Player.Sound += OnPlayerSound; Player.Rig.ClipEvent += OnRigEvent;
            camRig.Target = pgo.transform; camRig.Bounds = def.Bounds; camRig.Snap();
            var boss = BossAI.Current; if (boss != null) { boss.Engaging += OnBossEngaged; boss.Defeated += OnBossDefeated; }
            menus.Hide(); hud.SetVisible(true); hud.ShowTitle("level.number." + (index + 1), def.DisplayKey);
            Audio.Music(def.Music); Audio.Ambience(def.Theme); Audio.StepSurface = def.Theme == "Courtyard" ? "Grass" : "Stone"; deadSince = -1f; State = Mode.Playing; Save();
        }

        void OnLevelComplete()
        {
            int next = GameSession.Current.Level + 1;
            if (next >= Ids.Length) { StartCoroutine(Victory()); return; }
            StartCoroutine(CompleteThenLoad(next));
        }
        IEnumerator CompleteThenLoad(int next)
        {
            State = Mode.Loading; Audio.Play("Victory"); hud.SetVisible(false); menus.ShowComplete();   // Round 7 banner
            yield return new WaitForSecondsRealtime(1.8f);
            yield return LoadLevel(next, false);
        }
        IEnumerator Victory()
        {
            State = Mode.Victory; Audio.Music("Victory", false); hud.SetVisible(false); PlayerPrefs.DeleteKey("save");
            ClearLevel(); yield return LoadScene(EndScene);
            menus.ShowVictory(); yield return new WaitForSecondsRealtime(2.4f); Audio.Music("Outro");
        }

        // ---------------------------------------------------------------- per frame
        void Update()
        {
            GameInput.Tick();
            if (GameInput.PausePressed)
            {
                GameInput.ClearPause();
                if (State == Mode.Playing) SetPaused(true);
                else if (State == Mode.Paused) { if (menus.InSubmenu) menus.Back(); else SetPaused(false); }
                else if (State == Mode.Menu && menus.InSubmenu) menus.Back();
            }
            if (State != Mode.Playing || Player == null) return;
            var def = Level.Def;
            if (!Player.IsDead && Player.transform.position.y < def.KillY) FallRespawn();
            if (Player.IsDead)
            {
                if (deadSince < 0f) deadSince = Time.unscaledTime;
                if (Time.unscaledTime - deadSince > 2.0f) { State = Mode.Defeat; menus.ShowDefeat(); Audio.Music("Death", false); }
            }
        }
        void LateUpdate() { GameInput.ClearInteract(); }
        public bool SkipStory; public Menus MenuUi { get { return menus; } }
        public void BeginNewGame() { StartCoroutine(NewGame()); }

        void SetPaused(bool paused)
        {
            if (paused) { State = Mode.Paused; Time.timeScale = 0f; menus.ShowPause(); }
            else { State = Mode.Playing; Time.timeScale = 1f; menus.Hide(); }
        }
        void FallRespawn()
        {
            var s = GameSession.Current; s.Hearts = Mathf.Max(0, s.Hearts - 1); s.Notify(); Hud.Flash(); Audio.Play("Hurt");
            if (s.Hearts <= 0) { Player.Die(); return; }
            Player.Respawn((s.HasCheckpoint ? s.Checkpoint : Level.Def.Start) + Vector2.up * .05f); camRig.Snap();
        }
        void Retry()
        {
            var s = GameSession.Current; s.FullHeal(); Player.Respawn((s.HasCheckpoint ? s.Checkpoint : Level.Def.Start) + Vector2.up * .05f); camRig.Snap();
            menus.Hide(); State = Mode.Playing; deadSince = -1f; Audio.Music(Level.Def.Music);
        }

        // ---------------------------------------------------------------- hooks
        void OnPlayerSound(string id)
        {
            switch (id)
            {
                case "Jump": Audio.Play("Jump"); Audio.Play("JumpVoice", .06f, .5f); break;
                case "Land": Audio.Play("Land"); break;
                case "Sword": Audio.Play("Sword" + (Player.ComboStep > 0 ? (Player.ComboStep + 1).ToString() : "1")); Audio.Play("AttackVoice", .08f, .6f); break;
                case "Hurt": Audio.Play("Hurt"); Hud.Flash(); break;
                case "Dash": Audio.Play("Dash"); break;
                case "Death": Audio.Play("Death"); Audio.Play("DeathVoice"); Hud.Flash(); break;
            }
        }
        void OnRigEvent(string name) { if (name == "footstep") Audio.Play("Step", .08f); }
        void OnBossEngaged() { if (bossRoutine != null) StopCoroutine(bossRoutine); bossRoutine = StartCoroutine(BossMusic()); }
        IEnumerator BossMusic()
        {
            bossMusic = true; Audio.Music("BossIntro", false); yield return new WaitForSecondsRealtime(Audio.ClipLength("Music_BossIntro"));
            if (bossMusic) Audio.Music("BossLoop");
            var boss = BossAI.Current; while (boss != null && !boss.IsDead && !boss.Phase2) yield return null;
            if (boss != null && !boss.IsDead && bossMusic) Audio.Music("BossLoop_phase2");
        }
        void OnBossDefeated() { bossMusic = false; if (bossRoutine != null) StopCoroutine(bossRoutine); Audio.Music("Victory", false); }
    }
}
