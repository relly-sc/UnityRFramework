using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityRFramework.Editor
{
    /// <summary>供可选扩展在选中的 Canvas 下创建可编辑的 UGUI 控件，不依赖任一扩展。</summary>
    public static class UguiMenuBuilder
    {
        /// <summary>以单次撤销创建面板。内容构建失败时移除本次创建的对象。</summary>
        public static void Create(MenuCommand command, string title, float width, float height, Action<RectTransform> build)
        {
            GameObject parent = command.context as GameObject ?? Selection.activeGameObject;
            if (!parent || !parent.GetComponentInParent<Canvas>(true))
            {
                Debug.LogWarning("请在 Canvas 或其子物体上创建控件。");
                return;
            }

            var panel = new GameObject(title, typeof(RectTransform), typeof(Image));
            try
            {
                GameObjectUtility.SetParentAndAlign(panel, parent);
                var rect = (RectTransform)panel.transform;
                rect.sizeDelta = new Vector2(width, height);
                panel.GetComponent<Image>().color = new Color32(30, 36, 43, 248);
                build(rect);
                foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = parent.layer;
                Undo.RegisterCreatedObjectUndo(panel, "创建" + title);
                Selection.activeGameObject = panel;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(panel);
                throw;
            }
        }

        /// <summary>从父物体左上角按像素布局；负宽高保留右、下边距并随父物体拉伸。</summary>
        public static T Add<T>(RectTransform parent, string name, float x, float y, float width, float height)
            where T : Component
        {
            GameObject child;
            if (typeof(T) == typeof(Button)) child = DefaultControls.CreateButton(default);
            else if (typeof(T) == typeof(Slider)) child = DefaultControls.CreateSlider(default);
            else if (typeof(T) == typeof(InputField)) child = DefaultControls.CreateInputField(default);
            else if (typeof(T) == typeof(Text)) child = DefaultControls.CreateText(default);
            else child = new GameObject(name, typeof(RectTransform), typeof(T));

            child.name = name;
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0, height < 0 ? 0 : 1);
            rect.anchorMax = new Vector2(width < 0 ? 1 : 0, 1);
            rect.offsetMin = new Vector2(x, height < 0 ? -height : -y - height);
            rect.offsetMax = new Vector2(width < 0 ? width : x + width, -y);
            var label = child.GetComponentInChildren<Text>();
            if (label && typeof(T) != typeof(InputField))
            {
                label.text = name;
                label.fontSize = 16;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = Color.white;
                label.raycastTarget = false;
            }
            if (child.TryGetComponent(out Button button)) button.image.color = new Color32(42, 105, 112, 255);
            if (child.TryGetComponent(out Slider slider))
            {
                slider.fillRect.GetComponent<Image>().color = new Color32(39, 194, 166, 255);
                child.transform.Find("Background").GetComponent<Image>().color = new Color32(88, 100, 109, 255);
            }
            return child.GetComponent<T>();
        }

        /// <summary>在创建时一次性写入组件的序列化引用；字段名不匹配时立即报告。</summary>
        public static void Wire(Component target, params (string field, UnityEngine.Object value)[] bindings)
        {
            using (var data = new SerializedObject(target))
            {
                foreach (var pair in bindings)
                {
                    var property = data.FindProperty(pair.field)
                        ?? throw new ArgumentException("不存在的控件引用：" + pair.field);
                    property.objectReferenceValue = pair.value;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
