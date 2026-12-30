# 调色板（Expansion.ColorPicker）

使用核心与 Samples 3.0.0 或更高兼容版本。独立导入本扩展即可，无需第三方插件或其他扩展。场景需有 EventSystem 和可接收射线的 Canvas。在 Canvas 或其子物体上右键选择 `UnityRFramework → 调色板`，即可生成可编辑的 UGUI 层级。脚本命名空间为 `UnityRFramework.Expansion`。

在调色区域按下或拖动选择饱和度和明度，配合色相、透明度和十六进制输入框。支持可选井号及 RGB、RGBA、RRGGBB、RRGGBBAA。无效输入回退到原色，未提供透明度时默认为不透明。

根物体 `ColorPicker` 组件：初始颜色（Initial Color，`initialColor`）、颜色变化事件（On Changed，`onChanged`）。生成的其余引用可保留，替换布局时将选色点作为二维调色区域的子物体。

```csharp
picker.SetColor(Color.red, false); // 初始化时不通知
picker.OnChanged.AddListener(ApplyColor);
picker.TrySetHex("#3366CC80");
string text = picker.Hex;
Color color = picker.Value;
// 窗口关闭时移除监听
picker.OnChanged.RemoveListener(ApplyColor);
```
