using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityRFramework.Editor
{
    /// <summary>按实际导入位置定位示例，入口预制体沿用核心包的资源标识。</summary>
    public sealed class SampleSceneAssets
    {
        private const string FrameworkPrefabGuid = "ba31de88eaaac7a4b9f0b424190d48c1";

        /// <summary>为新示例场景创建与项目输入后端匹配的 UGUI 事件系统。</summary>
        public static GameObject CreateEventSystem()
        {
            return new GameObject("EventSystem", typeof(EventSystem), SampleSceneInputProcessor.ModuleType);
        }

        /// <summary>示例在 Assets 下的可写根目录。</summary>
        public string Root { get; }
        /// <summary>开发工程或已安装核心包中的框架入口。</summary>
        public GameObject FrameworkPrefab { get; }

        private SampleSceneAssets(string root, GameObject prefab)
        {
            Root = root;
            FrameworkPrefab = prefab;
        }

        /// <summary>生成场景前按生成器脚本名定位资源。重复导入时拒绝猜测输出目录。</summary>
        public static SampleSceneAssets Resolve(string generatorName)
        {
            string suffix = "/Scripts/Editor/" + generatorName + ".cs";
            string root = null;
            foreach (string guid in AssetDatabase.FindAssets(generatorName + " t:MonoScript", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(suffix, StringComparison.Ordinal)) continue;
                if (root != null)
                    throw new InvalidOperationException("找到多个示例生成器，请先检查重复导入的版本：" + generatorName);
                root = path.Substring(0, path.Length - suffix.Length);
            }

            if (string.IsNullOrEmpty(root))
                throw new InvalidOperationException("找不到已导入的示例生成器：" + generatorName);

            string prefabPath = AssetDatabase.GUIDToAssetPath(FrameworkPrefabGuid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                throw new InvalidOperationException("找不到 UnityRFramework.prefab，请检查核心包及其 .meta 文件。");
            return new SampleSceneAssets(root, prefab);
        }

        /// <summary>在当前示例下创建场景或资源目录，返回项目相对路径。</summary>
        public string EnsureFolder(string relativePath)
        {
            string current = Root;
            foreach (string part in relativePath.Split('/'))
            {
                if (string.IsNullOrWhiteSpace(part) || part == "." || part == ".."
                    || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains("\\"))
                    throw new ArgumentException("无效的示例子目录：" + relativePath, nameof(relativePath));
                string next = current + "/" + part;
                if (!AssetDatabase.IsValidFolder(next)
                    && AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(current, part)) != next)
                    throw new IOException("无法创建示例目录：" + next);
                current = next;
            }
            return current;
        }
    }
}
