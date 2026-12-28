using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static DeskFolder.L;

namespace DeskFolder
{
    /// 第一次打开时的引导，三页：分好了什么、怎么固定到任务栏、几个开关
    class GuideWindow : Window
    {
        readonly ContentControl _body = new ContentControl { Focusable = false }; readonly StackPanel _dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly Button _back, _next; int _at;

        public GuideWindow()
        {
            App.Current.ApplyTheme(); Ui.Base(this); Ui.DarkTitle(this); Title = L.AppName; Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; SetResourceReference(BackgroundProperty, "Page"); Icon = Ui.Ico(Store.LogoPath, 32);
            _back = Ui.Button(T("上一步", "Back"), () => Go(_at - 1), true); _back.Margin = new Thickness(0, 0, 8, 0); _next = Ui.Button("", () => { if (_at < 2) Go(_at + 1); else Close(); }, true); _next.SetResourceReference(BackgroundProperty, "Accent"); _next.Foreground = Brushes.White; _next.IsDefault = true; _next.MinWidth = 90;
            var foot = new Grid { Margin = new Thickness(0, 20, 0, 0), Children = { _dots, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { _back, _next } } } };
            Content = new StackPanel { Margin = new Thickness(32, 28, 32, 26), Children = { new Border { Height = 340, Child = _body }, foot } }; Go(0);
        }

        void Go(int n)
        {
            _at = n; _back.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible; _next.Content = n < 2 ? T("下一步", "Next") : T("开始用", "Start"); _body.Content = n == 0 ? Sorted() : n == 1 ? Pin() : Switches();
            _dots.Children.Clear(); for (int i = 0; i < 3; i++) { var e = new Border { Width = i == n ? 20 : 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(0, 0, 6, 0) }; e.SetResourceReference(Border.BackgroundProperty, i == n ? "Accent" : "Field"); _dots.Children.Add(e); }
        }

        static StackPanel Head(string title, string text) { var t = Ui.Text(text, 14, "Sub"); t.LineHeight = 23; t.Margin = new Thickness(0, 8, 0, 18); return new StackPanel { Children = { Ui.Text(title, 21, "Text", true), t } }; }

        UIElement Sorted()
        {
            int n = App.Store.Cats.Sum(c => c.Items.Count); var p = Head(T("桌面已经分好类了", "Your desktop is sorted"), T("桌面上的 " + n + " 样东西，按名字放进了下面这些分类。原来的文件一个都没动，不满意随时能调。", "The " + L.Items(n) + " on your desktop went into these categories by name. The original files haven't moved, and you can change anything later."));
            var w = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            foreach (var c in App.Store.Cats.Take(10))
            {
                var i = new Image { Source = Ui.Ico(App.Store.IconPath(c), 128), Width = 64, Height = 64 }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); var a = Ui.Text(c.Name, 13); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 8, 0, 0); var b = Ui.Text(L.Items(c.Items.Count), 12, "Sub"); b.HorizontalAlignment = HorizontalAlignment.Center;
                w.Children.Add(new StackPanel { Width = 96, Margin = new Thickness(0, 0, 0, 12), Children = { i, a, b } });
            }
            p.Children.Add(w); return p;
        }

        UIElement Pin()
        {
            var p = Head(T("放到任务栏上", "Put them on the taskbar"), T("Windows 不让软件自己固定图标，这一步得你来点，只要做一次。", "Windows doesn't let apps pin their own icons, so this part is up to you. You only do it once."));
            void Step(int n, UIElement x) { var c = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 12, 0) }; c.SetResourceReference(Border.BackgroundProperty, "Field"); var t = Ui.Text(n.ToString(), 12.5, "Text", true); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; c.Child = t; DockPanel.SetDock(c, Dock.Left); p.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 16), Children = { c, x } }); }
            var open = Ui.Button(T("打开图标文件夹", "Open icon folder"), () => Process.Start("explorer.exe", "\"" + Store.TaskbarDir + "\""), true); open.HorizontalAlignment = HorizontalAlignment.Left; Step(1, open);
            UIElement Line(string s) { var t = Ui.Text(s, 14); t.LineHeight = 22; t.VerticalAlignment = VerticalAlignment.Center; return t; }
            Step(2, Line(T("右键「" + L.AppName + "」，选「固定到任务栏」。看不到的话，先点「显示更多选项」。", "Right-click \"" + L.AppName + "\" and choose \"Pin to taskbar\". If it isn't there, click \"Show more options\" first.")));
            Step(3, Line(T("点一下这个按钮，所有分类就弹出来。想让某个分类单独占一个图标，也可以把它固定上去。", "Click that button and all your categories pop up. You can pin single categories as well if you like.")));
            return p;
        }

        UIElement Switches()
        {
            var p = Head(T("要不要再清爽一点", "Want it even cleaner?"), T("这两个开关以后都能在设置里改。", "You can change these in Settings anytime.")); var vis = Native.DesktopIconsVisible;
            p.Children.Add(SettingsWindow.Row(T("隐藏桌面图标", "Hide desktop icons"), T("桌面只留壁纸。文件原地不动，随时能切回来。", "Only the wallpaper stays. Your files don't move."), vis == false, on => { Native.ShowDesktopIcons(!on); return Native.DesktopIconsVisible == !on; }, vis != null));
            p.Children.Add(SettingsWindow.Row(T("开机自动启动", "Start with Windows"), T("点图标时立刻弹出。不开的话，每次开机后第一次点会稍慢。", "Folders open instantly. When off, the first click after startup is slower."), SettingsWindow.AutoStart, on => { SettingsWindow.AutoStart = on; return SettingsWindow.AutoStart == on; }, true));
            var tip = Ui.Text(T("小提示：随时按 Ctrl + Alt + F，打几个字就能找到电脑上的任何软件。", "Tip: press Ctrl + Alt + F anytime and type a few letters to find any app on this PC."), 13, "Sub"); tip.LineHeight = 21; tip.Margin = new Thickness(0, 22, 0, 0); p.Children.Add(tip); return p;
        }
    }
}
