using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static DeskFolder.L;
using Ellipse_ = System.Windows.Shapes.Ellipse;

namespace DeskFolder
{
    /// 总按钮：任务栏上只放一个图标，点开的窗口底下有一排分类，移上去就换到那个分类
    partial class PopupWindow
    {
        class Tab { public Category Cat; public Button Hit; public Border Back; public Lit Name; public UIElement Dot; public readonly TranslateTransform Move = new TranslateTransform(); }

        const double TabWide = 44, BarHigh = 50, BarGap = 10;
        bool _hub; POINT _still; double _slot; string _sig = ""; Category _aim;
        readonly List<Tab> _tabs = new List<Tab>();
        readonly Canvas _row = new Canvas { Height = BarHigh, HorizontalAlignment = HorizontalAlignment.Center }; readonly Jelly _slide = new Jelly { Height = BarHigh, IsHitTestVisible = false }; readonly TranslateTransform _barMove = new TranslateTransform();
        readonly ScrollViewer _roll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        readonly Border _bar = new Border { Height = BarHigh, CornerRadius = new CornerRadius(11), Padding = new Thickness(4, 0, 4, 0), Visibility = Visibility.Collapsed };
        readonly DispatcherTimer _hover = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(130) }; // 停一小会儿才换，鼠标路过不算
        Button _gear; UIElement _gearDot;

        const string GearShape = "M7.26,3.36 L7.51,1.24 L10.49,1.24 L10.74,3.36 L11.75,3.78 L13.43,2.46 L15.54,4.57 L14.22,6.25 L14.64,7.26 L16.76,7.51 L16.76,10.49 L14.64,10.74 L14.22,11.75 L15.54,13.43 L13.43,15.54 L11.75,14.22 L10.74,14.64 L10.49,16.76 L7.51,16.76 L7.26,14.64 L6.25,14.22 L4.57,15.54 L2.46,13.43 L3.78,11.75 L3.36,10.74 L1.24,10.49 L1.24,7.51 L3.36,7.26 L3.78,6.25 L2.46,4.57 L4.57,2.46 L6.25,3.78 Z M11.5,9 A2.5,2.5 0 1 1 6.5,9 A2.5,2.5 0 1 1 11.5,9 Z";

        void WireHub()
        {
            var g = Ui.Glyph(GearShape); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center;
            _gearDot = Dot(8, "Accent"); _gear = Ui.Button(new Grid { Width = 26, Height = 26, Children = { g, _gearDot } }, App.Current.ShowSettings); _gear.Width = _gear.Height = 40; _gear.Padding = new Thickness(0); _gear.Focusable = false; _gear.Margin = new Thickness(4, 0, 0, 0);
            DockPanel.SetDock(_gear, Dock.Right); _roll.Content = _row; _roll.Margin = new Thickness(TabWide, 0, 0, 0); // 和右边的齿轮对称，那一排才在正中
            _bar.SetResourceReference(Border.BackgroundProperty, "Field"); _bar.RenderTransform = _area.RenderTransform = _barMove; _bar.Child = new DockPanel { Children = { _gear, _roll } };
            _hover.Tick += (s, e) => { if (!_stage.CanMorph) return; /* 还在弹出来，画面是变形的，等放完再看 */ _hover.Stop(); var c = _aim; _aim = null; if (c != null && _shown && _hub && !_busy && !Multi && _search.Text == "" && Mouse.LeftButton == MouseButtonState.Released && Under(c)) Switch(c); };
        }

        /// 鼠标现在真的停在这个分类上。离开窗口时系统的通知可能迟到，所以切换前再看一眼
        bool Under(Category c)
        {
            var t = _tabs.FirstOrDefault(x => x.Cat == c); if (t == null || !Native.GetCursorPos(out var p) || p.X == _still.X && p.Y == _still.Y) return false; // 从打开到现在鼠标没动过，不算
            var q = t.Hit.PointFromScreen(new Point(p.X, p.Y)); return q.X >= 0 && q.Y >= 0 && q.X <= t.Hit.ActualWidth && q.Y <= t.Hit.ActualHeight;
        }

