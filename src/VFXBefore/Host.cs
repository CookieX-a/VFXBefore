using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Video;
using VFXBefore.Core;

namespace VFXBefore
{
    /// <summary>常驻对象：快捷键、谱面跟踪、播放同步和界面。</summary>
    internal sealed class Host : MonoBehaviour
    {
        public static Host Instance;
        public Session Session;
        public bool WindowOpen;

        private string chartPath;
        /// <summary>本次刚导出的谱面：退出重进之前不询问星球叠加。</summary>
        private string justExported;
        private bool justExportedSeen;
        private PlanetSample[][] mineTrack;
        private string message = "";
        private bool applied;
        private EventSystem disabledEvents;

        private ExportSettings form;
        private string widthText, heightText, fpsText;
        private bool customName;
        private bool separatePlanets;
        private ExportSettings defaults;
        private string defaultFormat;

        private void Awake() => Instance = this;

        public bool IsPlaying
        {
            get
            {
                if (scrController.instance == null || ADOBase.conductor == null || !ADOBase.conductor.isGameWorld)
                    return false;
                return ADOBase.editor == null || ADOBase.editor.playMode;
            }
        }

        private void Update()
        {
            bool hotkey = HotkeyInput.Poll(Hotkey.Parse(Main.Settings.HotkeyChord));
            TrackChart();
            if (RenderJob.Current != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) RenderJob.Current.Cancelled = true;
                return;
            }
            if (hotkey)
            {
                if (WindowOpen) CloseWindow();
                else if (ADOBase.editor != null && !ADOBase.editor.playMode) OpenWindow();
            }
            if (WindowOpen && (ADOBase.editor == null || Input.GetKeyDown(KeyCode.Escape))) CloseWindow();
        }

        private void TrackChart()
        {
            if (RenderJob.Current != null) return;
            string path = ADOBase.editor != null || ADOBase.isScnGame ? ADOBase.levelPath : null;
            // 游戏和我们自己拼出的路径分隔符可能不同，统一后再比较
            if (!string.IsNullOrEmpty(path)) path = Path.GetFullPath(path);
            if (path == chartPath) return;

            if (justExported != null)
            {
                if (path == justExported) justExportedSeen = true;
                else if (justExportedSeen) justExported = null;
            }
            chartPath = path;
            mineTrack = null;
            Visuals.Restore();
            Session = Session.Open(path);
            if (Session == null) return;
            if (Session.Warning != null) message = Session.Warning;
            if (path == justExported) Session.UseMine = false;
            else Session.DecidePlanetOverlay();
        }

        private scrConductor seenConductor;

        private void LateUpdate()
        {
            // 场景重新载入后物体都是新的，需要立刻重新隐藏
            if (ADOBase.conductor != seenConductor)
            {
                seenConductor = ADOBase.conductor;
                Visuals.Restore();
            }
            RenderJob job = RenderJob.Current;
            if (job != null)
            {
                if (!job.Capturing) return;
                Visuals.Apply(job.Profile);
                CameraRedirect.Active?.Apply();
                if (job.IsMine)
                {
                    if (mineTrack == null) mineTrack = Tracks.DecodePlanets(Session.Entry.PlanetData);
                    job.DrivePlanets(mineTrack);
                }
                applied = true;
                return;
            }

            if (Session != null && Session.IsGlobal && IsPlaying)
            {
                // 用 back-mine 或星球本来就在视频里时，隐藏实时星球
                Visuals.Apply(RenderProfile.GlobalPlayback(Session.UseMine || !Session.Entry.PlanetsSeparated));
                Synchronize();
                applied = true;
            }
            else if (applied)
            {
                Visuals.Restore();
                applied = false;
            }
        }

