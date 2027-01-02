using System.Collections.Generic;
using UnityEngine;
using VFXBefore.Core;

namespace VFXBefore
{
    /// <summary>当前应当隐藏和跳过哪些画面内容。</summary>
    internal struct RenderProfile
    {
        public bool HideFloors;
        public bool HidePlanets;
        public bool HideBackgroundSprites;
        public bool SkipFilters;
        public bool SkipBackgroundEvents;
        /// <summary>需要隐藏的装饰；null 表示全部显示。</summary>
        public System.Predicate<scrDecoration> HideDecoration;

        /// <summary>导出：画面里只留下要进视频的内容。</summary>
        public static RenderProfile Export(ExportMode mode, bool separatePlanets)
        {
            if (mode == ExportMode.GlobalVfx) return new RenderProfile { HidePlanets = separatePlanets };
            return new RenderProfile
            {
                HideFloors = true,
                HidePlanets = true,
                SkipFilters = true,
                HideDecoration = d => !IsBaked(d, mode)
            };
        }

        /// <summary>播放 GlobalVFX（以及合成 back-mine）：视频之上只画星球和判定。</summary>
        public static RenderProfile GlobalPlayback(bool hidePlanets) => new RenderProfile
        {
            HideFloors = true,
            HidePlanets = hidePlanets,
            HideBackgroundSprites = true,
            SkipFilters = true,
            SkipBackgroundEvents = true,
            HideDecoration = d => true
        };

        private static bool IsBaked(scrDecoration decoration, ExportMode mode)
        {
            var source = decoration.sourceLevelEvent;
            if (source == null) return false;
            double? depth = null;
            try { depth = System.Convert.ToDouble(source["depth"]); }
            catch (System.Exception) { /* 没有深度时按前景处理 */ }
            return ChartRewriter.IsBaked(
                source.eventType.ToString(), decoration.hitbox != HitboxType.None, depth, mode);
        }
    }

    /// <summary>
    /// 用 forceRenderingOff 隐藏对象：游戏自己开关 enabled 也不会让它重新出现，
    /// 对象和判定照常运行。
    /// </summary>
    internal static class Visuals
    {
        private static readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();
        private static int frame;

        public static void Apply(RenderProfile profile)
        {
            // 查找子对象较慢，开头几帧和之后每半秒做一次
            if (frame++ > 5 && frame % 30 != 0) return;

            var controller = scrController.instance;
            if (profile.HideFloors && ADOBase.lm != null && ADOBase.lm.listFloors != null)
            {
                foreach (scrFloor floor in ADOBase.lm.listFloors) Hide(floor);
            }
            if (profile.HidePlanets && controller != null && controller.planetarySystem != null)
            {
                foreach (scrPlanet planet in controller.planetarySystem.allPlanets) Hide(planet);
            }
            if (profile.HideDecoration != null && scrDecorationManager.instance != null)
            {
                foreach (scrDecoration decoration in scrDecorationManager.instance.allDecorations)
                {
                    if (decoration != null && profile.HideDecoration(decoration)) Hide(decoration);
                }
            }
            if (profile.HideBackgroundSprites)
            {
                if (scnGame.instance != null)
                {
                    Hide(scnGame.instance.custBG);
                    if (scnGame.instance.editorBG != null) HideObject(scnGame.instance.editorBG);
                }
                if (scrCamera.instance != null)
                {
                    Hide(scrCamera.instance.flashPlusRendererBg);
                    Hide(scrCamera.instance.flashPlusRendererFg);
                }
            }
        }

        public static void Restore()
        {
            foreach (var pair in hidden)
            {
                if (pair.Key != null) pair.Key.forceRenderingOff = pair.Value;
            }
            hidden.Clear();
            frame = 0;
        }

        private static void Hide(Component component)
        {
            if (component != null) HideObject(component.gameObject);
        }

        private static void HideObject(GameObject root)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!hidden.ContainsKey(renderer)) hidden.Add(renderer, renderer.forceRenderingOff);
                renderer.forceRenderingOff = true;
            }
        }
    }
}
