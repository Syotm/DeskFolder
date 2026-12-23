using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static DeskFolder.L;

namespace DeskFolder
{
    /// 选图标：上面选颜色，下面选图案。Look 是结果；选了自己的图片时 Picture 不为空
    class IconPicker : Window
    {
        public string Look; public BitmapSource Picture; readonly string _name; string _id, _color; readonly WrapPanel _grid = new WrapPanel(), _dots = new WrapPanel(); readonly Image _big = new Image { Width = 64, Height = 64 }, _small = new Image { Width = 24, Height = 24 }; readonly TextBox _hex = new TextBox { Style = Ui.S("Input"), Width = 104, Padding = new Thickness(30, 6, 8, 6), MaxLength = 9 }; readonly Ellipse _chip = new Ellipse { Width = 14, Height = 14, Margin = new Thickness(9, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }; readonly TextBlock _hint = Ui.Text("", 12, "Sub"); bool _mute;
       

        IconPicker(string name, string look)
        {
            _name = name; var a = look.Split('|'); _id = a[0]; _color = a.Length > 1 ? a[1] : "灰";
            Ui.Base(this); Ui.DarkTitle(this); Title = T("选图标", "Choose an icon"); Width = 612; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen; SetResourceReference(BackgroundProperty, "Page");

            var title = Ui.Text(name, 18, "Text", true); var sub = Ui.Text(T("右边小图是任务栏上的实际大小", "The small one on the right is its real taskbar size"), 12, "Sub"); _small.Margin = new Thickness(0, 0, 8, 0); _small.VerticalAlignment = VerticalAlignment.Center;
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), Children = { title, sub } }; DockPanel.SetDock(_big, Dock.Left); DockPanel.SetDock(_small, Dock.Right);
            var head = new DockPanel { Children = { _big, _small, texts } };
            _dots.Margin = new Thickness(-4, 14, -8, 6); _hint.VerticalAlignment = VerticalAlignment.Center; _hint.Margin = new Thickness(10, 0, 0, 0); _hex.ToolTip = T("填色号，比如 #07C160", "Type a hex code, like #07C160");
            System.Windows.Automation.AutomationProperties.SetName(_hex, T("色号", "Hex code"));
            _hex.TextChanged += (s, e) => { if (_mute) return; var h = Glyph.Hex(_hex.Text); if (h == null) { _hint.Text = T("色号是 # 加 6 位，比如 #07C160", "A hex code is # plus 6 digits, like #07C160"); return; } _hint.Text = T("自选颜色", "Custom color"); _color = h; Recolor(); };
            _hex.GotKeyboardFocus += (s, e) => _hex.Dispatcher.BeginInvoke(new Action(_hex.SelectAll));
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12), Children = { new Grid { Children = { _hex, _chip } }, _hint } };
            var scroll = new ScrollViewer { Height = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _grid, Margin = new Thickness(-6, 0, -10, 0) };
            var own = Ui.Button(T("用自己的图片…", "Use my own image…"), PickFile, true); DockPanel.SetDock(own, Dock.Left);
            var no = Ui.Button(T("取消", "Cancel"), Close, true); no.IsCancel = true; no.Margin = new Thickness(0, 0, 8, 0);
            var ok = Ui.Button(T("使用", "Use"), () => { Look = _id + "|" + _color; DialogResult = true; }, true); ok.IsDefault = true; ok.SetResourceReference(BackgroundProperty, "Accent"); ok.Foreground = Brushes.White;
            var foot = new DockPanel { Margin = new Thickness(0, 14, 0, 0), Children = { own, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { no, ok } } } };
            Content = new StackPanel { Margin = new Thickness(24, 20, 24, 20), Children = { head, _dots, line, scroll, foot } };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && !no.IsKeyboardFocused && !own.IsKeyboardFocused) { Look = _id + "|" + _color; DialogResult = true; e.Handled = true; } }; // 点过图案后直接回车也能确定
            Fill();
            Loaded += (s, e) => { Activate(); (_grid.Children.Cast<Button>().FirstOrDefault(b => (string)b.Tag == _id))?.BringIntoView(); };
        }

        public static IconPicker Ask(string name, string look) { var p = new IconPicker(name, look); return p.ShowDialog() == true ? p : null; }

        void Fill()
        {
            Dots(); Code(); Tile(Glyph.Letter, L.Name("首字"));
            foreach (var g in Glyph.All) Tile(g.Id, L.Name(g.Name));
            Preview();
        }

        /// 色板，后面接着别的分类正在用的自选颜色，方便配成一套
        void Dots()
        {
            _dots.Children.Clear();
            var mine = App.Store.Cats.Select(c => c.Look?.Split('|').ElementAtOrDefault(1)).Where(c => c != null && c.StartsWith("#")).Distinct();
            foreach (var c in Glyph.Shown.Concat(mine))
            {
                var b = Ui.Button(new Ellipse { Width = 22, Height = 22, Fill = new LinearGradientBrush(Glyph.C(c, 0), Glyph.C(c, 1), 90) }, () => { _color = c; Code(); Recolor(); }); b.Padding = new Thickness(5); b.Margin = new Thickness(0, 0, 5, 4); b.Tag = c; b.ToolTip = c.StartsWith("#") ? c : L.Name(c) + "  " + Glyph.HexOf(c); Mark(b, c == _color);
                System.Windows.Automation.AutomationProperties.SetName(b, T("颜色 ", "Color ") + L.Name(c)); _dots.Children.Add(b);
            }
        }

        void Code() { _mute = true; _hex.Text = Glyph.HexOf(_color); _mute = false; _hint.Text = _color.StartsWith("#") ? T("自选颜色", "Custom color") : L.Name(_color); }

        /// 只换颜色，不重建整页，打字时才跟手
        void Recolor()
        {
            foreach (Button b in _dots.Children) Mark(b, (string)b.Tag == _color);
            foreach (Button b in _grid.Children) ((Image)((Panel)b.Content).Children[0]).Source = Glyph.Render((string)b.Tag + "|" + _color, _name, 88);
            Preview();
        }

        void Tile(string id, string label)
        {
            var img = new Image { Source = Glyph.Render(id + "|" + _color, _name, 88), Width = 44, Height = 44 }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            var t = Ui.Text(label, 11.5, "Sub"); t.HorizontalAlignment = HorizontalAlignment.Center;
            Button b = null; b = Ui.Button(new StackPanel { Children = { img, t } }, () => { _id = id; foreach (Button x in _grid.Children) Mark(x, x == b); Preview(); });
            b.Tag = id; b.Width = 76; b.Padding = new Thickness(2, 6, 2, 6); b.Margin = new Thickness(1); Mark(b, id == _id);
            b.MouseDoubleClick += (s, e) => { Look = _id + "|" + _color; DialogResult = true; };
            System.Windows.Automation.AutomationProperties.SetName(b, label); _grid.Children.Add(b);
        }

        static void Mark(Button b, bool on) { if (on) b.SetResourceReference(BackgroundProperty, "Hover"); else b.Background = Brushes.Transparent; }
        void Preview() { _chip.Fill = new SolidColorBrush(Glyph.C(_color, 0)); _big.Source = Glyph.Render(_id + "|" + _color, _name, 128); _small.Source = Glyph.Render(_id + "|" + _color, _name, 24); }

        void PickFile()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("选一张图片", "Choose an image"), Filter = T("图片", "Images") + "|*.png;*.ico;*.jpg;*.jpeg;*.bmp" };
            if (d.ShowDialog(this) != true) return;
            Picture = Ui.Ico(d.FileName, 256);
            if (Picture == null) { MessageBox.Show(this, T("这张图片打不开，换一张试试。", "Couldn't open that image. Try another one."), L.AppName); return; }
            DialogResult = true;
        }
    }
}
