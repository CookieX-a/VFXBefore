using System;
using System.Collections.Generic;
using System.IO;

namespace VFXBefore.Core
{
    /// <summary>VFX Now 界面里的设置。分辨率和帧率的默认值由游戏层按屏幕填入。</summary>
    public sealed class ExportSettings
    {
        public const int MinSize = 64;
        public const int MaxSize = 16384;
        public const int MaxFps = 1000;

        public ExportMode Mode = ExportMode.GlobalVfx;
        public int Width = 1920;
        public int Height = 1080;
        public int Fps = 60;
        public string VideoFileName = "back.gvfx.mp4";
        public bool SeparatePlanets;
        /// <summary>占用上限，0.7 表示保留 30% 冗余。</summary>
        public double UsageLimit = 0.7;

        public List<string> Errors()
        {
            var errors = new List<string>();
            if (Width < MinSize || Height < MinSize || Width > MaxSize || Height > MaxSize)
                errors.Add("分辨率需在 " + MinSize + " 到 " + MaxSize + " 之间");
            else if (Width % 2 != 0 || Height % 2 != 0)
                errors.Add("宽和高必须是偶数");
            if (Fps < 1 || Fps > MaxFps) errors.Add("帧率需在 1 到 " + MaxFps + " 之间");
            if (!FileNames.IsVideoFileName(VideoFileName)) errors.Add("文件名无效，或格式不是 mp4 / webm");
            if (!(UsageLimit >= 0.1 && UsageLimit <= 1.0)) errors.Add("占用上限需在 10% 到 100% 之间");
            if (SeparatePlanets && Mode != ExportMode.GlobalVfx) errors.Add("只有 GlobalVFX 可以导出星球轨迹");
            return errors;
        }

        /// <summary>低配电脑可能解不动的组合。只提示，不阻止。</summary>
        public bool HeavyToDecode => (long)Width * Height * Fps > 1920L * 1080 * 60;
    }

    public sealed class ExportPlan
    {
        public string Directory;
        public string ChartPath;
        public string DerivedChartPath;
        public string VideoPath;
        public string ManifestPath;
        /// <summary>已经存在、需要玩家改名或删除的文件。</summary>
        public List<string> Conflicts = new List<string>();

        public static ExportPlan Create(string chartPath, ExportSettings settings)
        {
            List<string> errors = settings.Errors();
            if (errors.Count > 0) throw new ArgumentException(string.Join("；", errors));

            string full = Path.GetFullPath(chartPath);
            string directory = Path.GetDirectoryName(full);
            var plan = new ExportPlan
            {
                Directory = directory,
                ChartPath = full,
                DerivedChartPath = Path.Combine(directory, FileNames.DerivedChart(Path.GetFileName(full), settings.Mode)),
                VideoPath = Path.Combine(directory, settings.VideoFileName),
                ManifestPath = Path.Combine(directory, settings.Mode.ManifestFileName())
            };

            // 对着衍生谱面再导出一次会把视频套进视频
            string name = Path.GetFileName(full);
            foreach (string manifestName in new[] { "vfx.yaml", "gvfx.yaml" })
            {
                string path = Path.Combine(directory, manifestName);
                if (File.Exists(path) && Manifest.Load(path).FindByDerivedChart(name) != null)
                    throw new InvalidOperationException("当前打开的是导出生成的谱面，请打开原谱面再导出");
            }

            if (File.Exists(plan.VideoPath)) plan.Conflicts.Add(plan.VideoPath);
            if (File.Exists(plan.DerivedChartPath)) plan.Conflicts.Add(plan.DerivedChartPath);
            return plan;
        }
    }
}
