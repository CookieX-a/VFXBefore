namespace UnityEngine
{
    public class AudioBehaviour : Behaviour { }

    public sealed class AudioSource : AudioBehaviour
    {
        public float pitch => throw null;
    }

    public sealed class AudioListener : AudioBehaviour
    {
        public static float volume { get => throw null; set => throw null; }
    }
}
