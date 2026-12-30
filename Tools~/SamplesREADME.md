# UnityRFramework Samples

UnityRFramework 官方示例、验收场景与可选扩展。请先安装兼容版本的核心包，再通过 Unity Package Manager 按需导入 Sample。

优先从 `UnityRFramework → 安装扩展与示例` 选择功能：安装器先检查当前核心是否达到 Samples 清单声明的最低版本，再安装固定 UPM 依赖并导入所需 Sample。不同版本会先确认，本地插件不会被覆盖。“同步并重新导入”只重导选中项，同版依赖跳过、缺失依赖补齐、旧版依赖另行确认。请先备份导入目录中的项目改动。安装器不在启动时自动更换第三方插件。

Samples 包按自身版本 Tag 安装，例如 `https://github.com/relly-sc/UnityRFramework-Samples.git#3.0.0`。发布时自动创建对应 Tag，不创建 GitHub Release；同版本内容不变时复用原 Tag，内容改变必须增加 Samples 版本。Samples 版本与核心版本独立递增；核心修订号变化且清单仍兼容时，不需要重新导入 Samples。直接点击 Package Manager 的 Import 会绕过框架兼容检查，需要自行确认核心版本并安装插件。R3 的 NuGet 本体、Obfuz 加密虚拟机与密钥、HybridCLR 本机 Installer 初始化仍需按官方要求准备。

升级 3.0.0 前，请在旧设备上用原程序与原密钥迁出旧加密存档，并保留原件。备份并移出已导入的旧平台密钥扩展和旧版 `Sample.Storage`，升级后按需重新导入存档示例。项目密钥 `SaveKey.bytes` 不会自动转换旧密文；`Sample.Security` 仍用于内存数值保护。

Samples `3.0.0` 需要核心 `3.0.0` 或更高版本。先升级核心，再按需独立导入 `Expansion.ColorPicker`、`Expansion.SoftKeyboard`、`Expansion.VideoPlayer` 或 `Expansion.Carousel`，在 Canvas 子层级右键选择 `UnityRFramework` 下的对应控件。只有指针跟随提示 `PointerTooltip` 需要导入 `Expansion.UI`。已导入的其他扩展无需因此重新导入。

`Sample.Utilities` 将原相机、消息、Windows 启动工具及迁出核心的脚本按场景、UI、显示与输入、消息、平台和只读字段归类。`Sample.Security` 单独提供数值保护验收场景。存档、安全数值及 UI 生成器会把场景写入实际导入目录下的 `GameAssets/Scenes`。

从 1.x 升级时先备份并移出冲突目录，保留业务修改与 `.meta`，再导入新版本。使用迁出工具的项目需导入 `Sample.Utilities`，自定义程序集项目还须核对脚本归属。热更仅适配 HybridCLR 10.0.0；联合混淆配套 Obfuz 和 Obfuz4HybridCLR 4.0.0。升级前记录自定义 AOT 清单，升级后在 HybridCLR 步骤配置中恢复 AOT 补充元数据程序集（Patch AOT Assemblies，`PatchAotAssemblies`），重新安装原生环境并构建各平台主包。

`Expansion.R3` 提供可选响应式事件桥接与 UI/Entity 订阅生命周期管理；先安装 R3 本体和 R3.Unity，再导入此扩展。`Expansion.R3.Demo` 为独立中文 UGUI 示例，导入后从 `UnityRFramework → Expansion → R3 → 打开响应式交互示例` 运行。具体安装与用法见各 Sample 的 README；不要求接入 UniTask 或 MVVM。
