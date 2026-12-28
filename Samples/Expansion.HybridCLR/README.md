# Expansion.HybridCLR

可选的 HybridCLR 代码热更新通用扩展。它不修改 UnityRFramework 的 Library 或默认
Runtime，也不提供第二套下载器；DLL、PDB、AOT 补充元数据和 Manifest 均通过现有
`ResourceComponent` 加载。

`CompileAndStage(...)` 默认只发布 DLL，不发布 PDB。Portable PDB 仅用于改善热更新代码
堆栈信息，并非执行热更新代码的必要文件；只有目标 HybridCLR Player 已验证兼容对应符号
格式时，才应显式传入 `includePdb=true`。PDB 加载失败不应成为正式版本的启动依赖。

## 依赖

- UnityRFramework 2.0.0 或更高版本
- HybridCLR 10.0.0（固定版本，不提供 8.x 或 9.x 兼容层）
- IL2CPP 目标平台

通过 `UnityRFramework → 安装扩展与示例` 选择本扩展，由工具安装固定插件并导入代码。
直接通过包管理器导入时须自行准备依赖。工具不覆盖本地或嵌入式插件。仅安装核心不引入热更。

## 从旧版升级

1. 先备份插件设置、扩展和 Demo 里的项目修改，记录原 AOT 补充元数据程序集（Patch AOT Assemblies，旧字段 `patchAOTAssemblies`）。10.0.0 不再提供该字段，新版设置保存后可能丢失旧清单。
2. 将旧热更、联合混淆扩展及关联 Demo 连同 `.meta` 移出 Assets 备份，再升级插件和对应扩展。新插件会先触发编译，不要留下引用旧版命名空间的脚本。联合项目通过 `Expansion.Obfuz.HybridCLR` 一起安装。
3. 每台构建机重新执行 `HybridCLR/Installer...`。原生环境、热更 DLL、裁剪后 AOT 程序集和框架基线现在位于 `Library/HybridCLR`，不复用旧 `HybridCLRData`。清空 Library 后须重新安装并重建基线。
4. 按下文恢复自定义 AOT 清单，重新构建每个平台的 IL2CPP 主包及对应资源。新旧主包使用不同的资源发布目录，不向旧主包直接下发新工具链的热更产物。

## 提供能力

- `HybridCLRHotUpdateManifest`：描述代码版本、目标平台、AOT 元数据和热更新程序集。
- `HybridCLRAssemblyLoader`：加载元数据和程序集，创建 `IHotUpdateEntry` 入口。
- `IHotUpdateEntry` / `IHotUpdateContext`：AOT 与热更新程序集之间的稳定通信契约。
- `HybridCLRArtifactBuilder.ConfigureProject(...)`：只登记热更新程序集定义路径（Hot Update Assembly Definition Path，译名，参数 `hotUpdateAsmdefPath`），不再写入 AOT 清单。
- `UnityRFramework/Expansion/HybridCLR/配置并校验`：校验当前已有 HybridCLR 配置，并将
  当前平台设置为 IL2CPP；它不会猜测或硬编码业务程序集。
- `UnityRFramework/Expansion/HybridCLR/生成当前平台代码产物`：执行 HybridCLR 官方
  `Generate/All`。完整 Demo 通常直接使用 `Expansion.HybridCLR.Demo` 的构建菜单。

## 生命周期限制

已加载的热更新程序集不能在当前 Player 进程中卸载或替换。框架软重启会停止旧入口，
然后复用同一份已加载 DLL 创建新入口实例；它可以验证业务生命周期，但不会激活服务器上
刚发布的新 DLL。切换代码版本必须完整退出并重新启动 Player。

Editor 运行时只验证 Manifest、资源加载、入口和 UI 链路；真正的动态代码执行必须使用
目标平台的 IL2CPP Player 验收。AOT 补充元数据必须来自同平台、同主包构建生成的裁剪后
程序集，不能跨平台或跨主包混用。

Unity 2022 导出 iOS Simulator 工程时，本扩展会在 HybridCLR 后处理完成后自动从
`UnityFramework` 取消链接重复的 `libil2cpp.a`；`Device SDK` 真机工程不受影响。

## 项目接入步骤

### 1. 安装与配置

1. 安装 HybridCLR 10.0.0 并导入 `Expansion.HybridCLR`。
2. 执行 `HybridCLR/Installer...`，确认 Installer 状态正常。
3. 为热更新代码建立独立 asmdef，关闭自动引用（Auto Referenced，`autoReferenced=false`）。
4. AOT 程序集只引用本扩展提供的 `IHotUpdateEntry`、`IHotUpdateContext` 等稳定契约，
   不得直接引用热更新程序集。
