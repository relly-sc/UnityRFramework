using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace UnityRFramework.Expansion.Editor.Tests
{
    public sealed class SoftKeyboardControlTests
    {
        private RectTransform root;

        [SetUp]
        public void BuildPanel()
        {
            root = (RectTransform)new GameObject("TestPanel", typeof(RectTransform), typeof(Canvas)).transform;
            SoftKeyboardMenu.Build(root);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root.gameObject);

        [Test]
        public void NumberValidationCaseBackspaceAndCommit()
        {
            var keyboard = root.GetComponent<SoftKeyboard>();
            string output = null;
            keyboard.OnConfirmed.AddListener(s => output = s);
            keyboard.Open("", SoftKeyboard.InputMode.Decimal);
            foreach (string key in new[] { "Sign", "2", ".", ".", "q", "6", "OK" }) keyboard.Press(key);
            Assert.AreEqual("-2.6", output);
            keyboard.Open("12", SoftKeyboard.InputMode.Integer);
            keyboard.Press(".");
            Assert.AreEqual("12", keyboard.Draft);
            keyboard.Press("Cancel");
            Assert.AreEqual("-2.6", output);
            keyboard.Open("", SoftKeyboard.InputMode.Text);
            foreach (string key in new[] { "Shift", "a", "b", "Back", "OK" }) keyboard.Press(key);
            Assert.AreEqual("A", output);
            Assert.AreEqual(1, root.Find("Shift").GetComponent<Button>().onClick.GetPersistentEventCount());
        }

        [Test]
        public void CancelPreservesFieldAndConfirmRespectsLimit()
        {
            var field = DefaultControls.CreateInputField(default).GetComponent<InputField>();
            field.transform.SetParent(root);
            field.characterLimit = 3;
            field.text = "Hi";
            var keyboard = root.GetComponent<SoftKeyboard>();
            keyboard.Open(field);
            keyboard.Press("x");
            keyboard.Press("Cancel");
            Assert.AreEqual("Hi", field.text);
            keyboard.Open(field);
            keyboard.Press("y");
            keyboard.Press("z");
            keyboard.Press("OK");
            Assert.AreEqual("Hiy", field.text);
        }
    }
}
