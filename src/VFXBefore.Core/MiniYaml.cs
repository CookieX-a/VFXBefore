using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VFXBefore.Core
{
    /// <summary>
    /// 清单文件用到的 YAML 子集：块状映射、块状列表、单行标量和注释。
    /// 映射是 List&lt;KeyValuePair&lt;string, object&gt;&gt; 的封装 <see cref="JsonObject"/>，
    /// 列表是 List&lt;object&gt;，标量是 string。
    /// </summary>
    public static class MiniYaml
    {
        private const int MaxDepth = 16;

        private struct Line
        {
            public int Number;
            public int Indent;
            public string Text;
        }

        public static JsonObject Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var lines = Split(text);
            if (lines.Count == 0) return new JsonObject();
            int index = 0;
            object result = ReadBlock(lines, ref index, lines[0].Indent, 0);
            if (index != lines.Count) throw Error(lines[index].Number, "缩进不一致");
            return result as JsonObject ?? throw Error(lines[0].Number, "顶层必须是映射");
        }

        public static string Write(JsonObject root)
        {
            var sb = new StringBuilder();
            WriteMap(sb, root, 0, false);
            return sb.ToString();
        }

        private static FormatException Error(int line, string message) =>
            new FormatException("yaml 第 " + line.ToString(CultureInfo.InvariantCulture) + " 行：" + message);

        private static List<Line> Split(string text)
        {
            var result = new List<Line>();
            string[] raw = text.TrimStart('\uFEFF').Split('\n');
            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i].TrimEnd('\r');
                int indent = 0;
                while (indent < line.Length && line[indent] == ' ') indent++;
                if (indent < line.Length && line[indent] == '\t') throw Error(i + 1, "缩进不能用制表符");
                string body = StripComment(line.Substring(indent)).TrimEnd();
                if (body.Length == 0 || body == "---") continue;
                result.Add(new Line { Number = i + 1, Indent = indent, Text = body });
            }
            return result;
        }

        private static string StripComment(string s)
        {
            char quote = '\0';
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (quote != '\0')
                {
                    if (c == '\\' && quote == '"') i++;
                    else if (c == '\'' && quote == '\'' && i + 1 < s.Length && s[i + 1] == '\'') i++;
                    else if (c == quote) quote = '\0';
                }
                else if ((c == '"' || c == '\'') && (i == 0 || s[i - 1] == ' '))
                {
                    quote = c;
                }
                else if (c == '#' && (i == 0 || s[i - 1] == ' '))
                {
                    return s.Substring(0, i);
                }
            }
            return s;
        }

        private static bool IsItem(string text) => text == "-" || text.StartsWith("- ", StringComparison.Ordinal);

        private static object ReadBlock(List<Line> lines, ref int index, int indent, int depth)
        {
            if (depth > MaxDepth) throw Error(lines[index].Number, "嵌套过深");
            if (IsItem(lines[index].Text))
            {
                var list = new List<object>();
                while (index < lines.Count && lines[index].Indent == indent && IsItem(lines[index].Text))
                {
                    Line line = lines[index];
                    string rest = line.Text.Substring(1).TrimStart();
                    if (rest.Length == 0) throw Error(line.Number, "列表项不能为空");
                    if (KeyEnd(rest) < 0)
                    {
                        list.Add(Scalar(rest, line.Number));
                        index++;
                        continue;
                    }
                    // "- key: value" 等价于一个缩进到 key 处的映射
                    int childIndent = indent + (line.Text.Length - rest.Length);
                    lines[index] = new Line { Number = line.Number, Indent = childIndent, Text = rest };
                    list.Add(ReadBlock(lines, ref index, childIndent, depth + 1));
                }
                return list;
            }

            var map = new JsonObject();
            while (index < lines.Count && lines[index].Indent == indent && !IsItem(lines[index].Text))
            {
                Line line = lines[index];
                int colon = KeyEnd(line.Text);
                if (colon < 0) throw Error(line.Number, "应为“键: 值”");
                string key = line.Text.Substring(0, colon);
                if (map.Has(key)) throw Error(line.Number, "重复的键 " + key);
                string value = line.Text.Substring(colon + 1).Trim();
                index++;
                if (value.Length > 0)
                {
                    map[key] = Scalar(value, line.Number);
                }
                else if (index < lines.Count &&
                         (lines[index].Indent > indent || (lines[index].Indent == indent && IsItem(lines[index].Text))))
                {
                    map[key] = ReadBlock(lines, ref index, lines[index].Indent, depth + 1);
                }
                else
                {
                    map[key] = "";
                }
            }
            return map;
        }

        private static int KeyEnd(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == ':' && (i + 1 == text.Length || text[i + 1] == ' ')) return i;
                if (!char.IsLetterOrDigit(c) && c != '_') return -1;
            }
            return -1;
        }

        private static string Scalar(string value, int line)
        {
            char first = value[0];
            if (first == '"')
            {
                try
                {
                    return Json.Parse(value) as string ?? throw Error(line, "引号不匹配");
                }
                catch (FormatException)
                {
                    throw Error(line, "引号不匹配");
                }
            }
            if (first == '\'')
            {
                if (value.Length < 2 || value[value.Length - 1] != '\'') throw Error(line, "引号不匹配");
                return value.Substring(1, value.Length - 2).Replace("''", "'");
            }
            if ("[{&*|>!".IndexOf(first) >= 0) throw Error(line, "不支持的 YAML 写法");
            return value;
        }

        private static void WriteMap(StringBuilder sb, JsonObject map, int indent, bool firstInline)
        {
            bool first = true;
            foreach (var pair in map.Members)
            {
                if (!(first && firstInline)) sb.Append(' ', indent);
                first = false;
                sb.Append(pair.Key).Append(':');
                switch (pair.Value)
                {
                    case JsonObject child:
                        sb.Append('\n');
                        WriteMap(sb, child, indent + 2, false);
                        break;
                    case List<object> list:
                        sb.Append('\n');
                        foreach (object item in list)
                        {
                            sb.Append(' ', indent + 2).Append("- ");
                            if (item is JsonObject itemMap) WriteMap(sb, itemMap, indent + 4, true);
                            else { WriteScalar(sb, item); sb.Append('\n'); }
                        }
                        break;
                    default:
                        sb.Append(' ');
                        WriteScalar(sb, pair.Value);
                        sb.Append('\n');
                        break;
                }
            }
        }

        private static void WriteScalar(StringBuilder sb, object value)
        {
            switch (value)
            {
                case bool b: sb.Append(b ? "true" : "false"); break;
                case JsonNumber n: sb.Append(n.Raw); break;
                case string s:
                    // 字符串一律加引号，文件名里的 # 和冒号才不会被误读
                    sb.Append(Json.Write(s).TrimEnd('\n'));
                    break;
                default: throw new InvalidOperationException("无法写出标量");
            }
        }
    }
}
