using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static UnityRFramework.Editor.UguiMenuBuilder;

namespace UnityRFramework.Expansion.Editor
{
    internal static class ColorPickerMenu
    {
        [MenuItem("GameObject/UnityRFramework/调色板", false, 10)]
        private static void CreatePanel(MenuCommand command) => Create(command, "调色板", 360, 356, Build);

        /// <summary>生成可修改的调色板层级。</summary>
        internal static void Build(RectTransform root)
        {
            var plane = Add<ColorPlane>(root, "饱和度与明度", 16, 16, -16, 188);
            var marker = Add<Image>(plane.rectTransform, "选色点", 0, 0, 8, 8);
            marker.raycastTarget = false;
            marker.gameObject.AddComponent<Outline>();
            Add<Text>(root, "色相", 12, 217, 68, 32);
            Add<Text>(root, "透明度", 12, 257, 68, 32);
            var hex = Add<InputField>(root, "色值", 90, 300, -16, 38);
            hex.characterLimit = 9;
            Wire(root.gameObject.AddComponent<ColorPicker>(), ("plane", plane), ("marker", marker.rectTransform),
                ("hue", Add<Slider>(root, "色相滑条", 90, 217, -16, 32)),
                ("alpha", Add<Slider>(root, "透明度滑条", 90, 257, -16, 32)),
                ("preview", Add<Image>(root, "预览", 16, 300, 62, 38)), ("hex", hex));
        }
    }
}