        private void Synchronize()
        {
            var vfx = scrVfxPlus.instance;
            if (vfx == null || vfx.videoBG == null) return;
            VideoPlayer video = vfx.videoBG;
            video.aspectRatio = VideoAspectRatio.FitVertically;
            if (!video.isPlaying || !video.canSetTime || video.length <= 0 || scrController.instance.paused) return;

            scrConductor conductor = ADOBase.conductor;
            double countdown = conductor.separateCountdownTime
                ? conductor.crotchetAtStart * conductor.adjustedCountdownTicks : 0;
            SyncDecision d = SyncPolicy.Decide(
                conductor.songposition_minusi - countdown + vfx.vidOffset, video.time, video.length, conductor.song.pitch);
            if (d.Action == SyncAction.Play) video.playbackSpeed = (float)d.Speed;
            else if (d.Action == SyncAction.Seek && Time.unscaledTime - lastSeek > 0.5f)
            {
                video.time = d.SeekTo;
                lastSeek = Time.unscaledTime;
            }
        }

        private float lastSeek;

        public void Shutdown()
        {
            RenderJob.Current?.Abort();
            StopAllCoroutines();
            CloseWindow();
            Visuals.Restore();
        }

        // ---------------- 界面 ----------------

        private void OpenWindow()
        {
            if (form == null)
            {
                int width = Screen.width, height = Screen.height;
                double rate = 60;
                foreach (Resolution r in Screen.resolutions)
                {
                    if ((long)r.width * r.height > (long)width * height) { width = r.width; height = r.height; }
                    rate = Math.Max(rate, Compat.RefreshRate(r));
                }
                defaults = new ExportSettings
                {
                    Width = width & ~1, Height = height & ~1, Fps = (int)Math.Round(rate),
                    UsageLimit = Main.Settings.UsageLimit
                };
                defaultFormat = Application.platform == RuntimePlatform.LinuxPlayer ? "webm" : "mp4";
                ExportPreferences last = Main.Settings.Export;
                form = last.Restore(defaults, defaultFormat);
                customName = FileNames.IsVideoFileName(last.FileName);
                separatePlanets = last.SeparatePlanets;
                widthText = form.Width.ToString();
                heightText = form.Height.ToString();
                fpsText = form.Fps.ToString();
            }
            message = "";
            WindowOpen = true;
            disabledEvents = EventSystem.current;
            if (disabledEvents != null) disabledEvents.enabled = false;
        }

        /// <summary>记住界面里的选择，下次启动游戏时沿用。</summary>
        private void RememberChoices()
        {
            Main.Settings.UsageLimit = (float)form.UsageLimit;
            Main.Settings.Export.Remember(form, separatePlanets, defaults, defaultFormat);
            Main.Settings.Save(Main.Mod);
        }

        private void CloseWindow()
        {
            if (WindowOpen) RememberChoices();
            WindowOpen = false;
            if (disabledEvents != null) disabledEvents.enabled = true;
            disabledEvents = null;
        }

        private void OnGUI()
        {
            if (RenderJob.Current != null) { DrawProgress(RenderJob.Current); return; }
            if (WindowOpen) Centered(1, WindowWidth, WindowHeight, DrawWindow, "VFX Now    /    视频导出");
            else if (Session != null && Session.Prompt != PlanetOverlay.None) Centered(2, 520, 180, DrawPrompt, "VFXBefore");
            else if (message.Length > 0)
            {
                GUILayout.BeginArea(new Rect(20, 20, Screen.width - 40, 120));
                if (GUILayout.Button(message + "   （点击关闭）", GUILayout.ExpandWidth(false))) message = "";
                GUILayout.EndArea();
            }
        }

        private static void Centered(int id, float width, float height, GUI.WindowFunction draw, string title)
        {
            var rect = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            GUI.ModalWindow(0x5646 + id, rect, draw, title);
        }

        private static int WindowWidth => Math.Min(540, Screen.width - 16);
        private static int WindowHeight => Math.Min(408, Screen.height - 16);
        private Vector2 scroll;
        private static readonly string[] Modes = { "VFX", "VFXPro", "GlobalVFX" };
        private static readonly string[] Descriptions =
        {
            "渲染背景和装饰，轨道、星球与滤镜留在游戏中。",
            "仅渲染背景层，保留前景装饰和轨道。",
            "渲染完整画面。播放衍生谱面需要安装 VFXBefore。"
        };

