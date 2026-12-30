using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityRFramework.Expansion
{
    /// <summary>使用顶点色绘制饱和度与明度面板，不创建贴图或材质。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ColorPlane : MaskableGraphic, IPointerDownHandler, IDragHandler
    {
        /// <summary>归一化色相，仅在色相变化时重绘面板。</summary>
        internal float Hue
        {
            set
            {
                if (hue == value) return;
                hue = value;
                SetVerticesDirty();
            }
        }

        private float hue;

        /// <inheritdoc/>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            const int rows = 32;
            for (int i = 0; i <= rows; i++)
            {
                float v = (float)i / rows;
                float y = rect.yMin + v * rect.height;
                mesh.AddVert(new Vector3(rect.xMin, y), Color.HSVToRGB(hue, 0, v), Vector2.zero);
                mesh.AddVert(new Vector3(rect.xMax, y), Color.HSVToRGB(hue, 1, v), Vector2.zero);
                if (i == 0) continue;
                int k = 2 * i;
                mesh.AddTriangle(k - 2, k, k + 1);
                mesh.AddTriangle(k - 2, k + 1, k - 1);
            }
        }

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        /// <inheritdoc/>
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position,
                    eventData.pressEventCamera, out Vector2 point)) return;
            GetComponentInParent<ColorPicker>()?.SetSaturationValue(Rect.PointToNormalized(rectTransform.rect, point));
        }
    }
}
