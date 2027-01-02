using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Video;
using VFXBefore.Core;

namespace VFXBefore
{
    /// <summary>
    /// 逐帧渲染任务。导出视频和合成 back-mine 用的是同一条管线，
    /// 区别只在画面里保留什么、时间范围从哪来。
    /// </summary>
    internal sealed class RenderJob
    {
        private const double TailSeconds = 3;

        public static RenderJob Current { get; private set; }

        /// <summary>conductor 的歌曲时间是否由本任务接管。</summary>
        public static bool ClockActive;
        public static double ClockPosition;

        private readonly ExportSettings settings;
        private readonly Session mine;
        private ExportPlan plan;
        private readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();

        public RenderProfile Profile { get; private set; }
        public bool Capturing { get; private set; }
        public bool WaitingForStart { get; private set; }
        public bool Cancelled;
        public string Status = "准备中";
        public float Progress;
        public RenderTexture Target { get; private set; }
        public bool IsMine => mine != null;

        private RenderJob(ExportSettings settings, Session mine)
        {
            this.settings = settings;
            this.mine = mine;
        }

        public static RenderJob Export(ExportSettings settings)
        {
            if (!Compat.CanRender) throw new NotSupportedException("这个游戏版本不支持导出，详情见日志");
            if (string.IsNullOrEmpty(ADOBase.levelPath) || EditorState.HasUnsavedChanges())
                throw new InvalidOperationException("请先保存谱面再导出");
            if (ADOBase.lm.listFloors.Count < 2) throw new InvalidOperationException("谱面里还没有可以演奏的内容");
            var job = new RenderJob(settings, null);
            job.plan = ExportPlan.Create(ADOBase.levelPath, settings);
            if (job.plan.Conflicts.Count > 0)
                throw new IOException("同名文件已存在，请改名或删除：\n" + string.Join("\n", job.plan.Conflicts.ToArray()));
            job.Profile = RenderProfile.Export(settings.Mode, settings.SeparatePlanets);
            return Current = job;
        }

        public static RenderJob Mine(Session session)
        {
            if (!Compat.CanRender) throw new NotSupportedException("这个游戏版本不支持合成，详情见日志");
            ManifestEntry e = session.Entry;
            var settings = new ExportSettings
            {
                Mode = ExportMode.GlobalVfx, Width = e.Width, Height = e.Height, Fps = e.Fps,
                VideoFileName = FileNames.Mine(e.Video), UsageLimit = Main.Settings.UsageLimit
            };
            var job = new RenderJob(settings, session) { Profile = RenderProfile.GlobalPlayback(false) };
            return Current = job;
        }

        /// <summary>
        /// 协程里抛出的异常会让 finally 不执行，所以手动推进并在出错时释放。
        /// </summary>
        public IEnumerator Run(Action<string> done)
        {
            steps.Push(Steps());
            string error = null;
            while (steps.Count > 0)
            {
                object current;
                try
                {
                    if (!steps.Peek().MoveNext())
                    {
                        ((IDisposable)steps.Pop()).Dispose();
                        continue;
                    }
                    current = steps.Peek().Current;
                    if (current is IEnumerator nested)
                    {
                        steps.Push(nested);
                        continue;
                    }
                }
                catch (Exception e)
                {
                    error = e.Message;
                    Main.Log(e.ToString());
                    break;
                }
                yield return current;
            }
            Release();
            done(error);
        }

        /// <summary>模组被停用时调用。协程随后被直接停掉，所以在这里释放。</summary>
        public void Abort()
        {
            Cancelled = true;
            Release();
        }

        private void Release()
        {
            // 释放迭代器会执行其中的 finally，还原设置和摄像机
            while (steps.Count > 0) ((IDisposable)steps.Pop()).Dispose();
            Current = null;
        }

