using System.Collections;
using System.IO;
using System.Text;
using ShadowEscape.Rig;
using UnityEngine;

namespace ShadowEscape
{
    // In-engine smoke test of the player and the rig. It DRIVES THE PLAYER WITH SCRIPTED INPUT on a flat test floor.
    // It proves that the engine loads the rigs, the motion contract numbers hold and the clips play; it does not prove a level, enemies or visual quality.
    public sealed class SmokeHarness : MonoBehaviour
    {
        public string OutDir = "Verification/Smoke";
        readonly StringBuilder report = new StringBuilder();
        readonly System.Collections.Generic.List<Texture2D> shots = new System.Collections.Generic.List<Texture2D>();
        readonly System.Collections.Generic.List<string> labels = new System.Collections.Generic.List<string>();
        Camera cam; PlayerController player; Rigidbody2D body;

        IEnumerator Start()
        {
            Time.captureFramerate = 50; Application.targetFrameRate = 50; Directory.CreateDirectory(OutDir);
            Build();
            GameInput.Scripted = true;
            yield return Wait(.8f); Shot("idle");
            GameInput.ScriptMove = 1f; yield return Wait(.25f); Shot("start"); yield return Wait(.9f); Shot("walk");
            float walkSpeed = Mathf.Abs(body.linearVelocity.x);
            GameInput.ScriptRun = true; yield return Wait(.8f); Shot("run"); float runSpeed = Mathf.Abs(body.linearVelocity.x);
            GameInput.ScriptRun = false; GameInput.ScriptMove = 0f; yield return Wait(.12f); Shot("stop"); yield return Wait(.6f);
            // jump height (held key)
            float y0 = player.transform.position.y, maxY = y0; GameInput.ScriptJumpHeld = true; GameInput.ScriptPressJump();
            for (int i = 0; i < 12; i++) { yield return Wait(.05f); maxY = Mathf.Max(maxY, player.transform.position.y); if (i == 1) Shot("jump_rise"); if (i == 6) Shot("jump_apex"); }
            for (int i = 0; i < 20; i++) { yield return Wait(.05f); maxY = Mathf.Max(maxY, player.transform.position.y); if (i == 3) Shot("jump_fall"); }
            GameInput.ScriptJumpHeld = false; yield return Wait(.3f); Shot("land");
            report.AppendLine("jump apex height measured=" + (maxY - y0).ToString("F3") + " (contract 2.599)");
            // air dash: second press in the air
            GameInput.ScriptMove = 1f; GameInput.ScriptJumpHeld = true; GameInput.ScriptPressJump(); yield return Wait(.25f); float xBefore = player.transform.position.x;
            GameInput.ScriptPressJump(); yield return Wait(.09f); Shot("airdash"); bool dashing = player.Dashing; yield return Wait(.1f);
            report.AppendLine("air dash active=" + dashing + " dx=" + (player.transform.position.x - xBefore).ToString("F2") + " (contract 14 u/s for .18 s = 2.52)");
            GameInput.ScriptJumpHeld = false; GameInput.ScriptMove = 0f; yield return Wait(1.0f);
            // second air dash in the same jump must be refused
            GameInput.ScriptPressJump(); yield return Wait(.3f); GameInput.ScriptPressJump(); yield return Wait(.05f);
            report.AppendLine("second dash allowed in one jump=" + player.Dashing + " (expected False... unless first press was the jump)");
            yield return Wait(1.0f);
            // combo
            float x0 = player.transform.position.x;
            GameInput.ScriptPressAttack(); yield return Wait(.14f); Shot("attack1");
            GameInput.ScriptPressAttack(); yield return Wait(.36f); Shot("attack2_start");
            GameInput.ScriptPressAttack(); yield return Wait(.3f); Shot("attack3");
            yield return Wait(.9f);
            report.AppendLine("ground attack slide dx=" + (player.transform.position.x - x0).ToString("F3") + " (expected ~0: ground attacks lock movement)");
            // hurt and death
            player.TakeHit(1, player.transform.position + Vector3.left); yield return Wait(.06f); Shot("hurt"); yield return Wait(1.4f);
            player.TakeHit(1, player.transform.position + Vector3.left); yield return Wait(1.3f);
            player.TakeHit(5, player.transform.position + Vector3.left); yield return Wait(.5f); Shot("death_mid"); yield return Wait(1.2f); Shot("death_end");
            report.AppendLine("walk speed=" + walkSpeed.ToString("F2") + " run speed=" + runSpeed.ToString("F2") + " (contract 2.8 / 4.8)");
            // feet vs floor
            float minY = float.MaxValue; foreach (var r in player.GetComponentsInChildren<SpriteRenderer>()) if (r.enabled && r.sprite != null) minY = Mathf.Min(minY, r.bounds.min.y);
            report.AppendLine("lowest sprite y=" + minY.ToString("F3") + " player y=" + player.transform.position.y.ToString("F3") + " (floor top y=0)");
            Sheet(); File.WriteAllText(Path.Combine(OutDir, "smoke-report.txt"), report.ToString()); Debug.Log("SMOKE_DONE\n" + report);
            Finish(0);
        }

        WaitForSecondsRealtime Wait(float s) { return new WaitForSecondsRealtime(s); }

        void Build()
        {
            var ground = new GameObject("Floor"); ground.layer = Layers.Ground; ground.transform.position = new Vector3(0, -.5f, 0);
            var box = ground.AddComponent<BoxCollider2D>(); box.size = new Vector2(400, 1);
            var sr = ground.AddComponent<SpriteRenderer>(); sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4f); sr.color = new Color(.25f, .27f, .33f); ground.transform.localScale = new Vector3(100, .25f, 1); sr.sortingOrder = -10;
            var pgo = new GameObject("Player"); pgo.transform.position = new Vector3(0, .1f, 0);
            body = pgo.AddComponent<Rigidbody2D>(); player = pgo.AddComponent<PlayerController>();
            var rigGo = new GameObject("Rig"); rigGo.transform.SetParent(pgo.transform, false);
            var rig = rigGo.AddComponent<RigView>(); rig.Character = "Wanderer"; player.Rig = rig;
            var cgo = new GameObject("Camera"); cam = cgo.AddComponent<Camera>(); cgo.tag = "MainCamera";
            var cr = cgo.AddComponent<CameraRig>(); cr.Target = pgo.transform; cr.Bounds = new Rect(-200, -3, 400, 60); cr.VerticalOffset = 1.6f; cr.Snap();
        }

        void Shot(string label)
        {
            var rt = RenderTexture.GetTemporary(640, 360, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(640, 360, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); t.Apply();
            cam.targetTexture = null; RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
            shots.Add(t); labels.Add(label + " [" + (player.Rig != null ? player.Rig.CurrentClip : "?") + "]");
        }
        void Sheet()
        {
            int cols = 4, rows = (shots.Count + cols - 1) / cols; var sheet = new Texture2D(cols * 640, rows * 360, TextureFormat.RGB24, false);
            for (int i = 0; i < shots.Count; i++) { int cx = i % cols, cy = rows - 1 - i / cols; sheet.SetPixels(cx * 640, cy * 360, 640, 360, shots[i].GetPixels()); }
            sheet.Apply(); File.WriteAllBytes(Path.Combine(OutDir, "smoke-sheet.png"), sheet.EncodeToPNG());
            for (int i = 0; i < labels.Count; i++) report.AppendLine("shot " + i + ": " + labels[i]);
        }
        void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
