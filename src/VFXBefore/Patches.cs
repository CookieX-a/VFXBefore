using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using VFXBefore.Core;

namespace VFXBefore
{
    /// <summary>逐帧渲染时用固定步长的时间代替音频时钟，同时排除玩家的校准偏移。</summary>
    [HarmonyPatch(typeof(scrConductor), nameof(scrConductor.songposition_minusi), MethodType.Setter)]
    internal static class SongPositionSetPatch
    {
        private static void Prefix(ref double value)
        {
            if (RenderJob.ClockActive) value = RenderJob.ClockPosition;
        }
    }

    [HarmonyPatch(typeof(scrConductor), nameof(scrConductor.songposition_minusi), MethodType.Getter)]
    internal static class SongPositionGetPatch
    {
        private static void Postfix(ref double __result)
        {
            if (RenderJob.ClockActive) __result = RenderJob.ClockPosition;
        }
    }

    /// <summary>导出和合成时不显示判定文字。</summary>
    [HarmonyPatch]
    internal static class HitTextPatch
    {
        private static MethodBase TargetMethod()
        {
            var type = typeof(scrController).Assembly.GetType("scrHitTextManager");
            return (type == null ? null : AccessTools.DeclaredMethod(type, "ShowHitText"))
                ?? AccessTools.DeclaredMethod(typeof(scrController), "ShowHitText");
        }

        private static bool Prefix() => RenderJob.Current == null || !RenderJob.Current.Capturing;
    }

    /// <summary>询问框打开或渲染进行中时忽略按键。</summary>
    [HarmonyPatch]
    internal static class InputPatch
    {
        private static MethodBase TargetMethod()
        {
            var type = Compat.PlayerType;
            return (type == null ? null : AccessTools.DeclaredMethod(type, "ValidInputWasTriggered", System.Type.EmptyTypes))
                ?? AccessTools.DeclaredMethod(typeof(scrController), "ValidInputWasTriggered", System.Type.EmptyTypes);
        }

        private static bool Prefix(ref bool __result)
        {
            RenderJob job = RenderJob.Current;
            Session session = Host.Instance != null ? Host.Instance.Session : null;
            bool block = job != null
                ? !job.WaitingForStart
                : session != null && session.Prompt != PlanetOverlay.None;
            if (!block) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>VFX Now 打开或正在录制快捷键时，编辑器不处理快捷键。</summary>
    [HarmonyPatch(typeof(scnEditor), "Update")]
    internal static class EditorUpdatePatch
    {
        private static bool Prefix() =>
            !HotkeyInput.Recording && (Host.Instance == null || !Host.Instance.WindowOpen);
    }

    /// <summary>低画质设置下游戏默认不播背景视频，VFXBefore 的谱面需要播放。</summary>
    [HarmonyPatch(typeof(scrVfxPlus), "shouldPlayVideo", MethodType.Getter)]
    internal static class ShouldPlayVideoPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (Host.Instance != null && Host.Instance.Session != null) __result = true;
        }
    }

    [HarmonyPatch(typeof(scrCamera), nameof(scrCamera.SetupRTCam))]
    internal static class CameraTargetPatch
    {
        private static void Postfix()
        {
            if (RenderJob.Current != null && RenderJob.Current.Capturing) CameraRedirect.Active?.Apply();
        }
    }

    /// <summary>选择过预处理时，用 back-mine 代替原视频。</summary>
    [HarmonyPatch(typeof(scnGame), nameof(scnGame.UpdateVideo))]
    internal static class MineVideoPatch
    {
        private static void Postfix(scnGame __instance)
        {
            Session session = Host.Instance != null ? Host.Instance.Session : null;
            if (session == null || !session.UseMine || RenderJob.Current != null) return;
            if (__instance.videoBG == null) return;
            __instance.videoBG.url = session.MinePath;
            __instance.videoBG.Prepare();
        }
    }

    /// <summary>跳过不该出现在当前画面里的特效。</summary>
    [HarmonyPatch]
    internal static class EffectPatch
    {
        private static readonly string[] Filters =
        {
            "ffxSetFilterPlus", "ffxSetFilterAdvancedPlus", "ffxBloomPlus",
            "ffxHallOfMirrorsPlus", "ffxScreenTilePlus", "ffxScreenScrollPlus"
        };

        private static readonly string[] Backgrounds = { "ffxCustomBackgroundPlus", "ffxSetFrameRatePlus" };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string[] group in new[] { Filters, Backgrounds })
            {
                foreach (string name in group)
                {
                    MethodInfo method = AccessTools.DeclaredMethod(AccessTools.TypeByName(name), "StartEffect");
                    if (method != null) yield return method;
                    else Main.Log("此版本没有 " + name + ".StartEffect，已跳过");
                }
            }
        }

        private static bool Prefix(object __instance)
        {
            RenderProfile? profile = Active();
            if (profile == null) return true;
            bool background = System.Array.IndexOf(Backgrounds, __instance.GetType().Name) >= 0;
            return background ? !profile.Value.SkipBackgroundEvents : !profile.Value.SkipFilters;
        }

        private static RenderProfile? Active()
        {
            if (RenderJob.Current != null) return RenderJob.Current.Profile;
            Session session = Host.Instance != null ? Host.Instance.Session : null;
            if (session != null && session.IsGlobal && Host.Instance.IsPlaying)
                return RenderProfile.GlobalPlayback(false);
            return null;
        }
    }
}
