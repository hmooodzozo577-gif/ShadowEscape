using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace ShadowEscape
{
    // Builds a level and captures views at chosen x positions. THE PLAYER IS TELEPORTED for these shots: they show what the art and layout look like,
    // they are not a playthrough. Mode "bot" lets a greedy input bot try to run the level with real physics (still injected input).
    public sealed class LevelHarness : MonoBehaviour
    {
        public string LevelId = "dungeon"; public string Mode = "shots"; public string OutDir = "Verification/Levels"; public float[] Spots;
        readonly System.Collections.Generic.List<Texture2D> shots = new System.Collections.Generic.List<Texture2D>();
        readonly StringBuilder report = new StringBuilder();
        Camera cam; PlayerController player; LevelRoot level; const int W = 960, H = 540;

        IEnumerator Start()
        {
            Time.captureFramerate = 50; Application.targetFrameRate = 50; Directory.CreateDirectory(OutDir); GameInput.Scripted = true;
            GameSession.Current.Reset();
            var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera"; cam = cgo.AddComponent<Camera>(); var cr = cgo.AddComponent<CameraRig>();
            var def = Levels.ById(LevelId);
            level = LevelBuilder.Build(def, () => report.AppendLine("LEVEL_COMPLETE reached"));
            var pgo = Enemies.SpawnPlayer(def.Start); player = pgo.GetComponent<PlayerController>();
            cr.Target = pgo.transform; cr.Bounds = def.Bounds; cr.Snap();
            yield return new WaitForSecondsRealtime(.6f);
            if (Mode == "run")
            {
                // Close-up of the player's run: 24 frames every 0.04 s (a full 8-frame cycle at 20 fps is 0.4 s).
                cr.enabled = false; GameInput.ScriptMove = 1f; GameInput.ScriptRun = true;
                yield return new WaitForSeconds(.8f);
                for (int i = 0; i < 24; i++)
                {
                    cam.orthographicSize = 1.6f; cam.transform.position = new Vector3(player.transform.position.x, player.transform.position.y + .9f, -10f);
                    yield return new WaitForSeconds(.04f); Shot();
                    report.AppendLine("f" + i + " clip=" + player.Rig.CurrentClip + "@" + player.Rig.CurrentFrame.ToString("F2") + " vx=" + player.Velocity.x.ToString("F2") + " grounded=" + player.Grounded);
                }
                GameInput.ScriptMove = 0f;
            }
            else if (Mode == "lever")
            {
                Teleport(new Vector2(def.LeverPos.x - .2f, def.LeverPos.y + .05f)); yield return new WaitForSeconds(.5f);
                var lever = FindFirstObjectByType<Lever>(); var lc = lever.GetComponent<BoxCollider2D>();
                report.AppendLine("player " + player.transform.position.ToString("F2") + " lever trigger " + lc.bounds.ToString() + " overlaps=" + lc.bounds.Contains(player.transform.position + Vector3.up * .5f));
                GameInput.ScriptPressInteract(); yield return new WaitForSeconds(1f);
                report.AppendLine("after E: LeverPulled=" + GameSession.Current.LeverPulled + " bars solid=" + (level.Bars != null && level.Bars.GetComponent<BoxCollider2D>().enabled));
            }
            else if (Mode == "audit")
            {
                // Static layout audit (no play): coins, standing props, spikes against enemy patrols.
                foreach (var c in def.Coins)
                {
                    var inside = Physics2D.OverlapCircle(c + new Vector2(0f, .25f), .28f, Layers.GroundMask);
                    var below = Physics2D.Raycast(c + new Vector2(0f, .1f), Vector2.down, 20f, Layers.GroundMask);
                    var above = Physics2D.Raycast(c + new Vector2(0f, .5f), Vector2.up, 1.2f, Layers.GroundMask);
                    float h = below.collider != null ? c.y - below.point.y : 99f;
                    string issue = inside != null ? "INSIDE " + inside.name : h > 2.4f ? "TOO HIGH above " + (below.collider != null ? below.collider.name : "nothing") + " (" + h.ToString("F2") + ")" : h < .3f ? "TOO LOW (" + h.ToString("F2") + ")" : above.collider != null ? "UNDER " + above.collider.name + " (ceiling " + (above.point.y - c.y).ToString("F2") + " above)" : "";
                    report.AppendLine((issue == "" ? "ok   " : "FLAG ") + "coin " + c.ToString("F1") + " height " + h.ToString("F2") + " " + issue);
                }
                foreach (var p in def.Props)
                {
                    bool wall = p.Name.Contains("torch") || p.Name.Contains("banner");
                    var below = Physics2D.Raycast(new Vector2(p.X, p.Y + .2f), Vector2.down, 2f, Layers.GroundMask);
                    float gap = below.collider != null ? p.Y - below.point.y : 99f;
                    report.AppendLine((wall ? "WALL " : Mathf.Abs(gap) > .1f ? "FLAG " : "ok   ") + "prop " + p.Name + " at " + new Vector2(p.X, p.Y).ToString("F1") + (wall ? " hangs on the scrolling backdrop (moves at a different speed than the play plane)" : " gap to floor " + gap.ToString("F2")));
                }
                foreach (var s in def.Spikes) foreach (var e in def.Enemies)
                    if (e.Type == "guard" && s[0] >= e.Left - .5f && s[0] <= e.Right + .5f && Mathf.Abs(s[1] - e.Y) < .5f) report.AppendLine("FLAG spike at x=" + s[0] + " lies inside the patrol of " + e.Type + "@" + e.X + " (" + e.Left + ".." + e.Right + "): enemies walk over spikes unhurt");
            }
            else if (Mode.StartsWith("anim"))
            {
                // Close-up of one enemy fighting a passive player (player cannot die: 99 hearts). Frames every 0.1 s at gameplay animation speed.
                cr.enabled = false; cam.orthographicSize = 2.8f; GameSession.Current.Hearts = 99;
                string who = Mode.Substring(5); EnemyBase foe = null; BatAI bat = null;
                foreach (var e in EnemyBase.All) if (e != null && e.name.StartsWith(who) && (foe == null || Mathf.Abs(e.transform.position.x - def.Start.x) < Mathf.Abs(foe.transform.position.x - def.Start.x))) foe = e;
                if (who == "bat") bat = FindFirstObjectByType<BatAI>();
                Vector2 at = foe != null ? (Vector2)foe.transform.position : bat != null ? (Vector2)bat.transform.position + Vector2.down * 3f : def.Start;
                Teleport(at + new Vector2(who == "boss" ? -4.5f : -3.2f, .05f)); cr.enabled = false;
                report.AppendLine("ANIM TEST " + who + " foe=" + (foe != null ? foe.name : bat != null ? "bat" : "none") + " (player passive, teleported next to it)");
                for (int i = 0; i < 48; i++)
                {
                    var c = foe != null ? (Vector2)foe.transform.position : (Vector2)player.transform.position + Vector2.right * 1.5f;
                    cam.transform.position = new Vector3((c.x + player.transform.position.x) * .5f, c.y + (who == "boss" ? 1.8f : 1.2f), -10f);
                    if (who == "boss" && i == 30 && foe != null) { foe.TakeHit(9, player.transform.position); }   // force phase 2 for the transform clip
                    cam.orthographicSize = 2.8f; yield return new WaitForSeconds(.1f); Shot(); report.AppendLine("  f" + i + " foeClip=" + (foe != null && foe.Rig != null ? foe.Rig.CurrentClip + "@" + foe.Rig.CurrentFrame.ToString("F0") + " req=" + foe.Rig.RequestedTime.ToString("F3") + " t=" + Time.time.ToString("F2") + " dt=" + Time.deltaTime.ToString("F3") + " frame#" + Time.frameCount : "-") + " foeVx=" + (foe != null ? foe.GetComponent<Rigidbody2D>().linearVelocity.x.ToString("F1") : "-") + " playerHearts=" + GameSession.Current.Hearts);
                    if (i == 36 && foe != null) { foe.TakeHit(99, player.transform.position); }   // death clip
                }
            }
            else if (Mode == "plat")
            {
                var mps = FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None);
                foreach (var m in mps) report.AppendLine("platform A=" + m.A + " B=" + m.B + " speed=" + m.Speed + " dwell=" + m.Dwell + " start=" + m.transform.position);
                for (int i = 0; i < 40; i++) { yield return new WaitForSecondsRealtime(.4f); foreach (var m in mps) report.Append("t=" + (i * .4f).ToString("F1") + " x=" + m.transform.position.x.ToString("F2") + "  "); report.AppendLine(); }
            }
            else if (Mode == "greybox")
            {
                // "Core mechanics on abstract shapes": the same level with all art hidden; every real collider drawn as a flat box
                // (ground grey, one-way ledges light grey, hazards red, interactive objects gold, enemies purple, player cyan). Player TELEPORTED per shot.
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.11f, .12f, .15f);
                foreach (var p in FindObjectsByType<Parallax>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
                Greybox();
                foreach (float x in Spots) { Teleport(new Vector2(x, SurfaceY(x))); yield return new WaitForSecondsRealtime(.7f); HideArt(); Shot(); }
            }
            else if (Mode == "shots")
            {
                foreach (float x in Spots) { Teleport(new Vector2(x, SurfaceY(x))); yield return new WaitForSecondsRealtime(.7f); Shot(); }
            }
            Sheet(); File.WriteAllText(Path.Combine(OutDir, LevelId + "-" + Mode.Replace(":", "_") + "-report.txt"), report.ToString()); Debug.Log("LEVEL_HARNESS_DONE\n" + report);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit(0);
#endif
        }
        readonly System.Collections.Generic.HashSet<Renderer> grey = new System.Collections.Generic.HashSet<Renderer>();
        void Greybox()
        {
            var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.white); tex.Apply();
            var box = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f);
            foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                Color col; int order;
                if (c.GetComponentInParent<PlayerController>() != null) { col = new Color(.3f, .85f, 1f); order = 50; }
                else if (c.GetComponentInParent<EnemyBase>() != null || c.GetComponentInParent<BatAI>() != null) { col = new Color(.62f, .42f, .95f); order = 40; }
                else if (c.GetComponentInParent<Hazard>() != null) { col = new Color(.93f, .3f, .3f); order = 30; }
                else if (c.GetComponentInParent<Pickup>() != null || c.GetComponentInParent<Lever>() != null || c.GetComponentInParent<ExitDoor>() != null || c.GetComponentInParent<Checkpoint>() != null) { col = new Color(1f, .78f, .3f); order = 20; }
                else if (c.isTrigger) continue;
                else if (c.GetComponent<PlatformEffector2D>() != null || c.GetComponentInParent<MovingPlatform>() != null) { col = new Color(.62f, .66f, .74f); order = 10; }
                else { col = new Color(.4f, .44f, .5f); order = 5; }
                var b = c.bounds; var g = new GameObject("greybox"); g.transform.SetParent(c.transform, true); g.transform.position = new Vector3(b.center.x, b.center.y, 0f);
                var ls = c.transform.lossyScale; g.transform.localScale = new Vector3(b.size.x / Mathf.Max(.0001f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(.0001f, Mathf.Abs(ls.y)), 1f);
                var r = g.AddComponent<SpriteRenderer>(); r.sprite = box; r.color = col; r.sortingOrder = 1000 + order; grey.Add(r);
            }
            report.AppendLine("GREYBOX colliders drawn: " + grey.Count);
        }
        void HideArt() { foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (!grey.Contains(r)) r.enabled = false; }
        float SurfaceY(float x) { var hit = Physics2D.Raycast(new Vector2(x, 40f), Vector2.down, 80f, Layers.GroundMask); return hit.collider != null ? hit.point.y + .05f : 2f; }
        void Teleport(Vector2 p)
        {
            player.transform.position = p; var rb = player.GetComponent<Rigidbody2D>(); rb.linearVelocity = Vector2.zero; level.Camera = null;
            var cr = cam.GetComponent<CameraRig>(); cr.Snap();
        }
        public void Shot()
        {
            var rt = RenderTexture.GetTemporary(W, H, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply();
            cam.targetTexture = null; RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt); shots.Add(t);
        }
        void Sheet()
        {
            if (shots.Count == 0) return;
            for (int part = 0; part * 12 < shots.Count; part++)
            {
                int n = Mathf.Min(12, shots.Count - part * 12), cols = n > 4 ? 4 : 2, rows = (n + cols - 1) / cols; var sheet = new Texture2D(cols * W, rows * H, TextureFormat.RGB24, false);
                for (int i = 0; i < n; i++) sheet.SetPixels((i % cols) * W, (rows - 1 - i / cols) * H, W, H, shots[part * 12 + i].GetPixels());
                sheet.Apply(); File.WriteAllBytes(Path.Combine(OutDir, LevelId + "-" + Mode.Replace(":", "_") + (part > 0 ? "-" + part : "") + ".png"), sheet.EncodeToPNG());
            }
        }
    }

}
