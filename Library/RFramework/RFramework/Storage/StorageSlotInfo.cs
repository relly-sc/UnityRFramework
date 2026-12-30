using System;

namespace RFramework
{
    /// <summary>一个持久化存档槽位的文件元数据。</summary>
    public sealed class StorageSlotInfo
    {
        /// <summary>创建槽位信息。</summary>
        public StorageSlotInfo(string slotName, long size, DateTime lastWriteTimeUtc, bool hasBackup)
            : this(slotName, size, lastWriteTimeUtc, hasBackup, true)
        {
        }

        /// <summary>创建槽位信息；缺少主档时，大小和时间取自可尝试读取的备份。</summary>
        public StorageSlotInfo(string slotName, long size, DateTime lastWriteTimeUtc, bool hasBackup, bool hasPrimary)
        {
            SlotName = slotName;
            Size = size;
            LastWriteTimeUtc = lastWriteTimeUtc;
            HasBackup = hasBackup;
            HasPrimary = hasPrimary;
        }

        /// <summary>槽位名称。</summary>
        public string SlotName { get; }
        /// <summary>正式文件或仅存备份的字节数。</summary>
        public long Size { get; }
        /// <summary>最后写入时间（UTC）。</summary>
        public DateTime LastWriteTimeUtc { get; }
        /// <summary>是否存在备份文件。</summary>
        public bool HasBackup { get; }
        /// <summary>是否存在主档；仅有备份不代表文件或业务数据已通过校验。</summary>
        public bool HasPrimary { get; }
    }
}
