using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityRFramework.Expansion
{
    /// <summary>水平分页列表。只保留上一页、当前页和下一页，支持循环和定时轮播。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class PagedCarousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private RectTransform itemTemplate;
        [SerializeField] private Button previous;
        [SerializeField] private Button next;
        [SerializeField] private Text pageLabel;
        [SerializeField] private Sprite[] images = Array.Empty<Sprite>();
        [SerializeField] private bool loop = true;
        [SerializeField, Min(0)] private float autoSeconds;
        [SerializeField, Min(0)] private float snapSeconds = 0.22f;
        [SerializeField, Range(0.05f, 0.95f)] private float dragThreshold = 0.22f;
        [SerializeField] private UnityEvent<int> onPageChanged = new UnityEvent<int>();

        private readonly RectTransform[] pages = new RectTransform[3];
        private readonly int[] boundIndices = { -1, -1, -1 };
        private Action<int, GameObject> bind;
        private bool initialized;
        private bool dragging;
        private bool snapping;
        private int pointer;
        private int step;
        private float startedAt;
        private float startOffset;
        private float offset;
        private float elapsed;

        /// <summary>数据总数，与实例化视图数无关。</summary>
        public int ItemCount { get; private set; }

        /// <summary>当前页索引，从零开始；空列表为 -1。</summary>
        public int CurrentIndex { get; private set; } = -1;

        /// <summary>分页吸附完成或定位到不同页时触发。</summary>
        public UnityEvent<int> OnPageChanged => onPageChanged;

        private void OnEnable()
        {
            if (previous) previous.onClick.AddListener(Previous);
            if (next) next.onClick.AddListener(Next);
            if (!initialized) SetItemCount(images.Length, BindImage);
            else Refresh();
        }

        private void OnDisable()
        {
            if (previous) previous.onClick.RemoveListener(Previous);
            if (next) next.onClick.RemoveListener(Next);
            ResetMotion();
        }

        private void BindImage(int index, GameObject item)
        {
            if (item.TryGetComponent(out Image image)) image.sprite = images[index];
        }

        /// <summary>替换数据源并回到第一页。复用项可能同时绑定相同索引，绑定时应覆盖原有内容。</summary>
        public void SetItemCount(int count, Action<int, GameObject> binder)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count > 0 && binder == null) throw new ArgumentNullException(nameof(binder));
            initialized = true;
            bind = binder;
            ItemCount = count;
            CurrentIndex = count > 0 ? 0 : -1;
            Refresh();
        }

        /// <summary>取消当前拖动并重新绑定数据。</summary>
        public void Refresh()
        {
            ResetMotion();
            Render(true);
        }

        /// <summary>立即跳转到指定的有效索引。</summary>
        public void JumpTo(int index)
        {
            if (index < 0 || index >= ItemCount) throw new ArgumentOutOfRangeException(nameof(index));
            bool changed = index != CurrentIndex;
            CurrentIndex = index;
            Refresh();
            if (changed) onPageChanged.Invoke(index);
        }

        /// <summary>切换到前一页。</summary>
        public void Previous() => Snap(-1);

        /// <summary>切换到后一页。</summary>
        public void Next() => Snap(1);

        private int Resolve(int delta)
        {
            if (ItemCount == 0 || (ItemCount == 1 && delta != 0)) return -1;
            int index = CurrentIndex + delta;
            if (index < 0) return loop ? ItemCount - 1 : -1;
            if (index >= ItemCount) return loop ? 0 : -1;
            return index;
        }

        private void Render(bool force)
        {
            if (!itemTemplate) return;
            itemTemplate.gameObject.SetActive(false);
            for (int i = 0; i < pages.Length; i++)
            {
                int index = Resolve(i - 1);
                if (index < 0)
                {
                    if (pages[i]) pages[i].gameObject.SetActive(false);
                    boundIndices[i] = -1;
                    continue;
                }

                if (!pages[i]) pages[i] = Instantiate(itemTemplate, transform, false);
                if (force || boundIndices[i] != index)
                {
                    boundIndices[i] = index;
                    bind(index, pages[i].gameObject);
                }
                pages[i].gameObject.SetActive(true);
            }
            PositionPages();
            if (previous) previous.interactable = Resolve(-1) >= 0;
            if (next) next.interactable = Resolve(1) >= 0;
            if (pageLabel) pageLabel.text = $"{CurrentIndex + 1} / {ItemCount}";
        }

        private void PositionPages()
        {
            // 整页锚点随视口伸缩，无需在分辨率变化时重新创建内容。
            for (int i = 0; i < pages.Length; i++)
            {
                if (!pages[i]) continue;
                float x = i - 1 + offset;
                pages[i].anchorMin = new Vector2(x, 0);
                pages[i].anchorMax = new Vector2(x + 1, 1);
                pages[i].offsetMin = pages[i].offsetMax = Vector2.zero;
            }
        }

        private void ResetMotion()
        {
            dragging = snapping = false;
            elapsed = offset = 0;
        }

        private void Snap(int delta)
        {
            if (dragging || snapping || ItemCount < 2) return;
            step = Resolve(delta) < 0 ? 0 : delta;
            startOffset = offset;
            snapping = true;
            elapsed = 0;
            if (snapSeconds <= 0) Complete();
        }

        private void Complete()
        {
            int index = Resolve(step);
            ResetMotion();
            if (index == CurrentIndex || index < 0)
            {
                PositionPages();
                return;
            }
            CurrentIndex = index;
            int recycled = step > 0 ? 0 : 2;
            RectTransform spare = pages[recycled];
            pages[recycled] = pages[1];
            boundIndices[recycled] = boundIndices[1];
            pages[1] = pages[2 - recycled];
            boundIndices[1] = boundIndices[2 - recycled];
            pages[2 - recycled] = spare;
            boundIndices[2 - recycled] = -1;
            Render(false);
            onPageChanged.Invoke(CurrentIndex);
        }

        private void Update()
        {
            if (dragging || ItemCount < 2) return;
            elapsed += Time.unscaledDeltaTime;
            if (!snapping)
            {
                if (autoSeconds > 0 && elapsed >= autoSeconds && Resolve(1) >= 0) Next();
                return;
            }
            if (elapsed >= snapSeconds) Complete();
            else
            {
                offset = Mathf.SmoothStep(startOffset, -step, elapsed / snapSeconds);
                PositionPages();
            }
        }

        /// <inheritdoc/>
        public void OnBeginDrag(PointerEventData data)
        {
            if (dragging || snapping || ItemCount < 2 || data.button != PointerEventData.InputButton.Left) return;
            if (!Point(data, out Vector2 point)) return;
            pointer = data.pointerId;
            startedAt = point.x;
            dragging = true;
        }

        /// <inheritdoc/>
        public void OnDrag(PointerEventData data)
        {
            if (!dragging || pointer != data.pointerId || !Point(data, out Vector2 point)) return;
            float width = Mathf.Max(1, ((RectTransform)transform).rect.width);
            offset = Mathf.Clamp((point.x - startedAt) / width, Resolve(1) >= 0 ? -1 : 0, Resolve(-1) >= 0 ? 1 : 0);
            PositionPages();
        }

        private bool Point(PointerEventData data, out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                data.position, data.pressEventCamera, out point);

        /// <inheritdoc/>
        public void OnEndDrag(PointerEventData data)
        {
            if (!dragging || pointer != data.pointerId) return;
            dragging = false;
            Snap(Mathf.Abs(offset) < dragThreshold ? 0 : offset < 0 ? 1 : -1);
        }
    }
}
