# 变更日志

本文件记录 UnityRFramework 面向使用者的重要变更。版本号遵循 [Semantic Versioning 2.0.0](https://semver.org/lang/zh-CN/)，内容结构参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。

核心包与 Samples 包独立遵循以下版本规则；仅各自内容变化时递增，核心清单记录推荐 Samples 版本及其最低核心版本，不要求两包版本相等：

- 修复 Bug、小问题或进行兼容性调整：修订号加一，例如 `1.4.0` → `1.4.1`。
- 新增向后兼容的功能：次版本号加一，例如 `1.4.1` → `1.5.0`。
- 重构、重写、架构调整或其他不兼容的大改动：主版本号加一，例如 `1.5.0` → `2.0.0`。
- 每次版本发布都必须在本文件记录新增、变更和修复内容。

框架主仓库的 Git Tag 与 GitHub Release 由维护者明确指令发布，名称必须与目标 Package 版本完全一致。
日常补丁只更新 Package，不必逐个创建 Tag/Release；系列收口时发布该系列最新修订版。
例如 `1.11.x` 最后修订为 `1.11.2`，则发布 Tag/Release `1.11.2`，并汇总该系列改动。
发布 Tag 时同步创建同名 Release；后续补丁不自动移动已有 Tag，严重 Bug 可按维护者指令单独发布。
Samples 仓库独立按自身包版本自动创建 Tag，不自动创建 Release；已发布的同版本 Tag 不覆盖。

## 3.0.1 - 2026-12-30

### 修复

- FK-004：临时构建设置在任务成功、失败或取消时恢复并写盘，不再依赖构建号递增。指定本次编号或关闭自动递增也能恢复项目设置和场景清单；正式编号递增仅保存源 Profile。
- 恢复写盘被拒绝时保留任务锁和快照，重试可补写未完成的设置。仅更新核心包，Samples 仍为 3.0.0。

## 3.0.0 - 2026-12-30

### 不兼容变更与升级顺序

- 存档仅内置项目级加密认证。移除安装级密钥提供器、`IKeyStore`、平台工厂、`SetManagedSaveKeyStore` 及相关字段。保留通用 `IDataProtector` 与 `IKeyProvider` 接口。纯 C# 与 Unity 默认密钥标识统一为 `StorageOptions.DefaultKeyId`（`ProjectSaveKey.v1`）；自定义保护器若要求其他标识，需显式设置 `StorageOptions.KeyId`。
- **升级前**用旧程序、原设备和原密钥读取旧加密主档与备份，校验后安全迁出。保留原件，不用新密钥试写旧槽位。新版不自动转换旧密文。未加密存档无需因密钥变更转换。
- 先备份并移出旧版导入的 `Expansion.Security.Android`、`Expansion.Security.iOS`、`Expansion.Security.macOS`、`Expansion.Security.Windows` 和旧 `Sample.Storage`，再更新核心及 Samples。不要删除玩家设备上的历史密钥和存档。
- 完全移除广告模块、空实现、`GameEntry.Advertisement`、预制体子节点与调试信息；同步清理业务引用及自有预制体、场景中的旧组件。此版本不提供广告扩展。
- 自定义 `NetworkHelperBase` 子类须将重写的 `Update()` 改为 `Poll()`，由通道统一驱动；直接实现 `INetworkHelper` 的类不变。默认通道首次访问时创建，心跳与自动重连默认关闭。已有预制体保留原序列化设置，升级时按服务端协议核对。
- 资源缓存默认按完整地址和类型区分。除实现 `IResourceLocationNormalizer` 的辅助器外，加载和归还时请使用相同地址，不能再省略文件扩展名。默认 Resources 辅助器继续兼容省略扩展名。

### 核心

- 启用加密后自动读取 `Assets/Resources/UnityRFramework/SaveKey.bytes`。存档组件和 `UnityRFramework/存档工具` 支持首次生成与显式更换。更换前须确认并在工程外备份旧密钥，不自动迁移旧档；普通升级复用原密钥。运行时不生成或替换密钥，初始化失败会阻止保存。
- 保存与加载只用显式选项覆盖组件默认值，新增 `CreateDefaultOptions()`。支持通过 `IStorageLegacyReader<T>` 读取不同结构的旧版数据，再执行迁移。
- 仅剩备份的槽位也可列出，通过 `HasPrimary` 区分。自动恢复后的下一次成功保存保护有效备份，失败重试不轮换坏档。
- 修复并发资源加载提前释放、取消后立即重试、同帧重新加载误释放和单场景切换残留记录。修复场景 UI 重入关闭误销毁、更新漏帧、网络连接取消或移除后等待不结束、对象池回调异常导致计数错误。计时器保留原始回调异常。
- 一次性下载和可续传下载共用文件提交逻辑。传输失败或取消不删除原文件；不支持原子替换的平台先保留旧文件以便提交失败时回滚。
- 音频组件补齐暂停、继续、停止音乐、停止音效和停止全部音频。默认辅助器按需创建音效音源，回收时解除旧句柄；静音覆盖在播音效和 UI；音乐暂停不会触发完成，自然结束清空路径。已停止或被新请求替代的异步播放不会在加载结束后抢播。自定义辅助器可选实现 `IAudioPlaybackControl`。
- 减少实体、事件和资源空闲轮询的临时分配。编辑器与屏幕调试窗口共享只读模块信息，补充存档状态，查看时不创建模块或网络通道。
- 核心声明 UGUI 依赖。构建时检查默认加密存档所需的项目密钥；配置启用加密但明文 JSON 可能入包时仅提醒，不删除文件。配置、存档、YooAsset 密钥共用文件写入与校验逻辑，三者用途和密钥仍独立。
- 扩展安装器仅重导选中项，同版依赖跳过、缺失依赖补齐、旧版依赖覆盖前单独确认。安装 R3.Unity 前先检查 NuGet 依赖。
- 事件组件增加 `Check<T>`；状态机组件增加 `DestroyAllFsms`，仅清理经该组件创建的业务实例。
- 默认存档关闭备份时优先原子替换；初始化恢复中断后遗留的主档，已提交的新档优先，不采用临时文件。清理回滚文件失败不误报保存失败。
- 编辑器提供共享 UGUI 创建工具，安装器登记四个独立扩展。推荐 Samples 3.0.0。
- 调试窗口快捷键支持仅启用 Unity Input System 的项目；示例场景重载进入播放或构建时，按需转换官方场景副本中的默认旧输入模块。未增加核心输入模块或必装包。

### Samples 3.0.0

- Excel 与 CSV 的 Config 构建导出共用多表合并、保护和文件统计逻辑。构建步骤的本地化表源仍为 CSV。
- UI 示例不再引用独立的 Sample.UI 控制器，YooAsset 示例不再携带 HybridCLR 示例收集配置。通用 HybridCLR 配置加载和校验不再改写路径；示例目录修正改为手动操作。
- 移除四个平台密钥仓扩展，保留内存数值保护示例。存档场景改用项目密钥，将测试密钥删除和重建操作替换为自动档写入与读取。
- 独立提供 `Expansion.ColorPicker`、`Expansion.SoftKeyboard`、`Expansion.VideoPlayer` 和 `Expansion.Carousel`，支持从层级菜单生成可编辑的 UGUI 面板。
- `Expansion.UI` 增加指针跟随提示。创建菜单使用核心 3.0.0 的编辑器工具，最低核心版本同步调至 3.0.0。
- 示例生成器按项目输入方案创建事件系统。`Sample.Utilities` 的鼠标、窗口点击、焦点切换和环绕相机兼容新版输入，双输入仅读取旧后端。修正无焦点时反向切换的起点，双指缩放时避开 UI 触点。

## 2.0.1 - 2026-12-29

- 核心安装器推荐 Samples `2.0.1`，最低核心要求仍为 `2.0.0`。本次无需更换第三方插件或调整正式 Player 的混淆配置。

### Samples 2.0.1

- 修复 `Expansion.HybridCLR.Demo` 在编辑器中固定查找 Windows 热更清单的问题。加载时使用当前构建目标，保留自定义地址前缀和清单文件名。已有场景无需手动改写平台段。
- 补充 YooAsset、HybridCLR 与 Obfuz 在编辑器中使用内置资源验证两版热更 DLL 的步骤，区分源码模拟、实际 DLL 执行和真机验收。

## 2.0.0 - 2026-12-28

### 不兼容变更

- 核心移出 9 个运行时工具及只读字段绘制器。原项目用到物体朝向、界面拖拽、焦点导航、窗口点击、布局、截图、分辨率、光标或只读属性时，升级核心须同步导入 `Sample.Utilities`。使用自定义程序集时还需调整脚本位置或程序集引用。
- 扩展安装器在更换依赖前检查标准目录下不兼容的旧热更、混淆脚本及合并前的工具。发生冲突时列出需迁移的目录，不自动删除旧脚本。

### 修复

- 手动保存拒绝自动槽位名称的所有大小写变体。同一槽位仅大小写不同的请求共用一把锁，文件名保持原样。
- 默认存档辅助器在替换主档前保留旧备份，写入失败时恢复备份。备份轮换中断后，仍可列出、读取和删除暂存的旧备份。
- 补齐安装窗口和包清单遗漏的安全数值示例及轻量工具。发布前检查示例目录与清单一致性。

### Samples 2.0.0

- YooAsset 的启动重置仅在编辑器中执行，避免 Player 在 Obfuz 初始化前调用已混淆的重置方法。运行时仍在首个场景加载前注册默认密钥。
- 最低核心版本为 `2.0.0`。相机、消息、Windows 启动和核心迁出的工具合并为 `Sample.Utilities`，按六类目录存放，保留原命名空间与脚本 GUID。`Sample.Security` 作为独立验收场景导入。
- 热更扩展和 Demo 只适配 HybridCLR `10.0.0`。登记热更程序集的方法 `HybridCLRArtifactBuilder.ConfigureProject` 只接收程序集定义路径。AOT 补充元数据程序集（Patch AOT Assemblies，`HybridClrBuildConfiguration.PatchAotAssemblies`）改由框架步骤配置管理。升级前记录旧清单，升级后重新安装原生环境并构建各平台主包。
- 基线迁至 `Library/HybridCLR/UnityRFramework/PlayerBaselines`，排除临时裁剪构建，按插件版本和所选程序集校验。构建前检查原生环境、程序集名称和资源输出目录。
- Obfuz 与 Obfuz4HybridCLR 均调整为 `4.0.0`。联合构建在正式 Player 前生成桥接代码，清除临时裁剪构建的混淆结果，移除旧的混淆专用二次构建；YooAsset 内置资源需要的最终打包仍保留。
- 存档、安全数值、核心 UI 和 UI 扩展的场景生成器通过核心编辑器定位入口预制体和当前导入目录。生成前确认未保存的场景，UI 自检无需另外导入下载示例。
- 同步 macOS 密钥仓回退说明，使用独立的新 Samples 版本，保留已发布的 `1.12.4` Tag。

## 1.13.4 - 2026-10-27

### 修复

- Samples 安装改用自身包版本 Tag，不再依赖 `versions/{版本}` 分支。发布工作流自动创建 Samples Tag，同版本重复构建只校验并复用原 Tag，拒绝同版本不同内容；框架主仓库的 Tag/Release 仍由维护者控制。
- 发布顺序调整为先确认 Samples Tag，再发布引用该版本的核心 UPM，避免 Samples 发布失败后核心指向不存在的安装地址。
- Samples 安装说明同步修正，包版本独立更新至 `1.12.4`；保留旧安装地址的兼容 Tag，历史快照保留后清理对应版本分支。

## 1.13.3 - 2026-10-27

### 修复

- 扩展与示例窗口根据项目标准导入目录识别已导入版本；更新、尚未更新或卸载 Samples 包后，仍存在的旧版示例不再误报为“未导入”。显示当前版、旧版可更新及重复版本提示，并用绿色、黄色和灰色区分状态；第三方插件同步状态同步增加颜色区分。
- 状态识别仅扫描标准目录，不移动、删除或覆盖项目文件；原有重新导入确认与旧目录保护保持不变。Samples 包内容未变，继续使用 `1.12.3`。
- 第三方依赖只按已安装包的版本号判断是否需要同步，不再要求 Git 引用与清单 Tag 相同；同版本的 Gitee 镜像或分支安装可以直接复用，仍保留包错误检查和本地源码保护。

## 1.13.2 - 2026-10-26

### 修复

- Storage 自动管理及 `SetManagedSaveKeyStore` 仅在确认默认本地存档目录没有存档文件时创建缺失密钥；已有主档、备份或临时/回滚文件时不重建同名密钥。可读取的原密钥继续复用，显式 `RotateKey` 保留原有行为。
- 密钥仓初始化失败时移除旧保护器、保留错误诊断，组件的手动和自动保存入口抛出明确异常并停止写入，防止改用明文选项绕过失败状态。自定义 Helper 无法确认目录为空时也不隐式创建密钥，由项目显式接入已有密钥或保护器。
- 核心构建预检在仅安装 Obfuz 插件、尚未导入扩展时也检查初始化状态；Player/Release 遇到配置缺失或子对象为空时提前阻止构建并给出接入步骤。未导入扩展却开启插件全局混淆时明确报错，初始化完整且插件关闭时仅提示，不修改插件设置。

### 文档

- Samples `1.12.3` 修正 Windows 密钥仓丢钥与重启契约、补充 Obfuz 接入预检说明；安装级本机密钥不承诺 Steam 云同步、跨用户或重装恢复，云存档策略仍需单独设计和双设备验收。

## 1.13.1 - 2026-10-23

### 修复

- BGM 播放期间修改 `BgmVolume` 立即结合播放倍率和静音状态更新实际音源，暂停、静音中修改后恢复也使用新值；分类音量限制为 0~1，NaN 明确拒绝。
- 默认音频 Helper 将淡入淡出倍率与音量设置分离，避免协程逐帧写回旧音量导致音乐滑条或静音失效，保留淡出停止与完成回调行为。Samples 版本不变。

## 1.13.0 - 2026-10-17

### 新增

- `IStorageModule` 与 `StorageComponent` 新增 `LoadBackupAsync<T>()`，使用原槽位名称和同一槽位锁，只读取备份并复用认证、解压、反序列化及迁移。成功结果标记 `RecoveredFromBackup`，不会修复、覆盖或删除主档和备份，业务数据是否合法仍由项目判断。

### 修复

- Storage 主档密钥不可用、版本过新或迁移失败时不再自动回退旧备份；取消与保护、压缩模式不匹配继续停止加载，避免静默降级进度。较新业务版本在反序列化前拒绝，继续使用 `MigrationFailed` 原因报告。
- 自动读取备份期间取消时明确返回 `Cancelled`，不再用主档原始错误掩盖取消。

### 变更

- 核心与 Samples 版本解耦，安装器按独立 Samples 版本选择固定分支并检查最低核心版本；移除 Samples 对核心的精确 UPM 依赖。Samples 扩展源码未变，因解耦调整了包清单与 README，独立修订为 `1.12.2`，避免覆盖已发布的 `1.12.1`；后续仅核心更新不要求 Samples 跟随升版。

## 1.12.1 - 2026-10-15

### 修复

- Tag 自动发布工作流遇到已有 Release 时保留原有标题与说明并成功退出，处理手动创建与工作流同时发布的情况；真正的发布或访问错误仍报告失败。

### 文档

- 明确 Tag/Release 与实际 Package 版本一致，日常修订不强制发布，系列收口时使用最后一个修订版本号。

## 1.12.0 - 2026-10-15

### 新增

- Config 构建步骤支持分别启用 Config 与 Localization 导出，未启用的内容不检查源目录、不读取密钥或改写产物；CSV、Excel、输出路径及保护模式继续由框架配置资产管理。
- Obfuz 基础扩展支持无 HybridCLR 的普通 Player 构建，与 YooAsset Offline/Host 模式无耦合；构建结束检查混淆回调结果并归档映射，缺少成功回调或混淆失败不报告成功。
- 将 HybridCLR 联合准备、热更程序集混淆及最终 Player 重建移到可选的 Expansion.Obfuz.HybridCLR，由安装工具按需安装固定版本依赖；基础扩展不再强制安装 HybridCLR 与 Obfuz4HybridCLR。

### 变更

- 已有 HybridCLR 混淆项目更新后需额外导入联合扩展，Profile 仍启用 hybridclr 与 obfuz；普通 Player 项目只启用 obfuz。两种场景均以 Obfuz Settings 为混淆参数事实源。

### 修复

- Release 不再对普通项目强制采用 Player 优先顺序，Config 与 YooAsset 资源先完成再打包 Player，支持 Offline 一次完成发布；仅启用需要 AOT 基线的步骤时保留 Player 优先，YooAsset 开启内置拷贝后自动补建最终 Player。

## 1.11.2 - 2026-10-15

### 修复

- 扩展与示例安装窗口补齐每项用途介绍，未安装 Samples 包时也可查看，长文本随窗口宽度换行；同步修正 Samples 简介中已过期的手动安装插件说明。
- 移除重复的“安装 Samples”顶部菜单，统一通过“安装扩展与示例”窗口安装或更新 Samples 包，保留底层安装流程。
- 安装窗口按源码目录结构区分框架开发项目与消费级项目；开发项目显示本地源码状态，不再误报缺少 Samples 包，并阻止重复下载导入。

## 1.11.1 - 2026-10-15

### 修复

- 安装工具批量导入扩展与 Demo 后主动刷新 Unity 资源，避免需要手动刷新才能在 Project 窗口看到导入内容；完成提示改为在资源刷新之后显示。

## 1.11.0 - 2026-10-14

### 新增

- 新增核心“安装扩展与示例”工具，按框架固定版本清单先安装所选扩展的 UPM 依赖，再按依赖顺序导入 Sample 和 Demo；支持显式同步与重新导入，不在启动时自动升级插件。
- 安装前确认版本更换与覆盖导入，本地及嵌入式插件不自动覆盖；缺少 R3 NuGet 本体或 Obfuz 生成类型时阻止导入代码。安装任务支持 Domain Reload 后继续，失败时不继续导入。

### 变更

- Samples 包安装改为读取 `versions/{框架版本}` 固定版本分支；发布流程维护版本分支，但不自动创建 Git Tag 或 Release。
- 当前清单固定 YooAsset 3.0.5、UniTask 2.5.11、HybridCLR 8.13.0、Obfuz 3.1.0、Obfuz4HybridCLR 3.0.1、R3.Unity 1.3.1。HybridCLR 9.x 适配不在本次变更范围。

## 1.10.0 - 2026-10-14

### 新增

- 新增可选 `Expansion.R3`，通过 `Observe<T>()` 将框架事件转换为 R3 流，释放订阅时自动退订；提供按打开/显示周期管理订阅的 `R3UIFormLogic` 和 `R3EntityLogic`，覆盖关闭、隐藏、回收、异常和销毁清理。
- 新增独立 `Expansion.R3.Demo` 中文 UGUI 示例及场景生成工具，演示响应式积分、组合条件、搜索防抖和事件订阅开关；附带 Camera，较小窗口支持纵向滚动。核心不依赖 R3，Demo 不强制依赖 UniTask，也不限定 MVVM。
- R3 扩展和 Demo 遵循普通 Samples 不创建 asmdef 的规则，源码编入宿主默认程序集；8 项回归检查放在 Demo 编辑器工具中，不增加 NUnit 依赖。

## 1.9.0 - 2026-10-14

### 新增

- 新增“安装 AI 技能”编辑器窗口（UnityRFramework Skills），支持 Claude Code、Codex、Antigravity IDE、Cursor、OpenCode、Kimi Code 的项目或全局目录及自定义目录，提供安装、更新、确认覆盖更新和卸载；同一 Agent 的项目与全局安装互斥，只操作 `unityrframework-skills` 技能目录。
- 技能安装窗口完整显示“自定义”和安装状态，校验目录重复嵌套、同名文件占用等问题；隔离单个路径错误，并确保带末尾分隔符的安装路径不会将临时目录留在技能扫描目录中。
- 完善 UnityRFramework Skills：按需提供核心模块选型与用法、业务脚本生命周期规范、API 源码查询、跨模块示例和可选扩展边界，保留业务架构自由。

## 1.8.1 - 2026-10-13

### 文档

- 核心包附带 UnityRFramework AI 开发技能，按当前安装版本引导模块选用、项目接入、构建和可选扩展使用。

### 修复

- 修复框架入口预制体的 Advertisement 子节点引用类型错误，恢复有效的父子层级关系。
- 补齐 `GameEntry.Advertisement` 专用入口及框架停止、软重启时的组件缓存清理。

## 1.8.0 - 2026-10-12

### 新增

- 新增 Advertisement 核心模块和 Unity 入口组件；核心默认提供空实现，后续可按平台接入广告 SDK。
- Storage 新增固定自动存档槽位 `StorageSlotNames.AutoSave` 和 `SaveAutoAsync`，普通保存接口不能覆盖自动存档。

### 变更

- Sample.Storage 增加自动存档槽位的使用说明，业务可在重大选择、Boss 结算和地图切换完成后主动保存。

## 1.7.0 - 2026-10-10

### 新增

- 新增独立的 Setting 应用设置模块，默认通过 Unity PlayerPrefs 保存少量非敏感的 bool、int、float 和 string 设置；支持自定义 Helper，不与 Storage 存档共用槽位或密钥。Inspector、Editor Debugger 和 Player 屏幕调试窗口显示实际 Helper 与待保存状态。

### 修复

- Sample.Demo 切换语言后保存设置，软重启或重新启动时在创建大厅前恢复所选语言。

## 1.6.0 - 2026-10-09

### 新增

- CSV 与 Excel 配置表工具新增只读本地化键检查：对照语言表、代码固定键、Config 显式标记字段、Prefab 上的静态文本组件及保留键，报告缺失键、空译文、可能未使用键和动态调用。
- 新增 `LocalizedText` 组件，在语言加载和切换后自动刷新 UGUI 或 TMP 的静态文字，核心包不强制依赖 TMP。

## 1.5.0 - 2026-10-09

### 新增

- 核心框架菜单新增“安装 Samples”，通过 Package Manager 安装官方 Samples 发布仓库，并检查与核心包的版本是否一致。

## 1.4.5 - 2026-10-09

### 变更

- Config 密钥与 YooAsset 密钥统一为固定的 Resources 路径和自动读取方式；配置表工具、构建步骤及 ConfigComponent 不再要求填写密钥路径或编号。
- 现有 Config 密钥需原样移动到 `Assets/Resources/UnityRFramework/ConfigKey.bytes`，不要重新生成，否则旧加密配置将无法读取。

## 1.4.4 - 2026-10-09

### 变更

- 编辑器菜单统一归类：CSV 与 Excel 放入配置表工具，第三方扩展及其 Demo 放入 Expansion，普通 Demo 放入 Samples。

### 修复

- 补齐 YooAsset Bundle 加密的默认密钥文件生成与 Player 自动注册流程，避免 Builder 能加密但 Player 未配置解密密钥。
- Config 和 YooAsset 密钥工具区分首次生成与主动更换，首次生成保留已有密钥，避免小版本更新误使旧资源失效。

## 1.4.3 - 2026-10-08

### 变更

- 新建 Build Profile 的 Player 文件名模板简化为 `{ProductName}`，避免默认文件名重复包含平台、版本和构建号而过长。

## 1.4.2 - 2026-10-08

### 修复

- 修复构建工具新增场景条目时默认未启用，导致已选择场景仍无法通过构建校验的问题。

## 1.4.1 - 2026-10-08

### 新增

- 将核心包与 Samples 拆分为两个独立 UPM 发布产物；Samples 包显式依赖同版本核心包。
- 增加 GitHub Actions 发布流程，由 `main` 自动生成核心 `upm` 分支并同步 Samples 发布仓库。
- 增加项目级构建窗口状态隔离，避免不同 Unity 项目共享“最近构建”等 EditorPrefs 数据。
- 补全 RFramework 纯 C# 核心库 README，并增加独立变更日志。

### 变更

- 新建 Build Profile 时默认读取当前项目的平台、公司名称、产品名称和应用标识。
- `Sample.Demo` 根据当前 Config Helper 自动选择 JSON 或框架二进制配置路径。
- `Sample.Demo` 默认恢复为未加密 JSON 配置，附带的二进制配置恢复为可直接读取的标准 URFC 产物。

### 修复

- 修复 UPM 发布包缺少必要 `.meta` 文件导致不可变 Package 目录资源被 Unity 忽略的问题。
- 修复 Sample 升级后 HybridCLR 官方 Demo 输出路径仍指向旧版本目录的问题。
- 修复 `Sample.Demo` 导出器沿用旧生成命名空间，重新导出后会改变配置类型的问题。
- 修复部分 Unity 版本中运行时错误面板使用不可用内置字体的问题。
- 构建 Profile 允许沿用 Unity 新项目默认的 `DefaultCompany` 公司名称。

## 1.4.0 - 2026-10-08

### 新增

- 增加 Storage 核心模块及 Runtime Component，支持多槽位、原子写入、备份恢复、版本迁移、可选压缩和加密认证。
- 增加 Config 可选加密认证、`ConfigKey` 文件和构建期正式发布配置泄漏检查。
- 增加 `DefaultDataProtector`、`IKeyProvider`、`IKeyStore` 与安装级存档密钥管理边界。
- 增加 Windows DPAPI、Android Keystore、iOS Keychain 和 macOS Keychain 可选平台密钥仓扩展。
- 增加 `ProtectedInt`、`ProtectedLong`、`ProtectedFloat` 与内存篡改事件，用于基础数值防护。
- 增加 `Sample.Storage` 和 `Sample.Security` 验收内容。
- 增加 YooAsset Bundle/Manifest 可选保护实现，并保持其与 Config 加密相互独立。
- 构建工具路径字段支持从 Project 窗口拖入文件或文件夹，同时保留手动输入和选择按钮。

### 变更

- Config 构建步骤可选择框架 CSV 或 ExcelDataReader 扩展导出器，并统一 JSON、框架二进制和保护配置。
- UI Component 在未配置全局 Canvas 和 Layer Roots 时可按默认参数自动创建，兼容旧场景和旧 Demo。
- HybridCLR 与 Obfuz 构建步骤完善首次构建、AOT 基线复用和热更新程序集处理。
- 构建发布保留 Config 与 Localization JSON 文件，不再因 Release 清理误删开发或多语言数据。

### 修复

- 修复 macOS Player 未正确启用安装级密钥自动管理的问题。
- 修复 Config 内容格式、Helper 和加密认证路径不一致时产生的加载问题。
- 修复 Android 存档验收界面连续操作和移动端布局问题。

## 历史版本

| 版本 | 日期 | 说明 |
| --- | --- | --- |
| 1.3.0 | 2026-09-09 | 早期功能发布；当时尚未维护独立变更日志，完整差异请查看 Git Tag。 |
| 1.2.0 | 2026-08-12 | YooAsset Demo 构建读取各 Package 的 Builder 设置，并使用短 Bundle 内部名称规避 UPM Sample 路径过长。 |
| 1.1.0 | 2026-08-05 | 早期功能发布；完整差异请查看 Git Tag。 |
| 1.0.0 | 2026-07-29 | 首个公开版本。 |

[未发布]: https://github.com/relly-sc/UnityRFramework/compare/1.4.4...HEAD
[1.4.4]: https://github.com/relly-sc/UnityRFramework/compare/1.4.3...1.4.4
[1.4.3]: https://github.com/relly-sc/UnityRFramework/compare/1.4.2...1.4.3
[1.4.2]: https://github.com/relly-sc/UnityRFramework/compare/1.4.1...1.4.2
[1.4.1]: https://github.com/relly-sc/UnityRFramework/compare/1.4.0...1.4.1
[1.4.0]: https://github.com/relly-sc/UnityRFramework/releases/tag/1.4.0
