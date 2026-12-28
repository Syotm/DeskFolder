using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace DeskFolder
{
    /// 图标下面的软件名：提前画成一张图，切换分类时直接贴上去，不用临时排字、算影子。同样的字只画一次
    class Word : FrameworkElement
    {
        static readonly System.Collections.Generic.Dictionary<string, ImageSource> Done = new System.Collections.Generic.Dictionary<string, ImageSource>();
        readonly string _text; readonly double _size, _max, _k, _tall; readonly bool _wrap; readonly int _pad; readonly FormattedText[] _lines; Brush _ink = Brushes.White; bool? _dark; ImageSource _img; string _key;

        public Word(string text, double size, double max, bool wrap, double k)
        {
            _text = text; _size = size; _wrap = wrap; _k = k; _pad = (int)Math.Ceiling(10 * k); _max = Math.Ceiling(max * k) / k;
            _lines = Array.ConvertAll(wrap ? new[] { text } : text.Split('\n'), s => { var f = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Brushes.Black, null, TextFormattingMode.Ideal, k) { MaxTextWidth = _max, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis, LineHeight = 16 }; if (wrap) f.MaxTextHeight = 33; else f.MaxLineCount = 1; return f; });
            double h = 0; foreach (var f in _lines) h += f.Height; _tall = Math.Ceiling(h * k) / k; IsHitTestVisible = false;
        }

        /// ink = 字的颜色；dark：null = 不描影，true = 深色影子（配白字），false = 浅色影子（配黑字）
        public void Look(Brush ink, bool? dark)
        {
            string key = string.Join("|", _size, _max, _k, _wrap, dark, ink, _text); if (key == _key) return;
            _key = key; _ink = ink; _dark = dark; _img = null; InvalidateVisual();
        }

        public bool Ready => _img != null;
        public void Bake()
        {
            if (_img != null || _key == null || Done.TryGetValue(_key, out _img)) return;
            var g = new GeometryGroup { FillRule = FillRule.Nonzero }; double y = 0; foreach (var f in _lines)
            {
                var one = f.BuildGeometry(new Point(0, y)); y += f.Height; if (one == null || one.Bounds.IsEmpty) continue;
                double off = _max / 2 - (one.Bounds.X + one.Bounds.Width / 2); if (Math.Abs(off) > 1.5) one = new GeometryGroup { FillRule = FillRule.Nonzero, Children = { one }, Transform = new TranslateTransform(Math.Round(off * _k) / _k, 0) }; // 系统没居中的话自己挪
                g.Children.Add(one);
            }
            g.Freeze();
            var all = new ContainerVisual { Offset = new Vector(_pad / _k, _pad / _k) };
            if (_dark != null)
            {
                var halo = new DrawingVisual { Effect = Lit.Soft, Opacity = Lit.Strong(_dark.Value) }; var b = _dark.Value ? Brushes.Black : Brushes.White; var pen = new Pen(b, Lit.Fat) { LineJoin = PenLineJoin.Round }; pen.Freeze();
                using (var d = halo.RenderOpen()) d.DrawGeometry(b, pen, g); all.Children.Add(halo);
            }
            var face = new DrawingVisual(); using (var d = face.RenderOpen()) d.DrawGeometry(_ink, null, g); all.Children.Add(face);
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Round(_max * _k) + 2 * _pad, (int)Math.Round(_tall * _k) + 2 * _pad, 96 * _k, 96 * _k, PixelFormats.Pbgra32); bmp.Render(all); bmp.Freeze();
            if (Done.Count > 600) Done.Clear(); Done[_key] = _img = bmp;
        }

        protected override Size MeasureOverride(Size s) => new Size(_max, _tall);
        protected override void OnRender(DrawingContext d) { Bake(); if (_img != null) d.DrawImage(_img, new Rect(-_pad / _k, -_pad / _k, _img.Width, _img.Height)); }
    }

    /// 分类名、标题、分类名用的字。系统画小字只在横向做平滑，斜笔画会有台阶；这里按轮廓画，两个方向都平滑。
    /// 排版还是交给 TextBlock（看不见，只占位置），这里照着它的大小把字画出来；影子是垫在后面的另一层，不会弄花字的边缘
    class Lit : Grid
    {
        public readonly TextBlock Main; readonly Ink _ink, _halo; readonly Border _back;
        public const double Fat = 2.4; public static double Strong(bool dark) => dark ? .65 : .7;
        public static readonly Effect Soft = Ice(new BlurEffect { Radius = 6, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance });
        static T Ice<T>(T e) where T : Freezable { e.Freeze(); return e; }

        public Lit(TextBlock t)
        {
            Main = t; t.Opacity = 0; _ink = new Ink(t, 0); _halo = new Ink(t, Fat) { Effect = Soft };
            _back = new Border { Child = _halo, IsHitTestVisible = false, Visibility = Visibility.Collapsed }; Children.Add(t); Children.Add(_back); Children.Add(_ink);
        }

        /// null = 不描影，true = 深色影子（配白字），false = 浅色影子（配黑字）
        public void Glow(bool? dark)
        {
            _back.Visibility = dark == null ? Visibility.Collapsed : Visibility.Visible; _back.Opacity = Strong(dark == true);
            _halo.Paint = dark == true ? Brushes.Black : Brushes.White;
        }

        class Ink : FrameworkElement
        {
            static readonly DependencyProperty TextProperty = P("Text", typeof(string), ""), ForeProperty = P("Fore", typeof(Brush), null), PaintProperty = P("Paint", typeof(Brush), null), WideProperty = P("Wide", typeof(double), 0.0), TallProperty = P("Tall", typeof(double), 0.0), VisProperty = P("Vis", typeof(Visibility), Visibility.Visible);
            static DependencyProperty P(string n, Type t, object d) => DependencyProperty.Register(n, t, typeof(Ink), new FrameworkPropertyMetadata(d, FrameworkPropertyMetadataOptions.AffectsRender));
            readonly TextBlock _t; readonly double _pen; public Brush Paint { set => SetValue(PaintProperty, value); }
            public Ink(TextBlock t, double pen)
            {
                _t = t; _pen = pen; IsHitTestVisible = false;
                void B(DependencyProperty mine, DependencyProperty his) => SetBinding(mine, new Binding(his.Name) { Source = t });
                B(TextProperty, TextBlock.TextProperty); B(ForeProperty, TextBlock.ForegroundProperty); B(VisProperty, VisibilityProperty); B(MarginProperty, MarginProperty); B(HorizontalAlignmentProperty, HorizontalAlignmentProperty); B(VerticalAlignmentProperty, VerticalAlignmentProperty);
                SetBinding(WideProperty, new Binding("ActualWidth") { Source = t }); SetBinding(TallProperty, new Binding("ActualHeight") { Source = t }); SetBinding(WidthProperty, new Binding("ActualWidth") { Source = t }); SetBinding(HeightProperty, new Binding("ActualHeight") { Source = t });
            }
            protected override void OnRender(DrawingContext d)
            {
                double w = _t.ActualWidth, h = _t.ActualHeight; if (w < 1 || h < 1 || string.IsNullOrEmpty(_t.Text) || _t.Visibility != Visibility.Visible) return;
                bool wrap = _t.TextWrapping != TextWrapping.NoWrap; var g = new GeometryGroup { FillRule = FillRule.Nonzero }; double y = 0;
                foreach (var line in wrap ? new[] { _t.Text } : _t.Text.Split('\n')) // 不换行的字一行一行画，太长就在行尾截断
                {
                    var f = new FormattedText(line, CultureInfo.CurrentUICulture, _t.FlowDirection, new Typeface(_t.FontFamily, _t.FontStyle, _t.FontWeight, _t.FontStretch), _t.FontSize, Brushes.Black, null, TextFormattingMode.Ideal, VisualTreeHelper.GetDpi(this).PixelsPerDip)
                    { MaxTextWidth = w + 1, TextAlignment = _t.TextAlignment, Trimming = _t.TextTrimming };
                    if (!double.IsNaN(_t.LineHeight)) f.LineHeight = _t.LineHeight; if (wrap) f.MaxTextHeight = h + 1; else f.MaxLineCount = 1;
                    var one = f.BuildGeometry(new Point(-.5, y)); if (one != null) g.Children.Add(one); y += f.Height;
                }
                g.Freeze();
                if (_pen > 0) { var b = (Brush)GetValue(PaintProperty); var p = new Pen(b, _pen) { LineJoin = PenLineJoin.Round }; p.Freeze(); d.DrawGeometry(b, p, g); } else d.DrawGeometry(_t.Foreground, null, g);
            }
        }
    }

    /// 选中分类后面那块果冻。左右两条边各挂一根弹簧，前面的边先到，后面的跟上；拉长时变细，刹住时挤一下，再晃两下停住
    class Jelly : FrameworkElement
    {
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(Jelly), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        const double High = 40, Round = 9, Room = 4; // 平时的高度、圆角，上下各留多少给它鼓起来
        double _a, _b, _va, _vb, _ta, _tb, _s, _vs, _last; bool _on, _hit; readonly Stopwatch _clock = new Stopwatch();
        /// 这一下的力气：跳得远的晃得多一点
        double _kick;

        public Jelly() { Unloaded += (s, e) => Rest(); IsVisibleChanged += (s, e) => { if (!IsVisible) Rest(); }; }
        public bool Moving => _on;

        public void To(double a, double b, bool move)
        {
            if (a == _ta && b == _tb && _b > _a) return; // 已经在往那边走，刷新红点时别打断它
            _kick = Math.Min(1, .62 + Math.Abs(a - _ta) / 420); _ta = a; _tb = b; _hit = false;
            if (!move || _b <= _a) { Rest(); return; }
            if (_on) return;
            _on = true; _clock.Reset(); _last = 0; CompositionTarget.Rendering += Tick;
        }

        void Rest() { if (_on) CompositionTarget.Rendering -= Tick; _on = false; _a = _ta; _b = _tb; _va = _vb = _s = _vs = 0; InvalidateVisual(); }

        void Tick(object o, EventArgs e)
        {
            if (!_clock.IsRunning) { _clock.Start(); return; } // 画出第一帧才开始计时
            double now = _clock.Elapsed.TotalSeconds, dt = Math.Min(.034, now - _last) * App.Store.Speed / 100; if (now - _last < .001) return; _last = now;
            for (double left = dt; left > 0; left -= .002) Step(Math.Min(.002, left));
            if (Still) { Rest(); return; }
            InvalidateVisual();
        }

        bool Still => Math.Abs(_a - _ta) + Math.Abs(_b - _tb) < .25 && Math.Abs(_va) + Math.Abs(_vb) < 6 && Math.Abs(_s) < .012 && Math.Abs(_vs) < .25;

        void Step(double h)
        {
            bool right = _ta + _tb > _a + _b;
            // 前面那条边拉得紧，后面那条拖着
            Pull(ref _a, ref _va, _ta, right ? 19 : 30, h); Pull(ref _b, ref _vb, _tb, right ? 30 : 19, h);
            double gap = Math.Abs(_ta + _tb - _a - _b) / 2;
            if (!_hit && gap < 5) { _hit = true; _vs -= 5.2 * _kick; } // 到站：惯性把它挤扁一下
            _vs += (-28 * 28 * _s - 2 * .2 * 28 * _vs) * h; _s += _vs * h;
        }
        static void Pull(ref double x, ref double v, double to, double w, double h) { v += (w * w * (to - x) - 2 * .74 * w * v) * h; x += v * h; }

        protected override void OnRender(DrawingContext d)
        {
            double full = _tb - _ta, w = _b - _a; if (full <= 0 || w <= 1) return;
            double pull = Math.Max(-.35, Math.Min(1.2, w / full - 1)); // 比原来长了多少
            double s = Math.Max(-.18, Math.Min(.18, _s)), cx = (_a + _b) / 2;
            w *= 1 + s * .55; double hi = Math.Max(26, Math.Min(High + 2 * Room, High * (1 - s) * Math.Pow(1 + pull, -.32)));
            double waist = Math.Max(-2.5, Math.Min(5, pull * 7 + s * 14)); // 正 = 中间收腰，负 = 鼓肚子
            double end = Math.Max(0, Math.Min(5, Math.Abs(pull) * 6 + Math.Abs(s) * 14)), r = Math.Min(hi / 2, Round + Math.Abs(pull) * 12 + Math.Abs(s) * 30);
            double l = cx - w / 2, q = cx + w / 2, my = ActualHeight / 2, t = my - hi / 2, b = my + hi / 2; const double K = .5523;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(l + r, t), true, true);
                c.BezierTo(new Point(l + r + (w - 2 * r) * .33, t + waist), new Point(q - r - (w - 2 * r) * .33, t + waist), new Point(q - r, t), true, true);
                c.BezierTo(new Point(q - r * (1 - K), t), new Point(q, t + r * (1 - K)), new Point(q, t + r), true, true);
                c.BezierTo(new Point(q + end * .6, my - (hi / 2 - r) * .4), new Point(q + end * .6, my + (hi / 2 - r) * .4), new Point(q, b - r), true, true);
                c.BezierTo(new Point(q, b - r * (1 - K)), new Point(q - r * (1 - K), b), new Point(q - r, b), true, true);
                c.BezierTo(new Point(q - r - (w - 2 * r) * .33, b - waist), new Point(l + r + (w - 2 * r) * .33, b - waist), new Point(l + r, b), true, true);
                c.BezierTo(new Point(l + r * (1 - K), b), new Point(l, b - r * (1 - K)), new Point(l, b - r), true, true);
                c.BezierTo(new Point(l - end * .6, my + (hi / 2 - r) * .4), new Point(l - end * .6, my - (hi / 2 - r) * .4), new Point(l, t + r), true, true);
                c.BezierTo(new Point(l, t + r * (1 - K)), new Point(l + r * (1 - K), t), new Point(l + r, t), true, true);
            }
            g.Freeze(); d.DrawGeometry((Brush)GetValue(FillProperty), null, g);
        }
    }

    /// 查卡顿用。data 里有 frames.txt 时，把每次换分类后 0.8 秒内每一帧隔了多少毫秒记进去；没有这个文件就什么都不做
    static class Frames
    {
        static readonly string Log = System.IO.Path.Combine(Store.Data, "frames.txt"); static readonly bool On = System.IO.File.Exists(Log);
        static readonly Stopwatch Watch = new Stopwatch(); static readonly System.Collections.Generic.List<int> Gaps = new System.Collections.Generic.List<int>(); static double _last; static bool _busy;
        public static void Go() { if (!On) return; if (_busy) End(); Gaps.Clear(); _last = 0; _busy = true; Watch.Restart(); CompositionTarget.Rendering += Tick; }
        static void Tick(object s, EventArgs e) { double n = Watch.Elapsed.TotalMilliseconds; if (n - _last < 1) return; Gaps.Add((int)Math.Round(n - _last)); _last = n; if (n > 800) End(); }
        static void End()
        {
            CompositionTarget.Rendering -= Tick; _busy = false;
            try { var f = new System.IO.FileInfo(Log); if (f.Exists && f.Length > 200000) return; System.IO.File.AppendAllText(Log, DateTime.Now.ToString("HH:mm:ss ") + Gaps.Count + " | " + string.Join(" ", Gaps) + Environment.NewLine); } catch { }
        }
    }
}
