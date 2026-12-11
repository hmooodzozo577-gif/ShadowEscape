using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace ShadowEscape
{
    // Drives the REAL game (GameFlow, menus, HUD) with scripted input and captures the screen. Modes:
    //   ui   : menu (EN/AR), settings, new game, HUD, pause. Not a playthrough.
    //   (the bot modes are added in Bot.cs)
    public sealed class PlaythroughHarness : MonoBehaviour
    {
        public string Mode = "ui"; public string OutDir = "Verification/Flow";
        readonly System.Collections.Generic.List<Texture2D> shots = new System.Collections.Generic.List<Texture2D>();
        readonly StringBuilder report = new StringBuilder();

        IEnumerator Start()
        {
            Time.captureFramerate = 50; Application.targetFrameRate = 50; Directory.CreateDirectory(OutDir); GameInput.Scripted = true;
            yield return new WaitForSecondsRealtime(1.5f);
            var flow = GameFlow.I; if (flow == null) { report.AppendLine("FAIL: GameFlow did not start"); Finish(); yield break; }
            flow.SkipStory = true;
            if (Mode == "ui")
            {
                yield return Shot("menu_en");
                Loc.SetArabic(true); yield return new WaitForSecondsRealtime(.3f); yield return Shot("menu_ar");
                flow.MenuUi.ShowSettings(flow.MenuUi.ShowMain); yield return new WaitForSecondsRealtime(.3f); yield return Shot("settings_ar");
                Loc.SetArabic(false); yield return new WaitForSecondsRealtime(.3f); yield return Shot("settings_en");
                foreach (var btn in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                {
                    var txt = btn.GetComponentInChildren<UnityEngine.UI.Text>(); if (txt == null || !txt.text.StartsWith("Music")) continue;
                    string before = txt.text; btn.onClick.Invoke(); report.AppendLine("settings click test: '" + before + "' -> '" + txt.text + "' (volume now " + Audio.MusicVolume + ")");
                }
                flow.MenuUi.ShowControls(flow.MenuUi.ShowMain); yield return new WaitForSecondsRealtime(.3f); yield return Shot("controls_en");
                Loc.SetArabic(true); flow.MenuUi.ShowControls(flow.MenuUi.ShowMain); yield return new WaitForSecondsRealtime(.3f); yield return Shot("controls_ar"); Loc.SetArabic(false);
                flow.MenuUi.ShowLoading("loading_card_tower", .62f); yield return new WaitForSecondsRealtime(.5f); yield return Shot("loading");
                flow.MenuUi.ShowComplete(); yield return new WaitForSecondsRealtime(.3f); yield return Shot("level_complete");
                flow.BeginNewGame(); yield return new WaitForSecondsRealtime(3.2f); yield return Shot("level_title_hud");
                yield return new WaitForSecondsRealtime(2.5f); yield return Shot("hud_gameplay");
                GameInput.ScriptPressPause(); yield return new WaitForSecondsRealtime(.5f); report.AppendLine("state after pause press: " + flow.State); yield return Shot("pause");
                Loc.SetArabic(true); yield return new WaitForSecondsRealtime(.3f); yield return Shot("pause_ar");
                GameInput.ScriptPressPause(); yield return new WaitForSecondsRealtime(.5f); report.AppendLine("state after second pause press: " + flow.State);
                Loc.SetArabic(false);
                var p = flow.Player; if (p != null) { p.TakeHit(5, p.transform.position + Vector3.left); } yield return new WaitForSecondsRealtime(3f); report.AppendLine("state after lethal hit: " + flow.State); yield return Shot("defeat");
            }
            else if (Mode == "checks")
            {
                // Rule checks on the real game. The fall test TELEPORTS the player below the kill line; Continue uses a save written by GameFlow.Save.
                flow.BeginNewGame(); yield return new WaitForSecondsRealtime(4f);
                var s = GameSession.Current; var p = flow.Player; int h0 = s.Hearts; var def = flow.Level.Def;
                p.transform.position = new Vector3(26f, def.KillY - 1f, 0f); yield return new WaitForSecondsRealtime(.6f);
                report.AppendLine("FALL (teleported below kill line): hearts " + h0 + " -> " + s.Hearts + "; player back at " + flow.Player.transform.position.ToString("F1") + " (start " + def.Start + "); state " + flow.State);
                s.Level = 1; s.Coins = 7; s.DungeonKey = true; s.Hearts = 2; s.HasCheckpoint = true; s.Checkpoint = new Vector2(40f, 0f); flow.Save();
                report.AppendLine("SAVE written: level 2, 7 coins, Dungeon Key, 2 hearts, checkpoint (40, 0)");
                flow.MenuUi.OnToMenu(); yield return new WaitForSecondsRealtime(2f);
                report.AppendLine("back at menu: state " + flow.State + ", scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                flow.MenuUi.OnContinue(); yield return new WaitForSecondsRealtime(4f);
                s = GameSession.Current;
                report.AppendLine("CONTINUE: state " + flow.State + ", scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + ", level " + (s.Level + 1) + ", coins " + s.Coins + ", Dungeon Key " + s.DungeonKey + ", hearts " + s.Hearts + ", player at " + (flow.Player != null ? flow.Player.transform.position.ToString("F1") : "none"));
            }
            else if (Mode.StartsWith("campaign")) yield return Campaign(flow);
            else if (Mode == "record")
            {
                // Gameplay video: the real game from the main menu to the end screen, played by the bot (injected input).
                // Frames at 25 fps (every 2nd frame of the fixed 50 fps clock) as JPG plus the game's own audio through AudioRenderer.
                OutDir = "Verification/Video"; if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true); Directory.CreateDirectory(OutDir + "/frames");
                Time.captureFramerate = 50; recording = true; StartCoroutine(VideoRecorder());
                yield return new WaitForSecondsRealtime(4f);
                Mode = "campaign"; yield return Campaign(flow); Mode = "record";
                for (int i = 0; i < 250; i++) yield return null;   // 5 s of the end screen
                recording = false; yield return null; Audio.Recorder = null;
                File.WriteAllText(OutDir + "/audio_events.txt", audioLog.ToString());
                report.AppendLine("VIDEO frames=" + videoFrame + " (25 fps) audio events=" + audioEvents + " startFrame=" + recordStartFrame);
            }
            else if (Mode.StartsWith("review")) { OutDir = "Verification/Review"; Directory.CreateDirectory(OutDir); StartCoroutine(Recorder(flow)); Mode = Mode.Replace("review", "campaign"); yield return Campaign(flow); FlushSheet(); Mode = "review"; }
            Finish();
        }

        // Gameplay video. AudioRenderer gives no samples in batch mode, so every sound start is logged (frame, kind, clip, gain, pitch)
        // and Tools/docs/make_video.py mixes the same WAV files at those frames.
        bool recording; int videoFrame, audioEvents, recordStartFrame = -1; readonly StringBuilder audioLog = new StringBuilder();
        void HookAudio()
        {
            Audio.Recorder = (kind, clip, gain, pitch) => { audioEvents++; audioLog.Append(Time.frameCount).Append('\t').Append(kind).Append('\t').Append(clip).Append('\t').Append(gain.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append('\t').Append(pitch.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append('\n'); };
        }
        IEnumerator VideoRecorder()
        {
            var rt = new RenderTexture(1280, 720, 24); var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); int tick = 0;
            recordStartFrame = Time.frameCount; audioLog.Append("#start\t").Append(recordStartFrame).Append('\n');
            while (recording)
            {
                yield return null;
                if ((tick++ & 1) != 0) continue;   // 50 fps clock -> 25 fps video
                var cam = Camera.main; if (cam == null) continue;
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); cam.targetTexture = null; RenderTexture.active = null;
                File.WriteAllBytes(OutDir + "/frames/f" + (videoFrame++).ToString("00000") + ".jpg", tex.EncodeToJPG(88));
            }
        }

        // Review mode: while the bot plays, grab a frame every 0.6 s (game time) into 4x3 contact sheets and log what every nearby enemy is animating.
        readonly System.Collections.Generic.List<Texture2D> sheetFrames = new System.Collections.Generic.List<Texture2D>(); int sheetIndex; readonly StringBuilder sheetLog = new StringBuilder();
        IEnumerator Recorder(GameFlow flow)
        {
            float next = 0f, nextLog = 0f;
            while (true)
            {
                yield return null;
                if (flow.State != GameFlow.Mode.Playing || flow.Player == null) continue;
                if (Time.time >= next)
                {
                    next = Time.time + .6f; var cam = Camera.main; if (cam == null) continue;
                    var rt = RenderTexture.GetTemporary(480, 270, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                    var t = new Texture2D(480, 270, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); t.Apply(); cam.targetTexture = null; RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
                    sheetFrames.Add(t); sheetLog.AppendLine("  frame " + (sheetFrames.Count - 1) + ": level " + (GameSession.Current.Level + 1) + " player " + flow.Player.transform.position.ToString("F1") + " clip=" + flow.Player.Rig.CurrentClip);
                    if (sheetFrames.Count == 12) FlushSheet();
                }
                if (Time.time >= nextLog)
                {
                    nextLog = Time.time + 1f; var pp = flow.Player.transform.position;
                    foreach (var e in EnemyBase.All)
                    {
                        if (e == null || Vector2.Distance(e.transform.position, pp) > 8f) continue;
                        var rb = e.GetComponent<Rigidbody2D>();
                        report.AppendLine("  ANIM " + e.name + " pos=" + e.transform.position.ToString("F1") + " vx=" + (rb != null ? rb.linearVelocity.x.ToString("F1") : "?") + " clip=" + (e.Rig != null ? e.Rig.CurrentClip + "@" + e.Rig.CurrentFrame.ToString("F1") : "none") + " dead=" + e.IsDead + " hp=" + e.Health + " scale=" + (e.Rig != null ? e.Rig.transform.lossyScale.ToString("F2") : "-"));
                    }
                }
            }
        }
        void FlushSheet()
        {
            if (sheetFrames.Count == 0) return;
            var sheet = new Texture2D(4 * 480, 3 * 270, TextureFormat.RGB24, false); var black = new Color[480 * 270];
            for (int i = 0; i < 12; i++) { int cx = i % 4, cy = 2 - i / 4; if (i < sheetFrames.Count) sheet.SetPixels(cx * 480, cy * 270, 480, 270, sheetFrames[i].GetPixels()); else sheet.SetPixels(cx * 480, cy * 270, 480, 270, black); }
            sheet.Apply(); string name = "sheet_" + sheetIndex.ToString("000") + ".png"; File.WriteAllBytes(Path.Combine(OutDir, name), sheet.EncodeToPNG());
            report.AppendLine("SHEET " + name); report.Append(sheetLog); sheetLog.Length = 0; sheetFrames.Clear(); sheetIndex++;
        }

        // Real flow: New Game -> Dungeon -> Courtyard -> Tower -> victory, played by the bot with injected input. Mode "campaign:N" starts at level N through
        // the normal level loader (a fixture: session items of earlier levels are granted), which is reported as such.
        IEnumerator Campaign(GameFlow flow)
        {
            int startLevel = Mode.Contains(":") ? int.Parse(Mode.Substring(Mode.IndexOf(':') + 1)) : 0;
            var s = GameSession.Current;
            if (startLevel == 0) flow.BeginNewGame();
            else
            {
                report.AppendLine("FIXTURE: starting at level " + startLevel + " through the loader with earlier items granted (not a full campaign)");
                s.Reset(); s.DungeonKey = true; if (startLevel >= 2) s.CourtyardKey = true; flow.StartCoroutine(flow.LoadLevel(startLevel, false));
            }
            var bot = new Bot(flow, report); float started = Time.unscaledTime; int deaths = 0, lastLevel = -1;
            int guard = 0;
            while (guard++ < 200000)
            {
                yield return null;
                if (flow.State == GameFlow.Mode.Victory) { report.AppendLine("RESULT: reached Victory screen. deaths=" + deaths + " coins=" + s.Coins + " hearts=" + s.Hearts + " elapsed(real)=" + (Time.unscaledTime - started).ToString("F0") + "s"); break; }
                if (flow.State == GameFlow.Mode.Defeat) { deaths++; report.AppendLine("death #" + deaths + " in level " + s.Level + " at x=" + (flow.Player != null ? flow.Player.transform.position.x.ToString("F1") : "?")); if (deaths > 12) { report.AppendLine("RESULT: giving up after too many deaths"); break; } flow.MenuUi.OnRetry(); bot.Failed = false; continue; }
                if (flow.State != GameFlow.Mode.Playing || flow.Player == null) continue;
                if (s.Level != lastLevel) { lastLevel = s.Level; report.AppendLine("level " + (s.Level + 1) + " loaded at " + (Time.unscaledTime - started).ToString("F0") + "s, player start " + flow.Player.transform.position.ToString("F1")); yield return new WaitForSecondsRealtime(.5f); }
                int lv = s.Level;
                yield return bot.PlayLevel(lv);
                if (bot.Failed) { report.AppendLine("BOT STOPPED: " + bot.FailReason + " (level " + (lv + 1) + ")"); if (flow.Player != null && !flow.Player.IsDead) { yield return Shot("fail_level" + (lv + 1)); break; } bot.Failed = false; }
                // wait for the level to change (exit door opens, loader runs)
                float wait = 0f; while (flow.State == GameFlow.Mode.Playing && s.Level == lv && flow.Player != null && !flow.Player.IsDead && wait < 6f) { wait += Time.deltaTime; yield return null; }
            }
            report.AppendLine("final state=" + flow.State + " level=" + (s.Level + 1) + " deaths=" + deaths + " hearts=" + s.Hearts + " coins=" + s.Coins + " keys: D=" + s.DungeonKey + " C=" + s.CourtyardKey + " T=" + s.TowerSeal);
        }

        void Awake() { UiKit.UseCameraCanvas = true; DontDestroyOnLoad(gameObject); if (Mode == "record") HookAudio(); }   // the game now changes Unity scenes

        IEnumerator Shot(string label)
        {
            yield return null;
            var cam = Camera.main; if (cam == null) { report.AppendLine("no main camera for " + label); yield break; }
            var rt = RenderTexture.GetTemporary(1280, 720, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply(); cam.targetTexture = null; RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
            shots.Add(t); File.WriteAllBytes(Path.Combine(OutDir, label + ".png"), t.EncodeToPNG()); report.AppendLine("shot " + label + " " + t.width + "x" + t.height);
        }
        void Finish()
        {
            File.WriteAllText(Path.Combine(OutDir, Mode.Replace(":", "_") + "-report.txt"), report.ToString()); Debug.Log("PLAYTHROUGH_DONE\n" + report);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit(0);
#endif
        }
    }
}
