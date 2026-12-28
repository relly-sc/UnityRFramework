# UnityFramework 可搬运组件清单

> 审计日期：2026-07-28\
> 旧框架 Git 仓库：<https://github.com/relly-sc/UnityFramework.git>\
> 旧框架源码：旧仓库根目录下的 `UnityFramework/`。下文旧脚本路径相对此目录。\
> 当前目标：把旧框架当作需求和算法素材库，不把旧架构、旧依赖和历史缺陷复制进
> UnityRFramework。
> 接入状态：第二、三节已完成。第四节仅保留旧示例候选，按实际项目需求再评估。

## 一、审计结论

旧框架共有 344 个 C# 文件，约 4.7 万行，其中不但包含 50 个 Editor 脚本，
还包含 Runtime UI、Extension、Utility、Camera、GameObject 等代码。
本清单按以下方式审计：

- 对当前框架已经具备的 GF 派生模块，按模块边界、依赖和当前替代实现检查，不再逐类搬运。
- 对独立 Editor 工具和 Runtime 组件逐文件枚举；对具备通用价值的候选读取实现，
  检查用途、依赖、生命周期及明显缺陷。
- 对 `FlexReader/Demo`、旧 Debugger 窗口和旧 Task 业务系统按整体判定，不把示例或业务代码
  当作通用组件。

这些代码不适合整体搬运：

- 当前框架已经具备 Inspector、日志宏、配置表、Excel、资源路径和部分 Unity 扩展能力，
  继续复制会形成重复入口。
- 多数旧 Editor 工具没有 Undo、预览、范围限制和异常恢复，部分还会扫描所有已加载对象、
  自动保存场景或在启动时修改宏。
- 部分实现依赖旧 GF 类型、LitJson、NPOI、EPPlus、旧输入系统、全局单例或硬编码目录。
- Camera 更接近项目层或 XR 扩展，不属于通用框架核心。

因此采用三档结论：

1. **优先重写**：需求通用且当前缺失，但只借鉴功能，不复制旧实现。
2. **项目需要时重写**：有使用场景，但不应默认进入核心包。
3. **不搬运**：已被替代、风险高、过时或仅用于旧项目。

## 二、优先重写

### 2.1 已完成的 Editor 工具

> 实施状态：以下 8 项已于 2026-07-28 按新规范完成重写，正式代码位于
> `Assets/UnityRFramework/Scripts/Editor/Tools`。本节保留旧源码来源和重写约束，
> 作为后续维护审计依据。

| 优先级 | 功能 | 旧源码 | 推荐落点 | 必须修正 |
|---|---|---|---|---|
| P1 | Hierarchy 子物体排序 | `Editor/ChildObjSort.cs` | `Scripts/Editor/Tools/HierarchySiblingSorter.cs` | 只排序直接子节点；支持多选、升降序、自然排序；使用 `Undo.SetTransformParent` 或 `Undo.RecordObjects`；不要像旧代码一样把所有后代跨父节点重排 |
| P1 | Project/Hierarchy 批量重命名 | `Editor/Rename/Rename.cs`、`AssetsRename.cs` | `Scripts/Editor/Tools/BatchRenameWindow.cs` | 合并成一个窗口；区分资源与场景对象；支持预览、逐项/批量执行、序号、前后缀、查找替换和首尾字符删除；Project 资源保持唯一性校验，Hierarchy 按 Unity 规则允许同名；资源使用 `AssetDatabase.RenameAsset`，场景对象记录 Undo |
| P1 | Missing Script 清理 | `Editor/DeleteMissingScript/DeleteMissingScript.cs` | `Scripts/Editor/Tools/MissingScriptCleaner.cs` | 默认只处理选择项；提供扫描报告、确认和 Undo；场景、Prefab、文件夹分开处理；不能使用 `Resources.FindObjectsOfTypeAll` 无差别修改所有已加载对象 |
| P1 | 批量 TextureImporter 设置 | `Editor/Texture/TextureImporterSetting.cs` | `Scripts/Editor/Tools/TextureImportBatchWindow.cs` | 支持预览和指定平台；使用 `StartAssetEditing/StopAssetEditing` 的 `try/finally`；仅在设置变化时 `SaveAndReimport`；不对非纹理资源重复刷新 |
| P2 | UGUI 字体批量替换 | `Editor/Font/FontWindow.cs` | `Scripts/Editor/Tools/FontReplacementWindow.cs` | 默认 UGUI `Text`；场景对象记录 Undo；Prefab 使用 `PrefabUtility.LoadPrefabContents/SaveAsPrefabAsset/UnloadPrefabContents`；支持目录范围、预览和跳过列表 |
| P2 | 选中目录批量创建文件夹 | `Editor/CommonFolders/CreateFolders.cs` | `Scripts/Editor/Tools/FolderBatchCreator.cs` | 使用普通逐行相对路径，不沿用 `/ - +` 私有语法；限制在 Assets；逐项校验非法名称；通过 `AssetDatabase.CreateFolder` 创建 |
| P2 | GameObject 名称同步到 UGUI Text | `Editor/SetTextForName.cs` | `Scripts/Editor/Tools/UI/TextNameSynchronizer.cs` | 改成 Hierarchy 显式右键工具，不再挂临时 Runtime 组件；递归处理所选层级，Button 文本采用 Button GameObject 名称，其他 Text 采用自身名称；只修改文本并支持 Undo |
| P1 | UTF-8 C# 脚本生成 | `Editor/CustomScriptTemplate/CreateCustomScripts.cs` | `Scripts/Editor/Tools/Script/Utf8ScriptCreator.cs` | 已完成。生成 UTF-8 无 BOM、LF；支持 class/struct/enum/interface、class 可选继承 MonoBehaviour 或自定义父类、可选命名空间；窗口实时跟随 Project 选择，文件选择使用同级目录；校验 C# 标识符、文件冲突和选择目录；不修改 Unity 安装目录模板；仅保留 Project 右键入口 |

