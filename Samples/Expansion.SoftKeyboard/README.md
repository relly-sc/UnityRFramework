# 屏幕软键盘（Expansion.SoftKeyboard）

使用核心与 Samples 3.0.0 或更高兼容版本。独立导入本扩展即可，无需第三方插件或其他扩展。场景需有 EventSystem 和可接收射线的 Canvas。在 Canvas 或其子物体上右键选择 `UnityRFramework → 屏幕软键盘`，即可生成可编辑的 UGUI 层级。脚本命名空间为 `UnityRFramework.Expansion`。

根物体 `SoftKeyboard` 可绑定 UGUI InputField 或独立使用。支持英文大小写、数字、小数点、正负号、空格、退格、确认与取消，不是系统中文输入法。按钮上已有持久化点击事件，字母键名称用于大小写切换，不要随意改动。

- 输入模式（Mode，`mode`）：文本（Text，`InputMode.Text`）、整数（Integer，`InputMode.Integer`）、小数（Decimal，`InputMode.Decimal`）。允许负数（Allow Negative，`allowNegative`）控制正负号。
- 从输入框打开时识别整数、小数和 PIN 类型，遵守字符长度限制。确认前仅编辑草稿，确认后写回并通知确认事件（On Confirmed，`onConfirmed`）；取消事件（On Cancelled，`onCancelled`）不改原值。确认与取消均隐藏键盘，注意不要把目标输入框放在键盘下面。
- 用业务按钮打开 `keyboard.Open(field)`，或者调用 `keyboard.Open("12.5", SoftKeyboard.InputMode.Decimal)` 后通过 `keyboard.OnConfirmed` 取值。业务层仍需检查合法范围。
