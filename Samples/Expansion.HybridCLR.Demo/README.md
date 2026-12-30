# Expansion.HybridCLR.Demo

这是 `Expansion.YooAsset.Demo` 的可选代码热更新覆盖层。它复用已有的官方 Demo 业务、更新 UI
和资源热更流程，但使用独立的 `ExpansionHybridCLRDemoPackage`、收集分组、生成预制体、
启动场景与 Host 发布目录，并增加 HybridCLR DLL、AOT 补充元数据、代码版本 Manifest
与热更新入口 UI。

不需要代码热更新的项目只导入 `Expansion.YooAsset.Demo`，无需导入本 Sample。

从旧版示例升级后，若热更输出目录仍指向已不存在的官方示例路径，使用 HybridCLR 构建配置资产的上下文菜单“修正示例热更输出目录”。操作支持撤销，仅修正失效的官方示例路径；加载配置和构建校验不会自动修改资产。

## 导入依赖

按以下顺序导入并安装：

1. `Sample.Demo`
2. `Expansion.YooAsset`，并安装 YooAsset 3.0.5+
3. `Expansion.UniTask`，并安装 UniTask
4. `Expansion.YooAsset.Demo`
5. `Expansion.HybridCLR`，固定安装 HybridCLR 10.0.0
6. `Expansion.HybridCLR.Demo`
7. 执行 `HybridCLR/Installer...` 完成 HybridCLR 本机初始化

升级到 2.0.0 时先备份并移出旧版扩展和 Demo，重新安装匹配的原生环境，再按首次构建流程重建主包及资源。不能沿用旧版 Player 或 AOT 基线。Demo 菜单使用自身的必需 AOT 程序集列表（Required AOT Assemblies，译名，`RequiredAotAssemblies`）；框架构建工具则读取步骤配置资产的 AOT 补充元数据程序集（Patch AOT Assemblies，`PatchAotAssemblies`）。

## 首次构建（Host 联机模式）

1. 切换到目标平台。
2. 执行
   `UnityRFramework/Expansion/HybridCLR Demo/重建当前平台覆盖层`。
   工具会设置 IL2CPP、执行 HybridCLR `Generate/All`、在本 Sample 的 `Generated` 目录
   创建独立框架预制体和序列化 UGUI、重建独立启动场景，并追加 `hotupdate` 收集规则。
3. 为 `ExpansionHybridCLRDemoPackage` 准备内置目录。全部资源远程时，通过
   `UnityRFramework/Expansion/YooAsset/内置资源清单工具` 选择该 Package 并生成空
   `BuiltinCatalog`；存在内置 Bundle 时，按实际内置文件生成 Catalog。不能复用
   纯资源 Demo 的 `ExpansionDemoPackage` 的 Catalog。
4. 构建该平台 Player。此步骤会生成与该 Player 严格对应的裁剪后 AOT 程序集。
5. 执行
   `UnityRFramework/Expansion/HybridCLR Demo/构建 Host Package`。工具只重编热更新 DLL，
   并使用第 4 步 Player 留下的 AOT 裁剪产物生成 Manifest 和 Host Package，产物发布到
   `Bundles/ExpansionHybridCLRDemoServer`。不要在第 4、5 步之间再次执行 `Generate/All`。
   工具会校验 Player Build 后记录的 AOT 哈希；缺少基线或文件被改写时会拒绝发布。
6. 按 `Expansion.YooAsset.Demo` README 配置 Host URL 和本地 HTTP 服务，但使用本 Sample 的
   `ExpansionHybridCLRDemoServer` 服务目录。

采用 Host 联机模式时，构建 Player 前，必须在
`Expansion.HybridCLR.Demo/Generated/Prefabs/UnityRFramework.prefab` 的
Resource 组件上把模式设为 `Host`，并填写直接指向服务器包目录的
`defaultHostServer`。Builder 首次生成时仍使用 EditorSimulate；后续重建会保留该 Prefab
已有的模式和主/备用 Host URL，不再覆盖手动配置。

生成的启动场景位于
`Expansion.HybridCLR.Demo/Generated/Scenes/ExpansionHybridCLRDemoBoot.unity`，挂载
`ExpansionHybridCLRDemoGameEntry`；普通 Expansion Demo 继续使用自己的
`Expansion.YooAsset.Demo/Generated/Scenes/ExpansionDemoBoot.unity` 和 `ExpansionDemoGameEntry`。
两个 Builder 不再覆盖对方的生成物，执行哪个重建菜单，哪个启动场景就会成为 Build
Settings 第一项。HybridCLR Demo 仍复用 Expansion.YooAsset.Demo 的业务资源和流程，因此导入依赖
顺序保持不变，但这些业务资源会被独立收集到 `ExpansionHybridCLRDemoPackage`；运行时
不会依赖或加载 `ExpansionDemoPackage`。

本 Sample 沿用 Expansion.YooAsset.Demo 的 GUID 短 Bundle 命名规则，不把 UPM Sample 完整安装
路径写入 Bundle 文件名；热更新 DLL、AOT 元数据和代码 Manifest 也使用相同短名规则。

