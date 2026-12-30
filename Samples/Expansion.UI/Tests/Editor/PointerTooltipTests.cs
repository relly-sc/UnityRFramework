using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityRFramework.Expansion.Editor.Tests
{
    public sealed class PointerTooltipTests
    {
        [Test]
        public void TooltipStaysInsideCanvasAndDoesNotBlockPointer()
        {
            var root = new GameObject("TooltipTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var tooltip = root.AddComponent<PointerTooltip>();
                var box = new GameObject("Panel", typeof(RectTransform), typeof(Text));
                var rect = (RectTransform)box.transform;
                rect.SetParent(root.transform, false);
                rect.sizeDelta = new Vector2(48, 32);
                box.SetActive(false);
                using (var settings = new SerializedObject(tooltip))
                {
                    settings.FindProperty("panel").objectReferenceValue = rect;
                    settings.FindProperty("label").objectReferenceValue = box.GetComponent<Text>();
                    settings.FindProperty("delay").floatValue = 0;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                tooltip.SetMessage("测试");
                var data = new PointerEventData(null) { position = new Vector2(Screen.width, 0) };
                tooltip.OnPointerEnter(data);
                Assert.IsTrue(box.activeSelf);
                Assert.IsFalse(box.GetComponent<CanvasGroup>().blocksRaycasts);
                Rect bounds = ((RectTransform)root.transform).rect;
                Assert.LessOrEqual(rect.localPosition.x + 24, bounds.xMax + 0.01f);
                Assert.GreaterOrEqual(rect.localPosition.y - 16, bounds.yMin - 0.01f);
                tooltip.OnPointerExit(data);
                Assert.IsFalse(box.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
