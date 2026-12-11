using UnityEngine;

namespace ShadowEscape
{
    // Single place where keys are read (legacy Input Manager). Controls approved by the user:
    // A/D or arrows move, Space/W/Up jump (a second press in the air is the air dash), Shift run, F attack, E/Enter interact, Esc pause.
    // Tests may set Scripted = true and drive the fields below; such runs must be reported as injected input.
    public static class GameInput
    {
        public static bool Scripted;
        public static float ScriptMove; public static bool ScriptRun, ScriptJumpHeld;
        static bool sJump, sAttack, sInteract, sPause;
        public static void ScriptPressJump() { sJump = true; }
        public static void ScriptPressAttack() { sAttack = true; }
        public static void ScriptPressInteract() { sInteract = true; }
        public static void ScriptPressPause() { sPause = true; }
        // Latched per frame by Tick() so FixedUpdate consumers see presses that happened between fixed steps.
        public static float Move; public static bool Run, JumpHeld, JumpPressed, AttackPressed, InteractPressed, PausePressed;
        static int tickedFrame = -1;

        public static void Tick()
        {
            if (tickedFrame == Time.frameCount) return;
            tickedFrame = Time.frameCount;
            if (Scripted)
            {
                Move = ScriptMove; Run = ScriptRun; JumpHeld = ScriptJumpHeld;
                JumpPressed |= sJump; AttackPressed |= sAttack; InteractPressed |= sInteract; PausePressed |= sPause;
                sJump = sAttack = sInteract = sPause = false; return;
            }
            float m = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) m -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) m += 1f;
            Move = m; Run = !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));   // running is the default; Shift walks (user request)
            JumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            JumpPressed |= Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
            AttackPressed |= Input.GetKeyDown(KeyCode.F);
            InteractPressed |= Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            PausePressed |= Input.GetKeyDown(KeyCode.Escape);
        }
        // Called by the consumer after it has handled the presses of this fixed step.
        public static void ClearPresses() { JumpPressed = AttackPressed = false; }
        public static void ClearInteract() { InteractPressed = false; }
        public static void ClearPause() { PausePressed = false; }
    }

    public static class Layers
    {
        public const int Ground = 8, Player = 9, Enemy = 10, Trigger = 11;
        public static readonly int GroundMask = 1 << Ground, EnemyMask = 1 << Enemy, PlayerMask = 1 << Player;
    }

    public interface IDamageable
    {
        bool IsDead { get; }
        // Returns true if the hit landed (not dead, not invulnerable).
        bool TakeHit(int damage, Vector2 sourcePosition);
    }
}