启动入口会检查 `preload + hotupdate` 两类标签：有差量时沿用现有 UI 显示文件数、大小、
网速和进度；资源就绪后加载 AOT 元数据与热更新 DLL，显示代码版本，再由热更新按钮进入
现有 Demo。

## 编辑器离线验证：YooAsset + HybridCLR + Obfuz

这条流程通过 `Assets/StreamingAssets` 验证两版内置资源和热更 DLL，不需要服务器。
使用独立工程副本和独立构建输出，先按上面的重建菜单生成启动场景及收集规则。
另外导入 `Expansion.Obfuz` 与 `Expansion.Obfuz.HybridCLR`，按联合扩展 README 初始化插件、虚拟机和密钥。
不要将下列编辑器专用配置、映射或基线用于正式发布。

1. 在启动场景中检查资源组件（Resource Component，`ResourceComponent`）的设置（Settings）。
   运行模式（Play Mode，`playMode`）选择离线（Offline，`ResourcePlayMode.Offline`），
   包名（Package Name，`packageName`）填写 `ExpansionHybridCLRDemoPackage`。
   在 YooAsset 对应包和构建管线上，将首包资源拷贝选项（Bundled Copy Option，`BundledCopyOption`）
   设为清空后全部拷贝（Clear And Copy All，`EBundledCopyOption.ClearAndCopyAll`），该操作会替换此包的内置资源。
2. 仅在验证副本中配置 Obfuz 4.0.0（下列分组和字段英文为译名）：
   兼容性设置（Compatibility Settings，`compatibilitySettings`）中的目标运行时（Target Runtime，`targetRuntime`）
   选 Mono（`RuntimeType.Mono`）；程序集设置（Assembly Settings，`assemblySettings`）中关闭
   混淆 Obfuz 运行库（Obfuscate Obfuz Runtime，`obfuscateObfuzRuntime = false`）。
   需混淆的程序集（Assemblies To Obfuscate，`assembliesToObfuscate`）仍包含 `UnityRFramework.HotUpdate`。
   这不会把 Android 主包改成 Mono。直接复用正式混淆产物可能因编辑器加载的是原始运行库而出现
   `TypeLoadException`，或因 Mono 访问检查而出现 `MethodAccessException`。
3. 用框架构建工具启用 HybridCLR、Obfuz 和 YooAsset 步骤，选用上面的启动场景和资源包。
   HybridCLR 步骤的输出资源根目录（Output Asset Root，`OutputAssetRoot`）指向本 Demo 的 `GameAssets/HotUpdate`，
   入口类型全名（Entry Type Name（必填），`EntryTypeName`）为 `UnityRFramework.Sample.HotUpdateEntry`。
   给热更入口加一个可观察的首版标记，执行完整发布（Release，`BuildRecipe.Release`）建立本组基线。
   检查 `Assets/StreamingAssets/yoo/ExpansionHybridCLRDemoPackage/` 中的版本文件、内置目录、清单和 Bundle。
4. 要验证真正的包内 DLL，构建完成后在副本的 `UnityRFramework.HotUpdate.asmdef` 中临时将编辑器
   （Editor）加入排除平台（Exclude Platforms，译名，`excludePlatforms`）。重新打开副本，
   确认运行前未加载同名程序集，再运行 `ExpansionHybridCLRDemoBoot`。检查首版标记、版本和“进入 Demo”后的大厅。
   若源码程序集已加载，`HybridCLRAssemblyLoader` 会优先复用它，仅看到版本文字无法证明 DLL 被执行。
5. 退出播放，恢复程序集定义后再构建。修改热更代码标记，递增代码版本（Code Version，`CodeVersion`）
   和资源包版本（Package Version，`PackageVersion`），只执行热更新（Hot Update，`BuildRecipe.HotUpdate`）。
   不重建 Player，不重新生成 AOT 基线。确认内置版本已替换，再重复第 4 步，验证新标记和大厅。
   测试后恢复程序集定义；编辑器专用设置不要带回正式工程。

启动入口的清单地址（Manifest Location，`manifestLocation`）留空时使用 `HotUpdate/<平台>/Manifest`。
编辑器按当前构建目标（Active Build Target，译名，`EditorUserBuildSettings.activeBuildTarget`）解析，
Player 按实际运行平台解析。旧场景即使写着 `HotUpdate/StandaloneWindows64/Manifest`，
切换到 Android 后也会读取 `HotUpdate/Android/Manifest`。自定义前缀和平台段后的文件路径保持不变。
这只决定加载地址，不会生成缺失的对应平台产物。

编辑器不会执行 IL2CPP 的 AOT 补充元数据注册。上述验证不代表 APK 真机、正式混淆或远程差量下载通过。

## 后续代码更新（Host 联机模式）

1. 修改 `UnityRFramework.HotUpdate` 中的代码或 UI 行为。
2. 直接执行“构建 Host Package”；工具会重编热更新 DLL、生成新代码版本并发布，
   不会覆盖现有 Player 的 AOT 基线。
3. 不替换已发布 Player。
4. 完整退出 Player 进程后重新启动，下载差量并验证新代码版本。

