using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace VFXBefore
{
    public sealed class Settings : UnityModManager.ModSettings
    {
        public string FfmpegPath = "";
        public float UsageLimit = 0.7f;
        public KeyCode Hotkey = KeyCode.P;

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
                if (host != null)
                {
                    host.Shutdown();
                    Object.Destroy(host.gameObject);
                }
                harmony?.UnpatchAll(modEntry.Info.Id);
            }
            return true;
        }

        private static void OnSettingsGui(UnityModManager.ModEntry modEntry)
        {
            if (Compat.Problems.Count > 0)
                GUILayout.Label("这个游戏版本有 " + Compat.Problems.Count + " 个接口对不上，部分功能可能不可用，详情见日志");
            GUILayout.Label("在编辑器中按 Ctrl+" + Settings.Hotkey + " 打开 VFX Now");
            GUILayout.Label("FFmpeg 路径（留空则使用模组自带的）");
            Settings.FfmpegPath = GUILayout.TextField(Settings.FfmpegPath ?? "", GUILayout.Width(500));
        }
    }
}
