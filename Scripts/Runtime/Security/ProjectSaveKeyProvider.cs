using System;
using RFramework;

namespace UnityRFramework.Runtime
{
    /// <summary>只接受项目专用的存档密钥文件，不复用配置或资源包密钥。</summary>
    public sealed class ProjectSaveKeyProvider : IKeyProvider
    {
        /// <summary>项目存档独立的密钥标识，不接受旧版设备密钥标识。</summary>
        public const string KeyId = StorageOptions.DefaultKeyId;

        /// <summary>项目存档密钥在 Resources 中的固定路径。</summary>
        public const string ResourcePath = "UnityRFramework/SaveKey";

        private static readonly byte[] Header = { (byte)'U', (byte)'R', (byte)'S', (byte)'K' };
        private const int KeySize = 32;
        private readonly byte[] key;

        /// <summary>校验项目文件并复制密钥，不保留调用方缓冲区。</summary>
        public ProjectSaveKeyProvider(byte[] file)
        {
            try
            {
                key = ProjectKeyFileCodec.Decode(file, Header);
            }
            catch (RFrameworkException exception)
            {
                throw new RFrameworkException("SaveKey.bytes is missing or invalid. Restore the original project save key.", exception);
            }
        }

        /// <summary>检查用途、版本和文件损坏；校验和不代替对存档本身的认证。</summary>
        public static bool IsValidFile(byte[] file)
        {
            try
            {
                byte[] decoded = ProjectKeyFileCodec.Decode(file, Header);
                Array.Clear(decoded, 0, decoded.Length);
                return true;
            }
            catch (RFrameworkException)
            {
                return false;
            }
        }

#if UNITY_EDITOR
        /// <summary>仅生成独立的新文件内容，首次创建和经确认的更换由编辑器工具负责。</summary>
        public static byte[] GenerateFile()
        {
            byte[] data = new byte[KeySize];
            byte[] offset = new byte[1];
            try
            {
                using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
                {
                    random.GetBytes(data);
                    random.GetNonZeroBytes(offset);
                }
                return ProjectKeyFileCodec.Encode(data, offset[0], Header);
            }
            finally
            {
                Array.Clear(data, 0, data.Length);
            }
        }
#endif

        /// <inheritdoc />
        public bool TryGetKey(string keyId, out byte[] result)
        {
            result = keyId == KeyId ? (byte[])key.Clone() : null;
            return result != null;
        }
    }
}
