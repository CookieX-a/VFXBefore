using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using VFXBefore.Core;

int failed = 0, passed = 0;

void Test(string name, Action body)
{
    try { body(); passed++; }
    catch (Exception e) { failed++; Console.WriteLine($"失败 {name}\n  {e.Message}"); }
}

void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"期望 {expected}，实际 {actual}");
}

void True(bool value, string what = "条件不成立")
{
    if (!value) throw new Exception(what);
}

void Throws<T>(Action body) where T : Exception
{
    try { body(); }
    catch (T) { return; }
    throw new Exception($"应当抛出 {typeof(T).Name}");
}

// 带 BOM、尾随逗号、缺逗号，模拟真实谱面
const string Chart = "\uFEFF" + @"{
  ""angleData"": [0, 90.5, 180,],
  ""settings"": { ""version"": 15, ""bgVideo"": ""old.mp4"", ""vidOffset"": 12, ""loopVideo"": ""Enabled"", ""artist"": ""a # b: c"", },
  ""actions"": [
    { ""floor"": 1, ""eventType"": ""CustomBackground"" },
    { ""floor"": 2, ""eventType"": ""Flash"", ""plane"": ""Background"" },
    { ""floor"": 3, ""eventType"": ""Flash"", ""plane"": ""Foreground"" }
    { ""floor"": 4, ""eventType"": ""SetFilter"" },
  ],
  ""decorations"": [
    { ""eventType"": ""AddDecoration"", ""tag"": ""back"", ""depth"": 2 },
    { ""eventType"": ""AddDecoration"", ""tag"": ""front"", ""depth"": -1 },
    { ""eventType"": ""AddDecoration"", ""tag"": ""kill"", ""depth"": 5, ""hitbox"": ""Kill"" },
    { ""eventType"": ""AddText"", ""tag"": ""text"", ""depth"": 3 },
  ]
}";

List<string> Tags(string chart) =>
    ((List<object>)((JsonObject)Json.Parse(chart))["decorations"]).Select(d => (string)((JsonObject)d)["tag"]).ToList();

List<string> Events(string chart) =>
    ((List<object>)((JsonObject)Json.Parse(chart))["actions"]).Select(d => (string)((JsonObject)d)["eventType"]).ToList();

JsonObject Settings(string chart) => (JsonObject)((JsonObject)Json.Parse(chart))["settings"];

Test("记住上次的选择，没改过的项跟随屏幕", () =>
{
    var screen = new ExportSettings { Width = 2560, Height = 1440, Fps = 144 };
    var prefs = new ExportPreferences();
    var chosen = prefs.Restore(screen, "mp4");
    chosen.Mode = ExportMode.VfxPro;
    chosen.Fps = 60;
    chosen.VideoFileName = "back.vfxp.webm";
    prefs.Remember(chosen, true, screen, "mp4");

    var xml = new System.Xml.Serialization.XmlSerializer(typeof(ExportPreferences));
    var writer = new StringWriter();
    xml.Serialize(writer, prefs);
    var loaded = (ExportPreferences)xml.Deserialize(new StringReader(writer.ToString()))!;
    True(loaded.SeparatePlanets);

    var bigger = new ExportSettings { Width = 3840, Height = 2160, Fps = 240 };
    var next = loaded.Restore(bigger, "mp4");
    Equal(ExportMode.VfxPro, next.Mode);
    Equal(3840, next.Width);
    Equal(60, next.Fps);
    Equal("back.vfxp.webm", next.VideoFileName);
});

Test("自定义文件名会记住，填错的数值不覆盖原来的", () =>
{
    var screen = new ExportSettings { Width = 1920, Height = 1080, Fps = 60 };
    var prefs = new ExportPreferences { Width = 1280, Height = 720, Fps = 30 };
    var typing = prefs.Restore(screen, "mp4");
    typing.Width = 0;
    typing.Fps = 0;
    typing.VideoFileName = "mine.mp4";
    prefs.Remember(typing, false, screen, "mp4");
    var next = prefs.Restore(screen, "mp4");
    Equal(1280, next.Width);
    Equal(30, next.Fps);
    Equal("mine.mp4", next.VideoFileName);
});

