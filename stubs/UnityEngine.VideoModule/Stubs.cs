namespace UnityEngine.Video
{
    public enum VideoAspectRatio { FitVertically = 1 }

    public sealed class VideoPlayer : Behaviour
    {
        public delegate void EventHandler(VideoPlayer source);
        public event EventHandler seekCompleted;
        public bool canSetTime => throw null;
        public bool isPlaying => throw null;
        public bool isPrepared => throw null;
        public double length => throw null;
        public double time { get => throw null; set => throw null; }
        public string url { get => throw null; set => throw null; }
        public float playbackSpeed { set => throw null; }
        public VideoAspectRatio aspectRatio { set => throw null; }
        public void Pause() => throw null;
        public void Prepare() => throw null;
    }
}
