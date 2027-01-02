using System;
using System.IO;
using VFXBefore.Core;

namespace VFXBefore
{
    /// <summary>当前打开的谱面是否是 VFXBefore 生成的衍生谱面。</summary>
    internal sealed class Session
    {
        public string ChartPath;
        public string Directory;
        public string ManifestPath;
        public Manifest Manifest;
        public ManifestEntry Entry;
        public string Warning;
        public bool UseMine;
        /// <summary>等待玩家选择星球叠加方式。</summary>
        public PlanetOverlay Prompt;

        public bool IsGlobal => Entry.Mode == ExportMode.GlobalVfx;
        public string VideoPath => Path.Combine(Directory, Entry.Video);
        public string MinePath => Path.Combine(Directory, FileNames.Mine(Entry.Video));

        /// <returns>无关谱面返回 null，完全不干涉。</returns>
        public static Session Open(string chartPath)
        {
            if (string.IsNullOrEmpty(chartPath) || !File.Exists(chartPath)) return null;
            string directory = Path.GetDirectoryName(Path.GetFullPath(chartPath));
            string name = Path.GetFileName(chartPath);
            foreach (string yaml in new[] { "gvfx.yaml", "vfx.yaml" })
            {
                string path = Path.Combine(directory, yaml);
                if (!File.Exists(path)) continue;
                try
                {
                    Manifest manifest = Manifest.Load(path);
                    ManifestEntry entry = manifest.FindByDerivedChart(name);
                    if (entry == null) continue;
                    var session = new Session
                    {
                        ChartPath = chartPath, Directory = directory,
                        ManifestPath = path, Manifest = manifest, Entry = entry
                    };
                    if (!File.Exists(session.VideoPath))
                    {
                        Main.Log("缺少视频 " + entry.Video + "，按普通谱面处理");
                        return null;
                    }
                    string original = Path.Combine(directory, entry.Chart);
                    if (File.Exists(original) && Manifest.Sha256(original) != entry.ChartSha256)
                        session.Warning = "原谱面在导出后改过，建议重新导出";
                    return session;
                }
                catch (Exception e)
                {
                    Main.Log("无法读取 " + yaml + "：" + e.Message);
                }
            }
            return null;
        }

        public void DecidePlanetOverlay()
        {
            PlanetOverlay decision = PlanetOverlayPolicy.Decide(Entry, File.Exists(MinePath));
            UseMine = decision == PlanetOverlay.UseMine;
            Prompt = decision == PlanetOverlay.Ask || decision == PlanetOverlay.AskOutdated
                ? decision : PlanetOverlay.None;
        }
    }
}
