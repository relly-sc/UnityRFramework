using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RFramework;
using UnityEngine;

namespace UnityRFramework.Runtime
{
    /// <summary>存档模块的 Unity 入口组件。</summary>
    [AddComponentMenu("UnityRFramework/Storage")]
    [DisallowMultipleComponent]
    public sealed class StorageComponent : UnityRFrameworkComponent
    {
        private const string DefaultHelperTypeName =
            "UnityRFramework.Runtime.DefaultStorageHelper";
        private const string DefaultSerializerTypeName =
            "UnityRFramework.Runtime.JsonStorageSerializer";

        [SerializeField]
        [Tooltip("存档文件辅助器类型全名。")]
        private string storageHelperTypeName = DefaultHelperTypeName;

        [SerializeField]
        [Tooltip("存档序列化器类型全名。")]
        private string storageSerializerTypeName = DefaultSerializerTypeName;

        [SerializeField]
        [Tooltip("Application.persistentDataPath 下的存档子目录。")]
        private string storageDirectoryName = "Saves";

        [SerializeField]
        [Min(1)]
        [Tooltip("默认业务存档版本。")]
        private int defaultVersion = 1;

        [SerializeField]
        [Tooltip("默认存档压缩方式。")]
        private StorageCompressionMode defaultCompressionMode = StorageCompressionMode.None;

        [SerializeField]
        [Tooltip("默认存档保护方式。启用时从 Resources 加载独立的项目存档密钥。")]
        private StorageProtectionMode defaultProtectionMode = StorageProtectionMode.None;

        [SerializeField]
        [Tooltip("默认是否保留上一份存档备份。")]
        private bool createBackupByDefault = true;

        [SerializeField]
        [Tooltip("主存档损坏时默认是否尝试读取备份。")]
        private bool recoverFromBackupByDefault = true;

        private IStorageModule storageModule;

        /// <summary>当前存档根目录。</summary>
        public string StorageRootPath { get; private set; }

        /// <summary>项目存档密钥初始化失败原因；未启用或成功时为空。</summary>
        public string SaveKeyError { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            storageModule = RFrameworkModuleHost.Get<IStorageModule>();
            InstallHelper();
            InstallSerializer();
            InstallDefaultDataProtection();
        }

        /// <summary>替换平台文件系统辅助器。</summary>
        public void SetHelper(IStorageHelper helper)
        {
            GetStorageModule().SetHelper(helper);
        }

        /// <summary>替换存档序列化器。</summary>
        public void SetSerializer(IStorageSerializer serializer)
        {
            storageModule.SetSerializer(serializer);
        }

        /// <summary>注入或移除存档数据保护器。</summary>
        public void SetDataProtector(IDataProtector protector)
        {
            GetStorageModule().SetDataProtector(protector);
            if (protector != null) SaveKeyError = string.Empty;
        }

        /// <summary>使用项目的 SaveKey.bytes 内容；校验失败时阻止写入，不回退到其他密钥。</summary>
        public void SetProjectSaveKey(byte[] file)
        {
            SetDataProtector(null);
            try
            {
                var provider = new ProjectSaveKeyProvider(file);
                SetDataProtector(new DefaultDataProtector(provider));
            }
            catch (Exception exception)
            {
                SaveKeyError = exception.Message;
                throw;
            }
        }

        /// <summary>保存槽位；未指定的选项继承 Inspector 默认值。</summary>
        /// <exception cref="RFrameworkException">项目存档密钥初始化失败尚未解决，拒绝保存，包括显式明文选项。</exception>
        public Task<StorageResult> SaveAsync<T>(
            string slotName, T data, StorageOptions options = null,
            CancellationToken ct = default(CancellationToken))
        {
            ThrowIfSaveKeyInitializationFailed();
            return GetStorageModule().SaveAsync(slotName, data, ResolveOptions(options), ct);
        }

        /// <summary>写入固定的自动存档槽位；普通保存接口不能覆盖该槽位。</summary>
        /// <exception cref="RFrameworkException">项目存档密钥初始化失败尚未解决，拒绝保存。</exception>
        public Task<StorageResult> SaveAutoAsync<T>(
            T data, StorageOptions options = null,
            CancellationToken ct = default(CancellationToken))
        {
            ThrowIfSaveKeyInitializationFailed();
            return GetStorageModule().SaveAutoAsync(
                data, ResolveOptions(options), ct);
        }

        /// <summary>加载槽位；未指定的选项继承 Inspector 默认值。</summary>
        public Task<StorageLoadResult<T>> LoadAsync<T>(
            string slotName, StorageOptions options = null,
            IStorageMigration<T> migration = null,
            CancellationToken ct = default(CancellationToken))
        {
            return GetStorageModule().LoadAsync(
                slotName, ResolveOptions(options), migration, ct);
        }

