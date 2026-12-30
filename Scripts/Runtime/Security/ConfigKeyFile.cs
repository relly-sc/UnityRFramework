using System;
using RFramework;

namespace UnityRFramework.Runtime
{
    /// <summary>读取和生成经过简单偏移混淆的 Config 密钥文件。</summary>
    public static class ConfigKeyFile
    {
        public const string DefaultKeyId = "config-v1";
        public const string DefaultKeyResourcePath = "UnityRFramework/ConfigKey";
        private static readonly byte[] Magic = { (byte)'U', (byte)'R', (byte)'F', (byte)'K' };

        /// <summary>生成配置密钥文件内容，保持既有文件格式。</summary>
        public static byte[] Encode(byte[] key, byte offset) =>
            ProjectKeyFileCodec.Encode(key, offset, Magic);

        /// <summary>读取并校验配置密钥文件。</summary>
        public static byte[] Decode(byte[] fileBytes) =>
            ProjectKeyFileCodec.Decode(fileBytes, Magic);
    }

    /// <summary>项目密钥文件共用格式；不同用途由独立文件头区分，偏移混淆不提供保密保证。</summary>
    internal static class ProjectKeyFileCodec
    {
        private const byte Version = 1;
        private const int KeySize = 32;
        private const int FileSize = 42;

        /// <summary>生成密钥文件内容。</summary>
        internal static byte[] Encode(byte[] key, byte offset, byte[] magic)
        {
            if (key == null || key.Length != KeySize)
            {
                throw new RFrameworkException("Project key must contain exactly 32 bytes.");
            }

            byte[] result = new byte[FileSize];
            Buffer.BlockCopy(magic, 0, result, 0, magic.Length);
            result[4] = Version;
            result[5] = offset;
            for (int i = 0; i < KeySize; i++)
            {
                result[6 + i] = unchecked((byte)(key[i] + offset));
            }

            byte[] checksum = Utility.Verifier.GetCrc32Bytes(
                Utility.Verifier.GetCrc32(key));
            Buffer.BlockCopy(checksum, 0, result, 38, checksum.Length);
            return result;
        }

        /// <summary>读取并校验密钥文件。</summary>
        internal static byte[] Decode(byte[] fileBytes, byte[] magic)
        {
            if (fileBytes == null || fileBytes.Length != FileSize)
            {
                throw new RFrameworkException("Project key file format is invalid.");
            }

            for (int i = 0; i < magic.Length; i++)
            {
                if (fileBytes[i] != magic[i])
                {
                    throw new RFrameworkException("Project key file magic is invalid.");
                }
            }

            if (fileBytes[4] != Version)
            {
                throw new RFrameworkException("Project key file version is unsupported.");
            }

            byte offset = fileBytes[5];
            byte[] key = new byte[KeySize];
            for (int i = 0; i < KeySize; i++)
            {
                key[i] = unchecked((byte)(fileBytes[6 + i] - offset));
            }

            byte[] checksum = Utility.Verifier.GetCrc32Bytes(
                Utility.Verifier.GetCrc32(key));
            for (int i = 0; i < checksum.Length; i++)
            {
                if (fileBytes[38 + i] != checksum[i])
                {
                    Array.Clear(key, 0, key.Length);
                    throw new RFrameworkException("Project key file checksum is invalid.");
                }
            }

            return key;
        }
    }
}
