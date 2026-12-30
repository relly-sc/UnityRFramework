using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using static UnityRFramework.Editor.UguiMenuBuilder;

namespace UnityRFramework.Expansion.Editor
{
    internal static class VideoPlayerMenu
    {
        [MenuItem("GameObject/UnityRFramework/视频播放器", false, 12)]
        private static void CreatePanel(MenuCommand command) => Create(command, "视频播放器", 720, 450, Build);

        /// <summary>创建不需要额外 RenderTexture 资产的播放面板。</summary>
        internal static void Build(RectTransform root)
        {
            var panel = Add<Image>(root, "播放面板", 0, 0, -1, -1);
            panel.color = Color.black;
            RectTransform rect = panel.rectTransform;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var frame = Add<Image>(rect, "画面", 0, 0, -1, -80);
            frame.color = Color.black;
            var image = Add<RawImage>(frame.rectTransform, "视频", 0, 0, -1, -1);
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9;
            image.enabled = false;
            var status = Add<Text>(frame.rectTransform, "", 16, 12, -16, -12);
            status.name = "状态";
            status.supportRichText = false;
            var bar = Add<Image>(rect, "控制栏", 0, 0, -1, 80);
            bar.color = new Color32(30, 36, 43, 255);
            var row = bar.rectTransform;
            row.anchorMin = Vector2.zero;
            row.anchorMax = Vector2.right;
            row.anchoredPosition = new Vector2(0, 40);
            var sound = Add<Slider>(row, "音量", 310, 36, -104, 32);
            sound.value = 1;
            Add<Text>(row, "音量", 251, 36, 56, 32);
            var full = Add<Button>(row, "全屏", 0, 36, 78, 32);
            var rt = (RectTransform)full.transform;
            rt.anchorMin = rt.anchorMax = Vector2.one;
            rt.anchoredPosition = new Vector2(-52, -52);
            root.gameObject.AddComponent<VideoPlayer>().playOnAwake = false;
            Wire(root.gameObject.AddComponent<VideoPlayerPanel>(), ("panel", rect), ("display", image),
                ("aspect", fitter), ("play", Add<Button>(row, "播放", 12, 36, 76, 32)), ("fullscreen", full),
                ("volume", sound), ("progress", Add<Slider>(row, "进度", 12, 2, -12, 30)),
                ("clock", Add<Text>(row, "00:00 / 00:00", 94, 36, 152, 32)), ("status", status));
        }
    }
}
