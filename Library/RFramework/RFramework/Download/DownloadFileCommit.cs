using System;
using System.IO;

namespace RFramework
{
    /// <summary>仅在传输完成后提交同目录的临时文件。</summary>
    internal static class DownloadFileCommit
    {
        /// <summary>优先原子替换；平台不支持时先保留可回滚的旧文件。</summary>
        internal static void Commit(string partialPath, string targetPath, bool overwrite)
        {
            if (!File.Exists(targetPath))
            {
                File.Move(partialPath, targetPath);
                return;
            }

            if (!overwrite)
            {
                throw new RFrameworkException($"DownloadModule: target file already exists: '{targetPath}'.");
            }

            try
            {
                File.Replace(partialPath, targetPath, null);
            }
            catch (PlatformNotSupportedException)
            {
                string backup = targetPath + ".rollback." + Guid.NewGuid().ToString("N");
                File.Move(targetPath, backup);
                try
                {
                    File.Move(partialPath, targetPath);
                }
                catch
                {
                    if (!File.Exists(targetPath)) File.Move(backup, targetPath);
                    throw;
                }

                try { File.Delete(backup); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