Test("三种模式的文件名互不相同", () =>
{
    var modes = new[] { ExportMode.Vfx, ExportMode.VfxPro, ExportMode.GlobalVfx };
    Equal(3, modes.Select(m => FileNames.DefaultVideo(m, "mp4")).Distinct().Count());
    Equal("back.vfxp.mp4", FileNames.DefaultVideo(ExportMode.VfxPro, "mp4"));
    Equal("vfxp.yaml", ExportMode.VfxPro.ManifestFileName());
    True(ExportModes.ManifestFileNames.SequenceEqual(new[] { "gvfx.yaml", "vfx.yaml", "vfxp.yaml" }));
    Equal("vfxpro", ExportMode.VfxPro.Id());
});

Test("默认快捷键接受任一侧的 Alt，且顺序要对", () =>
{
    var hotkey = Hotkey.Parse("");
    Equal("Alt+X", hotkey.ToString());
    True(hotkey.Matches(new[] { "LeftAlt", "X" }));
    True(hotkey.Matches(new[] { "RightAlt", "X" }));
    True(!hotkey.Matches(new[] { "X", "LeftAlt" }), "顺序反了");
    True(!hotkey.Matches(new[] { "LeftShift", "LeftAlt", "X" }), "多按了键");
    True(!hotkey.Matches(new[] { "X" }));
});

Test("录制的快捷键区分左右", () =>
{
    var held = new HeldKeys();
    True(held.Press("RightControl"));
    True(held.Press("K"));
    True(!held.Press("K"));
    var hotkey = Hotkey.Parse(string.Join("+", held.Keys));
    Equal("右 Ctrl + K", hotkey.Display());
    True(!hotkey.Matches(new[] { "LeftControl", "K" }));
    held.ReleaseWhere(k => k == "K");
    True(held.Press("Alpha1"));
    Equal("右 Ctrl + 1", Hotkey.Parse(string.Join("+", held.Keys)).Display());
});

Test("VFX 去掉图片装饰和背景事件", () =>
{
    string result = ChartRewriter.Rewrite(Chart, ExportMode.Vfx, "back.vfx.mp4", -1600);
    Equal("kill,text", string.Join(",", Tags(result)));
    Equal("Flash,SetFilter", string.Join(",", Events(result)));
    Equal("back.vfx.mp4", (string)Settings(result)["bgVideo"]);
    Equal("-1600", ((JsonNumber)Settings(result)["vidOffset"]).Raw);
    Equal("Disabled", (string)Settings(result)["loopVideo"]);
    Equal("a # b: c", (string)Settings(result)["artist"]);
});

Test("VFXPro 保留前景装饰", () =>
{
    string result = ChartRewriter.Rewrite(Chart, ExportMode.VfxPro, "back.vfxp.mp4", 0);
    Equal("front,kill,text", string.Join(",", Tags(result)));
});

Test("GlobalVFX 保留全部内容", () =>
{
    string result = ChartRewriter.Rewrite(Chart, ExportMode.GlobalVfx, "back.gvfx.mp4", 0);
    Equal(4, Tags(result).Count);
    Equal(4, Events(result).Count);
    Equal("back.gvfx.mp4", (string)Settings(result)["bgVideo"]);
});

Test("改写拒绝带路径的视频名", () =>
    Throws<ArgumentException>(() => ChartRewriter.Rewrite(Chart, ExportMode.Vfx, "../x.mp4", 0)));

Test("数字原样保留", () =>
    True(ChartRewriter.Rewrite(Chart, ExportMode.Vfx, "a.mp4", 0).Contains("[0, 90.5, 180]")));

Test("过深的 JSON 报错而不是崩溃", () =>
    Throws<FormatException>(() => Json.Parse(new string('[', 100000))));

ManifestEntry Entry() => new ManifestEntry
{
    Mode = ExportMode.GlobalVfx, Chart = "我的 # 谱面.adofai", DerivedChart = "我的 # 谱面.gvfx.adofai",
    Video = "back.gvfx.mp4", VideoSha256 = "ab", ChartSha256 = "cd",
    Width = 1920, Height = 1080, Fps = 60, Frames = 2, FirstFrameTime = -1.6,
    CameraData = Tracks.EncodeCamera(new CameraSample[2])
};

Test("清单写出后能读回", () =>
{
    var manifest = new Manifest();
    manifest.Upsert(Entry());
    ManifestEntry back = Manifest.Parse(manifest.ToYaml()).FindByDerivedChart("我的 # 谱面.GVFX.adofai");
    True(back != null);
    Equal("我的 # 谱面.adofai", back.Chart);
    Equal(-1.6, back.FirstFrameTime);
    Equal(false, back.PlanetsSeparated);
    Equal(2, Tracks.DecodeCamera(back.CameraData).Length);
});