框架软重启不会激活新 DLL。它只会复用当前进程已经加载的程序集，用于验证入口
`Shutdown()` 和再次启动是否正确。

## 验收边界

- EditorSimulate：验证 Manifest、入口实例化、热更新 UI 和进入 Demo。
- 旧版 Windows IL2CPP Player 已完成 v1 首次下载、软重启、v2 差量下载和完整进程重启验收。HybridCLR 10.0.0 组合需重新验证。
- Android 等平台：必须重新生成对应平台 DLL、AOT 元数据和 YooAsset Bundle，不能复用
  Windows 产物。

## Windows 人工验收流程

以下流程用于验证完整资源热更与代码热更新闭环。每一步都应在前一步通过后继续。

### A. 验收前准备

- [ ] HFS 或其他静态文件服务已启动。
- [ ] `defaultHostServer` 能直接访问服务器上的 Package 目录，例如
      `http://192.168.3.155/ExpansionHybridCLRDemoServer`。
- [ ] 服务器已完整部署 `Bundles/ExpansionHybridCLRDemoServer` 内容；发布时最后替换
      `ExpansionHybridCLRDemoPackage.version`，避免客户端先看到尚未上传完成的新版本。
- [ ] 启动入口的清单地址（Manifest Location，`manifestLocation`）解析后与包内实际地址一致，例如
      `HotUpdate/StandaloneWindows64/Manifest`，无需手动切换平台段。
- [ ] Player 使用 Host 模式和 IL2CPP 构建。

### B. v1 首次启动与下载

1. 完整退出 Player。
2. 如需模拟全新安装，在 Player 关闭后清理该应用的 YooAsset Sandbox 缓存；不要删除
   服务器文件。
3. 启动 v1 Player。
4. 预期出现更新提示，显示待下载文件数和总大小。
5. 点击下载，检查进度、已下载大小和网速持续更新，直至下载完成。
6. 预期显示 HybridCLR 热更新入口 UI，其代码版本与服务器 Manifest 的
   `codeVersion` 一致。
7. 点击“进入 Demo”，确认大厅、场景、UI 和基础交互正常。

通过标准：无 `metadata type not match`、程序集加载失败、入口类型不存在或未处理异常。

本 Demo 默认不发布 PDB。若自行开启 PDB 后出现 `BadImageFormatException: LoadPDB Error:7`，
表示当前 Player 不接受该符号文件格式；关闭 `includePdb` 后重新构建 Host Package 即可，
无需重建 Player。

### C. 缓存与按需复用

1. 完整退出并重新启动同一个 Player，不清理缓存、不发布新版本。
2. 预期不重复下载已有文件，或下载计划显示 0 个文件。
3. 热更新入口仍显示相同代码版本，并能再次进入 Demo。

断网验收前至少在线成功启动一次，使 Helper 记录最后一次可用 Package Version。随后完整
退出或执行框架软重启并断开网络：本地 Manifest、启动 Bundle、热更新 DLL 和 AOT 元数据
均完整时应继续进入相同代码版本；缺少任一启动资源时应停留在下载或错误界面，而不是使用
不完整缓存继续启动。全新安装且没有本地可用版本不属于可离线启动场景。

### D. 框架软重启

1. 在未发布新代码版本时点击 Demo 的“重启”按钮。
2. 预期框架依次关闭并重新启动，热更新入口和 Demo 能再次进入。
3. 代码版本保持不变，因为软重启复用当前进程已加载的 DLL。

软重启只验收生命周期，不用于激活新代码。

### E. v2 代码热更新

1. 修改 `UnityRFramework.HotUpdate` 中一处可见文字或行为。
2. 不重新构建 Player，直接执行
   `UnityRFramework/Expansion/HybridCLR Demo/构建 Host Package`。
3. 将新的 `Bundles/ExpansionHybridCLRDemoServer` 内容部署到服务器，最后更新 `.version` 文件。
4. 保持旧 Player 文件不变，完整结束 Player 进程后重新启动。
5. 预期检测到差量文件；点击下载后显示新的 `codeVersion` 和新行为。
6. 点击“进入 Demo”，确认正式业务仍可运行。

如果服务器发布 v2 后只执行框架软重启，加载器应拒绝把已加载的 v1 DLL伪装成 v2，并提示
完整重启 Player。这是预期保护行为。

### F. 关闭与异常检查

- [ ] 点击游戏内退出按钮能正常结束进程。
- [ ] 编辑器停止 Play Mode、框架软重启和 Player 退出均无未处理异常。
- [ ] YooAsset 在关闭期间输出的 `operation has been aborted` 警告可单独记录；只要是主动
      取消且没有资源继续访问、日志关闭后写入或崩溃，不视为热更新失败。
- [ ] 断网、错误 Host URL 或缺失资源时，更新 UI 能显示错误并允许重试或退出。

## 构建产物位置

- Player：由使用者选择的 Unity Build 输出目录。
- Host 目录：`Bundles/ExpansionHybridCLRDemoServer`。
- Package：`ExpansionHybridCLRDemoPackage`。

代码版本和 Package 版本由每次“构建 Host Package”生成，不在文档中固定记录。
