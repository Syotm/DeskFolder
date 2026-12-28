using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using static DeskFolder.L;

namespace DeskFolder
{
    /// 一个正在运行的软件，和它开着的窗口（最近用过的在前）
    class Run
    {
        public string Name, Exe, Aumid; public readonly List<IntPtr> Wins = new List<IntPtr>();
        /// 商店应用的程序文件读不到图标，用系统的应用编号来取
        public string Path => Aumid != null && (Exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0 || Exe.EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) ? "shell:AppsFolder\\" + Aumid : Exe;
    }

    /// 「运行中的软件收进文件夹」：把别的软件的任务栏按钮撤下来，改在分类窗口里显示。
    /// 只撤按钮，不碰窗口本身，所以 Alt+Tab 照常；关掉开关或退出软件时按钮全部放回去
    static class Running
    {
        [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList { [PreserveSig] int HrInit(); [PreserveSig] int AddTab(IntPtr h); [PreserveSig] int DeleteTab(IntPtr h); [PreserveSig] int ActivateTab(IntPtr h); [PreserveSig] int SetActiveAlt(IntPtr h); }
        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarListObj { }
        delegate bool EnumProc(IntPtr h, IntPtr p);
        delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, EventProc f, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, uint f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref int n, StringBuilder s);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);

        static ITaskbarList _bar; static readonly HashSet<IntPtr> _hid = new HashSet<IntPtr>(); static readonly List<IntPtr> _hooks = new List<IntPtr>(); static EventProc _proc; static DispatcherTimer _again; static int _left;
        static readonly uint Me = (uint)Process.GetCurrentProcess().Id; static string _sig = "";
        public static bool On { get; private set; }
        public static List<Run> Apps = new List<Run>();
        /// 没有对应快捷方式的软件，临时放进按规则猜的分类里；软件关掉就消失
        static readonly Dictionary<Category, List<Item>> _guests = new Dictionary<Category, List<Item>>();
        public static event Action Changed;

        public static void Set(bool on)
        {
            if (on == On) return; On = on;
            if (on)
            {
                _proc = Event; foreach (var e in new uint[] { 0x0003, 0x0017, 0x8002, 0x8018 }) _hooks.Add(SetWinEventHook(e, e, IntPtr.Zero, _proc, 0, 0, 2)); // 切到前台、还原、显示、出现在当前桌面
                if (_again == null) { _again = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; _again.Tick += (s, e) => { Sweep(); if (--_left <= 0) _again.Stop(); }; }
                Sweep(); Soon();
            }
            else
            {
                foreach (var h in _hooks) UnhookWinEvent(h); _hooks.Clear(); _again?.Stop();
                foreach (var h in _hid.ToList()) if (IsWindow(h)) Bar?.AddTab(h);
                _hid.Clear(); Apps.Clear(); _guests.Clear(); _sig = ""; _unread.Clear(); UnreadChanged?.Invoke(); foreach (var i in App.Store.Cats.SelectMany(c => c.Items)) i.Live = null; Changed?.Invoke();
            }
        }

        /// 任务栏重启过，旧的连接作废，重新来一遍
        public static void Reconnect() { _bar = null; _hid.Clear(); if (On) { Sweep(); Soon(); } }

        static ITaskbarList Bar { get { if (_bar == null) try { var b = (ITaskbarList)new TaskbarListObj(); b.HrInit(); _bar = b; } catch (Exception e) { App.Log(e); } return _bar; } }