这些工具适合做成互相独立的 Editor 工具，不应依赖任何 Module，也不需要进入 Library。

### 2.2 已完成的通用能力

| 优先级 | 功能 | 旧源码 | 推荐落点 | 重写要求 |
|---|---|---|---|---|
| P1 | 普通按钮状态切换 | `Runtime/UI/UI/SetBtnState.cs` | `Samples/Expansion.UI/Scripts/Runtime/UI/ButtonState.cs` | 已完成并移入 Expansion.UI。保留普通/选中背景、图片、文字、颜色和事件；空引用安全；悬停只预览、不篡改持久选中状态 |
| P1 | 单选按钮状态组 | `Runtime/UI/UI/SetBtnStateOnly.cs` | `Samples/Expansion.UI/Scripts/Runtime/UI/ButtonStateGroup.cs` | 已完成并移入 Expansion.UI。成员显式注册，不在点击时扫描层级；支持初始选中、允许空选和运行时换组 |
| P1 | UGUI 文字渐变 | `Runtime/UI/UI/TextGradient.cs` | `Samples/Expansion.UI/Scripts/Runtime/UI/TextGradient.cs` | 已完成并移入 Expansion.UI。使用无分配双遍顶点处理，保留原始顶点颜色和 Alpha |
| P1 | UGUI 长按按钮 | `Runtime/UI/UI/LongClickButton.cs` | `Samples/Expansion.UI/Scripts/Runtime/UI/LongPressButton.cs` | 已完成并移入 Expansion.UI。达到阈值立即触发并抑制同次点击，移出立即取消并恢复 Normal 状态 |
| P1 | UGUI 双击按钮 | `Runtime/UI/UI/DoubleClickButton.cs` | `Samples/Expansion.UI/Scripts/Runtime/UI/DoubleClickButton.cs` | 已完成并移入 Expansion.UI。单击延迟到判定窗口结束，双击只触发双击事件；移出、取消和禁用时清除待判定点击 |

上述组件与框架模块无关，统一放在 `Samples/Expansion.UI`，不进入核心 Runtime 或
框架 README。旧实现只作为交互需求参考，不能原样复制。

## 三、已完成的工具与组件

零第三方依赖的通用脚本按用途归类。可独立使用的小工具集中放入 `Samples/Sample.Utilities/Scripts/Runtime`，每个脚本保留独立文件，统一维护导入入口和说明。含独立验收场景的示例单列，依赖第三方插件的功能按对应扩展管理。

### 3.1 Editor 工具

归属审核：WebGL 模板生成保留在核心编辑器工具；只读属性与绘制器配套放入
`Sample.Utilities`。框架自身不使用的独立脚本不再因零依赖而进入核心，
依赖第三方插件或平台 SDK 的独立功能按对应 `Expansion.*` 管理。

