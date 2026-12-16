using RoadCombat.Gameplay;
using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Development-only IMGUI overlay for touch input and the placeholder target (plan §11.1: debug
    /// controls are excluded from shipped UI). Dark panel so it stays legible on bright sky.
    /// </summary>
    public sealed class DebugHud : MonoBehaviour
    {
        public TouchInputDriver driver;
        public GrayboxTargetMover mover;
        public MonoBehaviour vehicleBehaviour;

        private GUIStyle labelStyle;
        private int fontSize;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (driver == null && mover == null) return;

            int size = Mathf.Max(18, Mathf.RoundToInt(Screen.height * 0.032f));
            if (labelStyle == null || fontSize != size)
            {
                fontSize = size;
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    fontStyle = FontStyle.Bold,
                };
                labelStyle.normal.textColor = Color.white;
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
                        $"L={left} R={right} Acc={accel} Brake={brake} Fire={fire}\n" +
                        $"steer={steer:0.00} throttle={throttle:0.00} brake={brakeAxis:0.00}\n";
            }
            if (mover != null)
            {
                text += $"special={mover.SpecialPressCount} recover={mover.RecoverPressCount} fire={mover.FirePressCount}\n" +
                        $"target={mover.transform.position} speed={mover.CurrentSpeed:0.0}";
            }
            if (vehicleBehaviour is IVehicleTelemetry telemetry)
            {
                text += "\n" + telemetry.DebugText;
            }

            Rect safe = Screen.safeArea;
            float pad = Mathf.Max(8f, Screen.height * 0.012f);
            float x = safe.xMin + pad * 2f;
            float y = Screen.height - safe.yMax + pad;
            float width = Mathf.Max(320f, safe.width * 0.42f);
            float height = labelStyle.CalcHeight(new GUIContent(text), width) + pad;
            Rect panel = new Rect(x, y, width, height);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(panel.x + pad, panel.y + pad * 0.5f, panel.width - pad * 2f, panel.height - pad), text, labelStyle);
        }
    }
}
