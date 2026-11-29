using UnityEngine;
using UnityEngine.InputSystem;

namespace BedSlug
{
    /// <summary>
    /// Keyboard + gamepad polling through the Input System.
    /// Move: A/D, arrows, left stick, d-pad.  Jump: Space, W, Up, Z, gamepad South.
    /// Run: Shift, gamepad right trigger/shoulder.  Swipe: X, J, gamepad West.  Pause: Esc, P, Start.
    /// </summary>
    public static class GameInput
    {
        static Keyboard K => Keyboard.current;
        static Gamepad G => Gamepad.current;

        public static float MoveX
        {
            get
            {
                float x = 0;
                if (K != null)
                {
                    if (K.aKey.isPressed || K.leftArrowKey.isPressed) x -= 1;
                    if (K.dKey.isPressed || K.rightArrowKey.isPressed) x += 1;
                }
                if (G != null)
                {
                    float s = G.leftStick.x.ReadValue() + G.dpad.x.ReadValue();
                    if (Mathf.Abs(s) > 0.3f) x = Mathf.Sign(s);
                }
                return Mathf.Clamp(x, -1, 1);
            }
        }

        public static float MoveY
        {
            get
            {
                float y = 0;
                if (K != null)
                {
                    if (K.sKey.isPressed || K.downArrowKey.isPressed) y -= 1;
                    if (K.wKey.isPressed || K.upArrowKey.isPressed) y += 1;
                }
                if (G != null)
                {
                    float s = G.leftStick.y.ReadValue() + G.dpad.y.ReadValue();
                    if (Mathf.Abs(s) > 0.4f) y = Mathf.Sign(s);
                }
                return Mathf.Clamp(y, -1, 1);
            }
        }

        public static bool JumpPressed =>
            (K != null && (K.spaceKey.wasPressedThisFrame || K.zKey.wasPressedThisFrame)) ||
            (G != null && G.buttonSouth.wasPressedThisFrame);

        public static bool JumpHeld =>
            (K != null && (K.spaceKey.isPressed || K.zKey.isPressed)) ||
            (G != null && G.buttonSouth.isPressed);

        // W / Up also jump when not climbing; the controller decides.
        public static bool UpPressed =>
            (K != null && (K.wKey.wasPressedThisFrame || K.upArrowKey.wasPressedThisFrame)) ||
            (G != null && G.dpad.up.wasPressedThisFrame);

        public static bool UpHeld =>
            (K != null && (K.wKey.isPressed || K.upArrowKey.isPressed)) ||
            (G != null && (G.dpad.up.isPressed || G.leftStick.y.ReadValue() > 0.5f));

        public static bool RunHeld =>
            (K != null && (K.leftShiftKey.isPressed || K.rightShiftKey.isPressed)) ||
            (G != null && (G.rightTrigger.ReadValue() > 0.3f || G.rightShoulder.isPressed));

        public static bool SwipePressed =>
            (K != null && (K.xKey.wasPressedThisFrame || K.jKey.wasPressedThisFrame || K.leftCtrlKey.wasPressedThisFrame)) ||
            (G != null && G.buttonWest.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        public static bool PausePressed =>
            (K != null && (K.escapeKey.wasPressedThisFrame || K.pKey.wasPressedThisFrame)) ||
            (G != null && G.startButton.wasPressedThisFrame);

        public static bool ConfirmPressed =>
            (K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame || K.spaceKey.wasPressedThisFrame)) ||
            (G != null && (G.buttonSouth.wasPressedThisFrame || G.startButton.wasPressedThisFrame));

        public static bool BackPressed =>
            (K != null && K.escapeKey.wasPressedThisFrame) || (G != null && G.buttonEast.wasPressedThisFrame);

        public static bool MenuUp =>
            (K != null && (K.upArrowKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame)) ||
            (G != null && G.dpad.up.wasPressedThisFrame);

        public static bool MenuDown =>
            (K != null && (K.downArrowKey.wasPressedThisFrame || K.sKey.wasPressedThisFrame)) ||
            (G != null && G.dpad.down.wasPressedThisFrame);

        public static float MenuX =>
            ((K != null && (K.rightArrowKey.wasPressedThisFrame || K.dKey.wasPressedThisFrame)) ||
             (G != null && G.dpad.right.wasPressedThisFrame)) ? 1 :
            ((K != null && (K.leftArrowKey.wasPressedThisFrame || K.aKey.wasPressedThisFrame)) ||
             (G != null && G.dpad.left.wasPressedThisFrame)) ? -1 : 0;

        public static bool AnyPressed =>
            (K != null && K.anyKey.wasPressedThisFrame) ||
            (G != null && (G.buttonSouth.wasPressedThisFrame || G.startButton.wasPressedThisFrame || G.buttonEast.wasPressedThisFrame)) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
    }
}
