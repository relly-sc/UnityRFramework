using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>使用独立预览场景验证输入适配，不切换宿主输入后端。</summary>
    public sealed class SampleSceneInputTests
    {
        private const string DemoHall = "6f736f8a947e2d1439456b9bbcfb888a";
        private Scene preview;

        [SetUp]
        public void SetUp()
        {
            preview = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        [Test]
        public void GeneratorCreatesSingleModuleForActiveBackend()
        {
            GameObject root = SampleSceneAssets.CreateEventSystem();
            SceneManager.MoveGameObjectToScene(root, preview);
            Assert.IsNotNull(root.GetComponent<EventSystem>());
            BaseInputModule[] modules = root.GetComponents<BaseInputModule>();
            Assert.AreEqual(1, modules.Length);
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Assert.AreEqual("UnityEngine.InputSystem.UI.InputSystemUIInputModule", modules[0].GetType().FullName);
#else
            Assert.IsInstanceOf<StandaloneInputModule>(modules[0]);
#endif
        }

        [Test]
        public void OnlyOfficialSceneIsAdaptedAndOnlyOnce()
        {
            GameObject root = CreateLegacySystem();
            SampleSceneInputProcessor.AdaptScene(preview, "business-scene", typeof(TestInputModule));
            Assert.IsNotNull(root.GetComponent<StandaloneInputModule>());
            SampleSceneInputProcessor.AdaptScene(preview, DemoHall, typeof(TestInputModule));
            TestInputModule installed = root.GetComponent<TestInputModule>();
            Assert.IsNotNull(installed);
            SampleSceneInputProcessor.AdaptScene(preview, DemoHall, typeof(TestInputModule));
            CollectionAssert.AreEqual(new BaseInputModule[] { installed }, root.GetComponents<BaseInputModule>());
        }

        [Test]
        public void PreservesCustomInputOverride()
        {
            GameObject root = CreateLegacySystem();
            var module = root.GetComponent<StandaloneInputModule>();
            module.inputOverride = root.AddComponent<BaseInput>();
            SampleSceneInputProcessor.AdaptScene(preview, DemoHall, typeof(TestInputModule));
            Assert.AreSame(module, root.GetComponent<BaseInputModule>());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PreservesDisabledOrCoexistingModules(bool disabled)
        {
            GameObject root = CreateLegacySystem();
            if (disabled) root.GetComponent<StandaloneInputModule>().enabled = false;
            else root.AddComponent<TestInputModule>();
            BaseInputModule[] original = root.GetComponents<BaseInputModule>();
            SampleSceneInputProcessor.AdaptScene(preview, DemoHall, typeof(TestInputModule));
            CollectionAssert.AreEqual(original, root.GetComponents<BaseInputModule>());
        }

        private GameObject CreateLegacySystem()
        {
            var root = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            SceneManager.MoveGameObjectToScene(root, preview);
            return root;
        }

        private sealed class TestInputModule : BaseInputModule
        {
            public override void Process() { }
        }
    }
}
