# 循环分页轮播（Expansion.Carousel）

使用核心与 Samples 3.0.0 或更高兼容版本。独立导入本扩展即可，无需第三方插件或其他扩展。场景需有 EventSystem 和可接收射线的 Canvas。在 Canvas 或其子物体上右键选择 `UnityRFramework → 循环分页轮播`，即可生成可编辑的 UGUI 层级。脚本命名空间为 `UnityRFramework.Expansion`。

在视口的 `PagedCarousel` 上配置图片数组（Images，`images`）即可按顺序翻页。首尾循环（Loop，`loop`）默认开启；自动翻页间隔（Auto Seconds，`autoSeconds`，秒）为 0 时关闭自动播放；吸附时长（Snap Seconds，`snapSeconds`，秒）为 0 时立即切页；拖动阈值（Drag Threshold，`dragThreshold`）按视口宽度比例判断。

自定义页使用页面模板（Item Template，`itemTemplate`），保留视口裁剪组件，不要再挂控制同一位置的布局组件。以下示例替换静态图片，避免为每条数据实例化一页：

```csharp
carousel.SetItemCount(sprites.Count, (index, page) =>
{
    page.GetComponent<Image>().sprite = sprites[index];
});
if (sprites.Count > 0) carousel.JumpTo(0);
```

页面变化事件（On Page Changed，`onPageChanged`）在切页完成后给出从零开始的索引。空列表索引为 -1。每次绑定须覆盖旧状态，避免累加点击监听。仅复用三个页面，两个数据循环时同一数据可对应两个视图。固定高度纵向滚动列表仍使用 `Expansion.UI` 的 `VirtualizedVerticalList`。
