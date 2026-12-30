using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityRFramework.Expansion.Editor.Tests
{
    public sealed class VideoPlayerControlTests
    {
        private RectTransform root;

        [SetUp]
        public void BuildPanel()
        {
            var canvas = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            root = (RectTransform)new GameObject("TestPanel", typeof(RectTransform)).transform;
            root.SetParent(canvas.transform, false);
            VideoPlayerMenu.Build(root);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root.parent.gameObject);

        [Test]
        public void PanelCanRestoreFullscreenAndReportEmptyAddress()
        {
            var panel = root.GetComponent<VideoPlayerPanel>();
            Assert.IsFalse(root.GetComponent<UnityEngine.Video.VideoPlayer>().playOnAwake);
            var image = root.GetComponentInChildren<RawImage>();
            Assert.IsNotNull(image);
            var view = root.GetChild(0);
            panel.ToggleFullscreen();
            Assert.IsTrue(panel.IsFullscreen);
            Assert.AreEqual(root.parent, view.parent);
            panel.ToggleFullscreen();
            Assert.IsFalse(panel.IsFullscreen);
            Assert.AreEqual(root, view.parent);
            string error = null;
            panel.OnError.AddListener(value => error = value);
            panel.OpenUrl("");
            Assert.IsNotEmpty(error);
            Assert.IsFalse(image.enabled);
            Assert.IsNull(image.texture);
        }
    }
}
