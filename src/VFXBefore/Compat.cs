using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace VFXBefore
{
    /// <summary>
    /// 模组不限定游戏版本。启动时逐项检查用到的接口，缺什么记什么，
    /// 只有导出离不开的部分缺失时才停掉导出。
    /// </summary>
    internal static class Compat
    {
        // 3.x 拆分了玩家输入与判定逻辑，避免直接引用旧版没有的类型。
        internal static readonly Type PlayerType = typeof(scrController).Assembly.GetType("scrPlayer");

        public static readonly List<string> Problems = new List<string>();

        /// <summary>歌曲时间接管是否成功；没有它无法逐帧渲染。</summary>
        public static bool CanRender { get; private set; }

        public static void Apply(Harmony harmony)
        {
            Problems.Clear();
            CanRender = true;
            CheckMembers();
            foreach (Type type in typeof(Compat).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    Report("补丁 " + type.Name + " 失败：" + e.GetBaseException().Message);
                    if (type == typeof(SongPositionSetPatch) || type == typeof(SongPositionGetPatch))
                        CanRender = false;
                }
            }
        }

        /// <summary>解析本程序集引用的每个外部成员，找出当前版本里不存在的。</summary>
        private static void CheckMembers()
        {
            Module module = typeof(Compat).Module;
            // 0x0A 是成员引用表，行号从 1 开始，越界即结束
            for (int row = 1; row < 0x10000; row++)
            {
                try
                {
                    module.ResolveMember(0x0A000000 | row);
                }
                catch (ArgumentOutOfRangeException)
                {
                    break;
                }
                catch (MissingMemberException e)
                {
                    Report(e.Message);
                }
                catch (TypeLoadException e)
                {
                    Report(e.Message);
                }
                catch (Exception)
                {
                    // 泛型成员脱离上下文时无法解析，不代表缺失
                }
            }
        }

        private static void Report(string problem)
        {
            Problems.Add(problem);
            Main.Log(problem);
        }

        /// <summary>Unity 2022.2 起刷新率换了属性，两种都认。</summary>
        public static double RefreshRate(Resolution resolution)
        {
            object boxed = resolution;
            PropertyInfo ratio = typeof(Resolution).GetProperty("refreshRateRatio");
            if (ratio != null)
            {
                object value = ratio.GetValue(boxed, null);
                PropertyInfo number = value.GetType().GetProperty("value");
                if (number != null) return (double)number.GetValue(value, null);
            }
            PropertyInfo legacy = typeof(Resolution).GetProperty("refreshRate");
            return legacy != null ? (int)legacy.GetValue(boxed, null) : 0;
        }
    }
}
