using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ShadowEscape
{
    // A scripted player used to verify routes with REAL physics, real enemies, real pickups and the real exit door.
    // It presses keys through GameInput (injected input) and follows hand-written waypoints per level; it never teleports or edits the session.
    // Passing proves the route is physically completable by this bot, not that it is fun or fair for a human.
    public sealed class Bot
    {
        readonly GameFlow flow; readonly StringBuilder report; float lastAttack = -10f; public int Deaths; public bool Failed; public string FailReason = "";
        PlayerController P { get { return flow.Player; } }
        PlayerController hooked;
        int lastHearts = 3;
        public Bot(GameFlow f, StringBuilder r) { flow = f; report = r; GameSession.Current.Changed += () => { int h = GameSession.Current.Hearts; if (h != lastHearts) { Log("  hearts " + lastHearts + " -> " + h + (flow.Player != null ? " at " + flow.Player.transform.position.ToString("F1") : "")); lastHearts = h; } }; }

        float lastTrace; public string Step = "";
        void Trace() { if (Time.unscaledTime - lastTrace > 1.5f && Alive) { lastTrace = Time.unscaledTime; var v = P.Velocity; Log("  [" + Step + "] pos=" + Pos.ToString("F1") + " vel=" + v.ToString("F1") + " grounded=" + P.Grounded + " hearts=" + GameSession.Current.Hearts + " state=" + flow.State); if (!P.Grounded && Mathf.Abs(v.x) < .1f) Log("    " + P.DebugState()); } }
        void Log(string s) { report.AppendLine(s); Debug.Log("BOT " + s); }
        static void Stop() { GameInput.ScriptMove = 0f; GameInput.ScriptRun = false; GameInput.ScriptJumpHeld = false; }
        Vector2 Pos { get { return P.transform.position; } }
        bool Alive { get { return P != null && !P.IsDead; } }

        // ------------------------------------------------------------------ perception
        IDamageable NearestFoe(int dir, float reach, float height)
        {
            IDamageable best = null; float bd = 99f; var p = Pos;
            foreach (var c in Physics2D.OverlapBoxAll(p + new Vector2(0f, 1f), new Vector2(reach * 2f, height * 2f), 0f, Layers.EnemyMask))
            {
                var d = c.GetComponentInParent<IDamageable>(); if (d == null || d.IsDead) continue;
                float dx = c.bounds.center.x - p.x; if (dir != 0 && Mathf.Sign(dx) != dir && Mathf.Abs(dx) > .8f) continue;
                if (Mathf.Abs(dx) < bd) { bd = Mathf.Abs(dx); best = d; }
            }
            return best;
        }
        bool Blocked(int dir)
        {
            var p = Pos; var hit = Physics2D.Raycast(p + new Vector2(0f, .45f), Vector2.right * dir, .7f, Layers.GroundMask);
            return hit.collider != null && !hit.collider.isTrigger && hit.collider.GetComponent<PlatformEffector2D>() == null;
        }
        bool GroundAt(float x, float y, float range = 1.3f) { return Physics2D.Raycast(new Vector2(x, y + .3f), Vector2.down, range, Layers.GroundMask).collider != null; }
        // nearest surface ahead that is level with or above us (jump target) within reach, or lower (drop target)
        bool Landing(int dir, out float distance, out float height)
        {
            var p = Pos; distance = 0f; height = 0f;
            for (float d = .6f; d <= 4.6f; d += .3f)
            {
                var hit = Physics2D.Raycast(new Vector2(p.x + dir * d, p.y + 2.6f), Vector2.down, 9f, Layers.GroundMask);
                if (hit.collider == null || hit.collider.isTrigger) continue;
                if (hit.point.y >= p.y - .3f && hit.point.y <= p.y + 2.3f) { distance = d; height = hit.point.y - p.y; return true; }
            }
            return false;
        }
        bool DropAhead(int dir)
        {
            var p = Pos;
            for (float d = .6f; d <= 1.2f; d += .3f)
            {
                var hit = Physics2D.Raycast(new Vector2(p.x + dir * d, p.y + .5f), Vector2.down, 5f, Layers.GroundMask);
                if (hit.collider != null && !hit.collider.isTrigger && hit.point.y < p.y - .3f) return true;
            }
            return false;
        }
        // Distance to the near edge of the closest hazard (spikes) ahead on our floor level; 99 when none.
        float HazardDistance(int dir)
        {
            var p = Pos; float best = 99f;
            foreach (var c in Physics2D.OverlapBoxAll(p + new Vector2(dir * 3f, .4f), new Vector2(6f, 1.2f), 0f))
            {
                if (c.GetComponent<Hazard>() == null) continue;
                float edge = dir > 0 ? c.bounds.min.x - p.x : p.x - c.bounds.max.x;
                if (edge > -.3f && edge < best) best = edge;
            }
            return best;
        }

        // ------------------------------------------------------------------ actions
        void PressAttack() { if (Time.time - lastAttack > .3f) { lastAttack = Time.time; GameInput.ScriptPressAttack(); } }
        IEnumerator JumpOnce(float hold = .5f, bool dashAfter = false, float dashAt = .38f)
        {
            GameInput.ScriptJumpHeld = true; GameInput.ScriptPressJump(); float t = 0f; bool dashed = false;
            while (t < hold && Alive) { t += Time.deltaTime; if (dashAfter && !dashed && t >= dashAt) { dashed = true; GameInput.ScriptPressJump(); } yield return null; }
            GameInput.ScriptJumpHeld = false;
        }
        // Fights the nearest foe in front until it is dead (or timeout). Moves in to strike range first.
        IEnumerator Fight(IDamageable foe, float timeout = 8f)
        {
            float t = 0f; var comp = foe as Component;
            while (foe != null && comp != null && !foe.IsDead && Alive && t < timeout)
            {
                t += Time.deltaTime; var fx = comp.transform.position; float dx = fx.x - Pos.x; int dir = dx >= 0 ? 1 : -1;
                if (Mathf.Abs(fx.y - Pos.y) > 3.2f) break;
                GameInput.ScriptRun = false;
                if (Mathf.Abs(dx) > 1.25f) GameInput.ScriptMove = dir;
                else if (dir != P.Facing) GameInput.ScriptMove = dir;   // turn towards it
                else { GameInput.ScriptMove = 0f; PressAttack(); }
                yield return null;
            }
            Stop();
        }

        // Walk to x with reflexes: fight foes in the way, jump walls and gaps that have a landing, jump spikes, stop at lethal edges.
        public IEnumerator Advance(float x, float tolerance = .35f, float timeout = 60f, bool run = true)
        {
            Step = "advance to " + x; float t = 0f; float stuck = 0f; float lastX = Pos.x;
            while (Alive && Mathf.Abs(Pos.x - x) > tolerance && t < timeout)
            {
                t += Time.deltaTime; Trace(); int dir = x >= Pos.x ? 1 : -1;
                var foe = NearestFoe(dir, 1.6f, 1.4f);
                if (foe != null && P.Grounded) { yield return Fight(foe); continue; }
                GameInput.ScriptMove = dir; GameInput.ScriptRun = run;
                if (P.Grounded && !P.Attacking && !P.Dashing)
                {
                    float hazDist = HazardDistance(dir);
                    if (hazDist < 3.6f) GameInput.ScriptRun = true;                    // build speed: spikes need a running jump
                    if (hazDist < 1.0f) { yield return JumpOnce(.6f); continue; }
                    if (Blocked(dir)) { yield return JumpOnce(.55f); continue; }
                    if (!GroundAt(Pos.x + dir * .55f, Pos.y))
                    {
                        float d, h;
                        if (Landing(dir, out d, out h)) { yield return JumpOnce(.55f, d > 3.6f, .38f); continue; }
                        if (!DropAhead(dir)) { Stop(); Fail("no landing ahead of x=" + Pos.x.ToString("F1") + " toward " + x); yield break; }
                    }
                }
                stuck = Mathf.Abs(Pos.x - lastX) < .01f ? stuck + Time.deltaTime : 0f; lastX = Pos.x;
                yield return null;
            }
            Stop();
            if (Alive && Mathf.Abs(Pos.x - x) > tolerance && t >= timeout) Fail("timeout advancing to x=" + x + " (at " + Pos.x.ToString("F1") + ")");
        }

        // Jump (optionally with an air dash) from the current spot towards a target standing point and wait until we stand there.
        public IEnumerator HopTo(Vector2 target, float jumpFromX, bool dash = false, float timeout = 4f)
        {
            if (Mathf.Abs(Pos.x - jumpFromX) > .25f) { yield return Walk(jumpFromX, .25f, 4f, false); }
            int dir = target.x >= Pos.x ? 1 : -1; float t = 0f;
            GameInput.ScriptMove = dir; GameInput.ScriptRun = true; yield return null; yield return null;
            GameInput.ScriptJumpHeld = true; GameInput.ScriptPressJump(); bool dashed = false; float held = 0f;
            while (Alive && t < timeout)
            {
                t += Time.deltaTime; held += Time.deltaTime;
                if (dash && !dashed && held >= .4f) { dashed = true; GameInput.ScriptPressJump(); }
                if (held > .45f) GameInput.ScriptJumpHeld = false;
                if (Mathf.Abs(Pos.x - target.x) < .5f) GameInput.ScriptMove = 0f; // do not overshoot the ledge
                if (P.Grounded && held > .2f) break;
                yield return null;
            }
            Stop(); yield return Settle();
            if (Alive && (Mathf.Abs(Pos.x - target.x) > 1.4f || Mathf.Abs(Pos.y - target.y) > .7f)) Fail("hop to " + target + " ended at " + Pos.ToString("F2"));
        }
        IEnumerator Settle() { for (int i = 0; i < 12; i++) yield return null; }
        // Plain walk without reflexes (used for short exact moves).
        IEnumerator Walk(float x, float tolerance, float timeout, bool run)
        {
            float t = 0f; while (Alive && Mathf.Abs(Pos.x - x) > tolerance && t < timeout) { t += Time.deltaTime; GameInput.ScriptMove = x >= Pos.x ? 1 : -1; GameInput.ScriptRun = run && Mathf.Abs(Pos.x - x) > 1.5f; yield return null; }
            Stop();
        }

        // Ride a moving platform across a pit: wait at the bank until the platform is at the near end, step on, wait for the far end, step off.
        public IEnumerator Ride(MovingPlatform mp, float bankX, float farBankX)
        {
            Step = "ride from " + bankX + " to " + farBankX; yield return Advance(bankX, .3f);
            if (!Alive) yield break;
            float nearX = Mathf.Abs(mp.A.x - bankX) < Mathf.Abs(mp.B.x - bankX) ? mp.A.x : mp.B.x, farX = nearX == mp.A.x ? mp.B.x : mp.A.x; int dir = farBankX >= bankX ? 1 : -1;
            float t = 0f; while (Alive && (Mathf.Abs(mp.transform.position.x - nearX) > .15f) && t < 20f) { t += Time.deltaTime; yield return null; }
            Log("  ride: platform at near end (x=" + mp.transform.position.x.ToString("F2") + "), player x=" + Pos.x.ToString("F2") + ", stepping on");
            GameInput.ScriptMove = dir; GameInput.ScriptRun = false; t = 0f; float lg = 0f;
            while (Alive && t < 3f && !(P.Grounded && Mathf.Abs(P.transform.position.x - mp.transform.position.x) < 1.2f)) { t += Time.deltaTime; lg += Time.deltaTime; if (lg > .2f) { lg = 0f; Log("    step-on: mp.x=" + mp.transform.position.x.ToString("F2") + " P=" + Pos.ToString("F2") + " grounded=" + P.Grounded); } yield return null; }
            Stop(); t = 0f; lg = 0f; // ride
            while (Alive && Mathf.Abs(mp.transform.position.x - farX) > .15f && t < 20f) { t += Time.deltaTime; lg += Time.deltaTime; if (lg > .5f) { lg = 0f; Log("    riding: mp.x=" + mp.transform.position.x.ToString("F2") + " P=" + Pos.ToString("F2") + " vel=" + P.Velocity.ToString("F1") + " grounded=" + P.Grounded); } yield return null; }
            yield return Advance(farBankX, .3f, 10f, false);
        }

        public IEnumerator Interact() { GameInput.ScriptPressInteract(); for (int i = 0; i < 4; i++) yield return null; }

        public void Fail(string why) { Failed = true; FailReason = why; Log("FAIL: " + why); }

        // ------------------------------------------------------------------ boss
        public IEnumerator FightBoss(float timeout = 120f)
        {
            float t = 0f; var boss = BossAI.Current; if (boss == null) { Fail("no boss in level"); yield break; }
            int hits = 0; float lastHitAt = -10f; const float Bait = 3.5f;
            // Hit and run: the boss out-reaches the sword (strike box reaches ~3.1 u, the sword ~2 u), so bait the swing from ~3.5 u, let it whiff,
            // run in during its recovery and strike twice, then back off before it can swing again.
            while (Alive && boss != null && !boss.IsDead && t < timeout)
            {
                t += Time.deltaTime; Trace(); float dx = boss.transform.position.x - Pos.x; float ad = Mathf.Abs(dx); int dir = dx >= 0 ? 1 : -1;
                GameInput.ScriptRun = false; Step = "boss d=" + ad.ToString("F1") + " cd=" + boss.AttackCooldown.ToString("F2") + (boss.Telegraphing ? " TELEGRAPH" : "") + " hp=" + boss.Health;
                var wave = FindWave();
                if (wave != null && P.Grounded && Mathf.Abs(wave.position.x - Pos.x) < 2.0f) { yield return JumpOnce(.6f); continue; }
                bool cornered = Blocked(-dir) || !GroundAt(Pos.x - dir * .8f, Pos.y);      // no room to back off: slip past the boss (players and enemies do not collide)
                if (cornered && ad < Bait + .3f && ad > .3f) { GameInput.ScriptMove = dir; GameInput.ScriptRun = true; yield return null; continue; }
                if (boss.Telegraphing && !boss.WaveAttack) { if (ad < Bait - .1f) { GameInput.ScriptMove = -dir; GameInput.ScriptRun = true; } else GameInput.ScriptMove = 0f; }
                else if (boss.Approaching && boss.AttackCooldown > .3f)
                {   // recovering: it cannot swing for a moment, go in and hit it
                    if (ad > 1.85f) { GameInput.ScriptMove = dir; GameInput.ScriptRun = true; }
                    else if (dir != P.Facing) GameInput.ScriptMove = dir;
                    else { GameInput.ScriptMove = 0f; if (Time.time - lastHitAt > .42f) { PressAttack(); lastHitAt = Time.time; hits++; } }
                }
                else
                {   // ready to swing: hold the bait distance
                    if (ad < Bait - .2f) { GameInput.ScriptMove = -dir; GameInput.ScriptRun = true; } else if (ad > Bait + .8f) GameInput.ScriptMove = dir; else GameInput.ScriptMove = 0f;
                }
                yield return null;
            }
            Stop(); Log("boss fight ended: boss dead=" + (boss == null || boss.IsDead) + " attacks thrown=" + hits + " time=" + t.ToString("F1"));
            for (int i = 0; i < 60; i++) yield return null;
            if (Alive && boss != null && !boss.IsDead) Fail("boss not defeated within " + timeout + " s");
        }
        Transform FindWave() { foreach (var w in Object.FindObjectsByType<GroundWave>(FindObjectsSortMode.None)) { if (Mathf.Abs(w.transform.position.y - Pos.y) < 2f) return w.transform; } return null; }

        // ------------------------------------------------------------------ routes
        public IEnumerator PlayLevel(int index)
        {
            if (hooked != P) { hooked = P; P.Sound += id => { if (id == "Hurt") { string near = ""; float bd = 99f; foreach (var e in Physics2D.OverlapCircleAll(P.LastHitFrom, 2.5f, Layers.EnemyMask)) { float d = Vector2.Distance(e.bounds.center, P.LastHitFrom); if (d < bd) { bd = d; near = e.transform.root.name + "/" + e.name; } } Log("  HURT at " + Pos.ToString("F1") + " from " + P.LastHitFrom.ToString("F1") + " (" + near + ") hearts=" + GameSession.Current.Hearts); } }; }
            var mps = new List<MovingPlatform>(Object.FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None)); mps.Sort((a, b) => a.A.x.CompareTo(b.A.x));
            switch (index)
            {
                case 0:
                    if (Pos.x < 21f) yield return Advance(20.5f); if (Failed) yield break;
                    if (Pos.x < 29f) yield return Ride(mps[0], 21.7f, 30.8f); if (Failed) yield break;
                    if (Pos.x < 57f) yield return Advance(57.4f); if (Failed) yield break;
                    if (Pos.x < 65f) yield return Ride(mps[1], 57.6f, 66.8f); if (Failed) yield break;
                    yield return Advance(86f); if (Failed) yield break;
                    break;
                case 1:
                    if (Pos.x < 25f) yield return Ride(mps[0], 17.7f, 26.6f); if (Failed) yield break;
                    if (!GameSession.Current.LeverPulled) { yield return Advance(42.8f); if (Failed) yield break; yield return Interact(); }
                    if (!GameSession.Current.CourtyardKey) { yield return Advance(62f); if (Failed) yield break; }
                    if (Pos.x < 71f) yield return Advance(71.4f); if (Failed) yield break;
                    if (Pos.x < 81f) yield return Ride(mps[1], 71.6f, 82.4f); if (Failed) yield break;
                    yield return Advance(109f); if (Failed) yield break;
                    break;
                case 2:
                    yield return TowerClimb(); if (Failed) yield break;
                    yield return Advance(40f); if (Failed) yield break;
                    yield return FightBoss(); if (Failed) yield break;
                    yield return Advance(61.8f); if (Failed) yield break;
                    break;
            }
            // exit door: press interact until the level completes
            for (int i = 0; i < 6 && flow.State == GameFlow.Mode.Playing && Alive; i++) { yield return Interact(); for (int k = 0; k < 40; k++) yield return null; }
        }

        static Vector2 Ledge(int i) { return new Vector2(4f + 2.4f * i, 1.8f * (i + 1)); } // ledge i: x 3+2.4i..5+2.4i, top 2(i+1)
        // Where are we? -1 floor, 0..9 climbing ledges, 100 seal spur, 101/102 bridge ledges, 103 arena, -99 in the air / unknown
        int WhereAmI()
        {
            var p = Pos; if (!P.Grounded) return -99;
            if (p.x >= 35.8f && Mathf.Abs(p.y - 23f) < .6f) return 103;
            if (p.y < 1f) return -1;
            // generous bounds: after a respawn the capsule can rest on a ledge corner up to ~0.7 u above its top
            for (int i = 0; i < 10; i++) if (Mathf.Abs(p.y - 1.8f * (i + 1)) < .85f && p.x > 2.3f + 2.4f * i && p.x < 5.7f + 2.4f * i) return i;
            if (Mathf.Abs(p.y - 12f) < .5f && p.x > 8.7f && p.x < 11.8f) return 100;
            if (Mathf.Abs(p.y - 19.5f) < .5f && p.x > 28f && p.x < 31f) return 101;
            if (Mathf.Abs(p.y - 21.2f) < .5f && p.x > 31.8f && p.x < 34.8f) return 102;
            return -99;
        }
        // Clears any enemy close to us before the next jump (bats swoop at the climber).
        IEnumerator ClearNearby()
        {
            for (int k = 0; k < 4; k++)
            {
                IDamageable foe = null; float bd = 3f;
                foreach (var c in Physics2D.OverlapCircleAll(Pos + Vector2.up, 3f, Layers.EnemyMask)) { var d = c.GetComponentInParent<IDamageable>(); if (d == null || d.IsDead) continue; float dist = Vector2.Distance(c.bounds.center, Pos); if (dist < bd) { bd = dist; foe = d; } }
                if (foe == null) yield break; yield return Fight(foe, 4f);
            }
        }
        // State based, so a knock-back to a lower ledge just resumes the climb from there.
        IEnumerator TowerClimb()
        {
            for (int guard = 0; guard < 80 && Alive && !Failed; guard++)
            {
                int at = WhereAmI(); if (at == -99) { yield return Settle(); continue; }
                yield return ClearNearby(); if (!Alive) yield break;
                at = WhereAmI(); if (at == -99) continue;
                bool seal = GameSession.Current.TowerSeal; Step = "tower from " + at;
                if (at == 103) yield break;
                else if (at == -1) { yield return HopTo(Ledge(0), 1.6f); }
                else if (at == 5 && !seal) { yield return HopTo(new Vector2(10.25f, 12f), Ledge(5).x - .8f, true); }
                else if (at == 100) { if (!seal) yield return Advance(10.2f, .3f, 6f, false); else yield return HopTo(Ledge(5), 11f, false); }
                else if (at >= 0 && at < 9) { yield return HopTo(Ledge(at + 1), Ledge(at).x + .8f); }
                else if (at == 9) { yield return HopTo(new Vector2(29.5f, 19.5f), Ledge(9).x + .8f); }
                else if (at == 101) { yield return HopTo(new Vector2(33.3f, 21.2f), 30.3f); }
                else if (at == 102) { yield return Advance(38f, .4f, 8f, true); }
                if (Failed) { Failed = false; FailReason = ""; yield return Settle(); } // a missed hop is retried from wherever we landed
            }
            if (WhereAmI() != 103) Fail("tower climb did not reach the arena (at " + Pos.ToString("F1") + ")");
        }
    }
}