        // 任务栏收到「窗口激活」时可能又把按钮加回来，所以隔一会儿再撤两次
        static void Soon() { _left = 4; _again.Stop(); _again.Start(); }
        static void Event(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || child != 0 || h == IntPtr.Zero || !On) return;
            try { if (ev == 0x0003) Seen(h); if (!IsApp(h) || !Eligible(h)) return; if (Bar?.DeleteTab(h) == 0) _hid.Add(h); Soon(); } catch (Exception e) { App.Log(e); }
        }

        static bool Eligible(IntPtr h)
        {
            string exe = ExeOf(h);
            return exe.Length > 0 && !App.Store.Excluded(exe);
        }

        public static void UpdateExclusions()
        {
            if (!On) return;
            foreach (var h in _hid.ToList())
                if (!IsWindow(h) || (!Eligible(h) && Bar?.AddTab(h) == 0)) _hid.Remove(h);
            Sweep();
        }

        static void Sweep()
        {
            try
            {
                var w = Windows().Where(Eligible).ToList(); foreach (var h in w) if (Bar?.DeleteTab(h) == 0) _hid.Add(h); _hid.RemoveWhere(h => !IsWindow(h));
                Scan(w); if (_unread.RemoveWhere(e => !Apps.Any(a => string.Equals(a.Exe, e, StringComparison.OrdinalIgnoreCase))) > 0) UnreadChanged?.Invoke(); string sig = string.Join(";", Apps.Select(a => a.Exe + a.Wins.Count).OrderBy(x => x)); if (sig != _sig) { _sig = sig; Changed?.Invoke(); }
            }
            catch (Exception e) { App.Log(e); }
        }

        /// 会出现在 Alt+Tab 里的窗口，最近用过的在前
        static List<IntPtr> Windows() { var l = new List<IntPtr>(); EnumWindows((h, p) => { if (IsApp(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }

        static bool IsApp(IntPtr h)
        {
            if (!Native.IsWindowVisible(h)) return false; int ex = GetWindowLong(h, -20); bool app = (ex & 0x40000) != 0;
            if (!app && ((ex & 0x80) != 0 || (ex & 0x8000000) != 0 || GetWindow(h, 4) != IntPtr.Zero)) return false;
            if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return false;
            GetWindowThreadProcessId(h, out uint pid); if (pid == Me || Title(h) == "") return false;
            var c = new StringBuilder(64); GetClassName(h, c, 64); return !new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow" }.Contains(c.ToString());
        }
        public static string Title(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString().Trim(); }

        // ---- 认出窗口是哪个软件 ----
        static readonly Dictionary<uint, Tuple<string, string>> _procs = new Dictionary<uint, Tuple<string, string>>(); static readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// 请一个进程自己退出：给它的每个窗口发「关闭」
        public static void AskQuit(uint id) => EnumWindows((h, p) => { GetWindowThreadProcessId(h, out uint pid); if (pid == id) PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); return true; }, IntPtr.Zero);
        /// 进程的程序路径和商店应用编号
        internal static Tuple<string, string> Proc(uint pid)
        {
            if (_procs.TryGetValue(pid, out var r)) return r; string exe = "", id = null; var p = OpenProcess(0x1000, false, pid);
            if (p != IntPtr.Zero) try
                {
                    int n = 1024; var s = new StringBuilder(n); if (QueryFullProcessImageNameW(p, 0, s, ref n)) exe = s.ToString();
                    try { n = 512; s = new StringBuilder(n); if (GetApplicationUserModelId(p, ref n, s) == 0) id = s.ToString(); } catch (EntryPointNotFoundException) { }
                }
                finally { CloseHandle(p); }
            return _procs[pid] = Tuple.Create(exe, id);
        }
        static string Describe(string exe)
        {
            if (_names.TryGetValue(exe, out var n)) return n; n = "";
            if (exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) n = T("文件资源管理器", "File Explorer"); else try { n = (FileVersionInfo.GetVersionInfo(exe).FileDescription ?? "").Trim(); } catch { }
            return _names[exe] = n == "" ? Path.GetFileNameWithoutExtension(exe) : n;
        }
        static string WindowId(IntPtr h)
        {
            try { var iid = typeof(IPropertyStore).GUID; if (SHGetPropertyStoreForWindow(h, ref iid, out var s) != 0 || s == null) return null; try { var k = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 }; s.GetValue(ref k, out var v); return v.vt == 31 && v.p != IntPtr.Zero ? Marshal.PtrToStringUni(v.p) : null; } finally { Marshal.ReleaseComObject(s); } } catch { return null; }
        }

        static void Scan(List<IntPtr> wins)
        {
            var alive = new HashSet<uint>(); var by = new Dictionary<string, Run>(StringComparer.OrdinalIgnoreCase); Apps = new List<Run>();
            foreach (var h in wins)
            {
                GetWindowThreadProcessId(h, out uint pid); alive.Add(pid); var p = Proc(pid); if (p.Item1 == "") continue;
                bool uwp = p.Item1.EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase); string id = uwp ? WindowId(h) : p.Item2, key = uwp ? id ?? Title(h) : p.Item1;
                if (!by.TryGetValue(key, out var r)) { by[key] = r = new Run { Exe = p.Item1, Aumid = id, Name = uwp ? Title(h) : Describe(p.Item1) }; Apps.Add(r); }
                r.Wins.Add(h);
            }
            foreach (var k in _procs.Keys.Where(k => !alive.Contains(k)).ToList()) _procs.Remove(k); // 进程编号会被系统重复使用，不留旧的

            var items = App.Store.Cats.SelectMany(c => c.Items).ToList(); foreach (var i in items) i.Live = null; var old = _guests.Values.SelectMany(l => l).ToList(); _guests.Clear();
            foreach (var r in Apps)
            {
                var hit = items.Where(i => i.Live == null).Select(i => new { i, s = Match(i, r) }).Where(x => x.s > 0).OrderByDescending(x => x.s).FirstOrDefault(); if (hit != null) { hit.i.Live = r; continue; }
                var g = old.FirstOrDefault(x => x.Path == r.Path && x.Name == r.Name) ?? new Item { Name = r.Name, Path = r.Path, Guest = true }; g.Live = r; g.Index();
                var c = App.Store.ClassifyApp(r.Name, r.Exe); if (!_guests.TryGetValue(c, out var list)) _guests[c] = list = new List<Item>(); list.Add(g);
            }
        }

        static readonly Dictionary<string, Tuple<DateTime, string, string>> _links = new Dictionary<string, Tuple<DateTime, string, string>>(StringComparer.OrdinalIgnoreCase);
        /// 快捷方式和软件有多像：4 同一个程序，3 由启动器带起来的，2 名字一样
        static int Match(Item i, Run r)
        {
            string t = i.Path, a = "";
            if (t.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                DateTime at; try { at = File.GetLastWriteTimeUtc(t); } catch { return 0; }
                if (!_links.TryGetValue(t, out var l) || l.Item1 != at) { l = Tuple.Create(at, Environment.ExpandEnvironmentVariables(Shell.Target(t)), Shell.Arguments(t)); _links[t] = l; }
                t = l.Item2; a = l.Item3;
            }
            string exe = Path.GetFileName(r.Exe);
            if (i.Set != null) return 0;
            if (string.Equals(t, r.Exe, StringComparison.OrdinalIgnoreCase) || string.Equals(t, r.Path, StringComparison.OrdinalIgnoreCase)) return a == "" ? 5 : 4;
            if (a.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0) return 3; // 例：Discord 的快捷方式是 Update.exe --processStart Discord.exe
            if (t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetFileName(t), exe, StringComparison.OrdinalIgnoreCase)) return 3; // 升级换了目录
            string n = Plain(i.Name); return n != "" && (n == Plain(r.Name) || n == Plain(Path.GetFileNameWithoutExtension(exe))) ? 2 : 0;
        }
        internal static string Plain(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        /// 这个分类里要多显示的运行中软件
        public static IEnumerable<Item> Guests(Category c) => On && _guests.TryGetValue(c, out var l) ? l : Enumerable.Empty<Item>();
        public static IEnumerable<Item> All => !On ? Enumerable.Empty<Item>() : App.Store.Cats.SelectMany(c => c.Items.Where(i => i.Live != null).Concat(Guests(c))).OrderBy(i => Apps.IndexOf(i.Live));
        public static void Forget() { _names.Clear(); _guests.Clear(); Refresh(); } // 换语言后重新取名字
        // ---- 新消息：窗口一闪，系统就会广播一声。任务栏按钮撤掉后看不到闪，改成在这里记下来 ----
        [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
        static readonly HashSet<string> _unread = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public static event Action UnreadChanged;
        public static bool Unread(Run r) => r != null && _unread.Contains(r.Exe);
        public static void Listen(IntPtr h) => RegisterShellHookWindow(h);
        static string ExeOf(IntPtr h) { GetWindowThreadProcessId(h, out uint pid); return Proc(pid).Item1; }
        public static void Flash(IntPtr h)
        {
            if (!On) return; string e = ExeOf(h); if (e == "" || App.Store.Excluded(e) || string.Equals(e, ExeOf(GetForegroundWindow()), StringComparison.OrdinalIgnoreCase)) return; // 正看着的不算
            if (_unread.Add(e)) { Sweep(); UnreadChanged?.Invoke(); }
        }
        static void Seen(IntPtr h) { if (_unread.Count > 0 && _unread.Remove(ExeOf(h))) UnreadChanged?.Invoke(); }
        /// 有新消息的软件，和它显示在哪个分类
        public static List<Tuple<Category, Item>> News()
        {
            var l = new List<Tuple<Category, Item>>(); if (!On || _unread.Count == 0) return l;
            foreach (var c in App.Store.Cats) foreach (var i in c.Items.Concat(Guests(c))) if (Unread(i.Live)) l.Add(Tuple.Create(c, i)); return l;
        }

        public static void Refresh() { if (On) { Seen(GetForegroundWindow()); Sweep(); } }

        public static bool Focus(IntPtr h)
        {
            if (!IsWindow(h)) return false; Seen(h); if (IsIconic(h)) ShowWindowAsync(h, 9); Native.SetForegroundWindow(h);
            // 从最小化还原要一点时间，期间焦点可能落回本软件自己的窗口；只在这种情况下再切一次，不抢别人的
            int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; t.Tick += (s, e) => { var f = GetForegroundWindow(); GetWindowThreadProcessId(f, out uint pid); if (f != h && (pid == Me || f == IntPtr.Zero)) Native.SetForegroundWindow(h); if (++n >= 3 || !IsWindow(h)) t.Stop(); }; t.Start();
            return true;
        }
        public static void Close(Run r) { foreach (var h in r.Wins) PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); } // 等于点窗口右上角的叉
    }
}
