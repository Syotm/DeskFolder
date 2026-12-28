using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static DeskFolder.L;
using Ellipse_ = System.Windows.Shapes.Ellipse;

namespace DeskFolder
{
    partial class PopupWindow : Window
    {
        const double Pad = 14;
        // 图标大小三档：图标、格子宽、格子高
        static double[] Dim => App.Store.Size == "s" ? new[] { 34.0, 84, 92 } : App.Store.Size == "l" ? new[] { 58.0, 122, 130 } : new[] { 44.0, 100, 108 };
        static double Art => Dim[0]; static double Tile => Dim[1] + App.Store.Gap; static double High => Dim[2] + App.Store.Gap - (App.Store.NoLabels ? 28 : 0);
        ListBox _list; readonly ListBox _base; readonly TextBox _search; readonly TextBlock _title, _hint, _empty; readonly Border _root; readonly Button _pin, _more; readonly Grid _box, _area;
        readonly Stage _stage; readonly DockPanel _head; readonly StackPanel _right; readonly Lit _name, _ask; bool _shown; RECT _panel;
        static readonly ConcurrentDictionary<string, IconArt> Icons = new ConcurrentDictionary<string, IconArt>(StringComparer.OrdinalIgnoreCase);
        readonly BlockingCollection<Tuple<string, Image>> _jobs = new BlockingCollection<Tuple<string, Image>>();
        Category _cat; POINT _at; int _hiddenAt; string _hiddenId; bool _busy, _pinned, _tap, _dbl; Point _down; ListBoxItem _downItem;
        readonly Canvas _bandLayer = new Canvas { IsHitTestVisible = false }; readonly Border _band = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Visibility = Visibility.Collapsed }; HashSet<object> _bandKeep;

