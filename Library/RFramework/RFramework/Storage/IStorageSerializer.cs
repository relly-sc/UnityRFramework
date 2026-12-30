namespace RFramework
{
    /// <summary>存档对象与字节数据之间的可替换序列化契约。</summary>
    public interface IStorageSerializer
    {
        /// <summary>序列化存档对象。</summary>
        byte[] Serialize<T>(T data);

        /// <summary>反序列化存档对象。</summary>
        T Deserialize<T>(byte[] data);
    }

    /// <summary>业务存档版本迁移契约。</summary>
    /// <typeparam name="T">存档数据类型。</typeparam>
    public interface IStorageMigration<T>
    {
        /// <summary>将旧版本数据迁移到目标版本。</summary>
        T Migrate(T data, int fromVersion, int targetVersion);
    }

    /// <summary>旧档无法直接反序列化为当前类型时，由迁移器先读取旧结构，再执行 Migrate。</summary>
    public interface IStorageLegacyReader<T> : IStorageMigration<T>
    {
        /// <summary>按旧版本读取已解封的序列化内容，返回用于迁移的对象。不得保留输入缓冲区。</summary>
        T DeserializeLegacy(IStorageSerializer serializer, byte[] data, int fromVersion);
    }
}
