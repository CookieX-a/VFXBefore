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

        /// <summary>视频、衍生谱面和清单文件名里的标识。</summary>
        public static string Tag(this ExportMode mode)
        {
            switch (mode)
            {
                case ExportMode.Vfx: return "vfx";
                case ExportMode.VfxPro: return "vfxp";
                case ExportMode.GlobalVfx: return "gvfx";
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }

        public static string ManifestFileName(this ExportMode mode) => mode.Tag() + ".yaml";

        /// <summary>打开谱面时要查找的全部清单。</summary>
        public static readonly string[] ManifestFileNames =
        {
            ExportMode.GlobalVfx.ManifestFileName(),
            ExportMode.Vfx.ManifestFileName(),
            ExportMode.VfxPro.ManifestFileName()
        };
    }
}
