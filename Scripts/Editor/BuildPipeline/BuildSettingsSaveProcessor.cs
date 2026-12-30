using System;
using UnityEditor;
using Object = UnityEngine.Object;

namespace UnityRFramework.Editor
{
    /// <summary>
    /// 限定构建事务的保存范围。Unity 2022.3 的 SaveAssetIfDirty 对内置项目设置
    /// 不生效，须在同步保存期间用 OnWillSaveAssets 过滤候选路径。
    /// </summary>
    internal sealed class BuildSettingsSaveProcessor : AssetModificationProcessor
    {
        private const string PlayerPath = "ProjectSettings/ProjectSettings.asset";
        private const string ScenesPath = "ProjectSettings/EditorBuildSettings.asset";

        private static BuildSettingsSnapshot saving;

        /// <summary>
        /// 仅保存回写时发生变化的设置文件。保存被拦截时抛出异常，交由运行器保留现场。
        /// </summary>
        /// <param name="snapshot">记录上次写入未完成的设置，供重试或重载后补写。</param>
        /// <param name="restore">同步回写项目设置的操作。</param>
        internal static void RestoreAndSave(BuildSettingsSnapshot snapshot, Action restore)
        {
            if (saving != null)
            {
                throw new InvalidOperationException("构建设置正在保存，不能嵌套恢复。");
            }

            Object player = LoadSettings(PlayerPath);
            Object scenes = LoadSettings(ScenesPath);
            int playerBefore = EditorUtility.GetDirtyCount(player);
            int scenesBefore = EditorUtility.GetDirtyCount(scenes);
            restore();

            // 未被恢复逻辑改动的脏设置不属于本次保存；上次失败的写入则不要求再次改值。
            snapshot.PlayerSavePending = EditorUtility.IsDirty(player)
                && (snapshot.PlayerSavePending || EditorUtility.GetDirtyCount(player) != playerBefore);
            snapshot.ScenesSavePending = EditorUtility.IsDirty(scenes)
                && (snapshot.ScenesSavePending || EditorUtility.GetDirtyCount(scenes) != scenesBefore);
            if (!snapshot.PlayerSavePending && !snapshot.ScenesSavePending)
            {
                return;
            }

            saving = snapshot;
            try
            {
                AssetDatabase.SaveAssets();
            }
            finally
            {
                saving = null;
            }

            snapshot.PlayerSavePending &= EditorUtility.IsDirty(player);
            snapshot.ScenesSavePending &= EditorUtility.IsDirty(scenes);
            if (snapshot.PlayerSavePending || snapshot.ScenesSavePending)
            {
                string path = snapshot.PlayerSavePending ? PlayerPath : ScenesPath;
                throw new InvalidOperationException($"恢复后未能保存 {path}。");
            }
        }

        private static Object LoadSettings(string path)
        {
            Object[] settings = AssetDatabase.LoadAllAssetsAtPath(path);
            if (settings.Length != 1 || settings[0] == null)
            {
                throw new InvalidOperationException($"无法定位项目设置：{path}。");
            }
            return settings[0];
        }

        private static string[] OnWillSaveAssets(string[] paths)
        {
            if (saving == null)
            {
                return paths;
            }

            return Array.FindAll(paths, path =>
                (saving.PlayerSavePending && path == PlayerPath)
                || (saving.ScenesSavePending && path == ScenesPath));
        }
    }
}
