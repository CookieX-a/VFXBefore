using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VFXBefore.Core;

namespace VFXBefore
{
    /// <summary>逐帧跟踪按住的键，用于触发快捷键和录制新的快捷键。</summary>
    internal static class HotkeyInput
    {
        // 鼠标和手柄按键排在键盘之后，不参与
        private static readonly KeyCode[] Keyboard = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>()
            .Where(k => k != KeyCode.None && k < KeyCode.Mouse0).Distinct().ToArray();

        private static readonly HeldKeys held = new HeldKeys();
        private static readonly Dictionary<string, KeyCode> codes = new Dictionary<string, KeyCode>();
        private static int lastDrawn;

        public static bool Recording { get; private set; }

        /// <summary>录制中最近一次按下时按住的组合。</summary>
        public static string Recorded { get; private set; } = "";

        public static void StartRecording()
        {
            Recording = true;
            Recorded = "";
            lastDrawn = Time.frameCount;
        }

        public static void StopRecording() => Recording = false;

        /// <summary>设置界面每次绘制时调用。界面关掉后录制自动取消。</summary>
        public static void KeepRecording() => lastDrawn = Time.frameCount;

        /// <summary>每帧调用一次。返回本帧是否按出了快捷键。</summary>
        public static bool Poll(Hotkey hotkey)
        {
            if (Recording && Time.frameCount - lastDrawn > 2) Recording = false;

            held.ReleaseWhere(name => !Input.GetKey(codes[name]));
            if (!Input.anyKeyDown) return false;

            bool pressed = false;
            // 同一帧里按下的几个键分不出先后，让修饰键排在前面
            foreach (KeyCode code in Keyboard.Where(Input.GetKeyDown)
                         .OrderByDescending(k => Hotkey.IsModifier(k.ToString())))
            {
                string name = code.ToString();
                codes[name] = code;
                pressed |= held.Press(name);
            }
            if (!pressed) return false;
            if (!Recording) return hotkey.Matches(held.Keys);
            Recorded = string.Join("+", held.Keys);
            return false;
        }
    }
}
