using System;

namespace VFXBefore.Core
{
    /// <summary>
    /// VFX Now 上次的选择，随模组设置保存。和默认值相同的项存成空值，
    /// 换了屏幕以后没改过的项继续跟随屏幕。
    /// </summary>
    public sealed class ExportPreferences
    {
        public ExportMode Mode = ExportMode.GlobalVfx;
        public int Width;
        public int Height;
        public int Fps;
        public string Format = "";
        public string FileName = "";
        public bool SeparatePlanets;

        /// <summary>按上次的选择生成界面初始值。<paramref name="defaults"/> 是按屏幕和系统算出的默认值。</summary>
        public ExportSettings Restore(ExportSettings defaults, string defaultFormat)
        {
            ExportMode mode = Enum.IsDefined(typeof(ExportMode), Mode) ? Mode : defaults.Mode;
            bool size = Width > 0 && Height > 0;
            string format = Array.IndexOf(FileNames.VideoExtensions, Format) >= 0 ? Format : defaultFormat;
            return new ExportSettings
            {
                Mode = mode,
                Width = size ? Width : defaults.Width,
                Height = size ? Height : defaults.Height,
                Fps = Fps > 0 ? Fps : defaults.Fps,
                VideoFileName = FileNames.IsVideoFileName(FileName) ? FileName : FileNames.DefaultVideo(mode, format),
                UsageLimit = defaults.UsageLimit
            };
        }

        /// <summary>记下界面里的选择。填到一半或超出范围的数值保留原来记住的。</summary>
        public void Remember(ExportSettings current, bool separatePlanets, ExportSettings defaults, string defaultFormat)
        {
            Mode = current.Mode;
            SeparatePlanets = separatePlanets;

            if (current.Width >= ExportSettings.MinSize && current.Width <= ExportSettings.MaxSize &&
                current.Height >= ExportSettings.MinSize && current.Height <= ExportSettings.MaxSize)
            {
                bool same = current.Width == defaults.Width && current.Height == defaults.Height;
                Width = same ? 0 : current.Width;
                Height = same ? 0 : current.Height;
            }
            if (current.Fps >= 1 && current.Fps <= ExportSettings.MaxFps)
                Fps = current.Fps == defaults.Fps ? 0 : current.Fps;

            if (!FileNames.IsVideoFileName(current.VideoFileName)) return;
            string format = System.IO.Path.GetExtension(current.VideoFileName).TrimStart('.').ToLowerInvariant();
            Format = format == defaultFormat ? "" : format;
            FileName = current.VideoFileName == FileNames.DefaultVideo(current.Mode, format) ? "" : current.VideoFileName;
        }
    }
}
