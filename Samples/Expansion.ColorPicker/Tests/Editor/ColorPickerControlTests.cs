using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityRFramework.Expansion.Editor.Tests
{
    public sealed class ColorPickerControlTests
    {
        private RectTransform root;

        [SetUp]
        public void BuildPanel()
        {
            root = (RectTransform)new GameObject("TestPanel", typeof(RectTransform), typeof(Canvas)).transform;
            ColorPickerMenu.Build(root);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root.gameObject);

        [Test]
        public void HexAlphaRoundTripAndInvalidInput()
        {
            var picker = root.GetComponent<ColorPicker>();
            int changed = 0;
            picker.OnChanged.AddListener(_ => changed++);
            Assert.IsTrue(picker.TrySetHex("3366CC80"));
            Assert.AreEqual("#3366CC80", picker.Hex);
            Assert.AreEqual(picker.Hex, root.GetComponentInChildren<InputField>().text);
            Assert.AreEqual(128f / 255, picker.Value.a, 0.001f);
            Assert.IsFalse(picker.TrySetHex("xx"));
            Assert.AreEqual("#3366CC80", picker.Hex);
            Assert.AreEqual(1, changed);
            picker.SetColor(Color.red, false);
            Assert.AreEqual("#FF0000FF", picker.Hex);
            Assert.AreEqual(1, changed);
        }
    }
}
