using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace DeskFolder
{
    /// 任务栏、桌面上的图标变白纸，是 Windows 的图标缓存坏了。删掉缓存、重启资源管理器，系统会重新生成
    static class Repair
    {
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        static Process[] Explorers { get { int s = Process.GetCurrentProcess().SessionId; return Process.GetProcessesByName("explorer").Where(p => { try { return p.SessionId == s; } catch { return false; } }).ToArray(); } }
        static IntPtr Tray => Native.FindWindow("Shell_TrayWnd", null);
        static bool Wait(Func<bool> f, int ms) { for (int t = 0; t < ms; t += 100) { if (f()) return true; Thread.Sleep(100); } return f(); }

        /// 返回没删掉的文件数，0 = 全部清干净
        public static int Run()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), dir = Path.Combine(local, @"Microsoft\Windows\Explorer"); int left = -1;
            try
            {
                var tray = Tray; if (tray != IntPtr.Zero) { PostMessage(tray, 0x5B4, IntPtr.Zero, IntPtr.Zero); Wait(() => Tray == IntPtr.Zero, 5000); } // 请它自己正常退出；强行结束的话系统会马上再拉起来
                foreach (var p in Explorers) try { if (!p.WaitForExit(1500)) p.Kill(); } catch { }
                Wait(() =>
                {
                    left = 0; foreach (var f in new[] { Path.Combine(local, "IconCache.db") }.Concat(Directory.Exists(dir) ? Directory.GetFiles(dir, "iconcache_*.db") : new string[0]))
                        try { if (File.Exists(f)) File.Delete(f); } catch { left++; }
                    return left == 0;
                }, 3000);
            }
            finally
            {
                if (!Wait(() => Tray != IntPtr.Zero, 800)) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")); // 无论如何都把任务栏带回来
                Wait(() => Tray != IntPtr.Zero, 10000);
            }
            return left;
        }
    }
}
