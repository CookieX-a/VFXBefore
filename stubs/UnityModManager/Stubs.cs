using System;

namespace UnityModManagerNet
{
    public class UnityModManager
    {
        public class ModInfo
        {
            public string Id;
        }

        public class ModEntry
        {
            public class ModLogger
            {
                public void Log(string str) => throw null;
            }

            public ModInfo Info;
            public string Path;
            public ModLogger Logger;
            public Func<ModEntry, bool, bool> OnToggle;
            public Action<ModEntry> OnGUI;
            public Action<ModEntry> OnSaveGUI;
        }

        public class ModSettings
        {
            public virtual void Save(ModEntry modEntry) => throw null;
            public static void Save<T>(T data, ModEntry modEntry) where T : ModSettings, new() => throw null;
            public static T Load<T>(ModEntry modEntry) where T : ModSettings, new() => throw null;
        }
    }
}
