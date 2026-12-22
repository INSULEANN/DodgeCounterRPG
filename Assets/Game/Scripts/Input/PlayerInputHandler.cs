using System;
using DodgeCounter.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DodgeCounter.InputHandling
{
    public enum InputAction4 { Left, Right, Down, Up }

    public enum DebugKey { ToggleOverlay, CycleDifficulty, CycleTestAttack, ToggleGodMode, CycleIndicators, Restart, ToggleMusic }

    /// <summary>
    /// Platform-independent input facade. Keyboard (PC) and on-screen touch buttons (iOS) both end up as the
    /// same events, so gameplay never knows which device was used.
    ///
    ///   A / Left arrow   -> Left      (Dodge Left / menu left)
    ///   D / Right arrow  -> Right     (Dodge Right / menu right)
    ///   S / Down arrow   -> Down      (Backstep / menu down)
    ///   W / Up arrow     -> Up        (menu up)
    ///   Enter / Space    -> Confirm
    ///   Esc / Backspace  -> Back
    ///   1-6              -> Number
    ///   M                -> Music on/off
    ///   F1..F5, R        -> Debug keys
    ///
    /// Works with the new Input System package and with the legacy Input Manager (whichever is active).
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        public event Action<InputAction4> DirectionPressed;
        /// <summary>Raised by touch dodge buttons (and by keyboard directions via CombatManager).</summary>
        public event Action<DodgeDirection> DodgeButtonPressed;
        public event Action ConfirmPressed;
        public event Action BackPressed;
        public event Action<int> NumberPressed;
        public event Action<DebugKey> DebugKeyPressed;

        /// <summary>Called by on-screen touch buttons.</summary>
        public void RaiseDodge(DodgeDirection direction) => DodgeButtonPressed?.Invoke(direction);

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) DirectionPressed?.Invoke(InputAction4.Left);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) DirectionPressed?.Invoke(InputAction4.Right);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) DirectionPressed?.Invoke(InputAction4.Down);
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) DirectionPressed?.Invoke(InputAction4.Up);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) ConfirmPressed?.Invoke();
            if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) BackPressed?.Invoke();
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) NumberPressed?.Invoke(1);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) NumberPressed?.Invoke(2);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) NumberPressed?.Invoke(3);
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) NumberPressed?.Invoke(4);
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) NumberPressed?.Invoke(5);
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) NumberPressed?.Invoke(6);
            if (kb.mKey.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.ToggleMusic);
            if (kb.f1Key.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.ToggleOverlay);
            if (kb.f2Key.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.CycleDifficulty);
            if (kb.f3Key.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.CycleTestAttack);
            if (kb.f4Key.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.ToggleGodMode);
            if (kb.f5Key.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.CycleIndicators);
            if (kb.rKey.wasPressedThisFrame) DebugKeyPressed?.Invoke(DebugKey.Restart);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) DirectionPressed?.Invoke(InputAction4.Left);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) DirectionPressed?.Invoke(InputAction4.Right);
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) DirectionPressed?.Invoke(InputAction4.Down);
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) DirectionPressed?.Invoke(InputAction4.Up);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) ConfirmPressed?.Invoke();
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) BackPressed?.Invoke();
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) NumberPressed?.Invoke(1);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) NumberPressed?.Invoke(2);
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) NumberPressed?.Invoke(3);
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) NumberPressed?.Invoke(4);
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) NumberPressed?.Invoke(5);
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) NumberPressed?.Invoke(6);
            if (Input.GetKeyDown(KeyCode.M)) DebugKeyPressed?.Invoke(DebugKey.ToggleMusic);
            if (Input.GetKeyDown(KeyCode.F1)) DebugKeyPressed?.Invoke(DebugKey.ToggleOverlay);
            if (Input.GetKeyDown(KeyCode.F2)) DebugKeyPressed?.Invoke(DebugKey.CycleDifficulty);
            if (Input.GetKeyDown(KeyCode.F3)) DebugKeyPressed?.Invoke(DebugKey.CycleTestAttack);
            if (Input.GetKeyDown(KeyCode.F4)) DebugKeyPressed?.Invoke(DebugKey.ToggleGodMode);
            if (Input.GetKeyDown(KeyCode.F5)) DebugKeyPressed?.Invoke(DebugKey.CycleIndicators);
            if (Input.GetKeyDown(KeyCode.R)) DebugKeyPressed?.Invoke(DebugKey.Restart);
#endif
        }

        public static DodgeDirection ToDodge(InputAction4 a)
        {
            switch (a)
            {
                case InputAction4.Left: return DodgeDirection.Left;
                case InputAction4.Right: return DodgeDirection.Right;
                case InputAction4.Down: return DodgeDirection.Back;
            }
            return DodgeDirection.None;
        }
    }
}
