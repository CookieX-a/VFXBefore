namespace UnityEngine
{
    public sealed class GUIStyle { }
    public sealed class GUILayoutOption { }

    public sealed class GUISkin
    {
        public GUIStyle box => throw null;
    }

    public enum ScaleMode { StretchToFill = 0, ScaleToFit = 2 }

    public class GUI
    {
        public delegate void WindowFunction(int id);
        public static Color color { get => throw null; set => throw null; }
        public static bool changed { get => throw null; set => throw null; }
        public static Color backgroundColor { get => throw null; set => throw null; }
        public static bool enabled { set => throw null; }
        public static GUISkin skin => throw null;
        public static Rect ModalWindow(int id, Rect clientRect, WindowFunction func, string text) => throw null;
        public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend) => throw null;
    }

    public class GUILayout
    {
        public static bool Button(string text, params GUILayoutOption[] options) => throw null;
        public static bool Toggle(bool value, string text, params GUILayoutOption[] options) => throw null;
        public static int Toolbar(int selected, string[] texts, params GUILayoutOption[] options) => throw null;
        public static float HorizontalSlider(float value, float leftValue, float rightValue, params GUILayoutOption[] options) => throw null;
        public static string TextField(string text, params GUILayoutOption[] options) => throw null;
        public static string TextField(string text, int maxLength, params GUILayoutOption[] options) => throw null;
        public static void Label(string text, params GUILayoutOption[] options) => throw null;
        public static void BeginArea(Rect screenRect) => throw null;
        public static void BeginArea(Rect screenRect, GUIStyle style) => throw null;
        public static void EndArea() => throw null;
        public static void BeginHorizontal(params GUILayoutOption[] options) => throw null;
        public static void EndHorizontal() => throw null;
        public static void FlexibleSpace() => throw null;
        public static Vector2 BeginScrollView(Vector2 scrollPosition, params GUILayoutOption[] options) => throw null;
        public static void EndScrollView() => throw null;
        public static void Space(float pixels) => throw null;
        public static GUILayoutOption Height(float height) => throw null;
        public static GUILayoutOption Width(float width) => throw null;
        public static GUILayoutOption ExpandWidth(bool expand) => throw null;
    }
}
