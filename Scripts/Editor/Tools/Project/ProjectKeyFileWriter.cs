using System;
using System.IO;
using System.Security.Cryptography;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor
{
    /// <summary>各用途独立生成密钥，只共享文件提交和校验。</summary>
    public static class ProjectKeyFileWriter
    {
        /// <summary>为 Config 或资源扩展生成独立内容密钥，由入口负责确认更换。</summary>
        public static void WriteContentKey(string path, bool replace)
        {
            byte[] original = replace ? File.ReadAllBytes(path) : null;
            byte[] key = new byte[32];
            byte[] offset = new byte[1];
            byte[] file = null;
            try
            {
                using (var random = RandomNumberGenerator.Create())
                {
                    random.GetBytes(key);
                    random.GetNonZeroBytes(offset);
                }
                file = ConfigKeyFile.Encode(key, offset[0]);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (replace) Replace(path, original, file);
                else WriteNew(path, file);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
                if (file != null) Array.Clear(file, 0, file.Length);
                if (original != null) Array.Clear(original, 0, original.Length);
            }
        }

        /// <summary>原文件仍与确认时一致才提交。临时文件不作为 Unity 资源导入。</summary>
        internal static void Replace(string path, byte[] original, byte[] file)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + "~";
            WriteNew(temporary, file);
            try
            {
                using (var stream = File.OpenRead(path)) VerifyContents(stream, original);
                File.Replace(temporary, path, null);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private static void VerifyContents(FileStream stream, byte[] expected)
        {
            stream.Position = 0;
            if (stream.Length != expected.Length)
                throw new IOException("密钥文件长度不符，操作已停止。");
            foreach (byte value in expected)
            {
                if (stream.ReadByte() != value)
                    throw new IOException("密钥文件内容校验失败，操作已停止。");
            }
        }

        /// <summary>独占创建并回读验证，不覆盖任何已有文件。</summary>
        internal static void WriteNew(string path, byte[] file)
        {
            // 只清理本次成功新建但写入失败的文件，不能删除其他进程先创建的同名文件。
            var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            try
            {
                using (stream)
                {
                    stream.Write(file, 0, file.Length);
                    stream.Flush(true);
                    VerifyContents(stream, file);
                }
            }
            catch
            {
                File.Delete(path);
                throw;
            }
        }
    }
}
