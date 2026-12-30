# 视频播放器（Expansion.VideoPlayer）

使用核心与 Samples 3.0.0 或更高兼容版本。独立导入本扩展即可，无需第三方插件或其他扩展。场景需有 EventSystem 和可接收射线的 Canvas。在 Canvas 或其子物体上右键选择 `UnityRFramework → 视频播放器`，即可生成可编辑的 UGUI 层级。脚本命名空间为 `UnityRFramework.Expansion`。

在根物体的 Unity 视频播放器（Video Player，`VideoPlayer`）上指定视频剪辑（Video Clip，`clip`）或网络地址（URL，`url`）。面板组件 `VideoPlayerPanel` 的启用时播放（Play On Enable，`playOnEnable`）默认关闭。无需单独创建 RenderTexture。

也可以在面板激活后调用 `panel.OpenUrl(path)` 或 `panel.OpenClip(clip)`。使用 `Play()`、`Pause()`、`Stop()` 控制播放，`Seek(0.5f)` 跳到中点，`SetVolume(0.5f)` 调整第一音轨音量。准备中可取消。错误事件（On Error，`onError`）报告地址或解码失败，停用时停止并清空画面。

全屏只铺满根 Canvas，不修改系统显示模式。进度跳转和直接音量控制依赖当前媒体与目标平台支持，无法操作时滑条禁用。使用 URL 时自行处理平台路径、网络权限和服务器访问策略；上线前用目标平台的实际媒体试播。
