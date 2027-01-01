using System;

namespace VFXBefore.Core
{
    public enum ExportMode
    {
        Vfx,
        VfxPro,
        GlobalVfx
    }

    public static class ExportModes
    {
        /// <summary>yaml 里使用的名字。</summary>
        public static string Id(this ExportMode mode)
        {
            switch (mode)
            {
                case ExportMode.Vfx: return "vfx";
                case ExportMode.VfxPro: return "vfxpro";
                case ExportMode.GlobalVfx: return "gvfx";
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }

        public static ExportMode Parse(string id)
        {
            switch (id)
            {
                case "vfx": return ExportMode.Vfx;
                case "vfxpro": return ExportMode.VfxPro;
                case "gvfx": return ExportMode.GlobalVfx;
                default: throw new FormatException("未知的模式：" + id);
            }
        }

        /// <summary>文件名里的标识。VFXPro 与 VFX 共用 vfx。</summary>
        public static string Tag(this ExportMode mode) => mode == ExportMode.GlobalVfx ? "gvfx" : "vfx";

        public static string ManifestFileName(this ExportMode mode) => mode.Tag() + ".yaml";
    }
}
