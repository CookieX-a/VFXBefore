using System;

namespace VFXBefore.Core
{
    /// <summary>
    /// 视频时间轴就是歌曲时间轴：视频第 t 秒对应歌曲时间 firstFrameTime + t。
    /// 这与游戏自带视频背景的约定一致，变速时视频随之变速。
    /// </summary>
    public static class VideoTiming
    {
        public static double SongTimeOfFrame(double firstFrameTime, int frame, int fps) =>
            firstFrameTime + (double)frame / fps;

        public static int FrameCount(double firstFrameTime, double endTime, int fps)
        {
            if (fps <= 0) throw new ArgumentOutOfRangeException(nameof(fps));
            if (endTime <= firstFrameTime) throw new ArgumentException("结束时间必须晚于起始时间");
            double exact = (endTime - firstFrameTime) * fps;
            // 减去微小量，避免 60.0000000001 被进位成 61
            return checked((int)Math.Ceiling(exact - 1e-6));
        }

        public static double VideoTime(double songTime, double firstFrameTime) => songTime - firstFrameTime;

        /// <summary>
        /// 游戏按 songTime - countdownOffset + vidOffset 定位视频，
        /// 由此反推 settings.vidOffset（毫秒）。
        /// </summary>
        public static int VidOffsetMs(double countdownOffset, double firstFrameTime) =>
            (int)Math.Round((countdownOffset - firstFrameTime) * 1000.0);
    }

    public enum SyncAction
    {
        /// <summary>还没到视频开头，停在第一帧。</summary>
        Wait,
        /// <summary>按给定速度播放。</summary>
        Play,
        /// <summary>偏差过大，跳转到目标时间。</summary>
        Seek,
        /// <summary>视频已经放完，停在最后一帧。</summary>
        Hold
    }

    public struct SyncDecision
    {
        public SyncAction Action;
        public double Speed;
        public double SeekTo;
    }

    /// <summary>每帧决定视频该怎么追上游戏时钟。小偏差调速，大偏差才跳转。</summary>
    public static class SyncPolicy
    {
        public const double Tolerance = 0.02;
        public const double SeekThreshold = 0.25;
        public const double MaxCorrection = 0.08;

        public static SyncDecision Decide(double targetTime, double videoTime, double duration, double pitch)
        {
            if (targetTime < 0) return new SyncDecision { Action = SyncAction.Wait };
            if (targetTime >= duration) return new SyncDecision { Action = SyncAction.Hold };

            double error = videoTime - targetTime;
            if (Math.Abs(error) > SeekThreshold)
                return new SyncDecision { Action = SyncAction.Seek, SeekTo = targetTime, Speed = pitch };

            double correction = 0;
            if (Math.Abs(error) > Tolerance)
                correction = Math.Max(-MaxCorrection, Math.Min(MaxCorrection, -error * 0.5));
            return new SyncDecision { Action = SyncAction.Play, Speed = pitch * (1 + correction) };
        }
    }

    public enum PlanetOverlay
    {
        /// <summary>星球已经在视频里。</summary>
        None,
        /// <summary>直接使用现成的 back-mine。</summary>
        UseMine,
        /// <summary>询问玩家：实时叠加还是预处理。</summary>
        Ask,
        /// <summary>back-mine 来自旧的视频，询问是否重做。</summary>
        AskOutdated
    }

    public static class PlanetOverlayPolicy
    {
        /// <summary>只在打开谱面时调用。导出完成后不调用，避免给作者生成用不到的文件。</summary>
        public static PlanetOverlay Decide(ManifestEntry entry, bool mineExists)
        {
            if (entry.Mode != ExportMode.GlobalVfx || !entry.PlanetsSeparated) return PlanetOverlay.None;
            if (!mineExists) return PlanetOverlay.Ask;
            if (!string.IsNullOrEmpty(entry.MineSourceSha256) &&
                !string.Equals(entry.MineSourceSha256, entry.VideoSha256, StringComparison.OrdinalIgnoreCase))
                return PlanetOverlay.AskOutdated;
            return PlanetOverlay.UseMine;
        }
    }
}
