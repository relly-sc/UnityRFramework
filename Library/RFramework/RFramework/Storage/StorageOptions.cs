namespace RFramework
{
    /// <summary>存档数据保护模式。</summary>
    public enum StorageProtectionMode
    {
        /// <summary>不加密。</summary>
        None = 0,

        /// <summary>加密并认证完整性。</summary>
        EncryptedAndAuthenticated = 1
    }

    /// <summary>存档压缩模式。</summary>
    public enum StorageCompressionMode
    {
        /// <summary>不压缩。</summary>
        None = 0,

        /// <summary>使用 GZip 压缩。</summary>
        GZip = 1
    }

    /// <summary>控制一次存档保存或加载的行为。</summary>
    public sealed class StorageOptions
    {
        /// <summary>新存档使用的项目密钥标识；不与旧版设备密钥共用标识。</summary>
        public const string DefaultKeyId = "ProjectSaveKey.v1";

        // 区分未指定与显式设置为 None、false 或 1，组件只为前者补齐面板默认值。
        private int? version;
        private StorageProtectionMode? protectionMode;
        private string keyId = DefaultKeyId;
        private bool keyIdSpecified;
        private StorageCompressionMode? compressionMode;
        private bool? createBackup;
        private bool? recoverFromBackup;

        /// <summary>当前业务存档版本。</summary>
        public int Version { get => version ?? 1; set => version = value; }

        /// <summary>数据保护模式，默认不加密。</summary>
        public StorageProtectionMode ProtectionMode
        {
            get => protectionMode ?? StorageProtectionMode.None;
            set => protectionMode = value;
        }

        /// <summary>加密时使用的密钥标识。</summary>
        public string KeyId
        {
            get => keyId;
            set { keyId = value; keyIdSpecified = true; }
        }

        /// <summary>压缩模式，默认不压缩。</summary>
        public StorageCompressionMode CompressionMode
        {
            get => compressionMode ?? StorageCompressionMode.None;
            set => compressionMode = value;
        }

        /// <summary>覆盖正式存档时是否保留上一份备份。</summary>
        public bool CreateBackup { get => createBackup ?? true; set => createBackup = value; }

        /// <summary>主存档缺失或损坏时是否尝试读取备份；取消、密钥不可用、模式不匹配或迁移失败不自动回退。</summary>
        /// <remarks>LoadBackupAsync 始终只读备份，不使用此选项。业务校验失败后由调用方决定是否显式读取备份。</remarks>
        public bool RecoverFromBackup { get => recoverFromBackup ?? true; set => recoverFromBackup = value; }

        /// <summary>复制选项，用给定默认值填补未显式设置的字段，不修改任何输入对象。</summary>
        public StorageOptions WithDefaults(StorageOptions defaults)
        {
            if (defaults == null) throw new System.ArgumentNullException(nameof(defaults));
            return new StorageOptions
            {
                Version = version ?? defaults.Version,
                ProtectionMode = protectionMode ?? defaults.ProtectionMode,
                KeyId = keyIdSpecified ? keyId : defaults.KeyId,
                CompressionMode = compressionMode ?? defaults.CompressionMode,
                CreateBackup = createBackup ?? defaults.CreateBackup,
                RecoverFromBackup = recoverFromBackup ?? defaults.RecoverFromBackup
            };
        }
    }
}
