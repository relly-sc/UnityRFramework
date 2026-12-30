# Sample.Storage

Storage 存档模块的独立轻量验收 Sample，仅依赖 UnityRFramework 核心。

## 使用方法

1. 在 Package Manager 中导入 `Sample.Storage`。
2. 打开 `GameAssets/Scenes/StorageAcceptance.unity`。
3. 运行场景，通过中文界面测试普通保存、读取、删除、多槽位、GZip 压缩、加密认证、备份恢复和自动档。
4. 验证软重启或构建 Player 前，将该场景添加到 Build Settings，并放在第 0 个启用位置。
5. 保存后执行“软重启框架”或完整退出并重新启动 Player，再读取相同槽位。

框架软重启会重载 Build Settings 的 0 号启动场景。Sample 不会自动修改项目的场景列表；
位置不正确时，“软重启框架”按钮会显示提示，不会跳转到其他 Demo。

场景使用独立目录 `Application.persistentDataPath/SampleStorage` ，不会操作其他 Demo 的存档。

## 自动存档槽位

“写入自动档”和“读取自动档”不使用手动槽位下拉框。核心 Storage 提供固定的 `StorageSlotNames.AutoSave` 自动存档槽位。业务在重大选择确认、Boss 结算、传送或地图切换完成等时机调用：

```csharp
StorageResult result = await GameEntry.Storage.SaveAutoAsync(data, options);
```

该槽位可以使用 `LoadAsync(StorageSlotNames.AutoSave, ...)` 读取，也会出现在槽位列表中；
普通手动保存会拒绝 `auto`、`Auto`、`AUTO` 等所有大小写变体，防止在大小写不敏感的文件系统上覆盖自动存档。

## 备份规则

- 首次保存某个槽位时没有旧文件，因此不会产生备份。
- 正常情况下再次保存同一槽位且 `CreateBackup` 开启时，覆盖前的主存档成为 `.save.bak`。
- 主档替换成功后只保留上一份备份。若写入因主档占用而失败，原主档和旧备份均保留。
- 轮换期间的旧备份暂存为 `.save.bak.previous`。如果进程中断且常规备份缺失，读档会使用该文件。
- 删除槽位会同时删除主存档、备份和临时文件。
- 读取时的加密和压缩选项必须与主存档一致；选项不匹配会明确报错，不会回退到旧配置的备份。
- “验证损坏后恢复”会读取当前槽位已有数据，覆盖一次以生成备份，再损坏主存档；恢复结果应与执行按钮前保存的数据一致。自动恢复后下一次成功写入保留有效备份，之后恢复正常轮换。

## 项目存档密钥

- 无密钥也能运行示例，此时加密开关禁用。示例的加密选项启动时默认关闭；读取已加密的槽位前需重新勾选“加密并认证”。
- 新项目在框架入口存档组件（`StorageComponent`）的“默认数据保护”（Default Data Protection，译名，`defaultProtectionMode`）中选择“项目级加密”（`StorageProtectionMode.EncryptedAndAuthenticated`），点击“首次生成 SaveKey.bytes”。示例自身可保持“不加密”（`StorageProtectionMode.None`）默认值，重启后按次选择。
- 固定路径为 `Assets/Resources/UnityRFramework/SaveKey.bytes`。现有项目请恢复原文件，不要重新生成；密钥损坏时示例停止操作。示例不会创建、更换或删除密钥。
- 旧版安装级密文需在升级前用原程序与原密钥迁出；项目密钥不能还原旧密文。请勿在正式数据上执行损坏测试。

若需要重新生成场景，执行 `UnityRFramework/Samples/生成存档验收场景`。
