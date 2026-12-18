using RoadCombat.Combat;
using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Non-consuming combat input adapter (plan §10.1 step 1, §11.1). The vehicle controller's
    /// <c>Sample()</c> already consumes the Special edge latch each physics tick, so combat reads
    /// held state only: <c>IsFireHeld</c> is the Fire hold, <c>IsSpecialHeld</c> is polled by
    /// <see cref="VehicleWeapons"/> which owns its own rising-edge detection.
    /// </summary>
    public sealed class TouchCombatInput : MonoBehaviour, ICombatInputSource
    {
        public TouchInputDriver driver;

        public bool IsFireHeld => driver != null && driver.IsHeld(TouchControl.Fire);

        public bool IsSpecialHeld => driver != null && driver.IsHeld(TouchControl.Special);
    }
}
