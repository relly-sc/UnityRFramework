using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace UnityRFramework.Runtime
{
    /// <summary>鼠标位置、可见性和锁定状态辅助。</summary>
    public static class MouseUtility
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        public static Vector3 Position => Mouse.current == null ? Vector3.zero : (Vector3)Mouse.current.position.ReadValue();

        public static bool IsButtonDown(int button) => GetButton(button)?.wasPressedThisFrame == true;

        public static bool IsButtonUp(int button) => GetButton(button)?.wasReleasedThisFrame == true;

        private static ButtonControl GetButton(int button)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return null;
            switch (button)
            {
                case 0: return mouse.leftButton;
                case 1: return mouse.rightButton;
                case 2: return mouse.middleButton;
                case 3: return mouse.backButton;
                case 4: return mouse.forwardButton;
                default: return null;
            }
        }
#else
        public static Vector3 Position => Input.mousePosition;

        public static bool IsButtonDown(int button)
        {
            return Input.GetMouseButtonDown(button);
        }

        public static bool IsButtonUp(int button)
        {
            return Input.GetMouseButtonUp(button);
        }
#endif

        public static void SetVisible(bool visible)
        {
            Cursor.visible = visible;
        }

        public static void SetLockState(CursorLockMode lockMode)
        {
            Cursor.lockState = lockMode;
        }
    }
}