Test("同一谱面再次导出只留一条记录", () =>
{
    var manifest = new Manifest();
    manifest.Upsert(Entry());
    manifest.Upsert(Entry());
    Equal(1, manifest.Entries.Count);
});

Test("清单不能指向目录外的文件", () =>
{
    var manifest = new Manifest();
    manifest.Upsert(Entry());
    foreach (string bad in new[] { "../evil.mp4", "C:\\\\evil.mp4", "/etc/x.mp4", "a.exe" })
    {
        string yaml = manifest.ToYaml().Replace("\"back.gvfx.mp4\"", "\"" + bad + "\"");
        Throws<FormatException>(() => Manifest.Parse(yaml));
    }
});

Test("手写注释和单引号可读", () =>
{
    var map = MiniYaml.Parse("# c\r\nversion: 1   # 尾注\r\nentries:\r\n- name: 'it''s # not a comment'\r\n  n: 2\r\n");
    var first = (JsonObject)((List<object>)map["entries"])[0];
    Equal("it's # not a comment", (string)first["name"]);
    Equal("2", (string)first["n"]);
});

Test("不支持的 yaml 写法报错", () =>
{
    Throws<FormatException>(() => MiniYaml.Parse("a: [1, 2]"));
    Throws<FormatException>(() => MiniYaml.Parse("a:\n\tb: 1"));
    Throws<FormatException>(() => MiniYaml.Parse("a: 1\na: 2"));
});

Test("星球轨迹编解码", () =>
{
    var frames = new[]
    {
        new[] { new PlanetSample { X = 1.5f, Scale = 1, R = 255, A = 128, Visible = true }, new PlanetSample { Y = -2 } }
    };
    PlanetSample[][] back = Tracks.DecodePlanets(Tracks.EncodePlanets(frames));
    Equal(1.5f, back[0][0].X);
    Equal((byte)128, back[0][0].A);
    Equal(-2f, back[0][1].Y);
    Equal(false, back[0][1].Visible);
});

Test("损坏或类型不符的轨迹报错", () =>
{
    string camera = Tracks.EncodeCamera(new CameraSample[3]);
    Throws<FormatException>(() => Tracks.DecodePlanets(camera));
    Throws<FormatException>(() => Tracks.DecodeCamera("AAAA"));
    Throws<FormatException>(() => Tracks.DecodeCamera("不是 base64"));
});

Test("镜头旋转走短的方向", () =>
{
    var frames = new[] { new CameraSample { Rotation = 350 }, new CameraSample { Rotation = 10, X = 2 } };
    CameraSample mid = Tracks.Sample(frames, 0.5);
    Equal(360f, mid.Rotation);
    Equal(1f, mid.X);
    Equal(350f, Tracks.Sample(frames, -5).Rotation);
});

Test("帧数与视频偏移", () =>
{
    Equal(60, VideoTiming.FrameCount(-0.5, 0.5, 60));
    Equal(61, VideoTiming.FrameCount(0, 1.001, 60));
    Equal(2100, VideoTiming.VidOffsetMs(0.5, -1.6));
    Equal(0.0, VideoTiming.VideoTime(VideoTiming.SongTimeOfFrame(-1.6, 0, 60), -1.6));
});

Test("同步策略", () =>
{
    Equal(SyncAction.Wait, SyncPolicy.Decide(-1, 0, 10, 1).Action);
    Equal(SyncAction.Hold, SyncPolicy.Decide(10, 10, 10, 1).Action);
    Equal(SyncAction.Seek, SyncPolicy.Decide(5, 1, 10, 1).Action);
    Equal(1.5, SyncPolicy.Decide(5, 5.01, 10, 1.5).Speed);
    True(SyncPolicy.Decide(5, 4.9, 10, 1).Speed > 1, "落后时应加速");
    True(SyncPolicy.Decide(5, 5.1, 10, 1).Speed < 1, "超前时应减速");
});

Test("星球叠加的询问时机", () =>
{
    ManifestEntry e = Entry();
    Equal(PlanetOverlay.None, PlanetOverlayPolicy.Decide(e, false));
    e.PlanetData = "x";
    Equal(PlanetOverlay.Ask, PlanetOverlayPolicy.Decide(e, false));
    Equal(PlanetOverlay.UseMine, PlanetOverlayPolicy.Decide(e, true));
    e.MineSourceSha256 = "old";
    Equal(PlanetOverlay.AskOutdated, PlanetOverlayPolicy.Decide(e, true));
});