5. 在项目 Editor Builder 中调用
   `HybridCLRArtifactBuilder.ConfigureProject(hotUpdateAsmdefPath)` 登记热更新程序集。
6. 在构建工具的 HybridCLR 步骤配置资产 `HybridClrBuildConfiguration` 中填写
   **AOT 补充元数据程序集 (Patch AOT Assemblies)**（字段 `PatchAotAssemblies`）。
   默认是 `mscorlib`、`System`、`System.Core`。按项目实际需求增减，不可留空、重复或包含路径、`.dll` 后缀。
   使用自定义发布脚本时，调用 `CompileAndStage` 必须显式传入此清单（参数 `patchAotAssemblies`），位于热更新程序集列表之后、调试符号开关之前。

### 2. 首次主包发布

使用构建工具时，启用 `hybridclr` 步骤并选择 `Player` Recipe：

构建配置面板的“HybridCLR Settings（只读）”分组仍从插件读取热更新程序集
（Hot Update Assemblies，译名，`SettingsUtil.HotUpdateAssemblyNamesExcludePreserved`）。
用“打开 HybridCLR 设置”修改热更程序集；上方的 AOT 清单由框架配置资产独立维护。
输出资源根目录（Output Asset Root，`OutputAssetRoot`）必须是 `Assets/` 下的专用子目录，暂存时会重建其中的当前平台目录。

1. 构建工具在 Player 构建前自动执行 HybridCLR 官方 `Generate/All`。
2. 构建该平台 Player。成功后，框架后处理器会在
   `Library/HybridCLR/UnityRFramework/PlayerBaselines/<BuildTarget>.json` 记录插件版本和全部裁剪程序集哈希。生成代码时的临时裁剪构建不会被当作正式主包。
3. 再执行 `HotUpdate` Recipe，核对当前插件、目标平台和所选 AOT 文件与基线一致，再编译热更新 DLL、生成 Manifest 和
   `.bytes` 产物，并通过后续资源步骤构建发布包。

选择 `Release` Recipe 时，上述动作在一条流水线内按“Generate/All → Player →
CompileDll/整理产物 → Obfuz（按需）→ YooAsset（按需）”顺序执行。
若 YooAsset 开启内置拷贝，资源完成后会再次打包最终 Player，确保最新清单和资源随包发布；
未启用内置拷贝时不增加这轮 Player 构建。

不使用构建工具时，仍可手动调用 `HybridCLRArtifactBuilder.GenerateCurrentTarget()`、构建
Player，再调用 `HybridCLRArtifactBuilder.CompileAndStage(...)`。

不要在正式 Player 构建和热更发布之间再次执行 `Generate/All`。该操作可能改写
`AssembliesPostIl2CppStrip`，框架的基线校验会拒绝继续发布。

### 3. 仅更新热代码

主包、AOT 程序集和目标平台均未变化时：

1. 修改热更新程序集代码。
2. 执行 `HotUpdate` Recipe，或直接调用 `CompileAndStage(...)`；不要重新执行
   `Generate/All`，也不要重新构建 Player。
3. 构建并发布新的资源包版本。
4. 用户完整退出并重新启动 Player 后，下载并执行新 DLL。

已加载程序集不能在当前进程中替换，因此框架软重启不会激活新代码版本。

### 4. 必须重建主包的情况

出现以下任一变化时，应重新执行“生成代码产物 → 构建 Player → 整理产物 → 发布资源包”
完整流程：

- Unity、HybridCLR 或影响 IL2CPP 的插件版本发生变化。
- AOT 程序集、泛型引用、裁剪规则、Scripting Backend 或 API Compatibility 发生变化。
- 新增或删除热更新程序集，或者改变 AOT/热更新程序集边界。
- 切换 Windows、Android、iOS 等目标平台。

只修改热更新程序集内部业务代码时，不需要重建主包。

### 5. 运行时接入

1. 通过现有资源模块先完成资源版本检查和下载。
2. 创建 `HybridCLRHotUpdateContext`，提供资源组件、代码版本和进入主业务的回调。
3. 调用 `HybridCLRAssemblyLoader.LoadAndStartAsync(...)`。
4. 应用关闭或框架重启时调用加载器 `Shutdown()`。
5. 若加载器提示已加载 DLL 与 Manifest 版本不一致，应要求用户完整退出应用，不能在当前
   进程继续重试新版本。

参考 HybridCLR 官方文档：

- https://www.hybridclr.cn/docs/basic/hotupdateassemblysetting
- https://www.hybridclr.cn/docs/basic/runhotupdatecodes
- https://www.hybridclr.cn/docs/basic/buildpipeline
