using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor
{
    /// <summary>项目存档密钥的首次生成和显式更换；不修改存档或其他用途的密钥。</summary>
    internal static class SaveKeyFileGenerator
    {
        /// <summary>与运行时 Resources 地址对应的唯一项目文件。</summary>
        internal const string DefaultPath = "Assets/Resources/" + ProjectSaveKeyProvider.ResourcePath + ".bytes";
        private const string CreateMenu = "UnityRFramework/存档工具/首次生成 SaveKey.bytes";
        private const string ReplaceMenu = "UnityRFramework/存档工具/更换 SaveKey.bytes";

        [MenuItem(CreateMenu, true)]
        private static bool CanCreate() => !EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(DefaultPath);

        [MenuItem(ReplaceMenu, true)]
        private static bool CanReplace() => !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(DefaultPath);

        /// <summary>首次生成，已有文件不覆盖。</summary>
        [MenuItem(CreateMenu)]
        internal static void GenerateDefault()
        {
            if (CanCreate()) UpdateKey(false);
        }

        /// <summary>要求用户确认旧档影响并选择安全备份位置后才更换。</summary>
        [MenuItem(ReplaceMenu)]
        internal static void ReplaceDefault()
        {
            if (CanReplace()) UpdateKey(true);
        }

        private static void UpdateKey(bool replace)
        {
            try
            {
                bool changed = replace ? TryReplace(DefaultPath, SelectBackup) : TryCreate(DefaultPath);
                if (!changed) return;
                AssetDatabase.ImportAsset(DefaultPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                Debug.Log(replace
                    ? "已备份旧密钥并更换 SaveKey.bytes。请保管新旧密钥并重新构建 Player。"
                    : "已生成 SaveKey.bytes，请安全备份，项目升级时沿用原文件。");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                || exception is NotSupportedException || exception is ArgumentException)
            {
                EditorUtility.DisplayDialog("存档密钥操作失败", exception.Message, "知道了");
            }
        }

        private static string SelectBackup()
        {
            if (!EditorUtility.DisplayDialog("更换 SaveKey.bytes",
                "使用新密钥构建的程序将无法读取旧密钥加密的主档和备份。此操作不会迁移存档。"
                + "普通升级请取消；确需更换时，请先迁出旧档。\n\n下一步请在工程外另存旧密钥，备份成功后才会更换。",
                "备份并更换", "取消")) return null;

            return EditorUtility.SaveFilePanel("将旧密钥备份到工程外的安全位置",
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "SaveKey-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), "bytes");
        }

        /// <summary>仅当文件不存在时创建，不覆盖无效文件。</summary>
        /// <param name="path">待创建的存档密钥文件路径。</param>
        /// <returns>创建并校验成功返回 true；已有文件时返回 false。</returns>
        internal static bool TryCreate(string path)
        {
            if (File.Exists(path)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] file = ProjectSaveKeyProvider.GenerateFile();
            try
            {
                ProjectKeyFileWriter.WriteNew(path, file);
                return true;
            }
            finally
            {
                Array.Clear(file, 0, file.Length);
            }
        }

        /// <summary>校验原文件并独立备份，在原目录原子替换。不迁移存档。</summary>
        /// <param name="path">已有的项目存档密钥文件路径。</param>
        /// <param name="selectBackup">确认风险后返回工程外的新备份路径，取消时返回空值。</param>
        /// <returns>替换成功返回 true；取消选择时返回 false。</returns>
        internal static bool TryReplace(string path, Func<string> selectBackup)
        {
            byte[] original = File.ReadAllBytes(path);
            try
            {
                if (!ProjectSaveKeyProvider.IsValidFile(original))
                    throw new IOException("SaveKey.bytes 文件无效，请恢复原密钥，不能直接更换。");
                string backup = selectBackup();
                if (string.IsNullOrEmpty(backup)) return false;
                backup = Path.GetFullPath(backup);
                string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (backup.StartsWith(project, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("旧密钥必须保存在 Unity 工程之外，避免随包发布或提交。");
                if (File.Exists(backup))
                    throw new IOException("备份文件已存在，请选择新文件名。");

                ProjectKeyFileWriter.WriteNew(backup, original);
                byte[] file = ProjectSaveKeyProvider.GenerateFile();
                try
                {
                    ProjectKeyFileWriter.Replace(path, original, file);
                    return true;
                }
                finally
                {
                    Array.Clear(file, 0, file.Length);
                }
            }
            finally
            {
                Array.Clear(original, 0, original.Length);
            }
        }
    }
}
