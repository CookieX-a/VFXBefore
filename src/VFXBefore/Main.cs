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
                try
                {
                    harmony = new Harmony(modEntry.Info.Id);
                    harmony.PatchAll(typeof(Main).Assembly);
                }
                catch (System.Exception e)
                {
                    // 游戏版本不匹配时整体停用，不让半套补丁留在游戏里
                    modEntry.Logger.Error("补丁失败，可能是游戏版本不受支持：" + e);
                    harmony?.UnpatchAll(modEntry.Info.Id);
                    return false;
                }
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
            GUILayout.Label("在编辑器中按 Ctrl+" + Settings.Hotkey + " 打开 VFX Now");
            GUILayout.Label("FFmpeg 路径（留空则在模组文件夹和系统 PATH 中查找）");
            Settings.FfmpegPath = GUILayout.TextField(Settings.FfmpegPath ?? "", GUILayout.Width(500));
        }
    }
}
