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
            var l = _list; var keep = new BitmapCache(_k); l.CacheMode = keep; var show = new DoubleAnimation(.15, 1, Pace(200)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }; bool shown = false, set = !glide; void Free() { if (shown && set && l.CacheMode == keep) l.CacheMode = null; } // 窗口还在变高变矮时先别撤，不然半路要把所有图标重画一遍
            show.Completed += (s, e) => { shown = true; Free(); }; l.BeginAnimation(OpacityProperty, show); if (glide) _stage.Morph(was, Follow, () => { set = true; Free(); });
        }

        /// 面板变高变矮时，搜索框跟着上沿走，图标和分类那一排都留在最终的位置，只是被上沿慢慢露出来。动的东西少，看着才顺
        void Follow(double dy) { _barMove.Y = -dy; _area.Clip = dy > 0 ? new RectangleGeometry(new Rect(-Pad, dy, _area.ActualWidth + 2 * Pad, Math.Max(0, _area.ActualHeight - dy + Pad))) : null; }

        static Duration Pace(double ms) => TimeSpan.FromMilliseconds(ms * 100 / App.Store.Speed);
        static DoubleAnimationUsingKeyFrames Ease(double to, double ms) => new DoubleAnimationUsingKeyFrames { Duration = Pace(ms), KeyFrames = { new SplineDoubleKeyFrame(to, KeyTime.FromPercent(1), Stage.Glide) } };
        static void Go(IAnimatable o, DependencyProperty p, double to, double ms) { if (ms > 0) o.BeginAnimation(p, Ease(to, ms)); else { o.BeginAnimation(p, null); ((DependencyObject)o).SetValue(p, to); } }

        // ---- 每个分类一张排好版的列表，叠在一起，切换时只换哪张露面，不用把图标拆下来重排 ----
        readonly Dictionary<Category, ListBox> _sheets = new Dictionary<Category, ListBox>(); DispatcherTimer _warm; double _wide = double.PositiveInfinity; bool _stale; string _look = ""; Func<ListBox> _makeList;
        static List<Item> Wanted(Category c) => c.Items.Concat(Running.Guests(c)).ToList();

        /// 某个分类的列表，缺的补上。one = 只补一个就回来（趁空准备时用）
        ListBox Sheet(Category c, bool one = false)
        {
            var want = Wanted(c);
            if (_sheets.TryGetValue(c, out var l) && !l.Items.Cast<ListBoxItem>().Select(x => (Item)x.Tag).SequenceEqual(want.Take(l.Items.Count))) { _area.Children.Remove(l); _sheets.Remove(c); l = null; }
            if (l == null) { _sheets[c] = l = _makeList(); l.Visibility = Visibility.Hidden; l.MaxWidth = _wide; l.Height = High; _area.Children.Insert(0, l); }
            while (l.Items.Count < want.Count) { var li = MakeTile(want[l.Items.Count]); l.Items.Add(li); if (one) { (((Panel)li.Content).Children[1] as Word)?.Bake(); break; } }
            return l;
        }

        void Use(ListBox l)
        {
            if (l == _list) { foreach (ListBoxItem li in l.Items) li.Opacity = 1; return; }
            var old = _list; _list = l; old.BeginAnimation(OpacityProperty, null); old.CacheMode = null; old.UnselectAll(); if (old.ActualHeight > 0) old.Height = old.ActualHeight; old.Visibility = Visibility.Hidden; if (old == _base) old.Items.Clear();
            foreach (ListBoxItem li in l.Items) li.Opacity = 1; Ink_(l); l.UnselectAll(); l.Height = double.NaN; l.Visibility = Visibility.Visible;
            if (l.Items.Count > 0 && VisualTreeHelper.GetChildrenCount(l) > 0 && VisualTreeHelper.GetChild(l, 0) is Border b && b.Child is ScrollViewer v && v.VerticalOffset > 0) v.ScrollToTop();
        }

        void DropSheets() { if (_list != _base) { Use(_base); } foreach (var l in _sheets.Values) _area.Children.Remove(l); _sheets.Clear(); _stale = false; }
        /// 上次打开时做好的还能不能用：屏幕缩放、主题、图标大小这些没变就能
        void KeepSheets() { string s = string.Join("|", _k, App.Dark, App.Store.Size, App.Store.Gap, App.Store.NoLabels, L.Code); if (s != _look || _stale) { DropSheets(); _look = s; } }

        /// 趁空把每个分类都备好，切过去才不卡：弹出动画放完后做一次；窗口关着时，有软件打开或关掉也重做一次
        void Warm(int wait = 520)
        {
            if (_warm == null) { _warm = new DispatcherTimer(DispatcherPriority.ApplicationIdle); _warm.Tick += (s, e) => { _warm.Interval = TimeSpan.FromMilliseconds(4); if (!_stage.CanMorph || _slide.Moving || !_shown && IsVisible) return; /* 正在放动画，等等 */ if (!Prepare()) _warm.Stop(); }; }
            _warm.Stop(); if (!_hub) return; _warm.Interval = TimeSpan.FromMilliseconds(wait); _warm.Start();
        }

        /// 做一小步，全做完了返回 false
        bool Prepare()
        {
            if (!_hub) return false; if (!_shown) KeepSheets();
            foreach (var c in App.Store.Cats) if (!_sheets.TryGetValue(c, out var l) || l.Items.Count < Wanted(c).Count) { Sheet(c, true); if (_sheets[c].Items.Count > 0 || Wanted(c).Count > 0) return true; }
            var ink = TextInk; var glow = TextGlow; foreach (var l in _sheets.Values) foreach (ListBoxItem li in l.Items) if (((Panel)li.Content).Children[1] is Word w) { w.Look(ink, glow); if (!w.Ready) { w.Bake(); return true; } }
            return false;
        }

        /// 软件启动后先备好，第一次点开也快
        public void Ready() { if (_shown || !App.Current.HubPinned) return; _hub = true; Native.GetCursorPos(out var p); _k = ScaleAt(p); Warm(100); }

        void Step(int by) { var l = App.Store.Cats; int at = l.IndexOf(_cat); if (at >= 0 && l.Count > 1) Switch(l[(at + by + l.Count) % l.Count]); }

        /// 分类、名字、图标有变化才重做这一排，平时只更新选中和红点
        void BuildTabs()
        {
            _bar.Visibility = _hub ? Visibility.Visible : Visibility.Collapsed; if (!_hub) return;
            string sig = L.Code + string.Join("|", App.Store.Cats.Select(c => c.Id + c.Name + c.Icon)); if (sig == _sig && _tabs.Select(t => t.Cat).SequenceEqual(App.Store.Cats)) { MarkTabs(false); return; } // 撤销、换工作空间之后，名字没变但分类是新的一份，也要重做，不然会点到旧的那份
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
