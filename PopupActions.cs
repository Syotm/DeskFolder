using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using static DeskFolder.L;

namespace DeskFolder
{
    partial class PopupWindow
    {
        readonly DispatcherTimer _typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(85) };
        readonly Dictionary<Item, ListBoxItem> _results = new Dictionary<Item, ListBoxItem>();
        readonly ScrollViewer _targets = new ScrollViewer { Visibility = Visibility.Collapsed, Height = 40,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };

        void ScheduleSearch()
        {
            _typing.Stop();
            if (_search.Text.Length == 0) Fill();
            else _typing.Start();
        }
        void WireActions()
        {
            _targets.PreviewDragOver += (s,e) =>
            {
                double x = e.GetPosition(_targets).X;
                if (x < 26) _targets.LineLeft();
                if (x > _targets.ActualWidth-26) _targets.LineRight();
            };
            _typing.Tick += (s,e) => Fill();
            PreviewMouseWheel += (s,e) =>
            {
                bool tabs = _hub && _bar.IsMouseOver; if (!App.Store.Wheel && !tabs || _cat == Everywhere || _busy || _search.Text.Length > 0 || Multi) return;
                // A scrollable list keeps its wheel. The header always switches.
                if (!tabs && !_head.IsMouseOver && _list.Items.Count > Math.Max(1,(int)(_list.ActualHeight/High)) * Math.Max(1,(int)(_list.ActualWidth/Tile))) return;
                var cats = App.Store.Cats;
                int at = cats.IndexOf(_cat);
                if (at < 0 || cats.Count < 2) return;
                if (_hub) { Step(e.Delta > 0 ? -1 : 1); e.Handled = true; return; }
                _cat = cats[(at + (e.Delta > 0 ? -1 : 1) + cats.Count) % cats.Count];
                Refresh();
                e.Handled = true;
            };
        }

        void ShowTargets()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var c in App.Store.Cats.Where(c => c != _cat))
            {
                var img = new Image { Width = 19, Height = 19, Source = Ui.Ico(App.Store.IconPath(c), 32), Margin = new Thickness(0,0,4,0) };
                var b = new Border { CornerRadius = new CornerRadius(5), Background = Brushes.Transparent,
                    Padding = new Thickness(6,1,6,1), AllowDrop = true,
                    Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { img, Ui.Text(c.Name,12) } } };
                b.DragEnter += (s,e) => b.SetResourceReference(BackgroundProperty, "Pick");
                b.DragLeave += (s,e) => b.Background = Brushes.Transparent;
                b.Drop += (s,e) =>
                {
                    e.Handled = true;
                    if (!(e.Data.GetData(typeof(Item)) is Item item)) return;
                    var picked = Picked;
                    App.Store.MoveTo(picked.Contains(item) ? picked : new List<Item> { item }, c);
                    App.Current.Changed();
                };
                row.Children.Add(b);
            }
            if (row.Children.Count == 0) return;
            _targets.Content = row;
            _head.Visibility = Visibility.Collapsed;
            _targets.Visibility = Visibility.Visible;
        }

        internal void Undo()
        {
            if (!App.Store.Undo()) return;
            _cat = App.Store.Find(_cat?.Id) ?? (_cat == Everywhere ? Everywhere : App.Store.Fallback);
            App.Store.WriteTaskbarLinks();
            Running.Forget(); App.Current.Changed();
        }

        bool LayoutDialog(Category c)
        {
            string screen = Store.Display(_at), id = _hub ? "hub" : c.Id;
            var cur = App.Store.Layout(id,screen);
            var w = CatOps.Dialog(this, T("此屏幕的布局", "Layout on this display"), 390);
            var body = new StackPanel { Margin = new Thickness(20) };
            body.Children.Add(Ui.Text((_hub ? T("全部分类", "All categories") : c.Name) + "   ·   " + screen, 13, "Sub"));
            ComboBox Choice(string caption, int value, int min, int max)
            {
                var a = new ComboBox { Margin = new Thickness(0,5,0,6) };
                a.Items.Add(T("自动", "Auto"));
                for (int k=min;k<=max;k++) a.Items.Add(k);
                a.SelectedIndex = value == 0 ? 0 : value-min+1;
                var label = Ui.Text(caption); label.Margin = new Thickness(0,12,0,0);
                body.Children.Add(label); body.Children.Add(a);
                return a;
            }
            var cols = Choice(T("每行图标数","Icons per row"), cur.cols,3,12);
            var rows = Choice(T("可见行数","Visible rows"), cur.rows,1,10);
            body.Children.Add(CatOps.Buttons(w,T("保存","Save"),() =>
            {
                App.Store.SetLayout(id,screen,cols.SelectedItem as int? ?? 0,rows.SelectedItem as int? ?? 0);
                w.Close(); Refresh();
            }));
            w.Content = body; w.ShowDialog(); return true;
        }

        MenuItem WorkspaceMenu()
        {
            var menu = M(T("工作空间", "Workspaces"), null);
            foreach (var m in App.Store.Modes)
            {
                string name = (string)m.Attribute("name");
                var b = M(name, () => { HideNow(); App.Current.UseMode(m); });
                b.IsChecked = name == App.Store.Active;
                menu.Items.Add(b);
            }
            menu.Items.Add(M(T("保存当前布局…", "Save current layout…"), () => Busy(() => CatOps.SaveMode(this))));
            return menu;
        }

        void ListMenu(object s, MouseButtonEventArgs e)
        {
            if (At(e.OriginalSource) != null) return;
            var menu = MoreMenu(); menu.PlacementTarget = _list; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; menu.IsOpen = true; e.Handled = true;
        }

        void Contrast()
        {
            bool dark = App.Dark;
            if (App.Store.Solid < 40 && _stage.ImageData is BitmapSource img)
            {
                var m = Monitor(_at).rcMonitor;
                int x = Math.Max(0, Math.Min(img.PixelWidth-1, (_panel.Left-m.Left)*img.PixelWidth/m.W));
                int y = Math.Max(0, Math.Min(img.PixelHeight-1, (_panel.Top-m.Top)*img.PixelHeight/m.H));
                int w = Math.Max(1, Math.Min(img.PixelWidth-x,_panel.W*img.PixelWidth/m.W));
                int h = Math.Max(1, Math.Min(img.PixelHeight-y,_panel.H*img.PixelHeight/m.H));
                var data = new byte[w*h*4];
                img.CopyPixels(new Int32Rect(x,y,w,h),data,w*4,0);
                double lum = 0;
                for (int j=0;j<data.Length;j+=4) lum += .114*data[j]+.587*data[j+1]+.299*data[j+2];
                dark = (lum / (w*h) * (100-App.Store.Solid) + (App.Dark ? 28 : 245)*App.Store.Solid) < 14500;
            }
            var text = dark ? Brushes.White : Ink; // 没变就别设，一设整个窗口都要重查一遍颜色
            if (_root.Resources["Text"] != text) { _root.Resources["Text"] = text; _root.Resources["Sub"] = dark ? Brushes.Gainsboro : Brushes.DarkSlateGray; }
            _contrastDark = dark;
            Shine();
        }
        bool _contrastDark, _singleClick; static readonly Brush Ink = new Func<Brush>(() => { var b = new SolidColorBrush(Color.FromArgb(0xE6, 0, 0, 0)); b.Freeze(); return b; })(); // 和系统浅色主题的字一样深，不用纯黑
    }
}
