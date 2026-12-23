using UnityEngine;
using UnityEngine.InputSystem;

namespace BaseGame.Core
{
    /// <summary>
    /// Every key and button the game reads, in one place, so bindings change in one file.
    /// Uses the Input System package (Project Settings > Player > Active Input Handling is the
    /// new Input System only). Add a property per action as the game grows.
    /// </summary>
    public static class GameInput
    {
        private static readonly Key[] DigitKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        private static readonly Key[] NumpadKeys =
        {
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9
        };

        /// <summary>WASD, arrow keys or the left stick. x = right, y = forward. Length at most 1.</summary>
        public static Vector2 Move
        {
            get
            {
                Vector2 move = Vector2.zero;

                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
                    if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                    if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                    if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                }

                Gamepad gamepad = Gamepad.current;
                if (gamepad != null) move += gamepad.leftStick.ReadValue();

                return Vector2.ClampMagnitude(move, 1f);
            }
        }

        /// <summary>Enter, Space or gamepad South.</summary>
        public static bool ConfirmPressed
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                return (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                                             || keyboard.spaceKey.wasPressedThisFrame))
                    || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
            }
        }

        /// <summary>Esc or gamepad Start.</summary>
        public static bool PausePressed =>
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        /// <summary>Space or gamepad South: roll the dice, or end the turn.</summary>
        public static bool RollPressed =>
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

        /// <summary>One step with the arrow keys or the gamepad's direction pad. x = right, y = up.</summary>
        public static Vector2Int StepPressed
        {
            get
            {
                Vector2Int step = Vector2Int.zero;
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    if (keyboard.leftArrowKey.wasPressedThisFrame) step.x--;
                    if (keyboard.rightArrowKey.wasPressedThisFrame) step.x++;
                    if (keyboard.downArrowKey.wasPressedThisFrame) step.y--;
                    if (keyboard.upArrowKey.wasPressedThisFrame) step.y++;
                }
                Gamepad gamepad = Gamepad.current;
                if (gamepad != null)
                {
                    if (gamepad.dpad.left.wasPressedThisFrame) step.x--;
                    if (gamepad.dpad.right.wasPressedThisFrame) step.x++;
                    if (gamepad.dpad.down.wasPressedThisFrame) step.y--;
                    if (gamepad.dpad.up.wasPressedThisFrame) step.y++;
                }
                return step;
            }
        }

        /// <summary>E or gamepad Select: the second button of a board game, for example to pay and leave the island.</summary>
        public static bool ExtraPressed =>
            (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);

        /// <summary>D: draw a card.</summary>
        public static bool DrawPressed => Keyboard.current != null && Keyboard.current.dKey.wasPressedThisFrame;

        /// <summary>L: call Last card.</summary>
        public static bool CallPressed => Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame;

        /// <summary>C: catch somebody who did not call.</summary>
        public static bool CatchPressed => Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;

        /// <summary>T: open or close the chat.</summary>
        public static bool ChatPressed => Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;

        /// <summary>V is held down: push to talk.</summary>
        public static bool TalkHeld => Keyboard.current != null && Keyboard.current.vKey.isPressed;

        /// <summary>
        /// Picks choice <paramref name="index"/> (0-based): number keys 1–9 or the numpad.
        /// With <paramref name="includeGamepad"/>, choices 0 to 3 are also West, North, East and the right shoulder button.
        /// </summary>
        public static bool ChoicePressed(int index, bool includeGamepad = true)
        {
            if (index < 0 || index > 8) return false;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard[DigitKeys[index]].wasPressedThisFrame || keyboard[NumpadKeys[index]].wasPressedThisFrame))
                return true;

            if (!includeGamepad) return false;
            Gamepad gamepad = Gamepad.current;
            if (gamepad == null) return false;
            switch (index)
            {
                case 0: return gamepad.buttonWest.wasPressedThisFrame;
                case 1: return gamepad.buttonNorth.wasPressedThisFrame;
                case 2: return gamepad.buttonEast.wasPressedThisFrame;
                case 3: return gamepad.rightShoulder.wasPressedThisFrame;
                default: return false;
            }
        }
    }
}
