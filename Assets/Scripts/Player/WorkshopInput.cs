using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Kiva.Core;

namespace Kiva.Player
{
    // Commands after key mapping and mouse sensitivity, before movement or aim validation.
    [Serializable]
    public struct WorkshopInput
    {
        // Mouse counts are scaled to degrees; a full stick turns this many degrees per second.
        const float MouseDegreesPerCount = .22f, StickDegreesPerSecond = 160f;
        static readonly string[] ToolActions = { "Tool1", "Tool2", "Tool3" };

        public Vector2 movement, turn;
        public bool spacePressed, ascendHeld, jetpackPressed, boostPressed, boostHeld, boostReleased, walkHeld;
        public bool attack, primary, secondary, retry, restart;
        public int selectMask, cycle;

        // False while gameplay input is off (menus, pause, level complete) or no device is attached.
        public static bool Read(out WorkshopInput input, bool flying = false)
        {
            input = default;
            if (!GameInput.GameplayEnabled) return false;
            if (Keyboard.current == null && Mouse.current == null && Gamepad.current == null) return false;
            var options = GameSettings.Current;
            var look = GameInput.Action("Look").ReadValue<Vector2>() * MouseDegreesPerCount
                + GameInput.Action("LookStick").ReadValue<Vector2>() * (StickDegreesPerSecond * Time.unscaledDeltaTime);
            input.turn = look * options.sensitivity;
            if (!options.invertY) input.turn.y = -input.turn.y;
            input.movement = Vector2.ClampMagnitude(GameInput.Action("Move").ReadValue<Vector2>(), 1);
            var jump = GameInput.Action("Jump");
            input.spacePressed = jump.WasPressedThisFrame();
            input.ascendHeld = jump.IsPressed();
            input.jetpackPressed = GameInput.Action("Jetpack").WasPressedThisFrame();
            input.walkHeld = !flying && !input.jetpackPressed && GameInput.Action("Walk").IsPressed();
            if (input.walkHeld)
                input.movement *= WorkshopMotor.WalkSpeed / WorkshopMotor.GroundSpeed;
            var boost = GameInput.Action("Boost");
            input.boostPressed = boost.WasPressedThisFrame();
            input.boostHeld = boost.IsPressed();
            input.boostReleased = boost.WasReleasedThisFrame();
            for (int i = 0; i < ToolActions.Length; i++)
                if (GameInput.Action(ToolActions[i]).WasPressedThisFrame()) input.selectMask |= 1 << i;
            float scroll = GameInput.Action("CycleScroll").ReadValue<float>();
            input.cycle = scroll == 0 ? 0 : scroll > 0 ? -1 : 1;
            if (GameInput.Action("CyclePrevious").WasPressedThisFrame()) input.cycle = -1;
            if (GameInput.Action("CycleNext").WasPressedThisFrame()) input.cycle = 1;
            input.attack = GameInput.Action("Attack").WasPressedThisFrame();
            input.primary = GameInput.Action("Primary").WasPressedThisFrame();
            input.secondary = GameInput.Action("Secondary").WasPressedThisFrame();
            input.retry = GameInput.Action("Retry").WasPressedThisFrame();
            input.restart = GameInput.Action("Restart").WasPressedThisFrame();
            return true;
        }
    }
}
