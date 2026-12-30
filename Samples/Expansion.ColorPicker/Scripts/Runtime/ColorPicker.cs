using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UnityRFramework.Expansion
{
    /// <summary>HSV 调色板，颜色以归一化 RGBA 保存，支持十六进制输入和实时预览。</summary>
    [DisallowMultipleComponent]
    public sealed class ColorPicker : MonoBehaviour
    {
        [SerializeField] private Color initialColor = new Color(0.12f, 0.76f, 0.61f);
        [SerializeField] private ColorPlane plane;
        [SerializeField] private RectTransform marker;
        [SerializeField] private Slider hue;
        [SerializeField] private Slider alpha;
        [SerializeField] private Image preview;
        [SerializeField] private InputField hex;
        [SerializeField] private UnityEvent<Color> onChanged = new UnityEvent<Color>();
        private float h, s, v, a;
        private bool initialized;

        /// <summary>当前颜色（含透明度）。</summary>
        public Color Value
        {
            get
            {
                if (!initialized) return initialColor;
                Color result = Color.HSVToRGB(h, s, v);
                result.a = a;
                return result;
            }
        }

        /// <summary>带井号的 RRGGBBAA 字符串。</summary>
        public string Hex => "#" + ColorUtility.ToHtmlStringRGBA(Value);

        /// <summary>颜色变化通知。</summary>
        public UnityEvent<Color> OnChanged => onChanged;

        private void OnEnable()
        {
            if (!initialized) SetColor(initialColor, false);
            else Refresh(false);
            if (hue) hue.onValueChanged.AddListener(ChangeHue);
            if (alpha) alpha.onValueChanged.AddListener(ChangeAlpha);
            if (hex) hex.onEndEdit.AddListener(SubmitHex);
        }

        private void OnDisable()
        {
            if (hue) hue.onValueChanged.RemoveListener(ChangeHue);
            if (alpha) alpha.onValueChanged.RemoveListener(ChangeAlpha);
            if (hex) hex.onEndEdit.RemoveListener(SubmitHex);
        }

        /// <summary>从外部设置颜色；初始化和双向绑定时可禁止回调。</summary>
        public void SetColor(Color value, bool notify = true)
        {
            Color old = Value;
            Color.RGBToHSV(value, out float newHue, out s, out v);
            if (s > 0) h = newHue;
            a = Mathf.Clamp01(value.a);
            v = Mathf.Clamp01(v);
            initialized = true;
            Refresh(notify && old != Value);
        }

        /// <summary>接受 RGB、RGBA、RRGGBB、RRGGBBAA，井号可省略；无效值不改变颜色。</summary>
        public bool TrySetHex(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (!text.StartsWith("#", StringComparison.Ordinal)) text = "#" + text;
            if (!ColorUtility.TryParseHtmlString(text, out Color value)) return false;
            SetColor(value);
            return true;
        }

        /// <summary>更新归一化的饱和度和明度。</summary>
        internal void SetSaturationValue(Vector2 point)
        {
            float x = Mathf.Clamp01(point.x);
            float y = Mathf.Clamp01(point.y);
            if (x == s && y == v) return;
            s = x;
            v = y;
            Refresh(true);
        }

        private void SubmitHex(string text)
        {
            if (!TrySetHex(text)) hex.SetTextWithoutNotify(Hex);
        }

        private void ChangeHue(float value)
        {
            h = value;
            Refresh(true);
        }

        private void ChangeAlpha(float value)
        {
            a = value;
            Refresh(true);
        }

        private void Refresh(bool notify)
        {
            if (plane) plane.Hue = h;
            if (marker)
            {
                marker.anchorMin = marker.anchorMax = new Vector2(s, v);
                marker.anchoredPosition = Vector2.zero;
            }
            if (hue) hue.SetValueWithoutNotify(h);
            if (alpha) alpha.SetValueWithoutNotify(a);
            if (hex) hex.SetTextWithoutNotify(Hex);
            if (preview) preview.color = Value;
            if (notify) onChanged.Invoke(Value);
        }
    }
}
