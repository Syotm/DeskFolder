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
        readonly WF.NotifyIcon _icon; ContextMenu _menu;

        public Tray()
        {
            System.Drawing.Icon ico;
            using (var s = typeof(Tray).Assembly.GetManifestResourceStream("tray.ico")) ico = new System.Drawing.Icon(s, WF.SystemInformation.SmallIconSize);
            _icon = new WF.NotifyIcon { Icon = ico, Text = L.AppName, Visible = true };
            _icon.MouseUp += (s, e) =>
            {
                Native.GetCursorPos(out var at);
                if (e.Button == WF.MouseButtons.Left) App.Current.Dispatcher.BeginInvoke(new Action(App.Current.ShowSettings));
                else if (e.Button == WF.MouseButtons.Right) App.Current.Dispatcher.BeginInvoke(new Action(() => Open(at)));
            };
        }

        public void Relabel() => _icon.Text = L.AppName;

        void Open(POINT at)
        {
            if (_menu != null) _menu.IsOpen = false;
            App.Current.ApplyTheme();
            var m = _menu = new ContextMenu { FontFamily = Ui.Font, FontSize = 13, Placement = PlacementMode.MousePoint, StaysOpen = false };
            MenuItem Add(string h, Action a) { var i = new MenuItem { Header = h }; i.Click += (s, e) => a(); m.Items.Add(i); return i; }
            void Line() { var b = new Border { Height = 1, Margin = new Thickness(8, 4, 8, 4) }; b.SetResourceReference(Border.BackgroundProperty, "Line"); m.Items.Add(new MenuItem { Header = b, IsEnabled = false, Template = LineTemplate() }); }

            foreach (var c in App.Store.Cats.ToList()) Add(c.Name, () => App.Current.OpenCategory(c, at));
            Line();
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

        public static bool Ready
        {
            get { try { return File.Exists(New) && !string.Equals(New, Exe, StringComparison.OrdinalIgnoreCase) && File.GetLastWriteTimeUtc(New) > File.GetLastWriteTimeUtc(Exe) && !File.ReadAllBytes(New).SequenceEqual(File.ReadAllBytes(Exe)); } catch { return false; } }
        }

        public static void Apply()
        {
            try
            {
                if (File.Exists(Old)) File.Delete(Old);
                File.Move(Exe, Old); // 正在运行的程序不能覆盖，但可以改名
                try { File.Copy(New, Exe); } catch { if (File.Exists(Exe)) File.Delete(Exe); File.Move(Old, Exe); throw; }
                Restart = true; App.Current.Shutdown();
            }
            catch (Exception e) { App.Log(e); MessageBox.Show(T("更新没成功，还在用原来的版本。\n", "The update didn't go through. You're still on the old version.\n") + e.Message, L.AppName); }
        }

        public static void Clean() { try { if (File.Exists(Old)) File.Delete(Old); } catch { } }
        public static string ExePath => Exe;
    }
}