        private IEnumerator Steps()
        {
            string ffmpeg = Encoder.Locate();
            bool inEditor = ADOBase.editor != null;
            if (!IsMine && !inEditor) throw new InvalidOperationException("请在编辑器里导出");

            string chartText = IsMine ? null : File.ReadAllText(plan.ChartPath);
            string videoPath = IsMine ? mine.MinePath : plan.VideoPath;
            string part = videoPath + ".part";

            var saved = GameState.Capture();
            var cameras = new CameraRedirect();
            Encoder encoder = null;
            Texture2D readback = null;
            VideoDriver video = null;
            bool success = false;
            try
            {
                RDC.auto = true;
                Persistence.visualEffects = VisualEffects.Full;
                Persistence.visualQuality = VisualQuality.High;
                AudioListener.volume = 0;
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;

                ADOBase.conductor.hasSongStarted = false;
                if (inEditor)
                {
                    ADOBase.editor.SelectFirstFloor();
                    ADOBase.editor.Play();
                }
                else
                {
                    WaitingForStart = true;
                    Status = "按任意键开始合成";
                }
                while (ADOBase.conductor == null || !ADOBase.conductor.hasSongStarted)
                {
                    CheckCancelled(inEditor && !WaitingForStart);
                    yield return null;
                }
                WaitingForStart = false;
                Status = "正在渲染";
                yield return null;
                yield return null;

                scrConductor conductor = ADOBase.conductor;
                double pitch = conductor.song.pitch;
                double first = IsMine ? mine.Entry.FirstFrameTime : conductor.songposition_minusi;
                double countdown = conductor.separateCountdownTime
                    ? conductor.crotchetAtStart * conductor.adjustedCountdownTicks : 0;
                var floors = ADOBase.lm.listFloors;
                double lastHit = floors[floors.Count - 1].entryTime;
                int frames = IsMine ? mine.Entry.Frames : 0;
                int estimate = IsMine ? frames : VideoTiming.FrameCount(first, Math.Max(first, lastHit) + TailSeconds, settings.Fps);

                PlanetSample[][] track = IsMine ? Tracks.DecodePlanets(mine.Entry.PlanetData) : null;
                var recorded = settings.SeparatePlanets ? new List<PlanetSample[]>() : null;

                ClockPosition = first;
                ClockActive = true;
                Time.captureDeltaTime = (float)(1.0 / (settings.Fps * pitch));

                Target = new RenderTexture(settings.Width, settings.Height, 24, RenderTextureFormat.ARGB32);
                if (!Target.Create()) throw new InvalidOperationException("显卡无法创建这个分辨率的画布，请调低分辨率");
                readback = new Texture2D(settings.Width, settings.Height, TextureFormat.RGBA32, false);
                cameras.Redirect(Target);
                Capturing = true;

                video = VideoDriver.Create(countdown);
                if (video != null)
                {
                    yield return video.Prepare();
                    video.Request(ClockPosition);
                }

                encoder = new Encoder(ffmpeg, settings.Width, settings.Height, settings.Fps, part, settings.UsageLimit);

                var watch = new Stopwatch();
                // 3.x 胜利状态跟随实际播放时间，离线渲染按末砖时间加固定片尾。
                bool fixedEnd = IsMine || Compat.PlayerType != null;
                double wonAt = double.NaN;
                int n = 0;
                while (true)
                {
                    CheckCancelled(inEditor);
                    watch.Reset();
                    watch.Start();
                    // 本帧的游戏逻辑照常推进一个步长，之后才按需冻结着等视频解码
                    yield return new WaitForEndOfFrame();
                    if (video != null) yield return video.Wait();

                    RenderTexture previous = RenderTexture.active;
                    try
                    {
                        cameras.CopyComposite();
                        RenderTexture.active = Target;
                        readback.ReadPixels(new Rect(0, 0, settings.Width, settings.Height), 0, 0, false);
                    }
                    finally { RenderTexture.active = previous; }
                    encoder.Write(readback.GetRawTextureData());
                    recorded?.Add(SamplePlanets());
                    n++;

                    if (fixedEnd)
                    {
                        if (n >= estimate) break;
                    }
                    else
                    {
                        if (double.IsNaN(wonAt) && scrController.instance.currentState == States.Won)
                            wonAt = ClockPosition;
                        if (!double.IsNaN(wonAt) && ClockPosition - wonAt >= TailSeconds) break;
                        if (ClockPosition > lastHit + 30) break;
                    }

                    if (n >= Tracks.MaxFrames) throw new InvalidOperationException("谱面过长");
                    ClockPosition = VideoTiming.SongTimeOfFrame(first, n, settings.Fps);
                    Time.timeScale = 1;
                    video?.Request(ClockPosition);
                    Progress = Mathf.Clamp01((float)n / estimate);
                    Status = "已渲染 " + n + " / 约 " + estimate + " 帧";

                    double pause = UsageBudget.PauseMs(watch.Elapsed.TotalMilliseconds, settings.UsageLimit);
                    if (pause > 0) System.Threading.Thread.Sleep((int)pause);
                }

                Status = "正在写入文件";
                encoder.Finish();
                while (!encoder.HasExited) yield return null;
                if (encoder.ExitCode != 0) throw new InvalidOperationException("FFmpeg 编码失败：" + encoder.Errors);
                SafeFile.Commit(part, videoPath);

                if (IsMine) SaveMine();
                else SaveExport(chartText, first, countdown, n, recorded);
                success = true;
            }
            finally
            {
                ClockActive = false;
                Capturing = false;
                WaitingForStart = false;
                encoder?.Dispose();
                video?.Dispose();
                cameras.Restore();
                Visuals.Restore();
                saved.Restore();
                if (Target != null) { Target.Release(); UnityEngine.Object.Destroy(Target); Target = null; }
                if (readback != null) UnityEngine.Object.Destroy(readback);
                if (!success && File.Exists(part)) File.Delete(part);
                if (inEditor && ADOBase.editor != null && ADOBase.editor.playMode) ADOBase.editor.SwitchToEditMode();
            }
        }

