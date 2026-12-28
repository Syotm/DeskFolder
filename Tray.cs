using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using WF = System.Windows.Forms;
using static DeskFolder.L;

namespace DeskFolder
{
    /// 右下角通知区（任务栏折叠小箭头里）的图标。左键开设置，右键出菜单
    class Tray : IDisposable
    {
        readonly WF.NotifyIcon _icon; ContextMenu _menu; readonly System.Drawing.Icon _plain, _dot;

        public Tray()
        {
            System.Drawing.Icon ico;
            using (var s = typeof(Tray).Assembly.GetManifestResourceStream("tray.ico")) ico = new System.Drawing.Icon(s, WF.SystemInformation.SmallIconSize);
            _plain = ico; _dot = Dotted(ico);
            _icon = new WF.NotifyIcon { Icon = ico, Text = L.AppName, Visible = true };
            _icon.MouseUp += (s, e) =>
            {
                Native.GetCursorPos(out var at);
                if (e.Button == WF.MouseButtons.Left) App.Current.Dispatcher.BeginInvoke(new Action(App.Current.ShowSettings));
                else if (e.Button == WF.MouseButtons.Right) App.Current.Dispatcher.BeginInvoke(new Action(() => Open(at)));
            };
        }

        public void Notify(string text) => _icon.ShowBalloonTip(6000, L.AppName, text, WF.ToolTipIcon.Info);
        public void Relabel() => News();

