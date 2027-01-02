using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace VFXBefore.Core
{
    /// <summary>vfx.yaml / gvfx.yaml 里一张谱面的记录。</summary>
    public sealed class ManifestEntry
    {
        public ExportMode Mode;
        public string Chart;
        public string DerivedChart;
        public string Video;
        public string VideoSha256;
        public string ChartSha256;
        public int Width;
        public int Height;
        public int Fps;
        public int Frames;
        /// <summary>视频第 0 帧对应的歌曲时间（秒）。</summary>
        public double FirstFrameTime;
        /// <summary>镜头轨迹，仅 GlobalVFX。</summary>
        public string CameraData;
        /// <summary>星球轨迹，仅在导出时选择分离星球才有。</summary>
        public string PlanetData;
        /// <summary>生成 back-mine 时使用的原视频哈希。</summary>
        public string MineSourceSha256;

        public bool PlanetsSeparated => !string.IsNullOrEmpty(PlanetData);
    }

    public sealed class Manifest
    {
        public const int CurrentVersion = 1;
        private const string DataEncoding = "gzip-base64";
        private const long MaxFileBytes = 256L * 1024 * 1024;

        public List<ManifestEntry> Entries { get; } = new List<ManifestEntry>();

        /// <summary>按正在打开的衍生谱面查找记录；原谱面和无关谱面返回 null。</summary>
        public ManifestEntry FindByDerivedChart(string fileName) =>
            Entries.Find(e => string.Equals(e.DerivedChart, fileName, StringComparison.OrdinalIgnoreCase));

        public void Upsert(ManifestEntry entry)
        {
            Entries.RemoveAll(e => string.Equals(e.DerivedChart, entry.DerivedChart, StringComparison.OrdinalIgnoreCase));
            Entries.Add(entry);
        }

        public static Manifest Load(string path)
        {
            if (new FileInfo(path).Length > MaxFileBytes) throw new FormatException("清单文件过大");
            return Parse(File.ReadAllText(path));
        }

        public void Save(string path) => SafeFile.WriteAllText(path, ToYaml());

        public static Manifest Parse(string yaml)
        {
            JsonObject root = MiniYaml.Parse(yaml);
            if (Int(root, "version") != CurrentVersion)
                throw new FormatException("清单版本不受支持，请更新 VFXBefore");

            var manifest = new Manifest();
            if (!(root["entries"] is List<object> entries)) throw new FormatException("清单缺少 entries");
            foreach (object item in entries)
            {
                var map = item as JsonObject ?? throw new FormatException("entries 的项必须是映射");
                var entry = new ManifestEntry
                {
                    Mode = ExportModes.Parse(Text(map, "mode")),
                    Chart = PlainName(map, "chart"),
                    DerivedChart = PlainName(map, "derivedChart"),
                    Video = PlainName(map, "video"),
                    VideoSha256 = Text(map, "videoSha256"),
                    ChartSha256 = Text(map, "chartSha256"),
                    Width = Int(map, "width"),
                    Height = Int(map, "height"),
                    Fps = Int(map, "fps"),
                    Frames = Int(map, "frames"),
                    FirstFrameTime = Number(map, "firstFrameTime"),
                    CameraData = Data(map, "camera"),
                    PlanetData = Data(map, "planets"),
                    MineSourceSha256 = map["mineSourceSha256"] as string
                };
                if (!FileNames.IsVideoFileName(entry.Video)) throw new FormatException("不支持的视频格式：" + entry.Video);
                if (entry.Width <= 0 || entry.Height <= 0 || entry.Fps <= 0 || entry.Frames <= 0)
                    throw new FormatException("尺寸、帧率和帧数必须为正数");
                manifest.Entries.Add(entry);
            }
            return manifest;
        }

        public string ToYaml()
        {
            var entries = new List<object>();
            foreach (ManifestEntry e in Entries)
            {
                var map = new JsonObject();
                map["mode"] = e.Mode.Id();
                map["chart"] = e.Chart;
                map["derivedChart"] = e.DerivedChart;
                map["video"] = e.Video;
                map["videoSha256"] = e.VideoSha256;
                map["chartSha256"] = e.ChartSha256;
                map["width"] = Num(e.Width);
                map["height"] = Num(e.Height);
                map["fps"] = Num(e.Fps);
                map["frames"] = Num(e.Frames);
                map["firstFrameTime"] = new JsonNumber(e.FirstFrameTime.ToString("R", CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(e.CameraData)) map["camera"] = DataMap(e.CameraData);
                if (e.PlanetsSeparated) map["planets"] = DataMap(e.PlanetData);
                if (!string.IsNullOrEmpty(e.MineSourceSha256)) map["mineSourceSha256"] = e.MineSourceSha256;
                entries.Add(map);
            }

            var root = new JsonObject();
            root["version"] = Num(CurrentVersion);
            root["entries"] = entries;
            return "# 由 VFXBefore 生成\n" + MiniYaml.Write(root);
        }

        public static string Sha256(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }
        }

        private static JsonNumber Num(int value) => new JsonNumber(value.ToString(CultureInfo.InvariantCulture));

        private static JsonObject DataMap(string data)
        {
            var map = new JsonObject();
            map["encoding"] = DataEncoding;
            map["data"] = data;
            return map;
        }

        private static string Text(JsonObject map, string key) =>
            map[key] is string s && s.Length > 0 ? s : throw new FormatException("缺少字段 " + key);

        private static string PlainName(JsonObject map, string key)
        {
            string name = Text(map, key);
            return FileNames.IsPlainFileName(name) ? name : throw new FormatException(key + " 只能是文件名");
        }

        private static int Int(JsonObject map, string key) =>
            int.TryParse(Text(map, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
                ? v : throw new FormatException(key + " 应为整数");

        private static double Number(JsonObject map, string key) =>
            double.TryParse(Text(map, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                && !double.IsNaN(v) && !double.IsInfinity(v)
                ? v : throw new FormatException(key + " 应为数值");

        private static string Data(JsonObject map, string key)
        {
            if (!map.Has(key)) return null;
            var section = map[key] as JsonObject ?? throw new FormatException(key + " 格式错误");
            if (Text(section, "encoding") != DataEncoding) throw new FormatException(key + " 编码不受支持");
            return Text(section, "data");
        }
    }
}