        public PopupWindow()
        {
            Ui.Base(this);
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -5000; Width = 400; Height = 300; Title = L.AppName; AllowDrop = true;
            AllowsTransparency = true; // 真透明的窗口：毛玻璃、边框、阴影都由 Stage 自己画，不依赖系统

            _title = Ui.Text("", 15, "Text", true); _title.VerticalAlignment = VerticalAlignment.Center; _title.TextWrapping = TextWrapping.NoWrap; _title.TextTrimming = TextTrimming.CharacterEllipsis;
            _search = new TextBox { Style = Ui.S("Input"), Width = 170, Height = 30, Padding = new Thickness(28, 0, 8, 0) };
            _search.TextChanged += (s, e) => ScheduleSearch();
            _hint = Ui.Text(T("搜索全部", "Search all"), 12.5, "Sub"); _hint.IsHitTestVisible = false; _hint.Margin = new Thickness(30, 0, 0, 0); _hint.VerticalAlignment = VerticalAlignment.Center;
            var lens = Ui.Glyph("M9,5 A4,4 0 1 1 1,5 A4,4 0 1 1 9,5 M8,8 L12,12"); lens.IsHitTestVisible = false; lens.HorizontalAlignment = HorizontalAlignment.Left; lens.VerticalAlignment = VerticalAlignment.Center; lens.Margin = new Thickness(9, 0, 0, 0); lens.Opacity = .75;
            _ask = new Lit(_hint) { IsHitTestVisible = false }; _box = new Grid { Children = { _search, _ask, lens } };

            _pin = Ui.Button(Ui.Glyph("M4,1 L10,1 M5,1 L5,6 L3,8.5 L11,8.5 L9,6 L9,1 M7,8.5 L7,13"), () => SetPinned(!_pinned)); _pin.ToolTip = T("保持打开（方便拖东西进来）", "Keep open (handy for dragging things in)"); _pin.Width = _pin.Height = 30; _pin.Margin = new Thickness(6, 0, 0, 0);
            var more = _more = Ui.Button(Ui.Glyph("M1,6 L1.01,6 M7,6 L7.01,6 M13,6 L13.01,6"), () => { }); ((System.Windows.Shapes.Path)more.Content).StrokeThickness = 2.6; more.ToolTip = T("更多", "More"); more.Width = more.Height = 30; more.Margin = new Thickness(2, 0, 0, 0);
            more.Click += (s, e) => { var m = MoreMenu(); m.PlacementTarget = more; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true; };
            var right = _right = new StackPanel { Orientation = Orientation.Horizontal, Children = { _pin, more } }; DockPanel.SetDock(right, Dock.Right);
            _name = new Lit(_title); var head = _head = new DockPanel { Margin = new Thickness(8, 0, 2, 10), Children = { right, _box, _name } };
            DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(_targets, Dock.Top);

            ListBox MakeList()
            {
                var l = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), FocusVisualStyle = null, SelectionMode = SelectionMode.Extended, ItemContainerStyle = Ui.S("Tile") };
                l.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
                ScrollViewer.SetHorizontalScrollBarVisibility(l, ScrollBarVisibility.Disabled); ScrollViewer.SetVerticalScrollBarVisibility(l, ScrollBarVisibility.Auto); ScrollViewer.SetCanContentScroll(l, false);
                l.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    _downItem = At(e.OriginalSource); _down = e.GetPosition(this); if (_downItem == null) return;
                    _dbl = false; _singleClick = e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None; if (Keyboard.Modifiers != ModifierKeys.None) return; // Ctrl 加减选、Shift 连选，交给列表自己处理
                    if (_tap) { e.Handled = true; return; } // 菜单里开的「多选」：单击 = 选中/取消，松手时处理
                    if (e.ClickCount == 2 && !App.Store.Single) { _dbl = true; e.Handled = true; return; } // 双击打开，等第二下松手再执行
                    if (_downItem.IsSelected && Multi) e.Handled = true; // 按住已选中的一员：先不收窄选择，可能是要整组拖动
                };
                l.SelectionChanged += (s, e) => { if (s == _list) ShowTitle(); };
                l.PreviewMouseMove += DragItem;
                l.PreviewMouseLeftButtonUp += (s, e) => { var i = At(e.OriginalSource); if (i != null && i == _downItem)
                    {
                        if (_dbl) Launch((Item)i.Tag, false);
                        else if (Keyboard.Modifiers == ModifierKeys.None && _tap) i.IsSelected = !i.IsSelected;
                        else if (Keyboard.Modifiers == ModifierKeys.None && App.Store.Single && !Multi && _singleClick) Launch((Item)i.Tag, false);
                        else if (Keyboard.Modifiers == ModifierKeys.None && Multi) { _list.UnselectAll(); i.IsSelected = true; } // 没拖动，只是点了一下：改为只选它
                    }
                    _downItem = null; _dbl = false; };
                l.MouseRightButtonUp += ListMenu; return l;
            }
            _makeList = MakeList; _list = _base = MakeList();
            _empty = Ui.Text("", 13, "Sub"); _empty.HorizontalAlignment = HorizontalAlignment.Center; _empty.VerticalAlignment = VerticalAlignment.Center; _empty.TextAlignment = TextAlignment.Center; _empty.IsHitTestVisible = false;
            _area = new Grid { Children = { _list, _empty } };
            _root = new Border { Padding = new Thickness(Pad), Background = Brushes.Transparent, Child = new DockPanel { Children = { _bar, head, _targets, _area } } };
            _band.SetResourceReference(Border.BackgroundProperty, "Pick"); _band.SetResourceReference(Border.BorderBrushProperty, "PickLine"); _bandLayer.Children.Add(_band);
            Content = _stage = new Stage(new Grid { Children = { _root, _bandLayer }, Background = Brushes.Transparent });
            _root.PreviewMouseLeftButtonDown += BandStart; _bandLayer.MouseMove += BandMove; _bandLayer.MouseLeftButtonUp += (s, e) => _bandLayer.ReleaseMouseCapture(); _bandLayer.LostMouseCapture += (s, e) => BandEnd();

            PreviewKeyDown += Keys_; DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : e.Data.GetDataPresent(typeof(Item)) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            Drop += Dropped;
            WireActions(); WireHub();
            Deactivated += (s, e) =>
            {
                if (_busy || _pinned) return;
                // 从别的分类切过来时，上一个窗口的「失焦」可能迟到；刚弹出的这一下不算数，把焦点拿回来（只拿一次）
                if (_shown && !_regrab && unchecked(Environment.TickCount - _shownAt) < 300) { _regrab = true; Dispatcher.BeginInvoke(new Action(() => { if (!_shown) return; Activate(); Native.SetForegroundWindow(Handle); _search.Focus(); })); return; }
                HideNow();
            };
            Closing += (s, e) => { e.Cancel = true; HideNow(); };
            var t = new Thread(LoadIcons) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        int _shownAt; bool _regrab;
        IntPtr Handle => new WindowInteropHelper(this).Handle;

        /// 后台先把窗口和所有图标备好，第一次点开也不用等
        public void Preload()
        {
            var h = new WindowInteropHelper(this).EnsureHandle(); uint made = Native.RegisterWindowMessage("TaskbarCreated"), shell = Native.RegisterWindowMessage("SHELLHOOK"); Running.Listen(h);
            HwndSource.FromHwnd(h).AddHook((IntPtr w, int msg, IntPtr a, IntPtr b, ref bool done) => { if (msg == (int)made) Dispatcher.BeginInvoke(new Action(Running.Reconnect), DispatcherPriority.Background); else if (msg == (int)shell && (a.ToInt64() & 0xFFFF) == 0x8006) Dispatcher.BeginInvoke(new Action(() => Running.Flash(b)), DispatcherPriority.Background); return IntPtr.Zero; }); // 0x8006：有窗口在闪
            foreach (var i in App.Store.Cats.SelectMany(c => c.Items)) if (!Icons.ContainsKey(i.IconKey)) _jobs.Add(Tuple.Create(i.IconKey, (Image)null));
            Apps.Refresh();
        }

        void LoadIcons()
        {
            foreach (var j in _jobs.GetConsumingEnumerable())
                try
                {
                    var b = Icons.GetOrAdd(j.Item1, p => Shell.Icon(p, 256));
                    if (b != null && j.Item2 != null) Dispatcher.BeginInvoke(new Action(() => Dress(j.Item2, b)));
                }
                catch (Exception e) { App.Log(e); }
        }

        /// 换语言后，常驻的几个文字跟着换
        public void Relabel()
        {
            Title = L.AppName; _hint.Text = T("搜索全部", "Search all"); _pin.ToolTip = T("保持打开（方便拖东西进来）", "Keep open (handy for dragging things in)"); _more.ToolTip = T("更多", "More");
            DropSheets(); if (_cat != null) Fill();
        }

        public void Toggle(Category c, POINT at, int tick, bool force, bool hub = false)
        {
            // 窗口开着时再点同一个图标：点下去的瞬间窗口已因失焦而收起，这里就不再弹出来
            if (!force && _hiddenId == (hub ? "#" : "") + c.Id && unchecked(tick - _hiddenAt) < 450 && !_shown) { _hiddenId = null; return; }
            if (!force && _shown && _cat == c && _hub == hub) { HideNow(); return; }
            if (_shown && _hub && hub && c != Everywhere) { Switch(c); return; }
            App.Current.ApplyTheme();
            Vanish(); // 正在收起、或者开着别的分类：先撤掉，才能抓到干净的背景
            Running.Refresh(); if (c == Everywhere) FillTop(); _hub = hub; _cat = c; _at = at; _k = ScaleAt(at); KeepSheets(); _search.Text = ""; Fill(); Tint(); Place(); Grab();
            Apps.Refresh(); Native.GetCursorPos(out _still); _shown = true; _shownAt = Environment.TickCount; _regrab = false; Animate(true); Show(); _box0 = new RECT(); Place(); Activate(); Native.SetForegroundWindow(Handle); _search.Focus(); Warm();
        }

        void Animate(bool open, Action done = null) => _stage.Play(App.Store.Anim, open, done);
        void Vanish() { _shown = false; _stage.Stop(); if (!IsVisible) return; Hide(); Stage.DwmFlush(); Stage.DwmFlush(); }
        void Grab()
        {
            _stage.Backdrop = App.Store.Solid == 0 || App.Store.Solid == 100 ? null : Stage.Capture(Monitor(_at).rcMonitor);
            Contrast();
        }
        static MONITORINFO Monitor(POINT p) { var mi = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO)) }; Native.GetMonitorInfo(Native.MonitorFromPoint(p, 2), ref mi); return mi; }

        // ---- 快捷键搜索：在鼠标所在的屏幕中间弹出，没打字时先列最常用的 ----
        static readonly Category Everywhere = new Category { Id = "*" };
        static void FillTop() => Everywhere.Items = Running.All.Concat(App.Store.All
            .Where(i => i.Live == null && (i.Uses > 0 || i.Last > 0)).OrderByDescending(i => i.Last).ThenByDescending(i => i.Uses)).Take(10).ToList();
        public void ToggleSearch()
        {
            if (_busy) return;
            FillTop(); Everywhere.Name = Everywhere.Items.Count > 0 ? T("最近使用", "Recent") : T("搜索", "Search"); Native.GetCursorPos(out var at); Toggle(Everywhere, at, Environment.TickCount, false);
        }

        // 太透时，名字要靠一圈描影才看得清
        static readonly System.Windows.Media.Effects.Effect HaloD = Halo(Colors.Black), HaloL = Halo(Colors.White);
        static System.Windows.Media.Effects.Effect Halo(Color c) { var e = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = 1, Color = c }; e.Freeze(); return e; }
        Brush TextInk => _root.TryFindResource("Text") as Brush ?? Brushes.White;
        void Ink_(ListBox l) { var b = TextInk; var g = TextGlow; foreach (ListBoxItem li in l.Items) if (((Panel)li.Content).Children[1] is Word w) w.Look(b, g); }
        bool? TextGlow => App.Store.Solid >= 40 ? (bool?)null : _contrastDark;
        void Tint() { _stage.Look(App.Dark, App.Store.Solid); Shine(); }
        /// 太透时给字和图标垫一圈影子
        void Shine()
        {
            var g = TextGlow; _name.Glow(g); _ask.Glow(g); _right.Effect = g == null ? null : g == true ? HaloD : HaloL; if (_hub) foreach (var t in _tabs) t.Name.Glow(g);
            Ink_(_list); // 别的分类等露面时再换颜色
        }

        /// 在设置里调浓度、换动画时，把真的分类窗口亮在旁边当预览，停手后自己收起
        DispatcherTimer _demo; bool Demo => _demo != null && _demo.IsEnabled; // 正摆在设置窗口旁边当预览，别挪回任务栏那边
        public void Preview(Window beside, bool replay, bool most = false)
        {
            if (_demo == null) { _demo = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }; _demo.Tick += (s, e) => { _demo.Stop(); if (!IsActive) HideNow(); }; }
            if (!_shown)
            {
                Vanish(); Native.GetWindowRect(new WindowInteropHelper(beside).Handle, out var r); var at = new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
                _hub = App.Current.HubPinned; DropSheets(); _cat = most ? App.Store.Cats.OrderByDescending(c => c.Items.Count).First() : App.Store.Cats.Where(c => c.Items.Count > 2).OrderBy(c => c.Items.Count).FirstOrDefault() ?? App.Store.Cats[0]; _at = at; _k = ScaleAt(at); _search.Text = ""; Fill(); Tint(); Place();
                // 放在设置窗口旁边，别挡住滑块：右边放得下放右边，否则放左边
                var w = Monitor(at).rcWork; int gap = (int)(20 * _k), pw = _panel.W, ph = _panel.H, x = r.Right + gap;
                if (x + pw > w.Right && r.Left - gap - pw < w.Left && r.W + pw + 3 * gap <= w.W) { int to = w.Right - pw - 2 * gap - r.W; beside.Left += (to - r.Left) / _k; x = to + r.W + gap; } // 两边都放不下：把设置窗口往左挪一点，别盖住它
                else if (x + pw > w.Right) x = Math.Max(w.Left, r.Left - gap - pw);
                int y = r.Top + (int)(60 * _k); Seat(new RECT { Left = x, Top = y, Right = x + pw, Bottom = y + ph }, new POINT { X = x + pw / 2, Y = y + ph + (int)(60 * _k) }); Grab();
                _shown = true; Animate(true); ShowActivated = false; Show(); ShowActivated = true; _box0 = new RECT(); Seat(_panel, _from);
            }
            else { Tint(); if (!_stage.HasBackdrop && App.Store.Solid > 0 && App.Store.Solid < 100) Grab(); Contrast(); if (replay) Animate(true); }
            _demo.Stop(); _demo.Start();
        }

        /// 换了图标大小：预览窗口重新排一遍，不播动画
        public void PreviewSize(Window beside, bool most = false) { string a = App.Store.Anim; if (_shown) Vanish(); App.Store.Anim = "none"; try { Preview(beside, false, most); } finally { App.Store.Anim = a; } }

        public void HideNow()
        {
            if (!_shown) return;
            _shown = false; _hiddenAt = Environment.TickCount; _hiddenId = (_hub ? "#" : "") + _cat?.Id; SetPinned(false); _tap = false; _hover.Stop(); if (_hub && _cat != null) App.Store.RememberHub(_cat.Id);
            Animate(false, () => { if (!_shown) { Hide(); _stage.Backdrop = null; } });
        }

        void SetPinned(bool v) { _pinned = v; if (v) _pin.SetResourceReference(BackgroundProperty, "Hover"); else _pin.Background = Brushes.Transparent; }

        /// 有软件打开或关掉了：窗口正开着、又没在选东西或搜索，就跟着更新
        public void RunningChanged() { if (_shown) MarkTabs(false); else { _stale = true; Warm(1500); } if (_shown && _search.Text == "" && !Multi && _list.SelectedItems.Count == 0 && !_busy && Mouse.LeftButton == MouseButtonState.Released) Refresh(); }

        public void Refresh() { _results.Clear(); DropSheets(); if (_cat == null) return; if (_cat == Everywhere) FillTop(); else if (!App.Store.Cats.Contains(_cat) && App.Store.Cats.FirstOrDefault(c => c.Id == _cat.Id) is Category now) _cat = now; else if (!App.Store.Cats.Contains(_cat)) { if (_hub) _cat = App.Store.Cats[0]; else { HideNow(); return; } } Fill(); if (_shown && !Demo) { Place(); Warm(); } else if (!_shown) Warm(1500); }

        void Fill()
        {
            _typing.Stop();
            if (_cat == null) return;
            string q = _search.Text.Trim().ToLowerInvariant(); _hint.Visibility = _search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            IEnumerable<Item> items = _cat.Items.Concat(Running.Guests(_cat));
            if (q != "")
            {
                var all = App.Store.Cats.SelectMany(c => c.Items.Concat(Running.Guests(c))).ToList();
                var have = new HashSet<string>(all.Select(i => Running.Plain(i.Name)));
                items = Finder.Search(all.Concat(Apps.Find(q, have)), q);
            }
            _tap = false;
            if (q == "") _results.Clear();
            if (q == "" && _hub && _cat != Everywhere) Use(Sheet(_cat));
            else
            {
                Use(_base); _list.Items.Clear();
                foreach (var i in items)
                {
                    if (q == "") _list.Items.Add(MakeTile(i));
                    else
                    {
                        if (!_results.TryGetValue(i, out var tile)) _results[i] = tile = MakeTile(i);
                        _list.Items.Add(tile);
                    }
                }
            }
            _title.Visibility = App.Store.Minimal && _cat != Everywhere && q == "" ? Visibility.Collapsed : Visibility.Visible;
            _pin.Visibility = App.Store.Minimal && !_pinned ? Visibility.Collapsed : Visibility.Visible;
            _empty.Text = _list.Items.Count > 0 ? "" : q != "" ? T("没有找到「" + _search.Text.Trim() + "」", "Nothing found for \"" + _search.Text.Trim() + "\"") : _cat == Everywhere ? T("打几个字，搜电脑上所有的软件", "Type to search every app on this PC") : T("这里还是空的\n把软件拖进来，或点右上角 ⋯ 添加", "Nothing here yet\nDrag apps in, or click ⋯ at the top right");
            if (q != "" && _list.Items.Count > 0) _list.SelectedIndex = 0;
            BuildTabs(); ShowTitle(); if (_hub && _shown && !Demo) Place();
        }

        void ShowTitle()
        {
            if (_cat == null) return; int n = _list.SelectedItems.Count;
            DockPanel.SetDock(_box, _hub ? Dock.Left : Dock.Right); _search.Width = _hub ? 240 : 170; _title.Margin = new Thickness(_hub ? 14 : 0, 0, 0, 0); if (_hub) _title.Visibility = Multi || _search.Text.Trim() != "" ? Visibility.Visible : Visibility.Collapsed; // 底下那排已经写着分类名，不重复
            _title.Text = Multi ? (n == 0 ? T("点图标来选", "Click icons to select") : T("已选 " + n + " 项", n + " selected")) : _search.Text.Trim() == "" ? _cat.Name : T("搜索结果", "Results");
            _title.ToolTip = Multi ? T("右键可以批量移动、移除", "Right-click to move or remove them together") : null;
        }

        List<Item> Picked => _list.Items.Cast<ListBoxItem>().Where(x => x.IsSelected && !((Item)x.Tag).Guest).Select(x => (Item)x.Tag).ToList(); // 临时显示的不参加批量操作
        bool Multi => _tap || _list.SelectedItems.Count > 1;
        void ClearPick() { _tap = false; _list.UnselectAll(); ShowTitle(); }

        // ---- 框选：从空白处按住拖动 ----
        static bool Inside<T>(object src) where T : DependencyObject { var d = src as DependencyObject; while (d != null && !(d is T)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return d != null; }
        void BandStart(object s, MouseButtonEventArgs e)
        {
            if (Inside<ListBoxItem>(e.OriginalSource) || Inside<System.Windows.Controls.Primitives.ButtonBase>(e.OriginalSource) || Inside<TextBox>(e.OriginalSource) || Inside<System.Windows.Controls.Primitives.ScrollBar>(e.OriginalSource)) return;
            _down = e.GetPosition(_bandLayer); _bandKeep = new HashSet<object>(Keyboard.Modifiers == ModifierKeys.None ? new object[0] : _list.SelectedItems.Cast<object>());
            if (_bandKeep.Count == 0 && !_tap) ClearPick();
            _bandLayer.CaptureMouse(); e.Handled = true;
        }
        void BandMove(object s, MouseEventArgs e)
        {
            if (_bandKeep == null) return; var p = e.GetPosition(_bandLayer);
            if (_band.Visibility != Visibility.Visible && Math.Abs(p.X - _down.X) < 5 && Math.Abs(p.Y - _down.Y) < 5) return;
            var q = new Rect(_down, p); q.Intersect(new Rect(0, 0, _bandLayer.ActualWidth, _bandLayer.ActualHeight)); if (q.IsEmpty) return;
            _band.Visibility = Visibility.Visible; Canvas.SetLeft(_band, q.X); Canvas.SetTop(_band, q.Y); _band.Width = q.Width; _band.Height = q.Height;
            foreach (ListBoxItem i in _list.Items)
            {
                var b = i.TransformToVisual(_bandLayer).TransformBounds(new Rect(12, 8, Math.Max(1, i.ActualWidth - 24), Math.Max(1, i.ActualHeight - 24))); // 碰到图标和名字才算，边角不算
                bool on = q.IntersectsWith(b) || _bandKeep.Contains(i); if (i.IsSelected != on) i.IsSelected = on;
            }
            ShowTitle();
        }
        void BandEnd() { if (_bandKeep == null) return; _bandKeep = null; _band.Visibility = Visibility.Collapsed; }

        // img.Tag 是图标后面的底板：平时放占位的首字，图标跟背景撞色时改当衬底
        void Dress(Image img, IconArt a)
        {
            var plate = (Border)img.Tag; bool on = App.Dark ? a.TooDark : a.TooLight; int px = (int)Math.Round((on ? Art * .73 : Art) * _k);
            var b = a.At(px, 96 * _k); img.Source = b; img.Width = b.PixelWidth / _k; img.Height = b.PixelHeight / _k; img.HorizontalAlignment = HorizontalAlignment.Center; img.VerticalAlignment = VerticalAlignment.Center;
            if (on)
            {
                plate.Child = null; plate.Visibility = Visibility.Visible; plate.Background = new SolidColorBrush(App.Dark ? Color.FromArgb(235, 244, 245, 248) : Color.FromArgb(235, 44, 47, 56)); img.Clip = null; return;
            }
            plate.Visibility = Visibility.Collapsed; img.Clip = a.Square ? new RectangleGeometry(new Rect(0, 0, img.Width, img.Height), Art * .2, Art * .2) : null;
        }

        ListBoxItem MakeTile(Item i)
        {
            var img = new Image { Width = Art, Height = Art }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            
            string words = i.Name; bool wrap = true;
            if (_search.Text.Trim() != "")
            {
                var source = i.Found ? (i.Folder ? T("文件夹", "Folder") : T("开始菜单", "Start menu")) :
                    App.Store.Cats.FirstOrDefault(c => c.Items.Contains(i) || Running.Guests(c).Contains(i))?.Name;
                if (source != null) { words = i.Name + "\n" + source; wrap = false; }
            }
            var tb = new Word(words, App.Store.Size == "s" ? 11.5 : App.Store.Size == "l" ? 13 : 12, Tile - 14, wrap, _k) { HorizontalAlignment = HorizontalAlignment.Center }; tb.Look(TextInk, TextGlow);
            if (App.Store.NoLabels) tb.Visibility = Visibility.Collapsed;
            // 图标取不到时的占位：名字首字
            var ph = new Border { Width = Art, Height = Art, CornerRadius = new CornerRadius(Art * .22), Child = Ui.Text(i.Name.Trim('《', '「', '【').PadRight(1).Substring(0, 1).ToUpperInvariant(), 20, "Sub", true) }; ph.SetResourceReference(Border.BackgroundProperty, "Field");
            var pt = (TextBlock)ph.Child; pt.HorizontalAlignment = HorizontalAlignment.Center; pt.VerticalAlignment = VerticalAlignment.Center;
            var pic = new Grid { Width = Art, Height = Art, Margin = new Thickness(0, 10, 0, 6), Children = { ph, img } };
            if (i.Live != null) { var dot = new Border { Width = 22, Height = 4, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -5), IsHitTestVisible = false }; dot.SetResourceReference(Border.BackgroundProperty, "Accent"); pic.Children.Add(dot); } // 正在运行
            if (Running.Unread(i.Live)) { var red = new Ellipse_ { Width = 13, Height = 13, Fill = new SolidColorBrush(Color.FromRgb(255, 69, 58)), Stroke = Brushes.White, StrokeThickness = 1.5, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, -4, 0), IsHitTestVisible = false }; pic.Children.Add(red); } // 有新消息
            img.Tag = ph; if (Icons.TryGetValue(i.IconKey, out var b) && b != null) Dress(img, b); else _jobs.Add(Tuple.Create(i.IconKey, img));
            var li = new ListBoxItem { Content = new StackPanel { Children = { pic, tb }, Background = Brushes.Transparent }, Width = Tile - 4, Height = High - 4, Tag = i, ToolTip = i.Set != null ? i.Name + T("\n启动组，双击一起打开 " + i.Set.Count + " 项", "\nLaunch set. Double-click to open " + L.Items(i.Set.Count)) : i.Found ? i.Name + T("\n来自开始菜单，右键可以放进分类", "\nFrom the Start menu. Right-click to add it to a category") : i.Live == null ? i.Name : i.Name + T("\n正在运行，双击切过去", "\nRunning. Double-click to switch to it") };
            System.Windows.Automation.AutomationProperties.SetName(li, i.Live == null ? i.Name : i.Name + T("，正在运行", ", running"));
            if (i.Folder) li.ToolTip = i.Path;
            if (_search.Text.Trim() != "") li.ToolTip += "\n" + words;
            li.PreviewMouseRightButtonDown += (s, e) => e.Handled = true;
            li.MouseRightButtonUp += (s, e) => { var m = li.IsSelected && !i.Guest && Picked.Count > 1 ? BatchMenu(Picked) : ItemMenu(i); m.PlacementTarget = li; m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; m.IsOpen = true; e.Handled = true; };
            return li;
        }

        // ---- 位置：贴着任务栏，水平对准刚才点的图标，在点的那块屏幕上弹出 ----
        // 选一个让最后一行尽量满的列数，免得剩一两个孤零零挂着
        static int Columns(int n)
        {
            if (n <= 8) return 4;
            return new[] { 5, 6, 7 }.Where(c => n > 12 || c < 7).OrderBy(c => (c - n % c) % c * 1.0 / c + Math.Max(0, (n + c - 1) / c - 4) * .3 + (c == 7 ? .15 : 0)).First();
        }
        double _k = 1; // 当前屏幕的缩放比例，图标按它取物理像素
        static double ScaleAt(POINT p) { try { if (Native.GetDpiForMonitor(Native.MonitorFromPoint(p, 2), 0, out uint d, out _) == 0) return d / 96.0; } catch { } return 1; }
        void Place()
        {
            var mon = Native.MonitorFromPoint(_at, 2);
            var mi = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO)) }; Native.GetMonitorInfo(mon, ref mi);
            double k = 1; try { if (Native.GetDpiForMonitor(mon, 0, out uint dx, out _) == 0) k = dx / 96.0; } catch { }
            var w = mi.rcWork; var m = mi.rcMonitor; int gap = (int)(12 * k);
            bool mid = _cat == Everywhere; int n = _cat.Items.Count + Running.Guests(_cat).Count(), most = _hub ? App.Store.Cats.Max(c => c.Items.Count + Running.Guests(c).Count()) : n; if (_hub && _search.Text.Trim() != "") n = _list.Items.Count;
            var layout = App.Store.Layout(_hub ? "hub" : _cat.Id, Store.Display(_at)); double head = Pad * 2 + 44 + (_hub ? BarHigh + BarGap : 0), tallest = w.H / k * .84;
            int cap = layout.rows > 0 ? layout.rows : mid ? 2 : App.Store.MaxRows > 0 ? App.Store.MaxRows : int.MaxValue, cols = layout.cols > 0 ? layout.cols : mid ? 5 : Columns(most), fit = Math.Max(1, (int)((tallest - head) / High));
            double Wide(int c) => Math.Max(372, c * Tile + Pad * 2 + 18); int Rows(int c) => Math.Max(1, (c + cols - 1) / cols);
            double room = w.W / k - 2 * Stage.Edge; int widest = Math.Max(3, (int)((room - Pad * 2 - 18) / Tile)); // 屏幕窄的时候，两边要给阴影留位置
            if (_hub && layout.cols == 0) while (Wide(cols) < BarWide && cols < widest) cols++; // 至少放得下那一排分类
            if (!mid && layout.cols == 0 && cap == int.MaxValue) while (Rows(most) > fit && cols < widest) cols++; // 要全部显示：一屏放不下就先加宽，实在放不下才滚动
            _wide = cols * Tile + 18; _base.MaxWidth = _wide; foreach (var s in _sheets.Values) s.MaxWidth = _wide; int full = Math.Min(Rows(most), cap), rows = mid ? 2 : _hub ? Math.Min(Rows(n), full) : layout.rows > 0 ? layout.rows : Math.Min(Rows(n), cap);
            double dw = Math.Max(Wide(cols), _hub ? BarWide : 0), dh = head + rows * High, max = tallest;
            int pw = (int)(Math.Min(dw, room) * k), ph = (int)Math.Min(dh, max) is var q ? (int)(q * k) : 0;
            bool auto = w.W == m.W && w.H == m.H; int bar = auto ? (int)(48 * k) : 0; // 任务栏自动隐藏时给它留出位置
            int hi = _hub ? (int)(Math.Min(head + full * High, max) * k) : ph; bool above = false; // 总窗口按最高的分类占位，切换时底边不动
            int x = _at.X - pw / 2, y = w.Bottom - bar - ph - gap;
            if (w.Top > m.Top) { y = w.Top + gap; above = true; }
            else if (w.Left > m.Left) { x = w.Left + gap; y = _at.Y - hi / 2; }
            else if (w.Right < m.Right) { x = w.Right - pw - gap; y = _at.Y - hi / 2; }
            if (mid) { x = w.Left + (w.W - pw) / 2; y = w.Top + (int)(w.H * .24); }
            x = Math.Max(w.Left + gap, Math.Min(w.Right - pw - gap, x)); y = Math.Max(w.Top + gap, Math.Min(w.Bottom - (w.Left > m.Left || w.Right < m.Right ? hi : ph) - gap, y));
            if (w.Left > m.Left || w.Right < m.Right) y += hi - ph;
            DockPanel.SetDock(_bar, above ? Dock.Top : Dock.Bottom); _bar.Margin = above ? new Thickness(0, 0, 0, BarGap) : new Thickness(0, BarGap, 0, 0); // 那一排总在靠任务栏的一边
            Seat(new RECT { Left = x, Top = y, Right = x + pw, Bottom = y + ph }, mid ? new POINT { X = x + pw / 2, Y = y + ph / 2 } : _at, hi - ph, above);
        }

        /// 把面板放到屏幕上的 p，动画从 from 冒出来。窗口要大到同时装下两者，外加鼓出去的余量
        POINT _from; RECT _box0;
        void Seat(RECT p, POINT from, int spare = 0, bool below = false)
        {
            int far = (int)(90 * _k), e = (int)(Stage.Edge * _k); _panel = p;
            _from = from = new POINT { X = Math.Max(p.Left - far, Math.Min(p.Right + far, from.X)), Y = Math.Max(p.Top - far, Math.Min(p.Bottom + far, from.Y)) }; // 鼠标在很远的地方（比如用键盘打开）就从近处冒
            int l = Math.Min(p.Left, from.X) - e, t = Math.Min(p.Top - (below ? 0 : spare), from.Y) - e, r = Math.Max(p.Right, from.X) + e, b = Math.Max(p.Bottom + (below ? spare : 0), from.Y) + e; var h = new WindowInteropHelper(this).EnsureHandle();
            var box = new RECT { Left = l, Top = t, Right = r, Bottom = b }; bool same = _shown && IsVisible && box.Equals(_box0); _box0 = box; // 换分类时窗口本身不动，就别去碰它
            if (!same) for (int i = 0; i < 2; i++) Native.SetWindowPos(h, (IntPtr)(-1), l, t, r - l, b - t, 0x0010); // 跨到不同缩放比例的屏幕时，第一次会被系统按比例改尺寸，再定一次
            var m = Monitor(_at).rcMonitor; Rect D(int x0, int y0, int x1, int y1) => new Rect((x0 - l) / _k, (y0 - t) / _k, (x1 - x0) / _k, (y1 - y0) / _k);
            _stage.Layout(D(p.Left, p.Top, p.Right, p.Bottom), new Point((from.X - l) / _k, (from.Y - t) / _k), D(m.Left, m.Top, m.Right, m.Bottom));
        }

        void Keys_(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && _search.Text == "") { Undo(); e.Handled = true; return; }
            if (e.Key == Key.Enter && _typing.IsEnabled) Fill();
            if (_hub && e.Key == Key.Tab && (Keyboard.Modifiers & ModifierKeys.Control) != 0) { Step((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1); e.Handled = true; return; }
            if (e.Key == Key.Escape) { if (_search.Text != "") _search.Text = ""; else if (Multi) ClearPick(); else HideNow(); e.Handled = true; return; }
            bool inSearch = _search.IsKeyboardFocused;
            if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control && (!inSearch || _search.Text == "")) { _list.SelectAll(); ShowTitle(); e.Handled = true; return; }
            if (_list.SelectedItems.Count > 1 && (e.Key == Key.Enter || (e.Key == Key.Delete && _search.Text == ""))) { if (e.Key == Key.Enter) LaunchAll(Picked); else RemoveAll(Picked); e.Handled = true; return; }
            if (e.Key == Key.Enter && (inSearch || _list.IsKeyboardFocusWithin)) { var i = (_list.SelectedItem ?? (inSearch && _search.Text != "" ? _list.Items.Cast<object>().FirstOrDefault() : null)) as ListBoxItem; if (i != null) Launch((Item)i.Tag, false); e.Handled = true; }
            else if (e.Key == Key.Down && inSearch && _list.Items.Count > 0) { if (_list.SelectedIndex < 0) _list.SelectedIndex = 0; ((ListBoxItem)_list.SelectedItem).Focus(); e.Handled = true; }
            else if (e.Key == Key.Up && !inSearch && _list.SelectedIndex >= 0 && _list.SelectedIndex < (int)(_list.ActualWidth / Tile)) { _search.Focus(); e.Handled = true; }
            else if (e.Key == Key.Delete && !inSearch && _list.SelectedItem is ListBoxItem d) { RemoveItem((Item)d.Tag); e.Handled = true; }
        }

        void Launch(Item i, bool admin, bool again = false)
        {
            if (i.Live != null && !admin && !again) { App.Store.RecordUse(i, false); var h = i.Live.Wins.FirstOrDefault(); if (!_pinned) HideNow(); if (Running.Focus(h)) return; }
            if (i.Guest) { Start(i.Path, i.Name, admin); return; }
            if (i.Set != null) { StartSet(i); return; }
            if (!Shell.Virtual(i.Path) && !File.Exists(i.Path) && !Directory.Exists(i.Path)) { Say(T("找不到「" + i.Name + "」了，可能被移动或删除。\n", "Can't find \"" + i.Name + "\". It may have been moved or deleted.\n") + i.Path); return; }
            if (!_pinned) HideNow(); App.Store.RecordUse(i);
            Start(i.Path, i.Name, admin);
        }

        void Start(string path, string name, bool admin)
        {
            if (!_pinned) HideNow();
            if (Shell.Virtual(path)) { try { Process.Start("explorer.exe", path); } catch (Exception e) { App.Log(e); } return; }
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = admin ? "runas" : "" }); }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { } // 用户在系统提示里点了取消
            catch (Exception e) { App.Log(e); Say(T("打不开「" + name + "」。\n", "Couldn't open \"" + name + "\".\n") + e.Message); }
        }

        /// 启动组：挨个打开，隔一小会儿一个，免得一起抢硬盘。已经开着的跳过
        public void StartSet(Item set)
        {
            if (!_pinned) HideNow();
            App.Store.RecordUse(set);
            Running.Refresh();
            var all = App.Store.All.ToDictionary(x => x.Id);
            var todo = new Queue<Item>(set.Set.Where(all.ContainsKey).Select(id => all[id]).Where(x => x.Live == null && x.Set == null));
            if (set.Set.Count == 0) { Say(T("启动组已空，请编辑成员。", "This set is empty. Edit its members first.")); return; }
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1) };
            t.Tick += (s, e) =>
            {
                if (todo.Count == 0) { t.Stop(); return; }
                var x = todo.Dequeue();
                if (App.Store.All.Contains(x) && !Store.Broken(x)) Start(x.Path, x.Name, false);
                if (todo.Count == 0) t.Stop();
                else t.Interval = TimeSpan.FromMilliseconds(Math.Max(1, set.Delay));
            };
            t.Start();
        }

        void Say(string s) { _busy = true; try { MessageBox.Show(s, L.AppName, MessageBoxButton.OK, MessageBoxImage.Information); } finally { _busy = false; } }
        T Busy<T>(Func<T> f) { _busy = true; try { return f(); } finally { _busy = false; if (_shown) { Activate(); Native.SetForegroundWindow(Handle); _search.Focus(); Keyboard.Focus(_search); } } }

        static MenuItem M(string h, Action a, bool on = true) { var m = new MenuItem { Header = h, IsEnabled = on }; if (a != null) m.Click += (s, e) => a(); return m; }
        Category Owner_(Item i) => App.Store.Cats.First(c => c.Items.Contains(i));

        ContextMenu ItemMenu(Item i)
        {
            var m = new ContextMenu { FontFamily = Ui.Font };
            if (i.Live != null)
            {
                foreach (var h in i.Live.Wins.Take(9)) { string t = Running.Title(h); m.Items.Add(M(T("切到  ", "Switch to  ") + (t.Length > 32 ? t.Substring(0, 32) + "…" : t).Replace("_", "__"), () => { if (!_pinned) HideNow(); Running.Focus(h); })); }
                m.Items.Add(M(T("再开一个", "Open another"), () => Launch(i, false, true))); m.Items.Add(M(i.Live.Wins.Count > 1 ? T("关闭全部窗口", "Close all windows") : T("关闭窗口", "Close window"), () => Running.Close(i.Live)));
            }
            if (i.Guest)
            {
                if (i.Live == null) m.Items.Add(M(T("打开", "Open"), () => Launch(i, false)));
                var keep = M(i.Found ? T("放进分类", "Add to category") : T("固定到", "Keep in"), null, File.Exists(i.Path) || Shell.Virtual(i.Path)); foreach (var c in App.Store.Cats) keep.Items.Add(M(c.Name, () => { var x = App.Store.Add(c, i.Path, false); if (x != null) { x.Name = i.Name; x.Index(); } App.Store.Save(); Running.Refresh(); App.Current.Changed(); }));
                m.Items.Add(keep); return m;
            }
            var own = Owner_(i); if (i.Set != null) { m.Items.Add(M(T("启动这一组", "Start this set"), () => StartSet(i))); m.Items.Add(M(T("编辑成员…", "Edit members…"), () => Busy(() => CatOps.EditSet(this, _cat, i, null)))); }
            else if (i.Live == null) m.Items.Add(M(T("打开", "Open"), () => Launch(i, false)));
            if (i.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || i.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) m.Items.Add(M(T("以管理员身份运行", "Run as administrator"), () => Launch(i, true)));
            if (!Shell.Virtual(i.Path)) m.Items.Add(M(T("打开所在位置", "Open file location"), () => { var t = i.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Shell.Target(i.Path) : i.Path; if (!File.Exists(t) && !Directory.Exists(t)) t = i.Path; HideNow(); Process.Start("explorer.exe", "/select,\"" + t + "\""); }));
            m.Items.Add(MoveMenu(new List<Item> { i }, own));
            m.Items.Add(M(T("搜索别名…", "Search alias…"), () =>
            {
                var alias = Busy(() => Ui.Ask(this, T("搜索别名（留空清除）", "Search alias (blank to clear)"), i.Alias, T("保存", "Save"), true));
                if (alias != null) { i.Alias = alias; i.Index(); App.Store.Save(); App.Current.Changed(); }
            }));
            m.Items.Add(M(T("重命名…", "Rename…"), () => { var n = Busy(() => Ui.Ask(this, T("重命名", "Rename"), i.Name, T("保存", "Save"))); if (n != null) { i.Name = n; i.Index(); App.Store.Save(); App.Current.Changed(); } }));
            m.Items.Add(M(T("更换图标…", "Change icon…"), () => PickIcon(i))); if (i.Icon != null) m.Items.Add(M(T("恢复原来的图标", "Restore original icon"), () => { App.Store.SetItemIcon(i, null); App.Current.Changed(); }));
            m.Items.Add(M(T("从这里移除", "Remove from here"), () => RemoveItem(i)));
            m.Items.Add(M(T("多选", "Select multiple"), () => { ClearPick(); _tap = true; var li = _list.Items.Cast<ListBoxItem>().FirstOrDefault(x => x.Tag == i); if (li != null) li.IsSelected = true; ShowTitle(); }));
            return m;
        }

        void PickIcon(Item i)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("给「" + i.Name + "」选图标", "Choose an icon for \"" + i.Name + "\""), Filter = T("图片或程序", "Images or programs") + "|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.exe;*.lnk", DereferenceLinks = false };
            if (Busy(() => d.ShowDialog(this)) != true) return;
            string ext = Path.GetExtension(d.FileName).ToLowerInvariant(); BitmapSource b = ext == ".exe" || ext == ".lnk" ? Shell.Icon(d.FileName, 256)?.Img : Ui.Ico(d.FileName, 256); // 选程序就取它自己的图标
            if (b == null) { Say(T("这个文件里取不到图标，换一个试试。", "No icon found in that file. Try another one.")); return; }
            try { App.Store.SetItemIcon(i, b); App.Current.Changed(); } catch (Exception e) { App.Log(e); Say(T("图标没换成。\n", "Couldn't change the icon.\n") + e.Message); }
        }

        ContextMenu BatchMenu(List<Item> l)
        {
            var m = new ContextMenu { FontFamily = Ui.Font }; var owners = l.Select(Owner_).Distinct().ToList();
            m.Items.Add(M(T("打开这 " + l.Count + " 项", "Open these " + L.Items(l.Count)), () => LaunchAll(l)));
            m.Items.Add(MoveMenu(l, owners.Count == 1 ? owners[0] : null));
            m.Items.Add(M(T("存成启动组…", "Save as a launch set…"), () => Busy(() => CatOps.EditSet(this, Owner_(l[0]), null, l)), l.Count(x => x.Set == null) > 1));
            m.Items.Add(M(T("从这里移除…", "Remove from here…"), () => RemoveAll(l)));
            m.Items.Add(M(T("取消选择", "Clear selection"), ClearPick));
            return m;
        }

        MenuItem MoveMenu(List<Item> l, Category own)
        {
            void To(Category c) { App.Store.MoveTo(l, c); App.Current.Changed(); }
            var mv = M(T("移到", "Move to"), null); foreach (var c in App.Store.Cats.Where(c => c != own)) mv.Items.Add(M(c.Name, () => To(c)));
            mv.Items.Add(M(T("新建分类…", "New category…"), () => { var c = Busy(() => CatOps.New(this)); if (c != null) To(c); }));
            return mv;
        }

        void LaunchAll(List<Item> l)
        {
            if (l.Count > 5 && !Busy(() => MessageBox.Show(T("要一次打开 " + l.Count + " 项吗？", "Open " + L.Items(l.Count) + " at once?"), L.AppName, MessageBoxButton.OKCancel) == MessageBoxResult.OK)) return;
            foreach (var i in l) Launch(i, false);
        }

        void RemoveAll(List<Item> l)
        {
            if (!Busy(() => MessageBox.Show(T("从这里移除选中的 " + l.Count + " 项？\n只是不在这里显示，桌面上的原文件不会动。", "Remove " + L.Items(l.Count) + " from here?\nThey just stop showing here. The original files on your desktop stay put."), L.AppName, MessageBoxButton.OKCancel) == MessageBoxResult.OK)) return;
            App.Store.RemoveItems(l); App.Current.Changed();
        }
        void RemoveItem(Item i) { if (i.Guest) return; App.Store.RemoveItems(new[] { i }); App.Current.Changed(); }

        static string Sets_ => Updater.Ready ? T("设置（有新版）…", "Settings (update ready)…") : T("设置…", "Settings…");
        ContextMenu MoreMenu()
        {
            var c = _cat; var st = App.Store; var m = new ContextMenu { FontFamily = Ui.Font };
            m.Items.Add(M(T("撤销整理  Ctrl+Z", "Undo organization  Ctrl+Z"), Undo, st.CanUndo));
            m.Items.Add(M(T("此屏幕的布局…", "Layout on this display…"), () => Busy(() => LayoutDialog(c))));
            m.Items.Add(WorkspaceMenu());
            if (c == Everywhere) { m.Items.Add(M(T("找回移除的…", "Restore removed…"), () => Busy(() => { CatOps.Restore(this); return 0; }))); m.Items.Add(M(Sets_, App.Current.ShowSettings)); return m; }
            m.Items.Add(M(T("添加应用或文件…", "Add apps or files…"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, DereferenceLinks = false, Title = T("添加到「" + c.Name + "」", "Add to \"" + c.Name + "\""), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) };
                if (Busy(() => d.ShowDialog(this)) == true) { foreach (var f in d.FileNames) st.Add(c, f, false); st.Save(); App.Current.Changed(); }
            }));
            m.Items.Add(M(T("添加文件夹…", "Add a folder…"), () =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = T("选一个文件夹，放进「" + c.Name + "」", "Pick a folder to add to \"" + c.Name + "\""), ShowNewFolderButton = false })
                    if (Busy(() => d.ShowDialog()) == System.Windows.Forms.DialogResult.OK) { st.Add(c, d.SelectedPath, false); st.Save(); App.Current.Changed(); }
            }));
            m.Items.Add(M(T("新建启动组…", "New launch set…"), () => Busy(() => CatOps.EditSet(this, c, null, null))));
            m.Items.Add(M(T("多选", "Select multiple"), () => { ClearPick(); _tap = true; ShowTitle(); }));
            m.Items.Add(M(T("按名称排序", "Sort by name"), () => { c.Items.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.CurrentCultureIgnoreCase)); st.Save(); App.Current.Changed(); }, c.Items.Count > 1));
            var cat = M(T("管理分类", "Manage category"), null);
            cat.Items.Add(M(T("新建分类…", "New category…"), () => Busy(() => CatOps.New(this))));
            cat.Items.Add(M(T("更换图标…", "Change icon…"), () => Busy(() => CatOps.ChangeIcon(c))));
            cat.Items.Add(M(T("重命名…", "Rename…"), () => Busy(() => CatOps.Rename(this, c))));
            cat.Items.Add(M(T("自动归类…", "Auto-sort rules…"), () => Busy(() => { CatOps.EditRules(this, c); return 0; })));
            cat.Items.Add(M(T("删除分类…", "Delete category…"), () => Busy(() => CatOps.Delete(c)), st.Cats.Count > 1));
            m.Items.Add(cat);
            m.Items.Add(M(T("找回移除的…", "Restore removed…"), () => Busy(() => { CatOps.Restore(this); return 0; })));
            m.Items.Add(M(Sets_, App.Current.ShowSettings));
            return m;
        }

        // ---- 拖动：窗口内拖动排序；从外面拖文件进来添加 ----
        static ListBoxItem At(object src) { var d = src as DependencyObject; while (d != null && !(d is ListBoxItem)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return (ListBoxItem)d; }
        void DragItem(object s, MouseEventArgs e)
        {
            if (_cat == Everywhere) return; // 搜索窗口不属于哪个分类，不排序
            if (_downItem == null || e.LeftButton != MouseButtonState.Pressed || _search.Text != "") return;
            if (((Item)_downItem.Tag).Guest) return;
            var p = e.GetPosition(this); if (Math.Abs(p.X - _down.X) < 8 && Math.Abs(p.Y - _down.Y) < 8) return;
            var li = _downItem; _downItem = null; li.Opacity = .4;
            if (!_hub) ShowTargets(); // 总窗口里直接拖到底下的分类上
            try { Busy(() => DragDrop.DoDragDrop(li, new DataObject(typeof(Item), li.Tag), DragDropEffects.Move)); }
            finally { _head.Visibility = Visibility.Visible; _targets.Visibility = Visibility.Collapsed; li.Opacity = 1; }
        }
        void Dropped(object s, DragEventArgs e)
        {
            var over = At(e.OriginalSource)?.Tag as Item; e.Handled = true; if (_cat == Everywhere) return;
            if (e.Data.GetData(typeof(Item)) is Item i && _cat.Items.Contains(i))
            {
                if (!App.Store.Reorder(_cat, Picked, i, over)) return;
            }
            else if (e.Data.GetData(DataFormats.FileDrop) is string[] fs) foreach (var f in fs) App.Store.Add(_cat, f, false);
            else return;
            App.Store.Save(); App.Current.Changed();
        }
    }
}
