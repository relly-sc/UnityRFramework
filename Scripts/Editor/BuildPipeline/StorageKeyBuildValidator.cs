using System;
using System.Collections.Generic;
using System.IO;
using RFramework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor
{
    /// <summary>预检已加载的目标场景，构建时复核实际送入 Player 的场景副本，不打开或保存用户场景。</summary>
    public sealed class StorageKeyBuildValidator : IBuildValidator, IProcessSceneWithReport
    {
        /// <inheritdoc/>
        public string Id => "core.storage-key";

        /// <inheritdoc/>
        public int callbackOrder => 0;

        /// <inheritdoc/>
        public void Validate(BuildValidationContext context, ICollection<BuildValidationIssue> issues)
        {
            if (context?.Profile?.Scenes == null || issues == null
                || (context.Recipe != BuildRecipe.Player && context.Recipe != BuildRecipe.Release)) return;

            foreach (BuildSceneEntry entry in context.Profile.Scenes)
            {
                if (entry == null || !entry.Enabled || entry.Scene == null) continue;
                Scene scene = SceneManager.GetSceneByPath(entry.ResolvePath());
                if (!scene.IsValid() || !scene.isLoaded) continue;
                string error = CheckScene(scene, SaveKeyFileGenerator.DefaultPath);
                if (error != null)
                {
                    issues.Add(BuildValidationIssue.Error("STORAGE_KEY", error, "存档"));
                    return;
                }
            }
        }

        /// <inheritdoc/>
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || !BuildPipeline.isBuildingPlayer) return;
            string error = CheckScene(scene, SaveKeyFileGenerator.DefaultPath);
            if (error != null) throw new BuildFailedException(error);
        }

        /// <summary>只对默认项目加密读取密钥；不检查由业务层接管的自定义保护器。</summary>
        internal static string CheckScene(Scene scene, string keyPath)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<StorageComponent>(true))
                {
                    if (component.CreateDefaultOptions().ProtectionMode != StorageProtectionMode.EncryptedAndAuthenticated)
                        continue;
                    byte[] file = null;
                    try
                    {
                        if (File.Exists(keyPath)) file = File.ReadAllBytes(keyPath);
                        if (file != null && ProjectSaveKeyProvider.IsValidFile(file)) return null;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        return $"场景 {scene.path} 无法读取存档密钥：{keyPath}。请检查文件权限。";
                    }
                    finally
                    {
                        if (file != null) Array.Clear(file, 0, file.Length);
                    }

                    return $"场景 {scene.path} 已启用项目存档加密，密钥缺失或无效：{keyPath}。"
                        + "已有存档请恢复原密钥；仅新项目使用 UnityRFramework/存档工具 首次生成。";
                }
            }
            return null;
        }
    }
}