        static UIElement Dot(double size, string brush)
        {
            var d = new Ellipse_ { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Visibility = Visibility.Collapsed, Stroke = Brushes.White, StrokeThickness = 1 };
            if (brush == null) d.Fill = new SolidColorBrush(Color.FromRgb(255, 69, 58)); else d.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, brush);
            return d;
        }

        /// 任务栏上的总按钮被点了
        public void ToggleHub(POINT at, int tick, Category go = null)
        {
            if (go == null && _shown && _hub) { HideNow(); return; } // 开着就收起，不管现在停在哪个分类
            Toggle(go ?? App.Store.HubCat, at, tick, go != null, true);
        }

        void Switch(Category c)
        {
            _hover.Stop(); if (_cat == c && _search.Text == "") return; var was = _stage.Shown; bool still = App.Store.Anim == "none", glide = !still && _stage.CanMorph;
            Frames.Go(); _cat = c; _moving = !still; if (_search.Text != "") _search.Text = ""; else Fill(); // 清空搜索框时会自己重排
            Place(); MarkTabs(!still); _moving = false; if (still) return;
            // 渐显期间把这一片图标先存成一张图，不用每一帧都重画阴影和文字
            var keep = new BitmapCache(_k); _list.CacheMode = keep; var show = new DoubleAnimation(.15, 1, Pace(200)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }; bool shown = false, set = !glide; void Free() { if (shown && set && _list.CacheMode == keep) _list.CacheMode = null; } // 窗口还在变高变矮时先别撤，不然半路要把所有图标重画一遍
            show.Completed += (s, e) => { shown = true; Free(); }; _list.BeginAnimation(OpacityProperty, show); if (glide) _stage.Morph(was, Follow, () => { set = true; Free(); });
        }

        /// 面板变高变矮时，搜索框跟着上沿走，图标和分类那一排都留在最终的位置，只是被上沿慢慢露出来。动的东西少，看着才顺
        void Follow(double dy) { _barMove.Y = -dy; _area.Clip = dy > 0 ? new RectangleGeometry(new Rect(-Pad, dy, _area.ActualWidth + 2 * Pad, Math.Max(0, _area.ActualHeight - dy + Pad))) : null; }

        static Duration Pace(double ms) => TimeSpan.FromMilliseconds(ms * 100 / App.Store.Speed);
        static DoubleAnimationUsingKeyFrames Ease(double to, double ms) => new DoubleAnimationUsingKeyFrames { Duration = Pace(ms), KeyFrames = { new SplineDoubleKeyFrame(to, KeyTime.FromPercent(1), Stage.Glide) } };
        static void Go(IAnimatable o, DependencyProperty p, double to, double ms) { if (ms > 0) o.BeginAnimation(p, Ease(to, ms)); else { o.BeginAnimation(p, null); ((DependencyObject)o).SetValue(p, to); } }

        readonly Dictionary<Item, ListBoxItem> _kept = new Dictionary<Item, ListBoxItem>(); DispatcherTimer _warm; // 这次打开期间做好的图标，来回切换时直接用
        ListBoxItem Kept(Item i) { if (!_kept.TryGetValue(i, out var li)) _kept[i] = li = MakeTile(i); li.IsSelected = false; li.Opacity = 1; return li; }
        /// 弹出动画放完后，趁空把别的分类也备好，第一次切过去也不卡
        void Warm()
        {
            if (_warm == null) { _warm = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(40) }; _warm.Tick += (s, e) => { var i = _shown && _hub && _search.Text == "" ? App.Store.Cats.SelectMany(c => c.Items.Concat(Running.Guests(c))).FirstOrDefault(x => !_kept.ContainsKey(x)) : null; if (i == null) { _warm.Stop(); return; } _warm.Interval = TimeSpan.FromMilliseconds(8); Kept(i); }; }
            _warm.Stop(); if (!_hub) return; _warm.Interval = TimeSpan.FromMilliseconds(650); _warm.Start();
        }

        void Step(int by) { var l = App.Store.Cats; int at = l.IndexOf(_cat); if (at >= 0 && l.Count > 1) Switch(l[(at + by + l.Count) % l.Count]); }

        /// 分类、名字、图标有变化才重做这一排，平时只更新选中和红点
        void BuildTabs()
        {
            _bar.Visibility = _hub ? Visibility.Visible : Visibility.Collapsed; if (!_hub) return;
            string sig = L.Code + string.Join("|", App.Store.Cats.Select(c => c.Id + c.Name + c.Icon)); if (sig == _sig) { MarkTabs(false); return; }
            _sig = ""; _goal.Clear(); _tabs.Clear(); _row.Children.Clear(); _slot = 0; _gear.ToolTip = T("设置", "Settings"); System.Windows.Automation.AutomationProperties.SetName(_gear, T("设置", "Settings"));
            foreach (var c in App.Store.Cats)
            {
                var img = new Image { Source = Ui.Ico(App.Store.IconPath(c), 64), Width = 26, Height = 26 }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                var word = Ui.Text(c.Name, 14); word.TextWrapping = TextWrapping.NoWrap; word.TextTrimming = TextTrimming.CharacterEllipsis; word.VerticalAlignment = VerticalAlignment.Center; word.HorizontalAlignment = HorizontalAlignment.Left; word.Margin = new Thickness(8, 0, 4, 0); word.MaxWidth = 110; TextOptions.SetTextHintingMode(word, TextHintingMode.Animated); /* 会跟着滑，用平滑的画法 */ var name = new Lit(word);
                name.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); _slot = Math.Max(_slot, Math.Ceiling(name.DesiredSize.Width));
                var dot = Dot(11, null); ((FrameworkElement)dot).Margin = new Thickness(0, -3, -3, 0);
                var back = new Border { CornerRadius = new CornerRadius(8), Width = 42, Height = 40, Background = Brushes.Transparent, Child = new Grid { Width = 26, Height = 26, Children = { img, dot } } }; var tab = new Tab { Cat = c, Back = back, Name = name, Dot = dot };
                var b = tab.Hit = Ui.Button(back, () => Switch(c)); b.Template = _bare; b.RenderTransform = tab.Move; Canvas.SetLeft(b, 1); Canvas.SetTop(b, 5); name.IsHitTestVisible = false; name.Opacity = 0; name.RenderTransform = tab.Move; Canvas.SetLeft(name, 35); b.AllowDrop = true; b.Focusable = false; /* 点完光标还在搜索框，可以直接打字；键盘用 Ctrl+Tab 换 */ System.Windows.Automation.AutomationProperties.SetName(b, c.Name);
                b.MouseEnter += (s, e) => { if (c != _cat) back.SetResourceReference(Border.BackgroundProperty, "Hover"); if (!App.Store.Glide || c == _cat) return; _aim = c; _hover.Stop(); _hover.Start(); };
                b.MouseLeave += (s, e) => { back.Background = Brushes.Transparent; if (_aim == c) { _aim = null; _hover.Stop(); } };
                // 把软件拖到分类图标上 = 移过去；从外面拖文件来 = 加进去
                b.DragEnter += (s, e) => back.SetResourceReference(Border.BackgroundProperty, "PickLine"); b.DragLeave += (s, e) => back.Background = Brushes.Transparent;
                b.Drop += (s, e) => { e.Handled = true; back.Background = Brushes.Transparent; DropOn(c, e.Data); };
                _tabs.Add(tab);
            }
            _row.Children.Add(_slide); foreach (var t in _tabs) { Canvas.SetTop(t.Name, BarHigh / 2 - Math.Ceiling(t.Name.DesiredSize.Height) / 2); _row.Children.Add(t.Name); } foreach (var t in _tabs) _row.Children.Add(t.Hit);
            _row.Width = _tabs.Count * TabWide + _slot; _slide.Width = _row.Width; _slide.SetResourceReference(Jelly.FillProperty, "Pick"); // 名字占的宽度都一样，切换时别的图标才不会从鼠标底下跑掉
            _sig = sig; MarkTabs(false); // 全部做好才记下来；中途出错的话，下次打开会重做
        }

        // 每个窗口自己建一份。做成共用的话，可能先被后台线程建出来，界面线程一用就报错，分类那一排就空了
        readonly ControlTemplate _bare = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };

        void DropOn(Category c, IDataObject d)
        {
            if (d.GetData(typeof(Item)) is Item i) { if (c == _cat) return; var l = Picked; App.Store.MoveTo(l.Contains(i) ? l : new List<Item> { i }, c); }
            else if (d.GetData(DataFormats.FileDrop) is string[] fs) { foreach (var f in fs) App.Store.Add(c, f, false); App.Store.Save(); }
            else return;
            App.Current.Changed();
        }

        void MarkTabs(bool move)
        {
            if (!_hub) return; move |= _moving; var news = new HashSet<Category>(Running.News().Select(x => x.Item1)); _gearDot.Visibility = Updater.Ready ? Visibility.Visible : Visibility.Collapsed;
            int sel = _tabs.FindIndex(t => t.Cat == _cat); bool fresh = _slide.ActualWidth == 0; if (fresh) move = false;
            for (int i = 0; i < _tabs.Count; i++)
            {
                var t = _tabs[i]; bool on = i == sel; t.Dot.Visibility = news.Contains(t.Cat) ? Visibility.Visible : Visibility.Collapsed; t.Hit.ToolTip = on || App.Store.Glide ? null : t.Cat.Name; t.Name.Glow(TextGlow); if (on) t.Back.Background = Brushes.Transparent;
                Aim(t.Move, TranslateTransform.XProperty, i * TabWide + (sel >= 0 && i > sel ? _slot : 0), move ? 300 : 0); Aim(t.Name, OpacityProperty, on ? 1 : 0, move ? on ? 300 : 100 : 0);
            }
            if (sel < 0) return; double a = sel * TabWide + 1, b = a + 42 + _slot; _slide.To(a, b, move); _row.BringIntoView(new Rect(a, 0, b - a, BarHigh));
        }

        bool _moving; /* 正在换分类：中途的刷新也要用动画走，不能直接跳到终点 */ readonly Dictionary<Tuple<object, DependencyProperty>, double> _goal = new Dictionary<Tuple<object, DependencyProperty>, double>();
        /// 已经在往那边走的不重来，免得刷新红点时动画卡一下
        void Aim(IAnimatable o, DependencyProperty p, double to, double ms) { var k = Tuple.Create((object)o, p); if (_goal.TryGetValue(k, out var g) && g == to) return; _goal[k] = to; Go(o, p, to, ms); }

        /// 这一排完整显示要多宽
        double BarWide => _tabs.Count * TabWide + _slot + 8 + TabWide * 2 + Pad * 2;
    }
}