        private void SaveExport(string chartText, double first, double countdown, int frames, List<PlanetSample[]> planets)
        {
            var entry = new ManifestEntry
            {
                Mode = settings.Mode,
                Chart = Path.GetFileName(plan.ChartPath),
                DerivedChart = Path.GetFileName(plan.DerivedChartPath),
                Video = settings.VideoFileName,
                VideoSha256 = Manifest.Sha256(plan.VideoPath),
                ChartSha256 = Manifest.Sha256(plan.ChartPath),
                Width = settings.Width, Height = settings.Height, Fps = settings.Fps,
                Frames = frames,
                FirstFrameTime = first,
                PlanetData = planets == null ? null : Tracks.EncodePlanets(planets.ToArray())
            };
            Manifest manifest = File.Exists(plan.ManifestPath) ? Manifest.Load(plan.ManifestPath) : new Manifest();
            manifest.Upsert(entry);
            SafeFile.WriteAllText(plan.DerivedChartPath, ChartRewriter.Rewrite(
                chartText, settings.Mode, settings.VideoFileName, VideoTiming.VidOffsetMs(countdown, first)));
            manifest.Save(plan.ManifestPath);
        }

        private void SaveMine()
        {
            mine.Entry.MineSourceSha256 = mine.Entry.VideoSha256;
            mine.Manifest.Save(mine.ManifestPath);
        }

        public string DerivedChartPath => plan?.DerivedChartPath;

        private void CheckCancelled(bool requirePlayMode)
        {
            if (Cancelled) throw new OperationCanceledException("已取消");
            if (requirePlayMode && ADOBase.editor != null && !ADOBase.editor.playMode)
                throw new OperationCanceledException("播放被中断，已取消");
        }