        private void Preset(string label, int width, int height, int fps)
        {
            if (!GUILayout.Button(label, GUILayout.Height(25))) return;
            widthText = width.ToString();
            heightText = height.ToString();
            fpsText = fps.ToString();
        }

        private void DrawWindow(int id)
        {
            // 在窗口内部绘制不透明底色，避免编辑器或其他模组的文字透出。
            Color tint = GUI.color;
            GUI.color = new Color(0.085f, 0.12f, 0.16f, 1f);
            GUI.DrawTexture(new Rect(2, 19, WindowWidth - 4,
                WindowHeight - 21), Texture2D.whiteTexture, ScaleMode.StretchToFill, true);
            GUI.color = tint;
            GUILayout.Space(6);
            bool changed = GUI.changed;
            GUI.changed = false;
            scroll = GUILayout.BeginScrollView(scroll);
            Color accent = new Color(0.42f, 0.86f, 1f, 1f);
            Color original = GUI.backgroundColor;
            GUI.backgroundColor = accent;
            ExportMode oldMode = form.Mode;
            form.Mode = (ExportMode)GUILayout.Toolbar((int)form.Mode, Modes, GUILayout.Height(30));
            GUI.backgroundColor = original;
            GUILayout.Label(Descriptions[(int)form.Mode]);
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            Preset("720p  ·  30 FPS", 1280, 720, 30);
            Preset("1080p  ·  60 FPS", 1920, 1080, 60);
            Preset("屏幕默认", defaults.Width, defaults.Height, defaults.Fps);
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            GUILayout.BeginHorizontal();
            GUILayout.Label("分辨率", GUILayout.Width(80));
            widthText = GUILayout.TextField(widthText, 5, GUILayout.Width(70));
            GUILayout.Label("×", GUILayout.Width(15));
            heightText = GUILayout.TextField(heightText, 5, GUILayout.Width(70));
            GUILayout.Label("帧率", GUILayout.Width(40));
            fpsText = GUILayout.TextField(fpsText, 4, GUILayout.Width(60));
            GUILayout.EndHorizontal();

            string extension = Path.GetExtension(form.VideoFileName).TrimStart('.').ToLowerInvariant();
            int format = Math.Max(0, Array.IndexOf(FileNames.VideoExtensions, extension));
            GUILayout.BeginHorizontal();
            GUILayout.Label("视频格式", GUILayout.Width(80));
            int chosen = GUILayout.Toolbar(format, FileNames.VideoExtensions);
            GUILayout.EndHorizontal();
            if (chosen != format)
                form.VideoFileName = Path.ChangeExtension(form.VideoFileName, FileNames.VideoExtensions[chosen]);
            if (form.Mode != oldMode && !customName)
                form.VideoFileName = FileNames.DefaultVideo(form.Mode, FileNames.VideoExtensions[chosen]);

            GUILayout.BeginHorizontal();
            GUILayout.Label("文件名", GUILayout.Width(80));
            string name = GUILayout.TextField(form.VideoFileName, 100);
            if (name != form.VideoFileName) { form.VideoFileName = name; customName = true; }
            if (GUILayout.Button("默认名称", GUILayout.Width(82)))
            {
                customName = false;
                form.VideoFileName = FileNames.DefaultVideo(form.Mode, FileNames.VideoExtensions[chosen]);
            }
            GUILayout.EndHorizontal();

            if (form.Mode == ExportMode.GlobalVfx)
                separatePlanets = GUILayout.Toggle(separatePlanets, "导出额外的星球轨迹（视频里不含星球）");
            // 切到别的模式时保留勾选状态，只是不生效
            form.SeparatePlanets = separatePlanets && form.Mode == ExportMode.GlobalVfx;

            GUILayout.Space(6);
            GUILayout.Label("占用上限 " + Math.Round(form.UsageLimit * 100) + "%（近似）");
            form.UsageLimit = Math.Round(GUILayout.HorizontalSlider((float)form.UsageLimit, 0.1f, 1f) * 20) / 20.0;

            int.TryParse(widthText, out form.Width);
            int.TryParse(heightText, out form.Height);
            int.TryParse(fpsText, out form.Fps);

            if (GUI.changed) message = "";
            GUI.changed |= changed;
            List<string> errors = form.Errors();
            foreach (string error in errors) GUILayout.Label(error);
            if (errors.Count == 0 && form.HeavyToDecode) GUILayout.Label("提示：超过 1080p60，低配电脑可能播放不动");
            if (message.Length > 0) GUILayout.Label(message);

            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("关闭  Esc", GUILayout.Width(100), GUILayout.Height(32))) CloseWindow();
            GUI.enabled = errors.Count == 0;
            GUI.backgroundColor = accent;
            if (GUILayout.Button("开始导出  ·  " + Modes[(int)form.Mode], GUILayout.Height(32))) StartExport();
            GUI.backgroundColor = original;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void StartExport()
        {
            try
            {
                Encoder.Locate();
                // 导出中途游戏出问题也不丢这次的选择
                RememberChoices();
                RenderJob job = RenderJob.Export(form);
                CloseWindow();
                message = "";
                StartCoroutine(job.Run(error =>
                {
                    if (error != null) { message = error; return; }
                    message = "导出完成";
                    justExported = Path.GetFullPath(job.DerivedChartPath);
                    justExportedSeen = false;
                    chartPath = null;
                    ADOBase.editor?.OpenLevel(job.DerivedChartPath);
                }));
            }
            catch (Exception e)
            {
                Main.Log(e.ToString());
                message = e.Message;
            }
        }

