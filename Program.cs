using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using static DeskFolder.L;

namespace DeskFolder
{
    static class Program
    {
        internal static readonly string Pipe = "DeskFolder." + Environment.UserName;

        // 任务栏图标每点一次都会启动一个新进程。后台已经在跑的话，这里只传一句话就退出，不加载界面，所以很快。
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--shell-icon") { Environment.ExitCode = Tweaks.Elevated(args); return; } // 管理员身份的那一份，改完就退
            if (Updater.FromNewFolder()) return;
            int tick = Environment.TickCount;
            Native.GetCursorPos(out var p);
            string msg = string.Join("\n", new[] { tick.ToString(), p.X.ToString(), p.Y.ToString() }.Concat(args));
            using (var m = new Mutex(true, "Local\\" + Pipe, out bool first))
            {
                if (!first) { Send(msg); return; }
                if (Updater.PendingUpdate && !args.Contains("--updated")) Updater.Restart = Updater.Rollback();
                else RunApp(msg);
                GC.KeepAlive(m);
            }
            if (args.Length == 0 || args[0] != "--quit") Relaunch(); // 单实例锁已经放开，才能启动新版
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Relaunch()
        {
            if (!Updater.Restart) return;
            try { System.Diagnostics.Process.Start(Updater.ExePath, "--updated"); }
            catch (Exception e)
            {
                App.Log(e);
                if (Updater.Rollback()) System.Diagnostics.Process.Start(Updater.ExePath);
                else MessageBox.Show(e.Message, L.AppName);
            }
        }

