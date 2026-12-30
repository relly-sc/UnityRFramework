using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using static UnityRFramework.Editor.UguiMenuBuilder;

namespace UnityRFramework.Expansion.Editor
{
    internal static class SoftKeyboardMenu
    {
        [MenuItem("GameObject/UnityRFramework/屏幕软键盘", false, 11)]
        private static void CreatePanel(MenuCommand command) => Create(command, "屏幕软键盘", 592, 350, Build);

        /// <summary>生成键盘布局，按钮的持久化监听可在 Inspector 中修改。</summary>
        internal static void Build(RectTransform root)
        {
            var keyboard = root.gameObject.AddComponent<SoftKeyboard>();
            Text preview = Add<Text>(root, "", 16, 8, -16, 46);
            preview.name = "输入预览";
            preview.supportRichText = false;
            preview.resizeTextForBestFit = true;
            Wire(keyboard, ("preview", preview));
            void Key(string key, string caption, float x, float y, float width)
            {
                Button button = Add<Button>(root, caption, x, y, width, 48);
                button.name = key;
                UnityEventTools.AddStringPersistentListener(button.onClick, keyboard.Press, key);
            }

            string[] rows = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm." };
            for (int i = 0; i < rows.Length; i++)
            {
                float start = 18 + (10 - rows[i].Length) * 28;
                for (int j = 0; j < rows[i].Length; j++)
                {
                    string c = rows[i][j].ToString();
                    Key(c, c, start + 56 * j, 60 + 56 * i, 52);
                }
            }
            Key("Shift", "大小写", 18, 284, 82);
            Key("Sign", "+/-", 106, 284, 56);
            Key("Space", "空格", 168, 284, 144);
            Key("Back", "退格", 318, 284, 82);
            Key("Cancel", "取消", 406, 284, 82);
            Key("OK", "确认", 494, 284, 80);
        }
    }
}
