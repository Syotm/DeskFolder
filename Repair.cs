using System;
using System.Collections.Generic;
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

        // 挂在任务栏进程里的美化软件，任务栏突然没了它会报错。先请它退出，任务栏回来后再开
        static readonly string[] Attached = { "TranslucentTB" };
        /// 退出了、却没能重新打开的软件名，空 = 没有
        public static string Lost = "";

        static List<Tuple<string, string, string>> Detach()
        {
            var l = new List<Tuple<string, string, string>>(); Lost = ""; int me = Process.GetCurrentProcess().SessionId;
            foreach (var n in Attached) foreach (var p in Process.GetProcessesByName(n)) try
                    {
                        if (p.SessionId != me) continue; var w = Running.Proc((uint)p.Id); if (!l.Any(x => x.Item1 == n)) l.Add(Tuple.Create(n, w.Item1, w.Item2));
                        Running.AskQuit((uint)p.Id); if (!p.WaitForExit(2500)) { p.Kill(); p.WaitForExit(2000); }
                    }
                    catch (Exception e) { App.Log(e); }
            return l;
        }
        static void Attach(List<Tuple<string, string, string>> l)
        {
            if (l.Count == 0) return; Thread.Sleep(3000); // 任务栏刚回来还没画完，等一下再挂
            foreach (var x in l) try { if (Process.GetProcessesByName(x.Item1).Length > 0) continue; if (x.Item3 != null) Process.Start("explorer.exe", "shell:AppsFolder\\" + x.Item3); else Process.Start(x.Item2); }
                catch (Exception e) { App.Log(e); Lost = x.Item1; }
        }

        /// 返回没删掉的文件数，0 = 全部清干净
        public static int Run()
        {
            var apps = Detach();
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
                Wait(() => Tray != IntPtr.Zero, 10000); Attach(apps);
            }
            return left;
        }
    }
}