        internal static void Send(string msg)
        {
            try
            {
                Native.AllowSetForegroundWindow(-1);
                using (var c = new NamedPipeClientStream(".", Pipe, PipeDirection.Out))
                {
                    c.Connect(5000);
                    var b = Encoding.UTF8.GetBytes(msg); c.Write(b, 0, b.Length);
                }
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RunApp(string msg)
        {
            try { new App().Start(msg); }
            catch (Exception e) { App.Log(e); if (!App.Up && Updater.PendingUpdate) Updater.Restart = Updater.Rollback(); if (App.Up) return; /* 已经正常跑过，这是退出时的小问题，不打扰 */ MessageBox.Show(T("启动失败：", "Couldn't start: ") + e.Message + T("\n详情记在 data\\error.log 里。", "\nDetails are in data\\error.log."), L.AppName); }
        }
    }

    class App : Application
    {
        public static Store Store;
        public static bool Dark, Up;
        PopupWindow _popup; SettingsWindow _settings; Tray _tray;
        readonly List<FileSystemWatcher> _watch = new List<FileSystemWatcher>();
        DispatcherTimer _sync;

        public static new App Current => (App)Application.Current;

        public static void Log(Exception e)
        {
            try { Directory.CreateDirectory(Store.Data); File.AppendAllText(Path.Combine(Store.Data, "error.log"), DateTime.Now.ToString("s") + " " + e + "\r\n"); } catch { }
        }

        public void Start(string msg)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += (s, e) => { Log(e.Exception); e.Handled = true; };
            using (var s = typeof(App).Assembly.GetManifestResourceStream("Theme.xaml")) Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(s));
            ApplyTheme();
            try { Backup.Swap(); }
            catch (InvalidDataException e) { Log(e); MessageBox.Show(e.Message, L.AppName); }
            Store = Store.Load(); ApplyTheme();
            Store.SyncDesktop(); Store.Save(false);
            Store.WriteTaskbarLinks();
            _popup = new PopupWindow();
            _tray = new Tray(); Exit += (s, e) => { Running.Set(false); Hotkey.Close(); _tray.Dispose(); };
            new Thread(Listen) { IsBackground = true }.Start();
            WatchDesktop();
            Hotkey.Pressed += _popup.ToggleSearch; bool conflict = !Hotkey.Set(Store.HotkeyText);
            Running.Changed += _popup.RunningChanged; Running.UnreadChanged += () => { _tray.News(); _popup.RunningChanged(); Beacon.Update(); };
            Hotkey.Numbered += n => { if (n < Store.Cats.Count) _popup.Toggle(Store.Cats[n], BarSpot(), Environment.TickCount, false, InHub(Store.Cats[n])); };
            string bad = Hotkey.Numbers(Store.Keys);
            if (conflict || bad != "") _tray.Notify(T("快捷键已被占用，请到「操作」页调整。", "Shortcuts in use. Check Behavior settings.") +
                " " + (conflict ? Store.HotkeyText : "") + (bad == "" ? "" : " Ctrl+Alt+" + bad));
            var look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) }; look.Tick += async (s, e) => { look.Interval = TimeSpan.FromHours(24); if (Store.Check && await Online.Check() == 1) SettingsChanged(); }; look.Start();
            var ready = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(2.5) }; ready.Tick += (s, e) => { ready.Stop(); _popup.Ready(); }; ready.Start();
            _popup.Relabel();
            Dispatcher.BeginInvoke(new Action(() => { try { Handle(msg); _popup.Preload(); Running.Set(Store.Tuck); Up = true; Updater.Confirm(); }
                catch (Exception e) { Log(e); MessageBox.Show(e.Message,L.AppName); Shutdown(); } }), DispatcherPriority.Background);
            Run();
            if (!Up && Updater.PendingUpdate) Updater.Restart = Updater.Rollback();
        }

        void Listen()
        {
            while (true)
                try
                {
                    using (var p = new NamedPipeServerStream(Program.Pipe, PipeDirection.In))
                    {
                        p.WaitForConnection();
                        using (var r = new StreamReader(p, Encoding.UTF8)) { var m = r.ReadToEnd(); Dispatcher.BeginInvoke(new Action(() => Handle(m))); }
                    }
                }
                catch (Exception e) { Log(e); Thread.Sleep(300); }
        }

        void Handle(string msg)
        {
            var a = msg.Split('\n');
            if (a.Length < 3) return;
            int tick = int.Parse(a[0]); var pt = new POINT { X = int.Parse(a[1]), Y = int.Parse(a[2]) };
            var args = a.Skip(3).ToList();
            if (args.Contains("--background")) return;
            if (args.Contains("--quit")) { Shutdown(); return; }
            if (args.Contains("--hub"))
            {
                Category last = null; foreach (var f in args.Where(f => File.Exists(f) || Directory.Exists(f))) { last = Store.Classify(f); Store.Add(last, f, false); } // 把文件拖到总按钮的快捷方式上 = 按规则归类
                if (last != null) { Store.Save(); Changed(); }
                _popup.ToggleHub(pt, tick, last); return;
            }
            int k = args.IndexOf("--open");
            var cat = k >= 0 && k + 1 < args.Count ? Store.Find(args[k + 1]) : null;
            if (cat == null) { if (Store.FirstRun) { Store.FirstRun = false; ShowGuide(); } else ShowSettings(); return; }
            // 把文件拖到「任务栏图标」文件夹里的快捷方式上 = 加进这个分类
            bool added = false;
            foreach (var f in args.Skip(k + 2).Where(f => File.Exists(f) || Directory.Exists(f))) { Store.Add(cat, f, false); added = true; }
            if (added) Store.Save();
            _popup.Toggle(cat, pt, tick, added);
        }

        /// 用键盘打开分类时没有点哪个图标，就从鼠标那块屏幕的任务栏中间冒出来
        static POINT BarSpot() { Native.GetCursorPos(out var p); var m = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO)) }; Native.GetMonitorInfo(Native.MonitorFromPoint(p, 2), ref m); return new POINT { X = (m.rcMonitor.Left + m.rcMonitor.Right) / 2, Y = m.rcMonitor.Bottom - 24 }; }
        public void Undo() => _popup.Undo();
        public void StartSet(Item i) => _popup.StartSet(i);
        GuideWindow _guide;
        public void ShowGuide() { if (_guide == null) { _guide = new GuideWindow(); _guide.Closed += (s, e) => _guide = null; } _guide.Show(); _guide.Activate(); }

        public void OpenCategory(Category c, POINT at) => _popup.Toggle(c, at, Environment.TickCount, true, InHub(c));

        HashSet<string> _pins; int _pinsAt;
        /// 任务栏上固定了哪些图标，几秒内不重复读
        public HashSet<string> Pins { get { if (_pins == null || unchecked(Environment.TickCount - _pinsAt) > 3000) { _pins = Shell.Pins(Updater.ExePath); _pinsAt = Environment.TickCount; } return _pins; } }
        public bool HubPinned => Pins.Contains("hub");
        /// 用总按钮、又没有单独固定这个分类时，从别处打开它也用总窗口
        public bool InHub(Category c) => HubPinned && !Pins.Contains(c.Id);

        public void Preview(Window beside, bool replay) => _popup.Preview(beside, replay);
        public void UseMode(System.Xml.Linq.XElement mode)
        {
            Store.Activate(mode);
            ApplyTheme(); Running.UpdateExclusions(); Running.Forget();
            if (_settings != null) { _settings.Close(); ShowSettings(); }
            Changed();
        }

        public void SetLang(string code)
        {
            if (L.Code == code) return; L.Code = code; Store.Save(); _popup.Relabel(); _tray.Relabel(); Running.Forget();
            if (_settings != null) { var old = _settings; double x = old.Left, y = old.Top; old.Close(); ShowSettings(); _settings.WindowStartupLocation = WindowStartupLocation.Manual; _settings.Left = x; _settings.Top = y; }
        }

        public bool SetTuck(bool on) { Store.Tuck = on; Store.Save(); Running.Set(on); return true; }

        bool _fixing;
        /// 修系统的白图标。要重启任务栏，先说清楚再动手
        public void FixIcons() => RestartBar(T("任务栏或桌面上有图标变成白纸，是 Windows 的图标缓存坏了。\n\n点「确定」会清掉缓存、重启任务栏：\n· 屏幕会闪一下，几秒后恢复\n· 开着的文件夹窗口会关掉，其他软件不受影响\n· TranslucentTB 会先退出，修完自动打开\n· 正在复制文件的话，等复制完再来", "Blank icons on the taskbar or desktop mean Windows' icon cache is damaged.\n\nOK clears the cache and restarts the taskbar:\n· The screen flickers and comes back in a few seconds\n· Open File Explorer windows close; other apps aren't affected\n· TranslucentTB is closed first and reopened afterwards\n· If you're copying files, wait until that finishes"), T("修复白图标", "Fix blank icons"), T("图标缓存已经清干净，系统正在重新生成。", "The icon cache is cleared. Windows is rebuilding it now."));

        /// 去掉箭头、盾牌之后要重启任务栏才看得到。可以先不重启，几项一起改完再来
        public void ApplyIcons() => RestartBar(T("改好了，重启任务栏后才看得到。现在重启吗？\n\n· 屏幕会闪一下，几秒后恢复\n· 开着的文件夹窗口会关掉，其他软件不受影响\n· TranslucentTB 会先退出，弄完自动打开\n· 正在复制文件的话先点「取消」，下次开机也会生效", "Done. You'll see it after the taskbar restarts. Restart it now?\n\n· The screen flickers and comes back in a few seconds\n· Open File Explorer windows close; other apps aren't affected\n· TranslucentTB is closed first and reopened afterwards\n· If you're copying files, click Cancel. It also takes effect the next time you start the PC"), L.AppName, null);

        async void RestartBar(string ask, string title, string good)
        {
            if (_fixing || MessageBox.Show(ask, title, MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return;
            _fixing = true; bool hidden = Native.DesktopIconsVisible == false;
            try
            {
                int left = await System.Threading.Tasks.Task.Run(() => Repair.Run()); await System.Threading.Tasks.Task.Delay(2000);
                if (hidden && Native.DesktopIconsVisible == true) Native.ShowDesktopIcons(false);
                Running.Reconnect(); if (left == 0 && good == null && Repair.Lost == "") return; MessageBox.Show((left == 0 ? good ?? "" : T("有 " + left + " 个缓存文件被别的程序占着，没删掉。如果还有白图标，重启电脑后再修一次。", left + " cache file(s) were in use and couldn't be deleted. If you still see blank icons, restart the PC and try again.")) + (Repair.Lost == "" ? "" : T("\n" + Repair.Lost + " 没能自动打开，请手动开一下。", "\nCouldn't reopen " + Repair.Lost + ". Please start it yourself.")), T("修复白图标", "Fix blank icons"));
            }
            catch (Exception e) { Log(e); MessageBox.Show(T("没修成。\n", "The repair didn't work.\n") + e.Message, T("修复白图标", "Fix blank icons")); }
            finally { _fixing = false; }
        }

        /// 桌面上的快捷方式刚改过名，分类里跟着认
        public void Resync() { if (Store.SyncDesktop()) Changed(); }
        public void PreviewSize(Window beside, bool most = false) => _popup.PreviewSize(beside, most);
        public void SettingsChanged() => _settings?.FillIcons();
        public void Changed() { _popup.Refresh(); SettingsChanged(); }

        public void ShowSettings()
        {
            _popup.HideNow();
            if (_settings == null) { _settings = new SettingsWindow(); _settings.Closed += (s, e) => _settings = null; }
            else _settings.FillIcons();
            _settings.Show(); _settings.Activate();
        }

        void WatchDesktop()
        {
            _sync = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _sync.Tick += (s, e) => { _sync.Stop(); if (Store.SyncDesktop()) Changed(); };
            foreach (var d in Store.Desktops)
                try
                {
                    var w = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
                    FileSystemEventHandler h = (s, e) => Dispatcher.BeginInvoke(new Action(() => { _sync.Stop(); _sync.Start(); }));
                    w.Changed += (s,e) => { if (Shell.IsShortcut(e.FullPath)) h(s,e); };
                    w.Error += (s,e) => h(s,null);
                    w.Created += h; w.Deleted += h; w.Renamed += (s, e) => h(s, e);
                    w.EnableRaisingEvents = true; _watch.Add(w);
                }
                catch (Exception e) { Log(e); }
        }

        static readonly string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public void ApplyTheme()
        {
            // 跟任务栏的深浅走
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Personalize)) Dark = !(k?.GetValue("SystemUsesLightTheme") is int v) || v == 0;
            if (Store != null && Store.Theme != "auto") Dark = Store.Theme == "dark";
            void B(string n, string dark, string light) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark ? dark : light)); b.Freeze(); Resources[n] = b; }
            B("Text", "#FFFFFF", "#1B1B1F"); B("Sub", "#B8BCC6", "#5A5E68"); B("Hover", "#24FFFFFF", "#16000000"); B("Line", "#30FFFFFF", "#26000000");
            B("Field", "#1CFFFFFF", "#12000000"); B("Menu", "#2A2C33", "#FAFAFC"); B("Page", "#1F2126", "#F6F7F9");
            var a = SystemParameters.WindowGlassColor; a.A = 255; double lum = .299 * a.R + .587 * a.G + .114 * a.B; if (lum > 165 || lum < 35) a = Color.FromRgb(0x2F, 0x6F, 0xEB); /* 太浅或太深时，白字会看不清 */ var ab = new SolidColorBrush(a); ab.Freeze(); Resources["Accent"] = ab;
            SolidColorBrush T(byte al) { var c = a; c.A = al; var x = new SolidColorBrush(c); x.Freeze(); return x; }
            Resources["Pick"] = T(0x59); Resources["PickLine"] = T(0xE0);
        }
    }
}
