using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace UnityRFramework.Runtime
{
    /// <summary>为窗口提供点击内、点击外和指针按下事件。</summary>
    [AddComponentMenu("UnityRFramework/UI/Window Pointer Events")]
    public sealed class WindowPointerEvents : MonoBehaviour
    {
        [SerializeField] private UnityEvent pointerInside;
        [SerializeField] private UnityEvent pointerOutside;
        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

        public UnityEvent PointerInside => pointerInside;
        public UnityEvent PointerOutside => pointerOutside;

        private void Update()
        {
            EventSystem system = EventSystem.current;
            if (system == null) return;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            Vector2 position = pointer.position.ReadValue();
#else
            if (!Input.GetMouseButtonDown(0)) return;
            Vector2 position = Input.mousePosition;
#endif

            PointerEventData eventData = new PointerEventData(system)
            {
                position = position
            };
            raycastResults.Clear();
            system.RaycastAll(eventData, raycastResults);
            bool inside = false;
            for (int i = 0; i < raycastResults.Count; i++)
            {
                Transform hit = raycastResults[i].gameObject.transform;
                if (hit == transform || hit.IsChildOf(transform))
                {
                    inside = true;
                    break;
                }
            }

            if (inside)
            {
                pointerInside?.Invoke();
            }
            else
            {
                pointerOutside?.Invoke();
            }
        }
    }
}