        /// 有新消息时图标上亮红点，鼠标停上去写着是谁
        public void News()
        {
            var l = Running.News(); string s = l.Count == 0 ? L.AppName : string.Join(T("、", ", "), l.Select(x => x.Item2.Name)) + T(" 有新消息", ": new activity");
            _icon.Text = s.Length > 60 ? s.Substring(0, 60) + "…" : s; _icon.Icon = l.Count == 0 ? _plain : _dot;
        }
        static System.Drawing.Icon Dotted(System.Drawing.Icon i)
        {
            using (var b = i.ToBitmap()) using (var g = System.Drawing.Graphics.FromImage(b))
            {
                float n = b.Width, d = n * .5f; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var ring = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 30, 32, 36))) g.FillEllipse(ring, n - d - 1, -1, d + 2, d + 2);
                using (var red = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 255, 69, 58))) g.FillEllipse(red, n - d, 0, d, d);
                return System.Drawing.Icon.FromHandle(b.GetHicon()); // 整个运行期间就这一个，退出时系统回收
            }
        }

        void Open(POINT at)
        {
            if (_menu != null) _menu.IsOpen = false;
            App.Current.ApplyTheme();
            var m = _menu = new ContextMenu { FontFamily = Ui.Font, FontSize = 13, Placement = PlacementMode.MousePoint, StaysOpen = false };
            MenuItem Add(string h, Action a) { var i = new MenuItem { Header = h }; i.Click += (s, e) => a(); m.Items.Add(i); return i; }
            void Line() { var b = new Border { Height = 1, Margin = new Thickness(8, 4, 8, 4) }; b.SetResourceReference(Border.BackgroundProperty, "Line"); m.Items.Add(new MenuItem { Header = b, IsEnabled = false, Template = LineTemplate() }); }

            var news = Running.News(); foreach (var x in news) Add(x.Item2.Name + T("  有新消息", "  new activity"), () => Running.Focus(x.Item2.Live.Wins.FirstOrDefault())); if (news.Count > 0) Line();
            var sets = App.Store.Cats.SelectMany(c => c.Items).Where(i => i.Set != null).ToList(); foreach (var i in sets) Add(T("启动  ", "Start  ") + i.Name, () => App.Current.StartSet(i)); if (sets.Count > 0) Line();
            foreach (var c in App.Store.Cats.ToList()) Add(c.Name, () => App.Current.OpenCategory(c, at));
            Line();
            foreach (var mode in App.Store.Modes)
                Add(T("切换到 ", "Switch to ") + (string)mode.Attribute("name"), () => App.Current.UseMode(mode));
            var vis = Native.DesktopIconsVisible;
            var hide = Add(T("隐藏桌面图标", "Hide desktop icons"), () => Native.ShowDesktopIcons(vis == false)); hide.IsChecked = vis == false; hide.IsEnabled = vis != null;
            var tuck = Add(T("运行中的软件收进文件夹", "Keep running apps in folders"), () => { App.Current.SetTuck(!App.Store.Tuck); App.Current.SettingsChanged(); }); tuck.IsChecked = App.Store.Tuck;
            Add(T("修复白图标…", "Fix blank icons…"), App.Current.FixIcons);
            Add(T("设置…", "Settings…"), App.Current.ShowSettings);
            if (Updater.Ready) Add(T("更新到新版并重启", "Update and restart"), Updater.Apply);
            Line();
            Add(T("退出", "Quit"), App.Current.Shutdown);

            // 菜单自己不会成为前台窗口，用一个看不见的小窗口当主人：点别处 → 它失去焦点 → 菜单收起
            var host = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Opacity = 0, ShowInTaskbar = false, Topmost = true, Width = 1, Height = 1, Left = 0, Top = 0, Title = "菜单" };
            bool closed = false; host.Deactivated += (s, e) => m.IsOpen = false;
            m.Closed += (s, e) => { if (!closed) { closed = true; host.Dispatcher.BeginInvoke(new Action(host.Close)); } };
            host.Show(); host.Activate(); Native.SetForegroundWindow(new WindowInteropHelper(host).Handle);
            m.PlacementTarget = host; m.IsOpen = true;
        }

        static ControlTemplate LineTemplate() => new ControlTemplate(typeof(MenuItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) { Name = "l" }.With(ContentPresenter.ContentSourceProperty, "Header") };

        public void Dispose() { _icon.Visible = false; _icon.Dispose(); }
    }

    static class Ext { public static FrameworkElementFactory With(this FrameworkElementFactory f, DependencyProperty p, object v) { f.SetValue(p, v); return f; } }

    /// 「新版」文件夹里放了新的 DeskFolder.exe 时，由用户在菜单里点一下完成替换
    static class Updater
    {
        static readonly string Exe = Assembly.GetExecutingAssembly().Location, New = Path.Combine(Store.Root, "新版", "DeskFolder.exe"), Old = Exe + ".old";
        public static bool Restart;

        public static string NewPath => New;
        static bool Local
        {
            get { try { return File.Exists(New) && !string.Equals(New, Exe, StringComparison.OrdinalIgnoreCase) && File.GetLastWriteTimeUtc(New) > File.GetLastWriteTimeUtc(Exe) && AssemblyName.GetAssemblyName(New).Version > Assembly.GetExecutingAssembly().GetName().Version; } catch { return false; } }
        }
        /// 「新版」文件夹里有，或者 GitHub 上查到了
        public static bool Ready => Local || Online.Ready;

        static bool _going;
        public static async void Apply()
        {
            if (_going) return; _going = true;
            try
            {
                if (!Local) await Online.Download();
                var candidate = AssemblyName.GetAssemblyName(New);
                var current = Assembly.GetExecutingAssembly().GetName();
                if (candidate.Name != current.Name || candidate.Version <= current.Version) throw new InvalidDataException(New);
                if (File.Exists(Old)) File.Delete(Old);
                File.Move(Exe, Old); // 正在运行的程序不能覆盖，但可以改名
                try { File.Copy(New, Exe); } catch { if (File.Exists(Exe)) File.Delete(Exe); File.Move(Old, Exe); throw; }
                try { File.WriteAllText(Pending, candidate.Version.ToString()); }
                catch { File.Delete(Exe); File.Move(Old, Exe); throw; }
                Restart = true; App.Current.Shutdown();
            }
            catch (Exception e) { App.Log(e); MessageBox.Show(T("更新没成功，还在用原来的版本。\n", "The update didn't go through. You're still on the old version.\n") + e.Message, L.AppName); }
            finally { _going = false; }
        }

        /// 直接双击「新版」文件夹里的 exe：请正在运行的那份退出，把自己换上去再打开。版本号变小也能换，更新按钮不行
        public static bool FromNewFolder()
        {
            string dir = Path.GetDirectoryName(Exe), home = Path.GetDirectoryName(dir); if (Path.GetFileName(dir) != "新版" || home == null) return false;
            string to = Path.Combine(home, "DeskFolder.exe"), old = to + ".old"; if (!File.Exists(to)) return false;
            try
            {
                using (var m = new System.Threading.Mutex(false, "Local\\" + Program.Pipe))
                {
                    bool mine; try { mine = m.WaitOne(0); } catch (System.Threading.AbandonedMutexException) { mine = true; }
                    if (!mine) { Program.Send("0\n0\n0\n--quit"); try { mine = m.WaitOne(15000); } catch (System.Threading.AbandonedMutexException) { mine = true; } }
                    if (!mine) throw new IOException(T("正在运行的那份没有退出。请先从托盘图标里退出，再试一次。", "The running copy didn't quit. Quit it from the tray icon and try again."));
                    try
                    {
                        for (int n = 0; ; n++) try { if (File.Exists(old)) File.Delete(old); File.Move(to, old); break; } catch (Exception e) when (n < 20 && (e is IOException || e is UnauthorizedAccessException)) { System.Threading.Thread.Sleep(250); } // 进程刚退，文件可能还占着一会儿
                        try { File.Copy(Exe, to); File.WriteAllText(to + ".pending", Online.Short(Online.Now)); } catch { if (File.Exists(to)) File.Delete(to); File.Move(old, to); throw; }
                    }
                    finally { m.ReleaseMutex(); }
                }
                System.Diagnostics.Process.Start(to, "--updated");
            }
            catch (Exception e) { MessageBox.Show(T("没换成，还是原来的版本。\n", "Nothing was changed.\n") + e.Message, L.AppName); }
            return true;
        }

        static string Pending => Exe + ".pending";
        public static bool PendingUpdate => File.Exists(Pending) && File.Exists(Old);
        public static void Confirm()
        {
            try
            {
                if (File.Exists(Pending)) File.Delete(Pending);
                if (File.Exists(Old)) File.Delete(Old);
            }
            catch (Exception e) { App.Log(e); }
        }

        public static bool Rollback()
        {
            return RestorePrevious(Exe);
        }

        internal static bool RestorePrevious(string exe)
        {
            string old = exe + ".old", pending = exe + ".pending";
            if (!File.Exists(old) || !File.Exists(pending)) return false;
            string failed = exe + ".failed-" + Guid.NewGuid().ToString("N");
            File.Move(exe, failed);
            try { File.Move(old, exe); }
            catch { File.Move(failed, exe); throw; }
            File.Delete(pending);
            return true;
        }
        public static string ExePath => Exe;
    }
}
