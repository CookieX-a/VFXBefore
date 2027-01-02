using System;
using System.IO;

namespace VFXBefore.Core
{
    public static class FileNames
    {
        /// <summary>游戏能播放的容器。</summary>
        public static readonly string[] VideoExtensions = { "mp4", "webm" };

        /// <summary>
        /// 只接受不带任何目录成分的文件名。yaml 可能来自下载的谱面包，不能让它指向别处。
        /// </summary>
        public static bool IsPlainFileName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 200) return false;
            if (name == "." || name == "..") return false;
            if (name.EndsWith(" ", StringComparison.Ordinal) || name.EndsWith(".", StringComparison.Ordinal)) return false;
            foreach (char c in name)
            {
                if (c < 0x20 || "<>:\"/\\|?*".IndexOf(c) >= 0) return false;
            }
            return true;
        }

        public static bool IsVideoFileName(string name)
        {
            if (!IsPlainFileName(name)) return false;
            string ext = Path.GetExtension(name).TrimStart('.').ToLowerInvariant();
            return Array.IndexOf(VideoExtensions, ext) >= 0;
        }

        public static string DefaultVideo(ExportMode mode, string extension) =>
            "back." + mode.Tag() + "." + extension;

        /// <summary>level.adofai 变为 level.gvfx.adofai 这样的名字，中间一段见 <see cref="ExportModes.Tag"/>。</summary>
        public static string DerivedChart(string chartFileName, ExportMode mode) =>
            Path.GetFileNameWithoutExtension(chartFileName) + "." + mode.Tag() + ".adofai";

        /// <summary>back.gvfx.mp4 变为 back-mine.gvfx.mp4。</summary>
        public static string Mine(string videoFileName)
        {
            string ext = Path.GetExtension(videoFileName);
            string stem = Path.GetFileNameWithoutExtension(videoFileName);
            if (stem.EndsWith(".gvfx", StringComparison.OrdinalIgnoreCase))
            {
                return stem.Substring(0, stem.Length - 5) + "-mine" + stem.Substring(stem.Length - 5) + ext;
            }
            return stem + "-mine" + ext;
        }
    }
}
