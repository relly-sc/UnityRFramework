using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityRFramework.Expansion
{
    /// <summary>挂到可命中的提示目标，多个目标可以共用一个初始隐藏的提示面板。</summary>
    [DisallowMultipleComponent]
    public sealed class PointerTooltip : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private Text label;
        [SerializeField, TextArea] private string message;
        [SerializeField, Min(0f)] private float delay = 0.35f;
        [SerializeField] private Vector2 offset = new Vector2(16, -18);

        private readonly Vector3[] corners = new Vector3[4];
        private int pointerId;
        private bool hovering;
        private bool visible;
        private float showAt;
        private Vector2 position;
        private Camera eventCamera;

        /// <summary>修改提示文本，空文本隐藏提示。</summary>
        public void SetMessage(string text)
        {
            message = text;
            if (string.IsNullOrEmpty(text)) Hide();
            else if (visible && label) label.text = text;
        }

        /// <inheritdoc/>
        public void OnPointerEnter(PointerEventData data)
        {
            if (!panel || !label || panel == transform || transform.IsChildOf(panel)) return;
            hovering = true;
            pointerId = data.pointerId;
            showAt = Time.unscaledTime + delay;
            OnPointerMove(data);
            if (delay <= 0f) UpdatePanel();
        }

        /// <inheritdoc/>
        public void OnPointerMove(PointerEventData data)
        {
            if (!hovering || pointerId != data.pointerId) return;
            position = data.position;
            eventCamera = data.enterEventCamera;
        }

        /// <inheritdoc/>
        public void OnPointerExit(PointerEventData data)
        {
            if (data.pointerId == pointerId) Hide();
        }

        private void LateUpdate() => UpdatePanel();

        private void UpdatePanel()
        {
            if (!hovering || Time.unscaledTime < showAt || !panel || !label || string.IsNullOrEmpty(message)) return;
            if (!visible)
            {
                if (!panel.TryGetComponent(out CanvasGroup group)) group = panel.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
                label.text = message;
                panel.gameObject.SetActive(true);
                panel.SetAsLastSibling();
                LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
                visible = true;
            }

            if (!(panel.parent is RectTransform bounds)) return;
            var canvas = panel.GetComponentInParent<Canvas>();
            Camera camera = canvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : canvas && canvas.worldCamera ? canvas.worldCamera : eventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(bounds, position, camera, out Vector2 local)) return;
            panel.localPosition = new Vector3(local.x + offset.x, local.y + offset.y, panel.localPosition.z);
            panel.GetWorldCorners(corners);
            Vector2 min = bounds.InverseTransformPoint(corners[0]);
            Vector2 max = min;
            for (int i = 1; i < 4; i++)
            {
                Vector2 corner = bounds.InverseTransformPoint(corners[i]);
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner);
            }
            Rect rect = bounds.rect;
            panel.localPosition += new Vector3(
                Mathf.Max(rect.xMin - min.x, Mathf.Min(0, rect.xMax - max.x)),
                Mathf.Max(rect.yMin - min.y, Mathf.Min(0, rect.yMax - max.y)), 0);
        }

        private void OnDisable() => Hide();

        private void Hide()
        {
            hovering = false;
            if (visible && panel) panel.gameObject.SetActive(false);
            visible = false;
        }
    }
}
