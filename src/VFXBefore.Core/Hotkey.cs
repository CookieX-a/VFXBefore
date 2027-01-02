using System;
using System.Collections.Generic;
using System.Linq;

namespace VFXBefore.Core
{
    /// <summary>
    /// 一组同时按住的键，按下的先后顺序也算数。键名与 Unity 的 KeyCode 一致；
    /// Alt、Control、Shift 表示左右任意一个。
    /// </summary>
    public sealed class Hotkey
    {
        public const string DefaultText = "Alt+X";
        private static readonly string[] AnySide = { "Alt", "Control", "Shift" };

        public IReadOnlyList<string> Keys { get; }

        private Hotkey(string[] keys) => Keys = keys;

        /// <summary>内容为空时返回默认值。</summary>
        public static Hotkey Parse(string text)
        {
            string[] keys = (text ?? "").Split('+').Select(k => k.Trim()).Where(k => k.Length > 0).Distinct().ToArray();
            return new Hotkey(keys.Length > 0 ? keys : DefaultText.Split('+'));
        }

        /// <summary>按住的键和顺序都一致才算。多按了别的键不触发。</summary>
        public bool Matches(IReadOnlyList<string> held)
        {
            if (held.Count != Keys.Count) return false;
            for (int i = 0; i < Keys.Count; i++)
            {
                if (!KeyMatches(Keys[i], held[i])) return false;
            }
            return true;
        }

        private static bool KeyMatches(string wanted, string actual) =>
            wanted == actual ||
            Array.IndexOf(AnySide, wanted) >= 0 && (actual == "Left" + wanted || actual == "Right" + wanted);

        public static bool IsModifier(string key) =>
            AnySide.Any(m => key == m || key == "Left" + m || key == "Right" + m);

        public override string ToString() => string.Join("+", Keys);

        /// <summary>给界面看的写法。</summary>
        public string Display() => string.Join(" + ", Keys.Select(DisplayName));

        private static string DisplayName(string key)
        {
            string side = "";
            if (IsModifier(key))
            {
                if (key.StartsWith("Left", StringComparison.Ordinal)) { side = "左 "; key = key.Substring(4); }
                else if (key.StartsWith("Right", StringComparison.Ordinal)) { side = "右 "; key = key.Substring(5); }
            }
            if (key == "Control") key = "Ctrl";
            if (key.Length == 6 && key.StartsWith("Alpha", StringComparison.Ordinal)) key = key.Substring(5);
            return side + key;
        }
    }

    /// <summary>当前按住的键，按按下顺序排列。</summary>
    public sealed class HeldKeys
    {
        private readonly List<string> keys = new List<string>();

        public IReadOnlyList<string> Keys => keys;

        /// <summary>原来没按住时返回 true。</summary>
        public bool Press(string key)
        {
            if (keys.Contains(key)) return false;
            keys.Add(key);
            return true;
        }

        public void ReleaseWhere(Predicate<string> released) => keys.RemoveAll(released);
    }
}
