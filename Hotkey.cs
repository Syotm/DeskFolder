using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace DeskFolder
{
    /// 全局快捷键。写法如 "Ctrl+Alt+F"，空字符串 = 不用
    static class Hotkey
    {
        public const string Default = "Ctrl+Alt+F";
        const int Id = 0x4446;
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        static bool _on, _hooked;
        public static event Action Pressed; public static event Action<int> Numbered; const int First = 0x4450; static readonly bool[] _num = new bool[9];

        public static bool Set(string s)
        {
            Hook();
            if (_on) { UnregisterHotKey(IntPtr.Zero, Id); _on = false; }
            if (string.IsNullOrEmpty(s)) return true;
            if (!Parse(s, out var m, out var k)) return false;
            return _on = RegisterHotKey(IntPtr.Zero, Id, (uint)m | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(k)); // 0x4000：按住不连发
        }

        /// Ctrl+Alt+1…9 开关。返回被别的软件占着的那几个数字
        public static string Numbers(bool on)
        {
            Hook(); string bad = ""; for (int i = 0; i < 9; i++) { if (_num[i]) { UnregisterHotKey(IntPtr.Zero, First + i); _num[i] = false; } if (on && !(_num[i] = RegisterHotKey(IntPtr.Zero, First + i, 0x4003, (uint)(0x31 + i)))) bad += (bad == "" ? "" : " ") + (i + 1); }
            return bad;
        }

        static void Hook()
        {
            if (!_hooked) // 快捷键消息直接发到界面线程，不需要另建隐藏窗口
            {
                ComponentDispatcher.ThreadPreprocessMessage += (ref MSG m, ref bool done) => { if (m.message == 0x0312 && m.wParam.ToInt32() == Id) { done = true; Pressed?.Invoke(); } else if (m.message == 0x0312 && m.wParam.ToInt32() is int n && n >= First && n < First + 9) { done = true; Numbered?.Invoke(n - First); } };
                _hooked = true;
            }
        }

        public static void Close() { if (_on) UnregisterHotKey(IntPtr.Zero, Id); _on = false; Numbers(false); }

        public static string Text(ModifierKeys m, Key k)
        {
            var l = new List<string>(); if (m.HasFlag(ModifierKeys.Control)) l.Add("Ctrl"); if (m.HasFlag(ModifierKeys.Alt)) l.Add("Alt"); if (m.HasFlag(ModifierKeys.Shift)) l.Add("Shift"); if (m.HasFlag(ModifierKeys.Windows)) l.Add("Win");
            string n = k.ToString(); if (k >= Key.D0 && k <= Key.D9) n = n.Substring(1); l.Add(n); return string.Join("+", l);
        }

        static bool Parse(string s, out ModifierKeys m, out Key k)
        {
            m = ModifierKeys.None; k = Key.None; var a = s.Split('+');
            foreach (var x in a.Take(a.Length - 1)) m |= x == "Ctrl" ? ModifierKeys.Control : x == "Alt" ? ModifierKeys.Alt : x == "Shift" ? ModifierKeys.Shift : x == "Win" ? ModifierKeys.Windows : ModifierKeys.None;
            string n = a.Last(); if (n.Length == 1 && char.IsDigit(n[0])) n = "D" + n;
            return Enum.TryParse(n, out k) && k != Key.None && m != ModifierKeys.None;
        }

        public static bool IsModifier(Key k) => k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin;
    }
}