        /// <summary>合成时按记录的轨迹摆放玩家的星球。在 LateUpdate 里调用。</summary>
        public void DrivePlanets(PlanetSample[][] track)
        {
            if (!ClockActive || !IsMine) return;
            ManifestEntry e = mine.Entry;
            Tracks.Locate(track.Length, (ClockPosition - e.FirstFrameTime) * e.Fps, out int a, out _, out _);
            var planets = scrController.instance.planetarySystem.allPlanets;
            for (int i = 0; i < planets.Count && i < track[a].Length; i++)
            {
                if (planets[i] == null || !track[a][i].Visible) continue;
                Transform t = planets[i].transform;
                t.position = new Vector3(track[a][i].X, track[a][i].Y, t.position.z);
                t.localScale = new Vector3(track[a][i].Scale, track[a][i].Scale, t.localScale.z);
            }
        }

        private static PlanetSample[] SamplePlanets()
        {
            var planets = scrController.instance.planetarySystem.allPlanets;
            var result = new PlanetSample[Mathf.Clamp(planets.Count, 1, Tracks.MaxPlanets)];
            for (int i = 0; i < result.Length && i < planets.Count; i++)
            {
                scrPlanet planet = planets[i];
                if (planet == null) continue;
                Transform t = planet.transform;
                var sprite = planet.GetComponentInChildren<SpriteRenderer>();
                Color32 color = sprite != null ? (Color32)sprite.color : new Color32(255, 255, 255, 255);
                result[i] = new PlanetSample
                {
                    X = t.position.x, Y = t.position.y, Scale = t.localScale.x,
                    R = color.r, G = color.g, B = color.b, A = color.a,
                    Visible = planet.gameObject.activeInHierarchy
                };
            }
            return result;
        }
    }

    /// <summary>逐帧定位游戏的背景视频。游戏原本按真实时间播放，逐帧渲染时会错位。</summary>
    internal sealed class VideoDriver : IDisposable
    {
        private readonly VideoPlayer player;
        private readonly double countdown;
        private readonly float vidOffset;
        private bool seeked;

        private VideoDriver(scrVfxPlus vfx, double countdown)
        {
            player = vfx.videoBG;
            vidOffset = vfx.vidOffset;
            this.countdown = countdown;
            // 告诉游戏已经播放过，避免它自己调用 Play
            vfx.hasPlayed = true;
            player.seekCompleted += OnSeek;
        }

        public static VideoDriver Create(double countdown)
        {
            var vfx = scrVfxPlus.instance;
            if (vfx == null || vfx.videoBG == null || !vfx.videoBG.gameObject.activeSelf ||
                string.IsNullOrEmpty(vfx.videoBG.url)) return null;
            return new VideoDriver(vfx, countdown);
        }

        public IEnumerator Prepare()
        {
            if (!player.isPrepared) player.Prepare();
            var watch = Stopwatch.StartNew();
            Time.timeScale = 0;
            while (!player.isPrepared)
            {
                if (watch.Elapsed.TotalSeconds > 30) throw new InvalidOperationException("原背景视频无法读取");
                yield return null;
            }
            player.Pause();
            Time.timeScale = 1;
        }

        private bool pending;

        /// <summary>让视频定位到下一帧要用的时间点。解码是异步的。</summary>
        public void Request(double songPosition)
        {
            double target = songPosition - countdown + vidOffset;
            pending = target >= 0 && (player.length <= 0 || target <= player.length);
            if (!pending) return;
            if (scnGame.instance != null && scnGame.instance.editorBG != null)
                scnGame.instance.editorBG.SetActive(false);
            seeked = false;
            player.time = target;
        }

        /// <summary>
        /// 在帧末调用。视频还没解码出来时冻结游戏时间多等几帧，动画才不会多走；
        /// 时间由调用方在截图之后恢复。
        /// </summary>
        public IEnumerator Wait()
        {
            if (!pending || seeked) yield break;
            Time.timeScale = 0;
            var watch = Stopwatch.StartNew();
            while (!seeked && watch.Elapsed.TotalSeconds < 3) yield return new WaitForEndOfFrame();
            // 定位完成的下一帧画面才换成新内容
            yield return new WaitForEndOfFrame();
        }

