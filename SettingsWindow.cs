using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static DeskFolder.L;

namespace DeskFolder
{
    partial class SettingsWindow : Window
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        readonly WrapPanel _icons = new WrapPanel { Margin = new Thickness(-8, 16, 0, 12) };

        CheckBox _tuck;
        readonly Button _new = Ui.Button(T("更新到新版并重启", "Update and restart"), Updater.Apply, true);

        public SettingsWindow()
        {
            App.Current.ApplyTheme(); Ui.Base(this); Ui.DarkTitle(this);
            Title = L.AppName; Width = 564; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SetResourceReference(BackgroundProperty, "Page");
            Icon = Ui.Ico(Store.LogoPath, 32);

            FillIcons();
            PreviewKeyDown += (s,e) =>
            {
                if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox) && App.Store.CanUndo)
                { App.Current.Undo(); e.Handled = true; }
            };
            string[] names = { T("分类", "Categories"), T("外观", "Look"), T("操作", "Behavior"), T("Windows 小优化", "Tweaks"), T("维护", "Upkeep") }; Func<UIElement>[] make = { CatsPage, LookPage, UsePage, TweakPage, KeepPage };
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 16, 22, 4) }; var body = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Height = Math.Min(500, SystemParameters.WorkArea.Height - 190) };
            void Go(int n) { Tab = n; for (int k = 0; k < tabs.Children.Count; k++) { var b = (Button)tabs.Children[k]; if (k == n) b.SetResourceReference(BackgroundProperty, "Hover"); else b.Background = Brushes.Transparent; ((TextBlock)b.Content).FontWeight = k == n ? FontWeights.SemiBold : FontWeights.Normal; } body.Content = _pages[n] = _pages[n] ?? new Border { Padding = new Thickness(28, 10, 28, 8), Child = make[n]() }; body.ScrollToTop(); }
            for (int k = 0; k < names.Length; k++) { int n = k; var b = Ui.Button(Ui.Text(names[k], 14), () => Go(n)); b.Padding = new Thickness(14, 7, 14, 7); b.Margin = new Thickness(0, 0, 4, 0); tabs.Children.Add(b); }

            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var quit = Ui.Button(T("退出软件", "Quit"), App.Current.Shutdown, true); quit.Margin = new Thickness(0, 0, 8, 0); foot.Children.Add(quit); foot.Children.Add(Ui.Button(T("完成", "Done"), Close, true));
            var ver = Ui.Text(T("版本 ", "Version ") + Online.Short(Online.Now), 12, "Sub"); ver.VerticalAlignment = VerticalAlignment.Center;
            _new.SetResourceReference(BackgroundProperty, "Accent"); _new.Foreground = Brushes.White; _new.Margin = new Thickness(12, 0, 0, 0);
            var bottom = new Grid { Margin = new Thickness(28, 0, 28, 20), Children = { new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0), Children = { ver, _new } }, foot } }; DockPanel.SetDock(bottom, Dock.Bottom); DockPanel.SetDock(tabs, Dock.Top);
            Content = new DockPanel { Children = { tabs, bottom, body } }; Go(Tab);
        }

        static int Tab; readonly UIElement[] _pages = new UIElement[5]; // 换语言会重开窗口，记住停在哪一页

        static StackPanel Page(params UIElement[] l) { var p = new StackPanel(); foreach (var x in l) p.Children.Add(x); return p; }
        static UIElement Line() { var b = new Border { Height = 1, Margin = new Thickness(0, 10, 0, 6) }; b.SetResourceReference(BackgroundProperty, "Line"); return b; }
        static StackPanel Buttons(params Button[] l) { var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 6) }; foreach (var b in l) { b.Margin = new Thickness(0, 0, 8, 0); p.Children.Add(b); } return p; }
        /// 左边标题和说明，右边一个控件
        static DockPanel Side(string title, UIElement sub, FrameworkElement right) { right.VerticalAlignment = VerticalAlignment.Center; right.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(right, Dock.Right); return new DockPanel { Margin = new Thickness(0, 10, 0, 6), Children = { right, new StackPanel { Children = { Ui.Text(title, 14), sub } } } }; }

        UIElement CatsPage()
        {
            var lead = Ui.Text(T("点图标可以换图案、改名、设自动归类、调顺序或删除。", "Click an icon to restyle, rename, set auto-sort rules, reorder or delete it."), 13, "Sub");
            var how = Ui.Text(T("放上任务栏：打开图标文件夹，右键「" + L.AppName + "」，选「固定到任务栏」（没有就先点「显示更多选项」）。这一个按钮能打开全部分类；想让某个分类单独占一个图标，就把它也固定上去。", "To put it on the taskbar: open the icon folder, right-click \"" + L.AppName + "\" and choose \"Pin to taskbar\" (try \"Show more options\" first if it's missing). That one button opens every category. You can pin single categories too."), 13, "Sub"); how.LineHeight = 21;
            return Page(HubRow(), Line(), lead, _icons, how, Buttons(Ui.Button(T("打开图标文件夹", "Open icon folder"), () => Process.Start("explorer.exe", "\"" + Store.TaskbarDir + "\""), true), Ui.Button(T("找回移除的项目…", "Restore removed…"), () => CatOps.Restore(this), true)), Line(), _modes);
        }

        UIElement LookPage()
        {
            var cards = new WrapPanel { Margin = new Thickness(-4, 8, -8, 4) };
            void Fill()
            {
                cards.Children.Clear();
                foreach (var st in Glyph.Styles)
                {
                    var pics = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                    foreach (var c in App.Store.Cats.Where(c => c.Look != "file").Take(3)) { var img = new Image { Source = Glyph.Render(Glyph.LookOf(c), c.Name, 72, st[0]), Width = 34, Height = 34, Margin = new Thickness(3, 0, 3, 0) }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); pics.Children.Add(img); }
                    var t = Ui.Text(st[L.En ? 2 : 1], 12, st[0] == App.Store.Style ? "Text" : "Sub", st[0] == App.Store.Style); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 6, 0, 0);
                    var b = Ui.Button(new StackPanel { Children = { pics, t } }, () => { if (App.Store.Style == st[0]) return; Mouse.OverrideCursor = Cursors.Wait; try { App.Store.SetStyle(st[0]); App.Current.Changed(); Fill(); } finally { Mouse.OverrideCursor = null; } });
                    b.Width = 148; b.Padding = new Thickness(4, 12, 4, 9); b.Margin = new Thickness(4); if (st[0] == App.Store.Style) { b.SetResourceReference(BackgroundProperty, "Pick"); b.SetResourceReference(BorderBrushProperty, "PickLine"); } else b.SetResourceReference(BackgroundProperty, "Field");
                    System.Windows.Automation.AutomationProperties.SetName(b, T("图标风格 ", "Icon style ") + st[L.En ? 2 : 1]); cards.Children.Add(b);
                }
            }
            Fill(); return Page(Ui.Text(T("分类图标的风格", "Category icon style"), 14), Ui.Text(T("一换全换，任务栏上固定的也会跟着变。", "Changes every category at once, including pinned ones."), 12, "Sub"), cards, Line(), SizeRow(), RowsRow(), ThemeRow(), GapRow(), Option(T("隐藏图标名称", "Hide labels"), T("悬停仍可查看名称。", "Hover to see names."), App.Store.NoLabels, x => App.Store.NoLabels = x), Option(T("极简模式", "Minimal mode"), T("隐藏分类标题和图钉。", "Hide the title and pin."), App.Store.Minimal, x => App.Store.Minimal = x), ClearRow(), AnimRow(), SpeedRow());
        }

        UIElement SizeRow()
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; var all = new[] { new[] { "s", T("小", "S") }, new[] { "m", T("中", "M") }, new[] { "l", T("大", "L") } };
            void Mark() { for (int k = 0; k < 3; k++) ((Button)p.Children[k]).SetResourceReference(BackgroundProperty, all[k][0] == App.Store.Size ? "Pick" : "Field"); }
            foreach (var x in all) { var b = Ui.Button(x[1], () => { App.Store.Size = x[0]; App.Store.Save(); Mark(); App.Current.PreviewSize(this); }, true); b.MinWidth = 44; b.Margin = new Thickness(p.Children.Count == 0 ? 0 : 4, 0, 0, 0); p.Children.Add(b); }
            Mark(); return Side(T("图标大小", "Icon size"), Ui.Text(T("分类窗口里软件图标的大小。", "Size of app icons in the category window."), 12, "Sub"), p);
        }

        UIElement UsePage()
        {
            var vis = Native.DesktopIconsVisible;
            _tuck = (CheckBox)Row(T("运行中的软件收进文件夹", "Keep running apps in folders"), T("任务栏只留文件夹。用 Alt + Tab 切换，或双击带横条的图标。", "Switch with Alt + Tab, or double-click an icon with a bar."), App.Store.Tuck, App.Current.SetTuck, true);
            string keys = T("Ctrl + Alt + 1 打开第一个分类，2 打开第二个，一直到 9。", "Ctrl + Alt + 1 opens the first category, 2 the second, up to 9."); var note = Ui.Text(keys, 12, "Sub");
            var num = (CheckBox)Row(T("分类快捷键", "Category shortcuts"), note, App.Store.Keys, on => { App.Store.Keys = on; App.Store.Save(); string bad = Hotkey.Numbers(on); note.Text = bad == "" ? keys : T("数字 " + bad + " 被别的软件占用了，其余的可以用。", "Another app is using " + bad + ". The rest work."); return true; }, true);
            return Page(Row(T("隐藏桌面图标", "Hide desktop icons"), T("桌面只留壁纸。文件原地不动，随时能切回来。", "Only the wallpaper stays. Your files don't move."), vis == false, on => { Native.ShowDesktopIcons(!on); return Native.DesktopIconsVisible == !on; }, vis != null), _tuck, ExceptionsRow(),
                Option(T("单击启动", "Single-click to open"), T("按住 Ctrl 或 Shift 仍可多选。", "Use Ctrl or Shift to select multiple items."), App.Store.Single, x => App.Store.Single = x),
                Option(T("滚轮切换分类", "Wheel to switch folders"), T("有滚动条时，请在标题栏滚动。", "Use the header when the list scrolls."), App.Store.Wheel, x => App.Store.Wheel = x),
                Option(T("鼠标移上去就切换分类", "Switch categories on hover"), T("用于总按钮打开的窗口。关掉后要点一下才切换。", "For the all-in-one window. When off, click to switch."), App.Store.Glide, x => App.Store.Glide = x),
                Row(T("开机自动启动", "Start with Windows"), T("点图标时立刻弹出。不开的话，每次开机后第一次点会稍慢。", "Folders open instantly. When off, the first click after startup is slower."), AutoStart, on => { AutoStart = on; return AutoStart == on; }, true), Line(), HotkeyRow(), num, LangRow());
        }

        UIElement TweakPage()
        {
            bool external = Tweaks.ExternalTemplate;
            var lead = Ui.Text(T("系统显示设置会保留修改前的值。已确认的文件改名不会自动撤销。", "Previous settings are preserved. Confirmed file renames are not undone."), 13, "Sub"); lead.Margin = new Thickness(0, 0, 0, 8);
            bool other = Tweaks.ArrowGoneAnotherWay;
            Func<bool, bool> Set(string id) => on => { if (!Tweaks.Hide(id, on)) return false; Dispatcher.BeginInvoke(new Action(App.Current.ApplyIcons)); return true; };
            return Page(lead,
                Row(T("去掉快捷方式的小箭头", "Hide shortcut arrows"), other ? T("已经用别的方法去掉了。", "Already removed another way.") : T("图标左下角的箭头。Windows 会问一次管理员权限。", "The arrow at the bottom left of icons. Windows asks for permission once."), other || Tweaks.Hidden(Tweaks.Arrow), Set(Tweaks.Arrow), !other),
                Row(T("去掉小盾牌", "Hide the shield badge"), T("图标右下角的盾牌。只去掉图案，软件要权限时照样会问你。", "The shield at the bottom right. Apps still ask for permission as usual."), Tweaks.Hidden(Tweaks.Shield), Set(Tweaks.Shield), true),
                Row(T("去掉「- 快捷方式」后缀", "Drop the \"- Shortcut\" suffix"), external ? T("检测到已有模板，未接管此项。", "An existing template controls this setting.") : T("新建的快捷方式只用原名。桌面上已有的，打开时会问你要不要一起改。", "New shortcuts keep the plain name. You can rename existing ones too."), Tweaks.Plain, on => { Tweaks.Plain = on; if (on) Dispatcher.BeginInvoke(new Action(CleanNames)); return Tweaks.Plain == on; }, !external));
        }

        /// 只有这里会动桌面上的文件名，而且先列出来、点了确定才改
        void CleanNames()
        {
            var l = Tweaks.Tailed(); if (l.Count == 0) return; string some = string.Join("\n", l.Take(8).Select(p => "· " + System.IO.Path.GetFileNameWithoutExtension(p.Key) + "  →  " + System.IO.Path.GetFileNameWithoutExtension(p.Value))) + (l.Count > 8 ? "\n· …" : "");
            if (MessageBox.Show(this, T("桌面上有 " + l.Count + " 个快捷方式的名字带后缀，要一起改掉吗？\n\n", "Rename " + L.Items(l.Count) + " on your desktop too?\n\n") + some, L.AppName, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            int bad = Tweaks.Rename(l); App.Current.Resync(); if (bad > 0) MessageBox.Show(this, T("有 " + bad + " 个没改成，可能是所有用户共用的，要管理员权限才能改名。", bad + " couldn't be renamed. They may be shared by all users, which needs administrator rights."), L.AppName);
        }

        UIElement KeepPage()
        {
            string idle = T("每天看一次 GitHub 发布页，不上传任何东西。", "Looks at the GitHub release page once a day. Nothing is uploaded."); var note = Ui.Text(idle, 12, "Sub");
            var auto = Row(T("自动检查更新", "Check for updates"), note, App.Store.Check, on => { App.Store.Check = on; App.Store.Save(); return true; }, true);
            Button now = null; now = Ui.Button(T("现在检查", "Check now"), async () => { now.IsEnabled = false; note.Text = T("正在检查…", "Checking…"); int n = await Online.Check(); now.IsEnabled = true; note.Text = n == 1 ? T("有新版 " + Online.NewVersion + "，点左下角的蓝色按钮更新。", "Version " + Online.NewVersion + " is out. Click the blue button below.") : n == 0 ? T("已经是最新版。", "You're up to date.") : n == -1 ? T("看不到发布页，仓库可能不是公开的。", "Can't see the release page. The repository may not be public.") : T("连不上 GitHub，检查一下网络。", "Couldn't reach GitHub. Check your connection."); FillIcons(); }, true);
            var b1 = Ui.Text(T("分类、规则、图标和设置存成一个文件，换电脑时导入。", "Saves categories, rules, icons and settings to one file."), 12, "Sub"); var b2 = Ui.Text(T("任务栏或桌面上有图标变成白纸时用。", "For when taskbar or desktop icons turn into blank pages."), 12, "Sub"); var b3 = Ui.Text(T("分类怎么来的、怎么固定到任务栏。", "How categories work and how to pin them."), 12, "Sub");
            var two = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Button(T("备份…", "Back up…"), SaveBackup, true), Ui.Button(T("恢复…", "Restore…"), LoadBackup, true) } }; ((Button)two.Children[1]).Margin = new Thickness(6, 0, 0, 0);
            return Page(auto, Buttons(now, Ui.Button(T("打开 GitHub 页面", "Open GitHub page"), () => Process.Start(new ProcessStartInfo(Online.Page) { UseShellExecute = true }), true)), Line(),
                Side(T("检查失效项目", "Check broken links"), Ui.Text(T("检查路径并手动重新定位，不改动原件。", "Relink missing items without changing originals."),12,"Sub"),
                    Ui.Button(T("检查…","Scan…"), ScanLinks, true)), Side(T("备份和恢复", "Backup"), b1, two), Side(T("修复白图标", "Fix blank icons"), b2, Ui.Button(T("修复…", "Fix…"), App.Current.FixIcons, true)), Side(T("使用引导", "Quick guide"), b3, Ui.Button(T("再看一遍", "Show again"), App.Current.ShowGuide, true)));
        }

        void SaveBackup()
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = T("备份到", "Back up to"), FileName = "DeskFolder " + DateTime.Now.ToString("yyyy-MM-dd") + Backup.Ext, Filter = T("DeskFolder 备份", "DeskFolder backup") + "|*" + Backup.Ext, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            if (d.ShowDialog(this) != true) return;
            try { Backup.Save(d.FileName); MessageBox.Show(this, T("备份好了。\n", "Backup saved.\n") + d.FileName, L.AppName); } catch (Exception e) { App.Log(e); MessageBox.Show(this, T("备份没成功。\n", "The backup didn't work.\n") + e.Message, L.AppName); }
        }
        void LoadBackup()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("选一个备份", "Choose a backup"), Filter = T("DeskFolder 备份", "DeskFolder backup") + "|*" + Backup.Ext }; if (d.ShowDialog(this) != true) return;
            if (MessageBox.Show(this, T("恢复后，现在的分类和设置会被备份里的替换掉，软件会重启。\n现在这份会留在 data.old 文件夹里，以防万一。", "Your current categories and settings will be replaced by the ones in the backup, and the app will restart.\nThe current ones are kept in the data.old folder, just in case."), L.AppName, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            try { if (!Backup.Stage(d.FileName)) { MessageBox.Show(this, T("这个文件不是能用的备份，什么都没改。", "That file isn't a usable backup. Nothing was changed."), L.AppName); return; } Updater.Restart = true; App.Current.Shutdown(); }
            catch (Exception e) { App.Log(e); MessageBox.Show(this, e.Message, L.AppName); }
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
            add.Width = 74; add.Padding = new Thickness(2, 8, 2, 8); add.Margin = new Thickness(1); add.ToolTip = T("新建分类", "New category"); System.Windows.Automation.AutomationProperties.SetName(add, T("新建分类", "New category")); _icons.Children.Add(add); FillModes();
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

        internal static UIElement Row(string title, string sub, bool on, Func<bool, bool> set, bool enabled) => Row(title, Ui.Text(sub, 12, "Sub"), on, set, enabled);
        static UIElement Row(string title, TextBlock sub, bool on, Func<bool, bool> set, bool enabled)
        {
            var c = new CheckBox { Style = Ui.S("Switch"), IsChecked = on, IsEnabled = enabled, Margin = new Thickness(0, 10, 0, 6), Content = new StackPanel { Children = { Ui.Text(title, 14), sub } } };
            c.Click += (s, e) => { bool want = c.IsChecked == true; try { if (!set(want)) c.IsChecked = !want; } catch (Exception x) { App.Log(x); c.IsChecked = !want; } };
            return c;
        }

        internal static bool AutoStart
        {
            get
            {
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("DeskFolder") != null; }
                catch (System.Security.SecurityException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
            set
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue("DeskFolder", "\"" + Assembly.GetExecutingAssembly().Location + "\" --background"); else k.DeleteValue("DeskFolder", false);
            }
        }
    }
}
