using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static UnityRFramework.Editor.UguiMenuBuilder;

namespace UnityRFramework.Expansion.Editor
{
    internal static class CarouselMenu
    {
        [MenuItem("GameObject/UnityRFramework/循环分页轮播", false, 13)]
        private static void CreatePanel(MenuCommand command) => Create(command, "循环分页轮播", 600, 360, Build);

        /// <summary>创建可裁剪的视口、复用模板和翻页操作区。</summary>
        internal static void Build(RectTransform root)
        {
            var view = Add<Image>(root, "视口", 10, 10, -10, -60);
            view.color = Color.black;
            view.gameObject.AddComponent<RectMask2D>();
            var item = Add<Image>(view.rectTransform, "页面模板", 0, 0, -1, -1);
            item.preserveAspect = true;
            item.gameObject.SetActive(false);
            Wire(view.gameObject.AddComponent<PagedCarousel>(), ("itemTemplate", item.rectTransform),
                ("previous", Add<Button>(root, "上一页", 14, 310, 96, 38)),
                ("next", Add<Button>(root, "下一页", 490, 310, 96, 38)),
                ("pageLabel", Add<Text>(root, "0 / 0", 120, 310, -120, 38)));
        }
    }
}
