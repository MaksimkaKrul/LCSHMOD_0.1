using LethalCompanyInputUtils.Api;
using UnityEngine.InputSystem;

namespace lcshmod
{
    internal sealed class LcshInputActions : LcInputActions
    {
        [InputAction("<Keyboard>/f9", Name = "Toggle Link Menu")]
        public InputAction ToggleMenuAction { get; set; } = null!;

        [InputAction("<Keyboard>/f10", Name = "Toggle Telemetry HUD")]
        public InputAction ToggleHudAction { get; set; } = null!;
    }
}