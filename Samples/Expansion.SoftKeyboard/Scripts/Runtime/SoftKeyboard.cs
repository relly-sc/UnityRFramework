using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UnityRFramework.Expansion
{
    /// <summary>面向触屏与 XR 的屏幕键盘，编辑副本，确认后再写回输入框。</summary>
    [DisallowMultipleComponent]
    public sealed class SoftKeyboard : MonoBehaviour
    {
        /// <summary>文本、整数或小数。</summary>
        public enum InputMode { Text, Integer, Decimal }

        [SerializeField] private Text preview;
        [SerializeField] private InputMode mode;
        [SerializeField] private bool allowNegative = true;
        [SerializeField] private UnityEvent<string> onConfirmed = new UnityEvent<string>();
        [SerializeField] private UnityEvent onCancelled = new UnityEvent();
        private InputField target;
        private string draft = string.Empty;
        private bool upper;
        private InputMode activeMode;

        /// <summary>尚未提交的输入内容。</summary>
        public string Draft => draft;

        /// <summary>确认时返回写回后的文本。</summary>
        public UnityEvent<string> OnConfirmed => onConfirmed;

        /// <summary>取消编辑通知。</summary>
        public UnityEvent OnCancelled => onCancelled;

        /// <summary>按输入框类型自动选择键盘；普通文本沿用面板模式。</summary>
        public void Open(InputField field)
        {
            if (!field) throw new ArgumentNullException(nameof(field));
            var type = field.contentType;
            InputMode selected = type == InputField.ContentType.IntegerNumber || type == InputField.ContentType.Pin
                ? InputMode.Integer : type == InputField.ContentType.DecimalNumber ? InputMode.Decimal : mode;
            Begin(field, field.text, selected);
        }

        /// <summary>独立编辑，不要求关联输入框。通过确认事件获取结果。</summary>
        public void Open(string value, InputMode inputMode) => Begin(null, value, inputMode);

        private void Begin(InputField field, string value, InputMode selected)
        {
            target = field;
            draft = value ?? string.Empty;
            upper = false;
            gameObject.SetActive(true);
            activeMode = selected;
            RefreshKeys();
            ShowDraft();
        }

        private void OnEnable()
        {
            activeMode = mode;
            RefreshKeys();
            ShowDraft();
        }

        private void OnDisable()
        {
            target = null;
            draft = string.Empty;
            if (preview) preview.text = string.Empty;
        }

        /// <summary>处理普通字符或功能键 Shift、Space、Sign、Back、OK、Cancel。</summary>
        public void Press(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            switch (key)
            {
                case "Cancel":
                    gameObject.SetActive(false);
                    onCancelled.Invoke();
                    return;
                case "OK":
                    if (activeMode != InputMode.Text && !ValidNumber(draft, false)) return;
                    string result = draft;
                    var field = target;
                    gameObject.SetActive(false);
                    if (field)
                    {
                        field.text = result;
                        result = field.text;
                    }
                    onConfirmed.Invoke(result);
                    return;
                case "Shift":
                    upper = !upper;
                    RefreshKeys();
                    return;
                case "Back":
                    if (draft.Length != 0)
                    {
                        int[] indices = StringInfo.ParseCombiningCharacters(draft);
                        draft = draft.Substring(0, indices[indices.Length - 1]);
                    }
                    break;
                case "Sign":
                    if (!CanSign) return;
                    if (draft.StartsWith("-", StringComparison.Ordinal)) draft = draft.Substring(1);
                    else if (Fits(draft.Length + 1)) draft = "-" + draft;
                    break;
                default:
                    string symbol = key == "Space" ? " " : upper ? key.ToUpperInvariant() : key;
                    if (!Fits(draft.Length + symbol.Length)) return;
                    string next = draft + symbol;
                    if (activeMode != InputMode.Text && !ValidNumber(next, true)) return;
                    draft = next;
                    break;
            }
            ShowDraft();
        }

        private bool CanSign => allowNegative && (!target || target.contentType != InputField.ContentType.Pin);

        private bool Fits(int length) => !target || target.characterLimit == 0 || length <= target.characterLimit;

        private bool ValidNumber(string value, bool editing)
        {
            bool dot = false;
            bool digit = false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c >= '0' && c <= '9') digit = true;
                else if (i == 0 && CanSign && c == '-') continue;
                else if (!dot && c == '.' && activeMode == InputMode.Decimal) dot = true;
                else return false;
            }
            return editing || digit;
        }

        private void ShowDraft()
        {
            if (!preview) return;
            preview.text = target && target.inputType == InputField.InputType.Password
                ? new string(target.asteriskChar, draft.Length) : draft;
        }

        private void RefreshKeys()
        {
            foreach (Button button in GetComponentsInChildren<Button>(true))
            {
                string key = button.name;
                if (key.Length == 1 && char.IsLetter(key[0]))
                {
                    Text label = button.GetComponentInChildren<Text>();
                    if (label) label.text = upper ? key.ToUpperInvariant() : key;
                    button.interactable = activeMode == InputMode.Text;
                }
                else if (key == "Shift" || key == "Space") button.interactable = activeMode == InputMode.Text;
                else if (key == ".") button.interactable = activeMode != InputMode.Integer;
                else if (key == "Sign") button.interactable = CanSign;
            }
        }
    }
}
