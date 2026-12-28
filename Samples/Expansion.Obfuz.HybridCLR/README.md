# Expansion.Obfuz.HybridCLR

Obfuz 与 HybridCLR 的可选联合构建扩展。普通 Player 混淆只需 `Expansion.Obfuz`，无需导入本扩展。

## 安装与配置

1. 打开 `UnityRFramework → 安装扩展与示例`，选择本扩展安装依赖。
2. 固定组合为 Obfuz 4.0.0、HybridCLR 10.0.0、Obfuz4HybridCLR 4.0.0。联合插件新安装固定到包含桥接生成修正的提交 `2fd1dd59392ce48c0064d0d8036a41e018771fcb`。已安装插件按版本号判断，不限制镜像来源；手动安装时需自行确认包含该修正。
3. 按官方要求生成 Obfuz 加密虚拟机及密钥，并通过 HybridCLR/Installer 完成本机初始化，再导入源码。
4. Profile 启用 `hybridclr` 与 `obfuz`，分别绑定现有配置资产；混淆程序集清单继续在 Obfuz Settings 维护，须包含需要混淆的热更程序集。

## 构建行为

- `Player`：构建前执行一次 `HybridCLR/ObfuzExtension/GenerateAll`，由插件临时裁剪并生成混淆后的桥接代码和泛型引用。跳过普通 `Generate/All`，只用正式 Player 建立 AOT 基线，不再为联合混淆单独重建主包。
- `Release`：完成 Player 后，再混淆热更程序集、重新生成桥接与泛型引用，并部署到 HybridCLR 配置的输出目录，供资源步骤收集。若 YooAsset 开启内置拷贝，资源完成后会再次打包最终 Player。
- `HotUpdate`：使用已有有效 AOT 基线执行热更混淆，不构建 Player。
- 联合步骤自动纳入计划，无需创建额外 Profile 条目。未启用 `hybridclr` 时不执行联合流程。

旧项目先备份插件设置、密钥、符号映射和项目改动，记录原 AOT 清单，移出旧热更、混淆及关联 Demo 源码。通过本扩展同时升级三个插件，执行 `HybridCLR/Installer...`，核对虚拟机和混淆清单，恢复构建步骤中的 AOT 补充元数据程序集（Patch AOT Assemblies，`PatchAotAssemblies`），重新构建主包和资源。只升级其中一个插件可能使旧联合插件无法编译。

本扩展不包含业务 Demo、不创建 asmdef；映射归档与普通 Player 混淆检查由基础扩展提供。
