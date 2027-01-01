using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VFXBefore.Core
{
    public static class Ffmpeg
    {
        /// <summary>从标准输入读 RGBA 原始帧，写出无音轨视频。</summary>
        /// <param name="bottomUp">Unity 读回的像素从最下面一行开始时需要翻转。</param>
        public static List<string> EncodeArguments(
            int width, int height, int fps, string outputPath, int threads, bool bottomUp)
        {
            var args = new List<string>
            {
                "-hide_banner", "-loglevel", "error", "-nostdin", "-y",
                "-f", "rawvideo", "-pix_fmt", "rgba",
                "-s", Text(width) + "x" + Text(height),
                "-r", Text(fps),
                "-i", "pipe:0",
                "-an"
            };
            // -nostdin 只关闭交互按键，不影响从 pipe:0 读数据
            if (bottomUp) { args.Add("-vf"); args.Add("vflip"); }

            // 输出先写到 .part，扩展名不可靠，所以显式指定容器
            string name = outputPath.EndsWith(".part", StringComparison.Ordinal)
                ? outputPath.Substring(0, outputPath.Length - 5) : outputPath;
            string extension = Path.GetExtension(name).ToLowerInvariant();
            if (extension == ".mp4")
            {
                args.AddRange(new[] { "-c:v", "libx264", "-preset", "medium", "-crf", "18", "-movflags", "+faststart" });
            }
            else if (extension == ".webm")
            {
                args.AddRange(new[] { "-c:v", "libvpx", "-b:v", "0", "-crf", "10", "-qmax", "36", "-deadline", "good" });
            }
            else
            {
                throw new ArgumentException("不支持的格式：" + extension);
            }

            args.AddRange(new[]
            {
                "-pix_fmt", "yuv420p",
                // 每秒一个关键帧，检查点和重开时跳转才够快
                "-g", Text(fps),
                "-threads", Text(Math.Max(1, threads)),
                "-f", extension.Substring(1),
                outputPath
            });
            return args;
        }

        /// <summary>
        /// 拼成 ProcessStartInfo.Arguments 需要的单个字符串（.NET Framework 没有 ArgumentList）。
        /// </summary>
        public static string Join(IEnumerable<string> args)
        {
            var sb = new StringBuilder();
            foreach (string arg in args)
            {
                if (sb.Length > 0) sb.Append(' ');
                Quote(sb, arg);
            }
            return sb.ToString();
        }

        private static void Quote(StringBuilder sb, string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '"' }) < 0)
            {
                sb.Append(arg);
                return;
            }

            sb.Append('"');
            int slashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { slashes++; continue; }
                // 引号前的反斜杠要翻倍
                sb.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                sb.Append(c);
            }
            sb.Append('\\', slashes * 2);
            sb.Append('"');
        }

        private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 占用冗余的近似实现：限制编码线程，并在每帧之间按比例歇一下。
    /// 模组无法精确限制显卡占用。
    /// </summary>
    public static class UsageBudget
    {
        public static int EncoderThreads(int processorCount, double limit) =>
            Math.Max(1, (int)Math.Floor(processorCount * limit));

        public static int PauseMs(double workMs, double limit)
        {
            if (limit >= 1 || workMs <= 0) return 0;
            double pause = workMs * (1 - limit) / Math.Max(limit, 0.1);
            return (int)Math.Min(1000, Math.Round(pause));
        }
    }
}
