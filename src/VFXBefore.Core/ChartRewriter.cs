using System;
using System.Collections.Generic;
using System.Globalization;

namespace VFXBefore.Core
{
    /// <summary>根据导出模式生成衍生谱面。原谱面从不改写。</summary>
    public static class ChartRewriter
    {
        /// <summary>
        /// 判断一个装饰是否烤进视频。导出渲染和谱面改写必须用同一条规则，
        /// 否则装饰会缺失或出现两遍。
        /// </summary>
        public static bool IsBaked(JsonObject decoration, ExportMode mode)
        {
            if (decoration == null) return false;
            double? depth = decoration["depth"] is JsonNumber n ? n.Value : (double?)null;
            return IsBaked(decoration["eventType"] as string, HasHitbox(decoration), depth, mode);
        }

        /// <summary>同一条规则，供游戏内用已经解析好的事件调用。</summary>
        public static bool IsBaked(string eventType, bool hasHitbox, double? depth, ExportMode mode)
        {
            if (mode == ExportMode.GlobalVfx) return true;
            if (eventType != "AddDecoration" || hasHitbox) return false;
            if (mode == ExportMode.Vfx) return true;

            // VFXPro：只烤背景装饰。没写深度时按前景处理，保持实时渲染。
            return depth >= 0;
        }

        private static bool HasHitbox(JsonObject decoration)
        {
            if (decoration["hitbox"] is string hitbox && hitbox.Length > 0 && hitbox != "None") return true;
            object fail = decoration["failHitbox"];
            return Equals(fail, true) || Equals(fail, "Enabled");
        }

        /// <param name="chartText">原谱面内容。</param>
        /// <param name="mode">导出模式。</param>
        /// <param name="videoFileName">与谱面同目录的视频文件名。</param>
        /// <param name="videoOffsetMs">写入 settings.vidOffset 的值。</param>
        public static string Rewrite(string chartText, ExportMode mode, string videoFileName, int videoOffsetMs)
        {
            if (!FileNames.IsVideoFileName(videoFileName))
                throw new ArgumentException("视频文件名无效：" + videoFileName, nameof(videoFileName));

            var root = Json.Parse(chartText) as JsonObject;
            var settings = root == null ? null : root["settings"] as JsonObject;
            if (settings == null) throw new FormatException("不是 ADOFAI 谱面：缺少 settings");

            // GlobalVFX 保留全部内容：装了模组时在载入阶段跳过，删掉 yaml 后仍能打开。
            if (mode != ExportMode.GlobalVfx)
            {
                // 旧版本谱面把装饰放在 actions 里
                Filter(root, "decorations", item => !IsBaked(item, mode));
                Filter(root, "actions", item => !IsBaked(item, mode) && !IsBakedBackgroundEvent(item));
            }

            settings["bgVideo"] = videoFileName;
            settings["vidOffset"] = new JsonNumber(videoOffsetMs.ToString(CultureInfo.InvariantCulture));
            if (settings.Has("loopVideo"))
            {
                settings["loopVideo"] = settings["loopVideo"] is bool ? (object)false : "Disabled";
            }
            return Json.Write(root);
        }

        private static bool IsBakedBackgroundEvent(JsonObject action)
        {
            if (action == null) return false;
            if (Equals(action["eventType"], "CustomBackground")) return true;
            return Equals(action["eventType"], "Flash") && Equals(action["plane"], "Background");
        }

        private static void Filter(JsonObject root, string key, Predicate<JsonObject> keep)
        {
            if (!(root[key] is List<object> list)) return;
            list.RemoveAll(item => !keep(item as JsonObject));
        }
    }
}