        private void OnSeek(VideoPlayer source) => seeked = true;

        public void Dispose()
        {
            Time.timeScale = 1;
            if (player != null) player.seekCompleted -= OnSeek;
        }
    }

    internal static class EditorState
    {
        /// <summary>编辑器没有公开这个属性。读不到时按没有改动处理。</summary>
        public static bool HasUnsavedChanges()
        {
            if (ADOBase.editor == null) return false;
            var property = AccessTools.Property(typeof(scnEditor), "unsavedChanges");
            return property != null && (bool)property.GetValue(ADOBase.editor, null);
        }
    }

    /// <summary>导出期间改过的玩家设置，结束后原样还原。</summary>
    internal struct GameState
    {
        private bool auto, runInBackground;
        private VisualEffects effects;
        private VisualQuality quality;
        private float volume, captureDelta, timeScale;
        private int vSync, frameRate;

        public static GameState Capture() => new GameState
        {
            auto = RDC.auto,
            effects = Persistence.visualEffects,
            quality = Persistence.visualQuality,
            volume = AudioListener.volume,
            runInBackground = Application.runInBackground,
            captureDelta = Time.captureDeltaTime,
            timeScale = Time.timeScale,
            vSync = QualitySettings.vSyncCount,
            frameRate = Application.targetFrameRate
        };

        public void Restore()
        {
            RDC.auto = auto;
            Persistence.visualEffects = effects;
            Persistence.visualQuality = quality;
            AudioListener.volume = volume;
            Application.runInBackground = runInBackground;
            Time.captureDeltaTime = captureDelta;
            Time.timeScale = timeScale;
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = frameRate;
        }
    }

    /// <summary>
    /// 把游戏摄像机画到导出画布上。界面画布不经过这些摄像机，所以不会进视频。
    /// </summary>
    internal sealed class CameraRedirect
    {
        private readonly Dictionary<Camera, RenderTexture> original = new Dictionary<Camera, RenderTexture>();
        private RenderTexture target;

        public void Redirect(RenderTexture texture)
        {
            target = texture;
            Apply();
        }

        /// <summary>游戏会在分辨率变化等时机重设摄像机目标，之后要重新指向画布。</summary>
        public void Apply()
        {
            scrCamera cam = scrCamera.instance;
            if (cam == null || target == null) return;
            if (Composite(cam) != null) return;
            // 镜厅等效果启用时，其他摄像机先画到游戏自己的纹理，再由 Overlaycam 输出
            if (cam.Overlaycam != null && cam.Overlaycam.gameObject.activeInHierarchy)
            {
                Set(cam.Overlaycam);
            }
            else
            {
                Set(cam.Bgcamstatic);
                Set(cam.BGcam);
                Set(cam.camobj);
            }
        }

        public void Restore()
        {
            foreach (var pair in original)
            {
                if (pair.Key != null) pair.Key.targetTexture = pair.Value;
            }
            original.Clear();
            target = null;
        }

        // 3.x 的主相机和背景相机共用渲染纹理。直接复制合成结果，保留游戏的相机链。
        private RenderTexture Composite(scrCamera cam)
        {
            if (Compat.PlayerType == null || cam == null || cam.camobj == null || cam.BGcam == null) return null;
            RenderTexture source = cam.camobj.targetTexture;
            return source != target && source == cam.BGcam.targetTexture ? source : null;
        }

        public void CopyComposite()
        {
            RenderTexture source = Composite(scrCamera.instance);
            if (source != null) Graphics.Blit(source, target);
        }

        private void Set(Camera camera)
        {
            if (camera == null) return;
            if (!original.ContainsKey(camera)) original.Add(camera, camera.targetTexture);
            camera.targetTexture = target;
        }

        public static CameraRedirect Active;

        public CameraRedirect() => Active = this;
    }
}
