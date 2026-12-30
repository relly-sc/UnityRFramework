using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RFramework;
using UnityEngine.Scripting;

namespace UnityRFramework.Runtime
{
    /// <summary>使用本地文件系统实现原子提交和备份的默认存档辅助器。</summary>
    [Preserve]
    public sealed class DefaultStorageHelper : StorageHelperBase
    {
        private const string SaveExtension = ".save";
        private const string BackupExtension = ".bak";
        private const string PreviousBackupExtension = ".bak.previous";
        private const string TemporaryExtension = ".tmp";
        private const string RollbackExtension = ".rollback";

        private string rootDirectory;

        /// <inheritdoc />
        public override void Initialize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new RFrameworkException("Storage root directory is invalid.");
            }

            rootDirectory = Path.GetFullPath(value);
            Directory.CreateDirectory(rootDirectory);
            // 兼容旧的两次移动及不支持 Replace 的平台。只恢复已提交过的主档，不提升临时文件。
            foreach (string rollback in Directory.GetFiles(rootDirectory, "*" + SaveExtension + RollbackExtension))
            {
                string target = rollback.Substring(0, rollback.Length - RollbackExtension.Length);
                if (!File.Exists(target)) File.Move(rollback, target);
                else TryCleanAfterCommit(rollback);
            }
        }

        /// <inheritdoc />
        public override async Task WriteAtomicAsync(
            string slotName, byte[] data, bool createBackup, CancellationToken ct)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            string target = GetPath(slotName);
            string backup = target + BackupExtension;
            string temporary = target + TemporaryExtension;
            Directory.CreateDirectory(rootDirectory);

            try
            {
                using (FileStream stream = new FileStream(
                    temporary, FileMode.Create, FileAccess.Write, FileShare.None,
                    81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await stream.WriteAsync(data, 0, data.Length, ct).ConfigureAwait(false);
                    await stream.FlushAsync(ct).ConfigureAwait(false);
                    stream.Flush(true);
                }

                ct.ThrowIfCancellationRequested();
                CommitTemporaryFile(temporary, target, backup, createBackup);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        /// <inheritdoc />
        public override async Task<byte[]> ReadAsync(
            string slotName, bool backup, CancellationToken ct)
        {
            string target = GetPath(slotName);
            string path = backup ? GetReadableBackup(target) : target;
            using (FileStream stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                if (stream.Length > int.MaxValue)
                {
                    throw new IOException("Storage file is too large.");
                }

                byte[] data = new byte[(int)stream.Length];
                int offset = 0;
                while (offset < data.Length)
                {
                    int read = await stream.ReadAsync(
                        data, offset, data.Length - offset, ct).ConfigureAwait(false);
                    if (read == 0) throw new EndOfStreamException("Storage file is truncated.");
                    offset += read;
                }
                return data;
            }
        }

        /// <inheritdoc />
        public override Task DeleteAsync(string slotName, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            string target = GetPath(slotName);
            DeleteIfExists(target + RollbackExtension);
            DeleteIfExists(target);
            DeleteIfExists(target + BackupExtension);
            DeleteIfExists(target + PreviousBackupExtension);
            DeleteIfExists(target + TemporaryExtension);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override Task<bool> ExistsAsync(string slotName, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(File.Exists(GetPath(slotName)));
        }

        /// <inheritdoc />
        public override Task<IReadOnlyList<StorageSlotInfo>> GetSlotsAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var result = new List<StorageSlotInfo>();
            if (!Directory.Exists(rootDirectory))
            {
                return Task.FromResult<IReadOnlyList<StorageSlotInfo>>(result);
            }

            // 主档优先；备份轮换中断时也只列举一次，临时文件不构成槽位。
            foreach (string path in Directory.EnumerateFiles(rootDirectory, "*" + SaveExtension + "*"))
            {
                ct.ThrowIfCancellationRequested();
                bool hasPrimary = path.EndsWith(SaveExtension, StringComparison.Ordinal);
                string target = path;
                if (!hasPrimary)
                {
                    if (path.EndsWith(SaveExtension + BackupExtension, StringComparison.Ordinal))
                        target = path.Substring(0, path.Length - BackupExtension.Length);
                    else if (path.EndsWith(SaveExtension + PreviousBackupExtension, StringComparison.Ordinal))
                        target = path.Substring(0, path.Length - PreviousBackupExtension.Length);
                    else
                        continue;
                    if (File.Exists(target) || path != GetReadableBackup(target)) continue;
                }

                FileInfo info = new FileInfo(path);
                if (!info.Exists) continue;
                result.Add(new StorageSlotInfo(
                    Path.GetFileNameWithoutExtension(target),
                    info.Length,
                    info.LastWriteTimeUtc,
                    !hasPrimary || File.Exists(GetReadableBackup(target)),
                    hasPrimary));
            }
            result.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.SlotName, b.SlotName));
            return Task.FromResult<IReadOnlyList<StorageSlotInfo>>(result);
        }

        private static void CommitTemporaryFile(
            string temporary, string target, string backup, bool createBackup)
        {
            if (!File.Exists(target))
            {
                File.Move(temporary, target);
                return;
            }

            if (createBackup)
            {
                // 先保留旧备份。主档被占用或平台不支持替换时，仍能恢复原来的两份文件。
                string previous = target + PreviousBackupExtension;
                if (File.Exists(backup))
                {
                    DeleteIfExists(previous);
                    File.Move(backup, previous);
                }
                try
                {
                    ReplaceWithBackup(temporary, target, backup);
                }
                catch
                {
                    if (!File.Exists(backup) && File.Exists(previous)) File.Move(previous, backup);
                    throw;
                }

                // 新主档与备份都已提交，清理失败留给下次轮换，不能误报本次保存失败。
                TryCleanAfterCommit(previous);
                return;
            }

            string rollback = target + RollbackExtension;
            DeleteIfExists(rollback);
            ReplaceWithBackup(temporary, target, rollback);
            TryCleanAfterCommit(rollback);
        }

        private static void TryCleanAfterCommit(string path)
        {
            try { DeleteIfExists(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void ReplaceWithBackup(string temporary, string target, string backup)
        {
            try
            {
                File.Replace(temporary, target, backup, true);
                return;
            }
            catch (PlatformNotSupportedException) { }
            catch (IOException) when (File.Exists(temporary) && File.Exists(target) && !File.Exists(backup))
            {
                // 部分移动平台不支持 Replace，仅在文件仍处于初始状态时尝试移动。
            }

            File.Move(target, backup);
            try
            {
                File.Move(temporary, target);
            }
            catch
            {
                if (!File.Exists(target) && File.Exists(backup)) File.Move(backup, target);
                throw;
            }
        }

        private static string GetReadableBackup(string target)
        {
            // 上次轮换若被进程退出打断，读档也能找到尚未归位的旧备份。
            string backup = target + BackupExtension;
            string previous = target + PreviousBackupExtension;
            return !File.Exists(backup) && File.Exists(previous) ? previous : backup;
        }

        private string GetPath(string slotName)
        {
            if (string.IsNullOrEmpty(rootDirectory))
            {
                throw new RFrameworkException("Storage helper is not initialized.");
            }

            string fileName = slotName + SaveExtension;
            string path = Path.GetFullPath(Path.Combine(rootDirectory, fileName));
            string root = rootDirectory.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new RFrameworkException("Storage slot resolves outside the storage root.");
            }
            return path;
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