Test("文件命名", () =>
{
    Equal("back-mine.gvfx.mp4", FileNames.Mine("back.gvfx.mp4"));
    Equal("a-mine.webm", FileNames.Mine("a.webm"));
    Equal("level.vfxp.adofai", FileNames.DerivedChart("level.adofai", ExportMode.VfxPro));
    Equal("back.gvfx.webm", FileNames.DefaultVideo(ExportMode.GlobalVfx, "webm"));
});

Test("设置校验", () =>
{
    Equal(0, new ExportSettings().Errors().Count);
    Equal(1, new ExportSettings { Width = 1921 }.Errors().Count);
    Equal(1, new ExportSettings { Mode = ExportMode.Vfx, SeparatePlanets = true }.Errors().Count);
    Equal(1, new ExportSettings { UsageLimit = double.NaN }.Errors().Count);
    True(new ExportSettings { Width = 3840, Height = 2160 }.HeavyToDecode);
});

Test("导出计划检测重名并拒绝衍生谱面", () =>
{
    string dir = Directory.CreateTempSubdirectory("vfxb").FullName;
    try
    {
        string chart = Path.Combine(dir, "level.adofai");
        File.WriteAllText(chart, Chart);
        var settings = new ExportSettings();
        Equal(0, ExportPlan.Create(chart, settings).Conflicts.Count);

        File.WriteAllText(Path.Combine(dir, "back.gvfx.mp4"), "x");
        Equal(1, ExportPlan.Create(chart, settings).Conflicts.Count);

        ManifestEntry e = Entry();
        e.Chart = "level.adofai";
        e.DerivedChart = "level.gvfx.adofai";
        var manifest = new Manifest();
        manifest.Upsert(e);
        string path = Path.Combine(dir, "gvfx.yaml");
        manifest.Save(path);
        manifest.Save(path);
        True(!File.Exists(path + ".part"));
        Throws<InvalidOperationException>(() => ExportPlan.Create(Path.Combine(dir, "level.gvfx.adofai"), settings));
    }
    finally { Directory.Delete(dir, true); }
});

Test("命令行引号", () =>
{
    Equal("a \"b c\" \"d\\\"e\" \"f g\\\\\" \"\"", Ffmpeg.Join(new[] { "a", "b c", "d\"e", "f g\\", "" }));
});

Test("占用预算", () =>
{
    Equal(5, UsageBudget.EncoderThreads(8, 0.7));
    Equal(1, UsageBudget.EncoderThreads(1, 0.7));
    Equal(30, UsageBudget.PauseMs(70, 0.7));
    Equal(0, UsageBudget.PauseMs(70, 1));
});

// 用本机 FFmpeg 实际编码一次，验证参数可用
bool hasFfmpeg = true;
try { Process.Start(new ProcessStartInfo("ffmpeg", "-version") { RedirectStandardOutput = true })!.WaitForExit(); }
catch (System.ComponentModel.Win32Exception) { hasFfmpeg = false; Console.WriteLine("未找到 ffmpeg，跳过编码测试"); }

if (hasFfmpeg)
{
    foreach (string ext in FileNames.VideoExtensions)
    {
        Test("FFmpeg 编码 " + ext, () =>
        {
            string dir = Directory.CreateTempSubdirectory("vfx b ").FullName;
            try
            {
                string output = Path.Combine(dir, "back.gvfx." + ext + ".part");
                var args = Ffmpeg.EncodeArguments(64, 64, 30, output, 2, true);
                var start = new ProcessStartInfo("ffmpeg", Ffmpeg.Join(args)) { RedirectStandardInput = true, RedirectStandardError = true };
                using var process = Process.Start(start)!;
                var frame = new byte[64 * 64 * 4];
                for (int i = 0; i < 15; i++) process.StandardInput.BaseStream.Write(frame);
                process.StandardInput.Close();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                True(process.ExitCode == 0, error);
                True(new FileInfo(output).Length > 0);
            }
            finally { Directory.Delete(dir, true); }
        });
    }
}

Console.WriteLine($"通过 {passed}，失败 {failed}");
return failed == 0 ? 0 : 1;
