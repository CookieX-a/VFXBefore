using System;
using System.Collections;

namespace UnityEngine
{
    public class Object
    {
        public static bool operator ==(Object x, Object y) => throw null;
        public static bool operator !=(Object x, Object y) => throw null;
        public static void Destroy(Object obj) => throw null;
        public static void DontDestroyOnLoad(Object target) => throw null;
    }

    public class Component : Object
    {
        public GameObject gameObject => throw null;
        public Transform transform => throw null;
        public T GetComponentInChildren<T>() => throw null;
    }

    public class Behaviour : Component
    {
        public bool enabled { set => throw null; }
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => throw null;
        public void StopAllCoroutines() => throw null;
    }

    public sealed class GameObject : Object
    {
        public GameObject(string name) => throw null;
        public bool activeInHierarchy => throw null;
        public bool activeSelf => throw null;
        public void SetActive(bool value) => throw null;
        public T AddComponent<T>() where T : Component => throw null;
        public T[] GetComponentsInChildren<T>(bool includeInactive) => throw null;
    }

    public class Transform : Component
    {
        public Vector3 position { get => throw null; set => throw null; }
        public Vector3 localScale { get => throw null; set => throw null; }
    }

    public class Renderer : Component
    {
        public bool forceRenderingOff { get => throw null; set => throw null; }
    }

    public sealed class SpriteRenderer : Renderer
    {
        public Color color => throw null;
    }

    public sealed class Camera : Behaviour
    {
        public RenderTexture targetTexture { get => throw null; set => throw null; }
    }

    public static class Graphics
    {
        public static void Blit(Texture source, RenderTexture dest) => throw null;
    }

    public class Texture : Object { }

    public class RenderTexture : Texture
    {
        public RenderTexture(int width, int height, int depth, RenderTextureFormat format) => throw null;
        public static RenderTexture active { get => throw null; set => throw null; }
        public bool Create() => throw null;
        public void Release() => throw null;
    }

    public sealed class Texture2D : Texture
    {
        public static Texture2D whiteTexture => throw null;
        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain) => throw null;
        public byte[] GetRawTextureData() => throw null;
        public void ReadPixels(Rect source, int destX, int destY, bool recalculateMipMaps) => throw null;
    }

    public class YieldInstruction { }
    public sealed class Coroutine : YieldInstruction { }
    public sealed class WaitForEndOfFrame : YieldInstruction { }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;
        public Vector3(float x, float y, float z) => throw null;
    }

    public struct Rect
    {
        public Rect(float x, float y, float width, float height) => throw null;
    }

    public struct Vector2 { }

    public struct Color
    {
        public Color(float r, float g, float b, float a) => throw null;
    }

    public struct Color32
    {
        public byte r;
        public byte g;
        public byte b;
        public byte a;
        public Color32(byte r, byte g, byte b, byte a) => throw null;
        public static implicit operator Color32(Color c) => throw null;
    }

    public struct Resolution
    {
        public int width => throw null;
        public int height => throw null;
    }

    public static class Application
    {
        public static bool runInBackground { get => throw null; set => throw null; }
        public static int targetFrameRate { get => throw null; set => throw null; }
        public static RuntimePlatform platform => throw null;
    }

    public sealed class Screen
    {
        public static int width => throw null;
        public static int height => throw null;
        public static Resolution[] resolutions => throw null;
    }

    public sealed class QualitySettings : Object
    {
        public static int vSyncCount { get => throw null; set => throw null; }
    }

    public class Time
    {
        public static float timeScale { get => throw null; set => throw null; }
        public static float captureDeltaTime { get => throw null; set => throw null; }
        public static float unscaledTime => throw null;
        public static int frameCount => throw null;
    }

    public struct Mathf
    {
        public static int Clamp(int value, int min, int max) => throw null;
        public static float Clamp01(float value) => throw null;
    }

    public enum KeyCode
    {
        None = 0,
        Escape = 27,
        P = 112,
        RightControl = 305,
        LeftControl = 306,
        Mouse0 = 323,
    }

    public enum RuntimePlatform { LinuxPlayer = 13 }
    public enum RenderTextureFormat { ARGB32 = 0 }
    public enum TextureFormat { RGBA32 = 4 }
}
