using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VFXBefore.Core
{
    /// <summary>保留原始写法的 JSON 数字，改写谱面时不改变精度。</summary>
    public sealed class JsonNumber
    {
        public JsonNumber(string raw) { Raw = raw; }
        public string Raw { get; }
        public double Value => double.Parse(Raw, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>保持键顺序的 JSON 对象。</summary>
    public sealed class JsonObject
    {
        public List<KeyValuePair<string, object>> Members { get; } = new List<KeyValuePair<string, object>>();

        public object this[string key]
        {
            get
            {
                int i = IndexOf(key);
                return i < 0 ? null : Members[i].Value;
            }
            set
            {
                int i = IndexOf(key);
                var pair = new KeyValuePair<string, object>(key, value);
                if (i < 0) Members.Add(pair);
                else Members[i] = pair;
            }
        }

        public bool Has(string key) => IndexOf(key) >= 0;

        private int IndexOf(string key)
        {
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                if (Members[i].Key == key) return i;
            }
            return -1;
        }
    }

    /// <summary>
    /// 宽容的 JSON 读取器。ADOFAI 谱面常见 BOM、尾随逗号、元素间缺逗号和字符串内的换行。
    /// </summary>
    public static class Json
    {
        private const int MaxDepth = 64;

        public static object Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            int pos = 0;
            if (text.Length > 0 && text[0] == '\uFEFF') pos = 1;
            object value = ReadValue(text, ref pos, 0);
            SkipSeparators(text, ref pos);
            if (pos != text.Length) throw Error(pos, "多余内容");
            return value;
        }

        public static string Write(object value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        private static FormatException Error(int pos, string message) =>
            new FormatException("JSON 第 " + pos + " 个字符处：" + message);

        private static void SkipSpace(string s, ref int pos)
        {
            while (pos < s.Length && char.IsWhiteSpace(s[pos])) pos++;
        }

        private static void SkipSeparators(string s, ref int pos)
        {
            while (pos < s.Length && (char.IsWhiteSpace(s[pos]) || s[pos] == ',')) pos++;
        }

        private static object ReadValue(string s, ref int pos, int depth)
        {
            if (depth > MaxDepth) throw Error(pos, "嵌套过深");
            SkipSpace(s, ref pos);
            if (pos >= s.Length) throw Error(pos, "意外结束");
            char c = s[pos];
            if (c == '{')
            {
                pos++;
                var obj = new JsonObject();
                while (true)
                {
                    SkipSeparators(s, ref pos);
                    if (pos >= s.Length) throw Error(pos, "对象未结束");
                    if (s[pos] == '}') { pos++; return obj; }
                    if (s[pos] != '"') throw Error(pos, "应为键名");
                    string key = ReadString(s, ref pos);
                    SkipSpace(s, ref pos);
                    if (pos >= s.Length || s[pos] != ':') throw Error(pos, "应为冒号");
                    pos++;
                    obj.Members.Add(new KeyValuePair<string, object>(key, ReadValue(s, ref pos, depth + 1)));
                }
            }
            if (c == '[')
            {
                pos++;
                var list = new List<object>();
                while (true)
                {
                    SkipSeparators(s, ref pos);
                    if (pos >= s.Length) throw Error(pos, "数组未结束");
                    if (s[pos] == ']') { pos++; return list; }
                    list.Add(ReadValue(s, ref pos, depth + 1));
                }
            }
            if (c == '"') return ReadString(s, ref pos);
            if (Match(s, ref pos, "true")) return true;
            if (Match(s, ref pos, "false")) return false;
            if (Match(s, ref pos, "null")) return null;

            int start = pos;
            while (pos < s.Length && "+-.eE0123456789".IndexOf(s[pos]) >= 0) pos++;
            string raw = s.Substring(start, pos - start);
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                throw Error(start, "无法识别的值");
            return new JsonNumber(raw);
        }

        private static bool Match(string s, ref int pos, string word)
        {
            if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0) return false;
            pos += word.Length;
            return true;
        }

        private static string ReadString(string s, ref int pos)
        {
            pos++;
            var sb = new StringBuilder();
            while (pos < s.Length)
            {
                char c = s[pos++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= s.Length) break;
                char e = s[pos++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (pos + 4 > s.Length ||
                            !int.TryParse(s.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                            throw Error(pos, "错误的 \\u 转义");
                        sb.Append((char)code);
                        pos += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw Error(pos, "字符串未结束");
        }

        private static void WriteValue(StringBuilder sb, object value, int indent)
        {
            switch (value)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: WriteString(sb, s); break;
                case JsonNumber n: sb.Append(n.Raw); break;
                case JsonObject o:
                    // 顶层和 settings 换行书写，事件对象保持一行，方便对比
                    bool multiline = indent < 2;
                    sb.Append('{');
                    for (int i = 0; i < o.Members.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        if (multiline) sb.Append('\n').Append('\t', indent + 1);
                        else if (i > 0) sb.Append(' ');
                        WriteString(sb, o.Members[i].Key);
                        sb.Append(": ");
                        WriteValue(sb, o.Members[i].Value, indent + 1);
                    }
                    if (multiline && o.Members.Count > 0) sb.Append('\n').Append('\t', indent);
                    sb.Append('}');
                    break;
                case List<object> list:
                    bool lines = list.Count > 0 && list[0] is JsonObject;
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        if (lines) sb.Append('\n').Append('\t', indent + 1);
                        else if (i > 0) sb.Append(' ');
                        WriteValue(sb, list[i], Math.Max(indent + 1, 2));
                    }
                    if (lines) sb.Append('\n').Append('\t', indent);
                    sb.Append(']');
                    break;
                default:
                    throw new InvalidOperationException("无法写出类型 " + value.GetType());
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
