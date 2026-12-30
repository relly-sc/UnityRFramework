using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace UnityRFramework.Runtime
{
    /// <summary>在当前根节点下用 Tab 和 Shift+Tab 切换可交互控件。</summary>
    [AddComponentMenu("UnityRFramework/UI/Tab Focus Navigator")]
    public sealed class TabFocusNavigator : MonoBehaviour
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private bool refreshEveryFrame;

        private readonly List<Selectable> selectables = new List<Selectable>();
        private bool dirty = true;

        public void Refresh()
        {
            selectables.Clear();
            RectTransform searchRoot = root != null ? root : transform as RectTransform;
            if (searchRoot != null)
            {
                Selectable[] found = searchRoot.GetComponentsInChildren<Selectable>(true);
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i].IsActive() && found[i].IsInteractable())
                    {
                        selectables.Add(found[i]);
                    }
                }
            }

            dirty = false;
        }

        public void MarkDirty()
        {
            dirty = true;
        }

        private void Update()
        {
            if (refreshEveryFrame || dirty)
            {
                Refresh();
            }

            EventSystem system = EventSystem.current;
            if (system == null || selectables.Count == 0) return;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.tabKey.wasPressedThisFrame) return;
            bool reverse = keyboard.shiftKey.isPressed;
#else
            if (!Input.GetKeyDown(KeyCode.Tab)) return;
            bool reverse = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            GameObject current = system.currentSelectedGameObject;
            int index = current != null
                ? selectables.FindIndex(item => item.gameObject == current)
                : -1;
            if (index < 0 && reverse) index = 0;
            int next = (index + (reverse ? -1 : 1) + selectables.Count) % selectables.Count;
            system.SetSelectedGameObject(selectables[next].gameObject);
        }
    }
}
