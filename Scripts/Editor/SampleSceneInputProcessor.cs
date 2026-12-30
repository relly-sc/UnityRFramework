using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace UnityRFramework.Editor
{
    /// <summary>仅处理官方示例进入播放或构建时的场景副本，不保存场景或修改项目设置。</summary>
    internal sealed class SampleSceneInputProcessor : IProcessSceneWithReport
    {
        // 通过场景标识限定范围，不依赖示例版本目录，也不处理同名业务场景。
        private static readonly HashSet<string> SampleScenes = new HashSet<string>
        {
            "6f736f8a947e2d1439456b9bbcfb888a", // DemoHall
            "15e74e08588682c4e99a81712019b95e", // DemoExpedition
            "699b3e904aed6554698243aeaca21fdb", // DownloadAcceptance
            "6a2b1e5cced07734da38de29cfa1ffa5", // SecurityAcceptance
            "f227de6665f3eb34eb7dbf269e840e84", // StorageAcceptance
            "3b77743ae3f783e429bff2876882732d", // UIAcceptance
            "0f3b257b13a03774bb66a663df71357f", // UIBindingAndToolsAcceptance
            "ae9614c99aa65204a9425342d5268989", // UIInteractionAcceptance
            "6c04815542a56d845bd7a095d544ca25", // R3Demo
            "6474cb96326803a459726225080ec7d6", // ExpansionDemoBoot
            "ad48f7c3ef5203b4fbcc0512cccf8c44", // ExpansionAcceptance
            "11b85b6eafe7d574abd247d8e4272f9b"  // ExpansionHybridCLRDemoBoot
        };

        /// <summary>仅启用新版输入时使用可选包，双输入沿用原来的单一模块。</summary>
        internal static Type ModuleType
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                return Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem")
                    ?? throw new BuildFailedException("仅启用新版输入时，示例场景需要安装 Unity Input System。");
#else
                return typeof(StandaloneInputModule);
#endif
            }
        }

        /// <summary>使用默认的场景处理顺序。</summary>
        public int callbackOrder => 0;

        /// <summary>只在旧输入后端不可用时转换官方示例。</summary>
        public void OnProcessScene(Scene scene, BuildReport report)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path)) return;
            AdaptScene(scene, AssetDatabase.AssetPathToGUID(scene.path));
#endif
        }

        /// <summary>按示例场景标识和目标模块处理，不扫描其他已打开的场景。</summary>
        internal static void AdaptScene(Scene scene, string guid, Type replacement = null)
        {
            if (!SampleScenes.Contains(guid)) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "EventSystem" && root.TryGetComponent(out EventSystem system))
                    ReplaceDefaultModule(system, replacement);
            }
        }

        /// <summary>只替换唯一且启用的原版旧模块，保留自定义、禁用和多模块配置。</summary>
        private static void ReplaceDefaultModule(EventSystem system, Type replacement)
        {
            BaseInputModule[] modules = system.GetComponents<BaseInputModule>();
            if (modules.Length != 1 || !modules[0].enabled || modules[0].inputOverride != null ||
                modules[0].GetType() != typeof(StandaloneInputModule)) return;

            replacement ??= ModuleType;
            if (replacement == typeof(StandaloneInputModule)) return;

            UnityEngine.Object.DestroyImmediate(modules[0]);
            system.gameObject.AddComponent(replacement);
        }
    }
}
