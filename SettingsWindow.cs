using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static DeskFolder.L;

namespace DeskFolder
{
    class SettingsWindow : Window
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        readonly WrapPanel _icons = new WrapPanel { Margin = new Thickness(-8, 16, 0, 12) };

        CheckBox _tuck;
        readonly Button _new = Ui.Button(T("更新到新版并重启", "Update and restart"), Updater.Apply, true);

        public SettingsWindow()
        {
            App.Current.ApplyTheme(); Ui.Base(this); Ui.DarkTitle(this);
            Title = L.AppName; Width = 520; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SetResourceReference(BackgroundProperty, "Page");
            Icon = Ui.Ico(System.IO.Path.Combine(Store.IconDir, "app.ico"), 32);

            var p = new StackPanel { Margin = new Thickness(28, 24, 28, 24) };
            p.Children.Add(Ui.Text(T("分类", "Categories"), 20, "Text", true)); var lead = Ui.Text(T("点图标可以换图案、改名、设自动归类、调顺序或删除。", "Click an icon to restyle, rename, set auto-sort rules, reorder or delete it."), 13, "Sub"); lead.Margin = new Thickness(0, 4, 0, 0); p.Children.Add(lead);
            FillIcons();
            p.Children.Add(_icons);
            var how = Ui.Text(T("放上任务栏：打开图标文件夹，右键图标，选「固定到任务栏」（没有就先点「显示更多选项」）。\n改了图标或名字，任务栏没跟着变的话，取消固定再固定一次。", "To put one on the taskbar: open the icon folder, right-click an icon and choose \"Pin to taskbar\" (try \"Show more options\" first if it's missing).\nIf a new icon or name doesn't show up there, unpin it and pin it again."), 13, "Sub"); how.LineHeight = 21; p.Children.Add(how);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 22) };
            row.Children.Add(Ui.Button(T("打开图标文件夹", "Open icon folder"), () => Process.Start("explorer.exe", "\"" + Store.TaskbarDir + "\""), true));
            var back = Ui.Button(T("找回移除的项目…", "Restore removed…"), () => CatOps.Restore(this), true); back.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(back);
            var fix = Ui.Button(T("修复白图标…", "Fix blank icons…"), App.Current.FixIcons, true); fix.ToolTip = T("任务栏或桌面上有图标变成白纸时用", "For when icons on the taskbar or desktop turn into blank pages"); fix.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(fix);
            p.Children.Add(row);

            var line = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 8) }; line.SetResourceReference(BackgroundProperty, "Line"); p.Children.Add(line);
            var vis = Native.DesktopIconsVisible;
            p.Children.Add(Row(T("隐藏桌面图标", "Hide desktop icons"), T("两块屏幕只留壁纸。文件原地不动，随时能切回来。", "Only the wallpaper stays. Your files don't move."), vis == false, on => { Native.ShowDesktopIcons(!on); return Native.DesktopIconsVisible == !on; }, vis != null));
            _tuck = (CheckBox)Row(T("运行中的软件收进文件夹", "Keep running apps in folders"), T("任务栏只留文件夹。用 Alt + Tab 切换，或双击带横条的图标。", "Switch with Alt + Tab, or double-click an icon with a bar."), App.Store.Tuck, App.Current.SetTuck, true); p.Children.Add(_tuck);
            p.Children.Add(Row(T("开机自动启动", "Start with Windows"), T("点图标时立刻弹出。不开的话，每次开机后第一次点会稍慢。", "Folders open instantly. When off, the first click after startup is slower."), AutoStart, on => { AutoStart = on; return AutoStart == on; }, true));

            p.Children.Add(ClearRow());
            p.Children.Add(AnimRow());
            p.Children.Add(SpeedRow());
            p.Children.Add(HotkeyRow());
            p.Children.Add(LangRow());

            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var quit = Ui.Button(T("退出软件", "Quit"), App.Current.Shutdown, true); quit.Margin = new Thickness(0, 0, 8, 0); foot.Children.Add(quit); foot.Children.Add(Ui.Button(T("完成", "Done"), Close, true));
            var ver = Ui.Text(T("版本 ", "Version ") + Ver, 12, "Sub"); ver.VerticalAlignment = VerticalAlignment.Center;
            _new.SetResourceReference(BackgroundProperty, "Accent"); _new.Foreground = Brushes.White; _new.Margin = new Thickness(12, 0, 0, 0);
            // 屏幕矮、缩放大时放不下：中间滚动，底下这排按钮始终看得见
            var bottom = new Grid { Margin = new Thickness(28, 0, 28, 24), Children = { new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0), Children = { ver, _new } }, foot } }; DockPanel.SetDock(bottom, Dock.Bottom);
            p.Margin = new Thickness(28, 24, 28, 0); MaxHeight = SystemParameters.WorkArea.Height - 12;
            Content = new DockPanel { Children = { bottom, new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false } } };
        }

        public void FillIcons()
        {
            if (_tuck != null) _tuck.IsChecked = App.Store.Tuck; _icons.Children.Clear(); _new.Visibility = Updater.Ready ? Visibility.Visible : Visibility.Collapsed;
            foreach (var c in App.Store.Cats)
            {
                var t = Ui.Text(c.Name, 12); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 6, 0, 0); t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap;
                var n = Ui.Text(L.Items(c.Items.Count), 11.5, "Sub"); n.HorizontalAlignment = HorizontalAlignment.Center;
                var img = new Image { Source = Ui.Ico(App.Store.IconPath(c), 80), Width = 40, Height = 40 }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                Button b = null; void Open() { var m = CatOps.Menu(this, c); m.PlacementTarget = b; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true; }
                b = Ui.Button(new StackPanel { Children = { img, t, n } }, Open); b.MouseRightButtonUp += (s, e) => { Open(); e.Handled = true; };
                b.Width = 74; b.Padding = new Thickness(2, 8, 2, 8); b.Margin = new Thickness(1); b.ToolTip = T("点一下管理这个分类", "Click to manage this category"); System.Windows.Automation.AutomationProperties.SetName(b, T("管理分类 ", "Manage ") + c.Name); _icons.Children.Add(b);
            }
            // 最后一格：新建分类
            var plus = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Child = Ui.Glyph("M8,1 L8,15 M1,8 L15,8") }; plus.SetResourceReference(BackgroundProperty, "Field");
            var mark = (FrameworkElement)plus.Child; mark.HorizontalAlignment = HorizontalAlignment.Center; mark.VerticalAlignment = VerticalAlignment.Center;
            var label = Ui.Text(T("新建", "New"), 12); label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new Thickness(0, 6, 0, 0);
            var blank = Ui.Text(" ", 11.5, "Sub");
            var add = Ui.Button(new StackPanel { Children = { plus, label, blank } }, () => CatOps.New(this));
            add.Width = 74; add.Padding = new Thickness(2, 8, 2, 8); add.Margin = new Thickness(1); add.ToolTip = T("新建分类", "New category"); System.Windows.Automation.AutomationProperties.SetName(add, T("新建分类", "New category")); _icons.Children.Add(add);
        }

        UIElement ClearRow() => Percent(T("毛玻璃浓度", "Glass density"), T("0% 完全透明，100% 不透。", "0% is fully clear, 100% is solid."), 0, 100, App.Store.Solid, v => { App.Store.Solid = v; App.Current.Preview(this, false); });
        UIElement SpeedRow()
        {
            var play = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(.25) }; play.Tick += (x, e) => { play.Stop(); App.Current.Preview(this, true); }; // 拖动时别每一格都重播，停一下再播
            return Percent(T("动画速度", "Animation speed"), T("对所有动画都一样，越大越快。", "Applies to all of them."), 50, 200, App.Store.Speed, v => { App.Store.Speed = v; play.Stop(); play.Start(); });
        }

        static UIElement Percent(string title, string sub, int min, int max, int now, Action<int> set)
        {
            var num = Ui.Text(now + "%", 13); num.Width = 40; num.TextAlignment = TextAlignment.Right; num.VerticalAlignment = VerticalAlignment.Center;
            var s = new Slider { Style = Ui.S("Bar"), Minimum = min, Maximum = max, Value = now, Width = 170, SmallChange = 5, LargeChange = 10, IsSnapToTickEnabled = true, TickFrequency = 5, VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(s, title);
            var save = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(.5) }; save.Tick += (x, e) => { save.Stop(); App.Store.Save(); };
            s.ValueChanged += (x, e) => { int v = (int)Math.Round(s.Value); num.Text = v + "%"; set(v); save.Stop(); save.Start(); };
            var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), Children = { s, num } }; DockPanel.SetDock(right, Dock.Right);
            return new DockPanel { Margin = new Thickness(0, 10, 0, 6), Children = { right, new StackPanel { Children = { Ui.Text(title, 14), Ui.Text(sub, 12, "Sub") } } } };
        }

        UIElement AnimRow()
        {
            string[] Cur() => Array.Find(Stage.Styles, x => x[0] == App.Store.Anim); var sub = Ui.Text(Stage.Note(Cur()), 12, "Sub");
            Button b = null; b = Ui.Button(Stage.Label(Cur()) + "  ▾", () =>
            {
                var m = new ContextMenu { FontFamily = Ui.Font, FontSize = 13, PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                foreach (var a in Stage.Styles) { var i = CatOps.Item(Stage.Label(a), () => { App.Store.Anim = a[0]; App.Store.Save(); b.Content = Stage.Label(a) + "  ▾"; sub.Text = Stage.Note(a); App.Current.Preview(this, true); }); i.IsChecked = a[0] == App.Store.Anim; m.Items.Add(i); }
                m.IsOpen = true;
            }, true);
            b.MinWidth = 130; b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(b, Dock.Right);
            return new DockPanel { Margin = new Thickness(0, 10, 0, 6), Children = { b, new StackPanel { Children = { Ui.Text(T("弹出动画", "Animation"), 14), sub } } } };
        }

        static string Ver { get { var v = typeof(App).Assembly.GetName().Version; return v.ToString(v.Build > 0 ? 3 : 2); } }

        // 两种语言都写上，看不懂当前语言也找得到
        UIElement LangRow()
        {
            Button b = null; b = Ui.Button((L.En ? "English" : "中文") + "  ▾", () =>
            {
                var m = new ContextMenu { FontFamily = Ui.Font, FontSize = 13, PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                foreach (var x in new[] { new[] { "zh", "中文" }, new[] { "en", "English" } }) { var i = CatOps.Item(x[1], () => Dispatcher.BeginInvoke(new Action(() => App.Current.SetLang(x[0])))); i.IsChecked = L.Code == x[0]; m.Items.Add(i); }
                m.IsOpen = true;
            }, true);
            b.MinWidth = 130; b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(b, Dock.Right);
            return new DockPanel { Margin = new Thickness(0, 10, 0, 6), Children = { b, new StackPanel { Children = { Ui.Text("语言 / Language", 14), Ui.Text(T("分类和软件的名字不会变。", "Category and app names stay as they are."), 12, "Sub") } } } };
        }

        // 点按钮后按下新的组合键；Esc 取消，Delete 停用
        UIElement HotkeyRow()
        {
            string idle = T("在哪都能按，弹出搜索框，打几个字回车就开。", "Works anywhere. Type a few letters and press Enter."); var sub = Ui.Text(idle, 12, "Sub"); bool wait = false;
            string Show() => App.Store.HotkeyText == "" ? T("未设置", "Not set") : App.Store.HotkeyText.Replace("+", " + ");
            Button b = null; b = Ui.Button(Show(), () => { wait = true; Hotkey.Set(""); b.Content = T("按下新的组合…", "Press new keys…"); sub.Text = T("要带上 Ctrl、Alt 或 Win。Esc 取消，Delete 停用。", "Include Ctrl, Alt or Win. Esc cancels, Delete turns it off."); }, true); b.MinWidth = 130; b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(b, Dock.Right);
            void End(string note) { wait = false; b.Content = Show(); sub.Text = note; }
            void Back(string note) { Hotkey.Set(App.Store.HotkeyText); End(note); }
            b.LostKeyboardFocus += (s, e) => { if (wait) Back(idle); };
            b.Unloaded += (s, e) => { if (wait) Back(idle); };
            b.PreviewKeyDown += (s, e) =>
            {
                if (!wait) return; e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key; var m = Keyboard.Modifiers; if (Hotkey.IsModifier(k)) return;
                if (m == ModifierKeys.None && k == Key.Escape) { Back(idle); return; }
                if (m == ModifierKeys.None && (k == Key.Delete || k == Key.Back)) { App.Store.HotkeyText = ""; App.Store.Save(); End(T("快捷键已停用。", "Shortcut turned off.")); return; }
                if ((m & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0) { sub.Text = T("要带上 Ctrl、Alt 或 Win，免得平时打字误触。", "Include Ctrl, Alt or Win so normal typing doesn't trigger it."); return; }
                string t = Hotkey.Text(m, k);
                if (!Hotkey.Set(t)) { sub.Text = t.Replace("+", " + ") + T(" 被别的软件占用了，换一组。", " is used by another app. Try something else."); return; }
                App.Store.HotkeyText = t; App.Store.Save(); End(idle);
            };
            return new DockPanel { Margin = new Thickness(0, 10, 0, 6), Children = { b, new StackPanel { Children = { Ui.Text(T("快捷键搜索", "Search shortcut"), 14), sub } } } };
        }

        static UIElement Row(string title, string sub, bool on, Func<bool, bool> set, bool enabled)
        {
            var c = new CheckBox { Style = Ui.S("Switch"), IsChecked = on, IsEnabled = enabled, Margin = new Thickness(0, 10, 0, 6), Content = new StackPanel { Children = { Ui.Text(title, 14), Ui.Text(sub, 12, "Sub") } } };
            c.Click += (s, e) => { bool want = c.IsChecked == true; try { if (!set(want)) c.IsChecked = !want; } catch (Exception x) { App.Log(x); c.IsChecked = !want; } };
            return c;
        }

        static bool AutoStart
        {
            get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("DeskFolder") != null; }
            set
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue("DeskFolder", "\"" + Assembly.GetExecutingAssembly().Location + "\" --background"); else k.DeleteValue("DeskFolder", false);
            }
        }
    }
}
