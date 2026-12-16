using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Development-only IMGUI overlay for touch input and the placeholder target (plan §11.1: debug
    /// controls are excluded from shipped UI). Simple labels, safe-area anchored, font scaled to screen.
    /// </summary>
    public sealed class DebugHud : MonoBehaviour
    {
        public TouchInputDriver driver;
        public GrayboxTargetMover mover;

        private GUIStyle labelStyle;
        private int fontSize;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (driver == null && mover == null) return;

            int size = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.03f));
            if (labelStyle == null || fontSize != size)
            {
                fontSize = size;
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = size };
            }

            string text = "";
            if (driver != null)
            {
                // Read held state only; never Sample() here because that consumes edge latches.
                bool left = driver.IsHeld(TouchControl.SteerLeft);
                bool right = driver.IsHeld(TouchControl.SteerRight);
                bool accel = driver.IsHeld(TouchControl.Accelerate);
                bool brake = driver.IsHeld(TouchControl.Brake);
                bool fire = driver.IsHeld(TouchControl.Fire);
                float steer = (right ? 1f : 0f) - (left ? 1f : 0f);
                float brakeAxis = brake ? 1f : 0f;
                float throttle = brake ? 0f : ((accel || driver.autoAccelerate) ? 1f : 0f);
                text += $"pointers={driver.ActivePointerCount}\n" +
                        $"held L={left} R={right} Acc={accel} Brake={brake} Fire={fire}\n" +
                        $"steer={steer:0.00} throttle={throttle:0.00} brake={brakeAxis:0.00}\n";
            }
            if (mover != null)
            {
                text += $"special={mover.SpecialPressCount} recover={mover.RecoverPressCount} fire={mover.FirePressCount}\n" +
                        $"target={mover.transform.position} speed={mover.CurrentSpeed:0.0}";
            }

            Rect safe = Screen.safeArea;
            Rect area = new Rect(safe.xMin + 8f, Screen.height - safe.yMax + 8f, safe.width - 16f, safe.height - 16f);
            GUI.Label(area, text, labelStyle);
        }
    }
}