| 功能 | 旧源码 | 结论 |
|---|---|---|
| WebGL 模板生成 | `Editor/WebGLTemplates/WebGLTemplates.cs` | 已完成，核心包 Editor 工具位于 `Scripts/Editor/Tools/WebGL/WebGLTemplateGenerator.cs`；生成 `Assets/WebGLTemplates/UnityRFramework/index.html`，使用当前 Unity 版本支持的占位符，已有模板默认不覆盖 |
| UGUI 长按/双击按钮 Inspector | `Editor/UI/*Inspector.cs` | 已完成并移入 `Samples/Expansion.UI/Scripts/Editor`；仅绘制对应组件的专用配置提示，普通序列化字段继续使用默认 Inspector |
| ReadOnly Drawer | `Editor/Attribute/ReadOnlyDrawer.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/Inspector/ReadOnlyAttribute.cs` 与 `Samples/Sample.Utilities/Scripts/Editor/ReadOnlyDrawer.cs` 配套使用 |

### 3.2 Runtime / XR 工具

| 功能 | 旧源码 | 结论 |
|---|---|---|
| UGUI 拖拽 | `Runtime/UI/UI/UGUIDrag.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/UI/UGUIDrag.cs`；基于 `RectTransformUtility` 和 Canvas 相机，支持父容器边界约束 |
| Tab 焦点导航 | `Runtime/UI/UI/TabToNextPartController.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/UI/TabFocusNavigator.cs`；过滤不可交互控件，支持 Tab、Shift+Tab 和运行时刷新 |
| 点击窗口内/外事件 | `Runtime/UI/UI/UIWindow.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/UI/WindowPointerEvents.cs`；使用 EventSystem 射线结果区分窗口内外点击 |
| Billboard/朝向目标 | `Runtime/UI/UI/LookAtTarget.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/Scene/Billboard.cs`；使用 `LateUpdate`，支持反向朝向和轴锁定 |
| 动态 RectTransform 辅助 | `Runtime/Extension/RectTransformExtension.cs` | 已完成精选能力，`Samples/Sample.Utilities/Scripts/Runtime/UI/RectTransformExtensions.cs`；只保留尺寸、锚点、拉伸和 Pivot 操作 |
| 截图 | `Runtime/Utility/ScreenUtil.cs` | 已完成基础能力，`Samples/Sample.Utilities/Scripts/Runtime/DisplayAndInput/ScreenCaptureUtility.cs`；校验尺寸，恢复相机 RenderTexture 状态并支持 PNG 写入 |
| 跨程序启动参数 | `Runtime/Utility/AcrossProgramUtil.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/Platform/WindowsProcessLauncher.cs`；提供 Windows 外部程序启动和命令行参数读取 |
| 分辨率和光标 | `ResolutionUtil.cs`、`MouseInfoUtil.cs` | 已完成通用基础能力，`Samples/Sample.Utilities/Scripts/Runtime/DisplayAndInput/ResolutionUtility.cs` 与 `MouseUtility.cs` |
| Camera 控制器 | `Runtime/Camera/*` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/Scene/OrbitCameraController.cs`；提供不依赖第三方输入包的 UGUI/鼠标/触摸环绕控制器 |
| 小项目 Messenger | `Runtime/Utility/Messenger.cs` | 已完成，`Samples/Sample.Utilities/Scripts/Runtime/Messaging/Messenger.cs`；仅供小项目使用，不替代框架 EventModule |

## 四、旧 Samples 后续素材

旧目录：旧仓库根目录下的 `Samples/`，与 `UnityFramework/` 同级。

该目录共有 1203 个文件，其中包括 92 个 C#、30 个场景和 31 个 Prefab。这些内容是
旧项目中的示例和小功能，本阶段不搬运；以下只记录值得以后重写的需求。迁移时不得连同
旧 GF 入口、内嵌插件源码或旧场景结构整体复制。

### 4.1 有实际复用价值

| 功能 | 旧目录 | 后续方向 |
|---|---|---|
| UGUI 调色板/颜色选择器 | `ColorPalette` | 对 XR 标注、材质调色和编辑工具有价值；重写 HSV/Alpha 模型，移除静态单例和固定 256×256 颜色数组，输出 `Color` 与十六进制文本 |
| 屏幕软键盘 | `InnerKeyBoard`、`KeyBoard` | 对无实体键盘的 XR/触屏项目价值较高；合并两套实现，去除 `py4n/input.core` 等依赖和乱码源码，支持普通文本、数字、小数、正负号、大小写、退格、确认与取消 |
| 循环列表/分页 ScrollView | `ScrollView/demo1`、`demo2` | 保留虚拟化列表、轮播和分页吸附需求；按通用数据源和 Item 复用接口重写，不保留硬编码 Sprite、固定间距和旧拖拽计算 |
| UGUI 表情、行内图片和超链接 | `EmojiText`、`LinkSpriteText` | 聊天、说明书和培训内容可能使用；旧实现较大且绑定旧图集格式，后续应拆成解析、网格生成、点击命中和 Editor 图集生成四部分 |
| 视频播放控制器 | `VideoPlay` | 对 XR 本地/远程视频展示有直接价值；基于 `VideoPlayer` 重写播放、暂停、进度、音量、全屏、加载和错误状态，不依赖旧 UI 包装层 |
| Tooltip/鼠标跟随提示 | `GameMain/Examples/TipsUI` | 桌面和编辑型 XR 项目常用；基于 Canvas 坐标转换重写，支持屏幕边缘避让、延迟显示和复用实例 |
| 触摸旋转/缩放/射线选择 | `Touch` | 移动端查看器有价值；按新 Input System 或项目输入抽象重写，区分单指旋转、双指缩放、UI 穿透和相机/物体控制 |
| Slider 控制 Animator 进度 | `UISliderControlAnimator` | 产品演示和机械动画拖动有用；改为普通 `Slider` 组合组件，处理 Animator Layer、状态切换、归一化时间和禁用恢复 |
| WebGL 浏览器互操作 | `WebGL` | WebGL 项目可能需要 URL、Cookie、文件选择、下载和 JavaScript 回调；放 Expansion/Platform/WebGL，重新定义 `.jslib` 协议和异常边界 |
| Windows 外部程序窗口嵌入 | `EmbedEXE` | 工业/XR 多程序集成偶尔有用；放 Expansion/Platform/Windows，处理进程退出、窗口句柄变化、位数、权限和 Shutdown 清理 |
| 问答/单选题 UI | `ChoiceQuestion`、`Question` | 培训、考核类 XR 项目可作为业务 Sample；数据结构、答题状态和 UI 展示应与当前 Config/UI/Event 重新组合，不进入框架 Runtime |

### 4.2 可保留为视觉或交互参考

| 功能 | 旧目录 | 结论 |
|---|---|---|
| UI 飘动、闪光、正弦线 | `Logo`、`GameMain/Examples/Skode`、`Sine` | 可作为效果 Sample；旧实现依赖 DOTween 或逐帧重建，不进入默认 Runtime |
| 第一人称移动 | `FPS` | 只保留需求；旧 Input Manager 实现不搬，项目按 Input System/XRI Character Controller 选择方案 |
| TMP 链接与富文本 | `TextMeshProDemo`、`TextPro` | 当前默认 UGUI；以后接入 TMP 扩展时参考交互需求，不复制旧 Inspector 和后处理器 |
| 音视频覆盖层交互 | `VideoPlay/Overlay.cs` | 与视频控制器一起重新设计，不单独搬运 |
| Wave/轮播/滚动展示 | `Logo`、`ScrollView/demo3` | 只作为视觉和交互原型，算法需按实际 UI 重新实现 |

### 4.3 不作为搬运来源

| 旧目录 | 原因 |
|---|---|
| `GameMain/Examples/Launcher` | 绑定旧框架启动、网络、设置、Entity 和 UI 生命周期，当前 Demo 已承担框架验收职责 |
| `GameMain/Plugins/Demigiant` | 内嵌的旧 DOTween 源码；需要 DOTween 时应通过正式扩展和受控版本接入 |
| `HybridCLRDemo`、`ProtobufDemo` | 第三方插件示例应跟随当前插件版本和官方 API 重新建立，不从旧 Demo 复制 |
| `Weather` | 绑定具体天气接口、城市码和旧数据结构，不是框架通用能力 |
| `Task` | 绑定旧业务 Task 系统，当前框架没有对应业务模块 |
| `GameMain/Examples/Encryption`、`AsyncLoadScene`、`ScriptableObject` | 当前 Utility、SceneModule 或 Unity 原生能力已经覆盖，示例本身没有额外迁移价值 |
| `GameMain/Examples/SpecialButton` | 仅演示旧长按/双击按钮；对应 Runtime 组件会单独重写 |

## 五、已经被当前框架覆盖

以下旧代码无需搬运：

| 旧能力 | 当前替代 |
|---|---|
| `TransformExtension`、`GameObjectExtension`、`VectorExtension` 的常用方法 | `Scripts/Runtime/Utility/UnityExtension.cs` 已包含组件获取、层级、坐标、缩放和 Vector 转换 |
| `StringExtension.ReadLine` | 当前 `StringExtension.cs` 已实现 |
| `SpriteUtil`、`StreamUtil`、`AssetUtility` 的本地图片/文本/字节加载 | `LocalFileResourceHelper` 已统一处理 persistentDataPath、StreamingAssets、Resources，以及 byte/string/TextAsset/Texture2D/Sprite/AudioClip |
| `ExcelTool`、`ExcelToJson` | 当前 CSV ConfigPipeline 与 Expansion ExcelDataReader 工具已支持 Config/Localization、JSON、URFC/URFL、Bundle 和自定义导出器 |
| GF 模块 Inspector | 当前 `Scripts/Editor/Inspectors` 已按 UnityRFramework Component 重写 |
| `LogScriptingDefineSymbols` | 当前已有 UnityRFramework 日志宏工具 |
| `Type.cs`、`HelperInfo.cs` | 当前 Inspector 已有自己的 Helper 类型发现和绘制逻辑，不应重新引入 GF Editor 基类 |
| `Open`、路径打开工具 | 当前 `Scripts/Editor/OpenFolder.cs` 已覆盖常用运行目录与 Editor 日志 |
| `EncryptionUtil`、Hex/转换、Random、Path、Json | Library `Utility` 已提供对应基础设施；缺失能力应直接补当前 Utility 并测试，不复制另一套 |

## 六、明确不搬运

| 旧代码 | 原因 |
|---|---|
| `Editor/Inspector/*` | 绑定旧 GF 类型，当前已有对应 Inspector |
| `Editor/Excel/*` | 已被当前 ExcelDataReader + ConfigPipeline 替代；旧实现混用 NPOI/EPPlus/ExcelDataReader，并存在重复解析链 |
| `CustomScriptTemplate/.cs`、`CustomScriptingDefineSysmbols/.cs` | 非法占位 C# 文件 |
| `EditorSetMaterial.cs` | 强项目操作，旧实现是临时 MonoBehaviour 工作流；当前不保留此需求 |
| `EditorSetMesh.cs` | 依赖具体模型命名规则，容易误匹配；当前不保留此需求 |
| `SerializableDictionary.cs`、`CustomDictionary.cs`、`SerializableDictionaryPropertyDrawer.cs` | 当前没有必须使用序列化字典的框架契约；实现和 Drawer 体量大、反射路径复杂，不为“可能会用”引入维护成本 |
| `SkipUnityLogo.cs` | 非 Editor 工具；在后台 `Task.Run` 调 Unity `SplashScreen` API，线程模型不安全，且启动画面策略不应由框架强制绕过 |
| `UnityInitialzeOnLoad/*` | 打开编辑器即改宏，并在进入 Play Mode 前自动保存所有场景和资产，副作用过大 |
| `BoxColliderExtendEditor` | 反射 Unity 私有 `BoxCollider2DEditor`，每次绘制 Inspector 都修改 Collider，版本脆弱且不可控 |
| `DeleteMissingScript` 原实现 | 无范围限制、无预览、无 Undo；只保留需求，按第二节重写 |
| `TimeLock` | 依赖 LitJson、旧 EncryptionUtil 和 ExcelTool，属于具体产品授权逻辑 |
| `DemoWindow` | Editor API 演示代码，不是生产工具 |
| `SCPackages` | 安装固定个人仓库且失败判断方式不可靠，不应由框架提供 |
| `SetWebglMemorySize` | 旧 WebGL 配置 API和单位处理已不可靠，必须按目标 Unity 版本另做 |
| `WebGLTemplates` 原实现 | 硬编码目录和 Unity 2020 模板，只能作为需求参考 |
| `MonoSingleton`、`Singleton` | 与 Module 入口和生命周期契约冲突 |
| `Runtime/Message/Message.cs`、`Runtime/Utility/Delegation.cs` | 与保留的 Messenger 需求重复；`Message` 不支持同事件多监听者，`Delegation` 又硬编码 XR 事件。只保留精简 Messenger Sample |
| `FlexReader`、旧 Json/XML/Binary Helper | 当前 Config/Localization 和 Utility 已有正式扩展点；旧实现会重复维护格式体系 |
| `HttpHelper` | 同步阻塞网络调用，不符合当前 WebRequestModule 的异步、取消和关闭契约 |
| `UtilityTools.cs` | 1014 行杂项集合，混合 UI、场景、音频、Android、序列化和文件操作；应按真实需求逐个实现，不能搬文件 |
| `DeepCopyBinary` 相关扩展 | 依赖已废弃且不安全的 BinaryFormatter |

## 七、后续维护

第二、三节按现有实现维护。轻量工具继续归入 `Sample.Utilities`，安全数值验收独立放在 `Sample.Security`。第四节未安排开发，已有固定高度虚拟列表和环绕相机触控能力，后续按实际需求评估其余部分。