        private void DrawPrompt(int id)
        {
            GUILayout.Label(Session.Prompt == PlanetOverlay.AskOutdated
                ? "作者的视频更新过了，原来的 back-mine 已过期。要怎么叠加星球？"
                : "这张谱面没有包含星球。要怎么叠加你的星球？");
            if (GUILayout.Button("游玩时叠加渲染星球")) Session.Prompt = PlanetOverlay.None;
            if (GUILayout.Button("预处理星球叠加（生成 " + FileNames.Mine(Session.Entry.Video) + "）")) StartMine();
        }

        private void StartMine()
        {
            Session session = Session;
            try
            {
                Encoder.Locate();
                session.Prompt = PlanetOverlay.None;
                mineTrack = Tracks.DecodePlanets(session.Entry.PlanetData);
                RenderJob job = RenderJob.Mine(session);
                StartCoroutine(job.Run(error =>
                {
                    if (error != null) { message = error; return; }
                    message = "合成完成，之后直接使用 back-mine";
                    session.UseMine = true;
                    // 游戏场景里重新载入，让视频换成刚生成的文件
                    if (ADOBase.editor == null) ADOBase.RestartScene();
                    else if (!EditorState.HasUnsavedChanges()) ADOBase.editor.OpenLevel(session.ChartPath);
                    else message = "合成完成。保存后重新打开谱面即可使用 back-mine";
                    chartPath = null;
                }));
            }
            catch (Exception e)
            {
                Main.Log(e.ToString());
                message = e.Message;
            }
        }

        private static void DrawProgress(RenderJob job)
        {
            if (job.Target != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), job.Target, ScaleMode.ScaleToFit, false);
            }
            GUILayout.BeginArea(new Rect(12, Screen.height - 112, Math.Min(440, Screen.width - 24), 100), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label(job.Status);
            GUILayout.FlexibleSpace();
            GUILayout.Label(Math.Floor(job.Progress * 100) + "%");
            GUILayout.EndHorizontal();
            GUI.enabled = false;
            GUILayout.HorizontalSlider(job.Progress, 0, 1);
            GUI.enabled = true;
            if (GUILayout.Button("取消（Esc）")) job.Cancelled = true;
            GUILayout.EndArea();
        }
    }
}