        /// <summary>只加载槽位备份并按需迁移，不改写主档或备份；成功后仍需业务校验。</summary>
        /// <remarks>未提供选项时使用 Inspector 默认值；忽略 RecoverFromBackup，成功结果标记来自备份。</remarks>
        public Task<StorageLoadResult<T>> LoadBackupAsync<T>(
            string slotName, StorageOptions options = null,
            IStorageMigration<T> migration = null,
            CancellationToken ct = default(CancellationToken))
        {
            return GetStorageModule().LoadBackupAsync<T>(
                slotName, ResolveOptions(options), migration, ct);
        }

        /// <summary>删除槽位及其备份。</summary>
        public Task<StorageResult> DeleteAsync(
            string slotName, CancellationToken ct = default(CancellationToken))
        {
            return storageModule.DeleteAsync(slotName, ct);
        }

        /// <summary>仅检查主档是否存在；仅剩备份时请查询槽位列表。</summary>
        public Task<bool> ExistsAsync(
            string slotName, CancellationToken ct = default(CancellationToken))
        {
            return storageModule.ExistsAsync(slotName, ct);
        }

        /// <summary>列举现有槽位。</summary>
        public Task<IReadOnlyList<StorageSlotInfo>> GetSlotsAsync(
            CancellationToken ct = default(CancellationToken))
        {
            return storageModule.GetSlotsAsync(ct);
        }

        private StorageOptions ResolveOptions(StorageOptions options)
        {
            StorageOptions defaults = CreateDefaultOptions();
            return options == null ? defaults : options.WithDefaults(defaults);
        }

        /// <summary>创建当前组件读写默认值的独立副本，修改副本不会改变面板或其他请求。</summary>
        public StorageOptions CreateDefaultOptions()
        {
            return new StorageOptions
            {
                Version = Math.Max(1, defaultVersion),
                CompressionMode = defaultCompressionMode,
                ProtectionMode = defaultProtectionMode,
                CreateBackup = createBackupByDefault,
                RecoverFromBackup = recoverFromBackupByDefault
            };
        }

        private void ThrowIfSaveKeyInitializationFailed()
        {
            if (!string.IsNullOrEmpty(SaveKeyError))
                throw new RFrameworkException("Storage key is unavailable; saving is blocked until key initialization is resolved. " + SaveKeyError);
        }

        private void InstallDefaultDataProtection()
        {
            if (defaultProtectionMode != StorageProtectionMode.EncryptedAndAuthenticated) return;
            byte[] bytes = null;
            try
            {
                TextAsset asset = Resources.Load<TextAsset>(ProjectSaveKeyProvider.ResourcePath);
                bytes = asset != null ? asset.bytes : null;
                SetProjectSaveKey(bytes);
            }
            catch (Exception exception)
            {
                SetDataProtector(null);
                SaveKeyError = exception.Message;
                Debug.LogError("项目存档密钥初始化失败：" + exception.Message, this);
            }
            finally
            {
                if (bytes != null) Array.Clear(bytes, 0, bytes.Length);
            }
        }

        private IStorageModule GetStorageModule()
        {
            return storageModule ?? (storageModule = RFrameworkModuleHost.Get<IStorageModule>());
        }

        private void InstallHelper()
        {
            if (string.IsNullOrWhiteSpace(storageHelperTypeName))
                storageHelperTypeName = DefaultHelperTypeName;

            StorageHelperBase helper = ComponentFactory.Create<StorageHelperBase>(
                storageHelperTypeName, null);
            if (helper == null)
            {
                throw new RFrameworkException(
                    $"Storage helper '{storageHelperTypeName}' is missing or invalid.");
            }

            helper.name = helper.GetType().Name + " (Storage Helper)";
            helper.transform.SetParent(transform);
            string directory = string.IsNullOrWhiteSpace(storageDirectoryName)
                ? "Saves"
                : storageDirectoryName.Trim();
            if (Path.IsPathRooted(directory))
            {
                throw new RFrameworkException("Storage directory name must be a relative child path.");
            }

            string persistentRoot = Path.GetFullPath(Application.persistentDataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            StorageRootPath = Path.GetFullPath(Path.Combine(persistentRoot, directory));
            if (!StorageRootPath.StartsWith(persistentRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new RFrameworkException(
                    "Storage directory must remain inside Application.persistentDataPath.");
            }
            helper.Initialize(StorageRootPath);
            SetHelper(helper);
        }

        private void InstallSerializer()
        {
            if (string.IsNullOrWhiteSpace(storageSerializerTypeName))
                storageSerializerTypeName = DefaultSerializerTypeName;

            Type type = Utility.Assembly.GetType(storageSerializerTypeName);
            if (type == null || !typeof(IStorageSerializer).IsAssignableFrom(type))
            {
                throw new RFrameworkException(
                    $"Storage serializer '{storageSerializerTypeName}' is missing or invalid.");
            }

            try
            {
                storageModule.SetSerializer((IStorageSerializer)Activator.CreateInstance(type));
            }
            catch (Exception exception)
            {
                throw new RFrameworkException(
                    $"Storage serializer '{storageSerializerTypeName}' could not be created.",
                    exception);
            }
        }
    }
}
