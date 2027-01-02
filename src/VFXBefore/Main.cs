using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;
using VFXBefore.Core;

namespace VFXBefore
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public string FfmpegPath = "";
        public float UsageLimit = 0.7f;
        public string HotkeyChord = Hotkey.DefaultText;
        public ExportPreferences Export = new ExportPreferences();

        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
    }

    public static class Main
    {
        internal static UnityModManager.ModEntry Mod;
        internal static Settings Settings;
        private static Harmony harmony;
        private static Host host;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Mod = modEntry;
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            modEntry.OnToggle = OnToggle;
            modEntry.OnSaveGUI = entry => Settings.Save(entry);
            modEntry.OnGUI = OnSettingsGui;
            return true;
        }

        internal static void Log(string message) => Mod.Logger.Log(message);

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enable)
        {
            if (enable)
            {
                harmony = new Harmony(modEntry.Info.Id);
                Compat.Apply(harmony);
                var go = new GameObject("VFXBefore");
                Object.DontDestroyOnLoad(go);
                host = go.AddComponent<Host>();
            }
            else
            {
                HotkeyInput.StopRecording();
                if (host != null)
                {
                    host.Shutdown();
                    Object.Destroy(host.gameObject);
                }
                harmony?.UnpatchAll(modEntry.Info.Id);
            }
            return true;
        }

        private static void DrawHotkey(UnityModManager.ModEntry modEntry)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("打开 VFX Now 的快捷键：" + Hotkey.Parse(Settings.HotkeyChord).Display());
            if (!HotkeyInput.Recording)
            {
                if (GUILayout.Button("更改")) HotkeyInput.StartRecording();
                if (GUILayout.Button("恢复默认"))
                {
                    Settings.HotkeyChord = Hotkey.DefaultText;
                    Settings.Save(modEntry);
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                return;
            }

            HotkeyInput.KeepRecording();
            string recorded = HotkeyInput.Recorded;
            GUILayout.Label(recorded.Length == 0 ? "请按下新的组合键" : "新的：" + Hotkey.Parse(recorded).Display());
            if (GUILayout.Button("完成"))
            {
                if (recorded.Length > 0)
                {
                    Settings.HotkeyChord = recorded;
                    Settings.Save(modEntry);
                }
                HotkeyInput.StopRecording();
            }
            if (GUILayout.Button("取消")) HotkeyInput.StopRecording();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private static void OnSettingsGui(UnityModManager.ModEntry modEntry)
        {
            if (Compat.Problems.Count > 0)
                GUILayout.Label("这个游戏版本有 " + Compat.Problems.Count + " 个接口对不上，部分功能可能不可用，详情见日志");
            DrawHotkey(modEntry);
            GUILayout.Label("FFmpeg 路径（留空则使用模组自带的）");
            Settings.FfmpegPath = GUILayout.TextField(Settings.FfmpegPath ?? "", GUILayout.Width(500));
        }
    }
}
