# 轻量脚本工具集

通过 `UnityRFramework → 安装扩展与示例` 导入 `Sample.Utilities`。运行时脚本在 `Scripts/Runtime` 下按用途分组，只读字段的绘制器在 `Scripts/Editor`。无需安装第三方插件、导入 `Expansion.UI` 或修改框架入口。

| 运行时目录 | 用途 | 脚本 | 使用方式 |
| --- | --- | --- | --- |
| `Scene` | 三维模型展示 | `OrbitCameraController.cs` | 挂到相机上，通过 `Focus` 指定环绕目标。支持鼠标操作、单指旋转和双指缩放。 |
| `Scene` | 物体朝向 | `Billboard.cs` | 挂到需要朝向目标的物体上，未指定目标时面向主相机。 |
| `UI` | 界面拖拽 | `UGUIDrag.cs` | 挂到 UGUI 拖动区域，可限制目标不超出父容器。 |
| `UI` | 键盘焦点 | `TabFocusNavigator.cs` | 挂到控件容器，使用 Tab 或 Shift+Tab 切换焦点。动态增删控件后调用 `MarkDirty()`。 |
| `UI` | 窗口内外点击 | `WindowPointerEvents.cs` | 挂到窗口根节点，通过事件系统区分窗口内外的点击。 |
| `UI` | 动态布局 | `RectTransformExtensions.cs` | 设置尺寸、锚点、拉伸或轴心。 |
| `DisplayAndInput` | 相机截图 | `ScreenCaptureUtility.cs` | 调用 `CaptureCamera` 获取纹理，按需用 `SavePng` 保存，用完后由调用方销毁纹理。 |
| `DisplayAndInput` | 屏幕分辨率 | `ResolutionUtility.cs` | 查询可用分辨率，或应用选定的分辨率和窗口模式。 |
| `DisplayAndInput` | 鼠标与光标 | `MouseUtility.cs` | 读取鼠标位置及按键状态，控制光标显示和锁定。 |
| `Inspector` | 面板只读字段 | `ReadOnlyAttribute.cs`、`ReadOnlyDrawer.cs` | 在序列化字段上使用 `[UnityRFramework.Runtime.ReadOnly]`。两个文件配套使用，绘制器须留在 `Editor` 目录。仅限制面板编辑。 |
| `Messaging` | 小型场景消息 | `Messenger.cs` | 用 `Subscribe`、`Publish`、`Unsubscribe` 订阅、发送和取消订阅。同一消息名保持相同参数类型。跨模块业务事件仍使用框架事件模块。 |
| `Platform` | Windows 程序启动 | `WindowsProcessLauncher.cs` | 通过 `TryLaunch` 启动受信任的程序，失败时检查错误信息。通过 `GetArguments` 读取当前进程的启动参数。 |

## 输入兼容

鼠标工具、窗口点击、键盘焦点和环绕相机在仅启用新版输入时使用 Unity Input System。
环绕相机随组件启停配对启用和释放增强触摸支持。只用旧输入或启用双输入时沿用传统接口，
不要求安装新包。若自行迁入自定义程序集，仅新版输入的项目需引用 `Unity.InputSystem`。
业务场景仍需自行配置匹配的 UGUI 事件系统。

## 从旧版核心升级

原 `Sample.Camera`、`Sample.Messenger`、`Expansion.Platform.Windows` 已合并。旧项目应先备份并将这些旧目录及其 `.meta` 移出 Assets，导入新工具集后再合并业务改动。不要在迁移中途保存引用这些脚本的场景或预制体。

上表中除环绕相机、消息、Windows 启动外的工具已从核心移出，原命名空间 `UnityRFramework.Runtime` 和脚本 GUID 保持不变。使用这些工具的项目应在升级核心后同步导入本工具集，再打开和保存关联场景、预制体。若编译错误导致框架菜单不可用，可通过包管理器导入对应版本的 `Sample.Utilities`。不要在旧核心仍包含同名脚本时重复导入。

本工具集不自带程序集定义。使用自定义程序集的项目应将所需运行时脚本放在业务程序集可引用的目录中，并随脚本保留 `.meta` 文件。只读绘制器留在可引用该属性的编辑器程序集内。若项目已有同名脚本，先备份和合并本地修改，避免重复定义。
