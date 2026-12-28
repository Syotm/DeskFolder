using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DeskFolder
{
    /// 分类窗口的「舞台」：自己画毛玻璃、边框、阴影，并负责弹出/收起动画。
    /// 窗口比面板大一圈，水泡可以从任务栏图标处冒出来、鼓出边界再弹回去。
    class Stage : Grid
    {
        public static readonly string[][] Styles = {
            new[]{"bubble","水泡","从点的图标里冒出来，鼓一下再定住。","Bubble","Rises out of the icon you click, swells, then settles."}, new[]{"jelly","果冻","原地弹出来，上下晃两下。","Jelly","Pops up in place and wobbles."}, new[]{"ripple","涟漪","从点的位置一圈圈荡开。","Ripple","Spreads out in a ring from where you click."},
            new[]{"drawer","抽屉","从任务栏里拉出来。","Drawer","Pulls up out of the taskbar."}, new[]{"slide","上滑","轻轻滑上来，最安静。","Slide","Glides up gently. The quietest one."}, new[]{"zoom","缩放","由小变大淡入。","Zoom","Grows and fades in."}, new[]{"none","无动画","直接出现。","None","Just appears."} };
        public static string Label(string[] a) => a[L.En ? 3 : 1]; public static string Note(string[] a) => a[L.En ? 4 : 2];
        public const double Radius = 12, Edge = 44;

        readonly Shade _shadow = new Shade { IsHitTestVisible = false }; readonly Image _glass = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false }; readonly Rectangle _tint = new Rectangle();
        readonly Grid _host = new Grid(); readonly Path _line = new Path { StrokeThickness = 1, IsHitTestVisible = false }, _gloss = new Path { IsHitTestVisible = false }; readonly Ellipse _shine = new Ellipse { IsHitTestVisible = false }, _ring = new Ellipse { StrokeThickness = 2, IsHitTestVisible = false };
        readonly RectangleGeometry _shape = new RectangleGeometry(); readonly ScaleTransform _sc = new ScaleTransform(); readonly TranslateTransform _tr = new TranslateTransform();
        Rect _p; Point _o; double _blur = 1; string _style; bool _open; Action _done; readonly Stopwatch _clock = new Stopwatch(); bool _running; double _t, _last;

        public Stage(UIElement content)
        {
            ClipToBounds = false; _host.Children.Add(content);
            _host.RenderTransform = new TransformGroup { Children = { _sc, _tr } };
            foreach (FrameworkElement e in new FrameworkElement[] { _glass, _host, _shine, _ring }) { e.HorizontalAlignment = HorizontalAlignment.Left; e.VerticalAlignment = VerticalAlignment.Top; }
            _tint.Clip = _shape; _line.Data = _shape; _gloss.Data = _shape; _line.SetResourceReference(Shape.StrokeProperty, "Line");
            // 水泡边缘：中间清透，越靠边越亮，带一点青到粉的虹彩
            _gloss.Fill = new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb(0, 255, 255, 255), .74), new GradientStop(Color.FromArgb(34, 150, 225, 255), .87), new GradientStop(Color.FromArgb(70, 255, 185, 225), .95), new GradientStop(Color.FromArgb(150, 235, 250, 255), 1) } };
            _gloss.Stroke = new LinearGradientBrush(Color.FromArgb(230, 255, 255, 255), Color.FromArgb(60, 170, 220, 255), 70); _gloss.StrokeThickness = 1.6;
            _shine.Fill = new RadialGradientBrush(Color.FromArgb(235, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)); _shine.RenderTransformOrigin = new Point(.5, .5); _shine.RenderTransform = new RotateTransform(-28); _ring.Stroke = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)); _ring.Opacity = _shine.Opacity = _gloss.Opacity = 0;
            foreach (var e in new UIElement[] { _shadow, new Grid { Children = { _glass }, Clip = _shape, IsHitTestVisible = false }, _tint, _host, _line, _gloss, _shine, _ring }) Children.Add(e);
        }

        /// solid：0 = 完全透明，100 = 不透。15 以内模糊也跟着一起淡掉，到 0 就是一块清玻璃
        public void Look(bool dark, int solid)
        {
            byte a = (byte)Math.Max(1, Math.Round(255 * solid / 100.0)); // 至少留 1，否则空白处点不中，会点到后面去
            _tint.Fill = new SolidColorBrush(dark ? Color.FromArgb(a, 0x1A, 0x1C, 0x20) : Color.FromArgb(a, 0xF4, 0xF6, 0xFA));
            _glass.Opacity = _blur = Math.Min(1, solid / 15.0); _shadow.Visibility = solid < 4 ? Visibility.Hidden : Visibility.Visible;
        }

        /// 全部以窗口内坐标（dip）给出。screen 是背景图对应的屏幕范围
        public void Layout(Rect panel, Point origin, Rect screen)
        {
            bool grew = _p.Height > 0 && _p != panel; _p = panel; _o = origin; _host.Width = panel.Width; _host.Height = panel.Height; _host.Margin = new Thickness(panel.X, panel.Y, 0, 0);
            _glass.Width = screen.Width; _glass.Height = screen.Height; _glass.Margin = new Thickness(screen.X, screen.Y, -screen.Width, -screen.Height);
            _shadow.At = panel;
            if (!_running) { Rest(); if (grew) Seal(); }
        }

        public bool HasBackdrop => _glass.Source != null;
        public ImageSource ImageData => _glass.Source;
        public ImageSource Backdrop { set => _glass.Source = value; }

        void Set(Rect r, double radius) { _shape.Rect = r; _shape.RadiusX = _shape.RadiusY = Math.Max(0, Math.Min(radius, Math.Min(r.Width, r.Height) / 2)); }
        void Rest()
        {
            if (_follow != null) { _follow(0); _follow = null; _shadow.At = _p; }
            Set(_p, Radius); _sc.ScaleX = _sc.ScaleY = 1; _tr.X = _tr.Y = 0; _host.Opacity = _shadow.Opacity = 1; Opacity = 1; Clip = _host.Clip = null; _gloss.Opacity = _shine.Opacity = _ring.Opacity = 0; _host.IsHitTestVisible = true;
        }

        public void Play(string style, bool open, Action done)
        {
            Stop(); _style = style; _open = open; _done = done; Rest(); _host.IsHitTestVisible = open;
            if (style == "none") { Finish(); return; }
            _running = true; _clock.Reset(); _t = _last = 0; Frame(0); CompositionTarget.Rendering += Tick;
        }
        /// 换分类时面板高度变了：从原来的样子平滑过渡。只移动画面，不重新排版。follow 收到画面这一刻偏移了多少，让底下那一排留在原地
        Action<double> _follow; const string Morphing = "morph";
        public Rect Shown => _shape.Rect;
        public bool CanMorph => !_running || _style == Morphing;
        /// 上下两条边各挂一根不回弹的弹簧。中途又换分类时，带着现在的速度接着走，不会顿一下
        double _top, _end, _vTop, _vEnd;
        public void Morph(Rect was, Action<double> follow, Action done)
        {
            bool going = _running && _style == Morphing; double a = going ? _vTop : 0, b = going ? _vEnd : 0; Stop(); Rest();
            if (Math.Abs(was.Y - _p.Y) + Math.Abs(was.Bottom - _p.Bottom) < 1) { done?.Invoke(); return; }
            _follow = follow; _top = was.Y; _end = was.Bottom; _vTop = a; _vEnd = b; _style = Morphing; _open = true; _done = done; _running = true; _clock.Reset(); _last = 0; Pose(); CompositionTarget.Rendering += Tick;
        }
        static void Pull(ref double x, ref double v, double to, double h) { const double W = 18; double d = x - to, c = v + W * d, e = Math.Exp(-W * h); x = to + (d + c * h) * e; v = (v - W * c * h) * e; }
        /// Windows 11 里已经在屏幕上的东西换位置用的曲线：起步顺，收尾慢
        public static System.Windows.Media.Animation.KeySpline Glide => new System.Windows.Media.Animation.KeySpline(.45, .45, 0, 1);
        void Pose()
        {
            var r = new Rect(_p.X, _top, _p.Width, Math.Max(1, _end - _top)); Set(r, Radius);
            double dy = _top - _p.Y; _tr.Y = dy; _host.Clip = new RectangleGeometry(new Rect(0, 0, _p.Width, r.Height)); // 搜索框跟着上边走，分类那一排不动
            _shadow.At = r; _follow(dy);
        }

        /// 面板外面的一圈阴影，用渐变直接画出来。只画在面板外面，玻璃才透；大小变化时也只是重画几块渐变，不用做模糊
        class Shade : FrameworkElement
        {
            const double In = Radius, Far = 26, Down_ = 5; Rect _at; public Rect At { get => _at; set { if (_at == value) return; _at = value; InvalidateVisual(); } }
            static readonly double[] Level = { .46, .42, .36, .25, .16, .09, .034, .01, 0 }, Dist = { -12, -8, -5, 0, 4, 8, 13, 18, 26 };
            static GradientStopCollection Stops() { var g = new GradientStopCollection(); for (int i = 0; i < Level.Length; i++) g.Add(new GradientStop(Color.FromArgb((byte)Math.Round(255 * Level[i]), 0, 0, 0), (Dist[i] + In) / (In + Far))); return g; }
            static T Ice<T>(T b) where T : Brush { b.Freeze(); return b; }
            static readonly Brush Up = Ice(new LinearGradientBrush(Stops(), new Point(0, 1), new Point(0, 0))), Down = Ice(new LinearGradientBrush(Stops(), new Point(0, 0), new Point(0, 1))), Left = Ice(new LinearGradientBrush(Stops(), new Point(1, 0), new Point(0, 0))), Right = Ice(new LinearGradientBrush(Stops(), new Point(0, 0), new Point(1, 0)));
            static Brush Corner(double x, double y) => Ice(new RadialGradientBrush(Stops()) { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = 1, RadiusY = 1 });
            static readonly Brush TL = Corner(1, 1), TR = Corner(0, 1), BL = Corner(1, 0), BR = Corner(0, 0);
            protected override void OnRender(DrawingContext d)
            {
                if (_at.Width < 2 * In || _at.Height < 2 * In) return; double n = In + Far, l = _at.X + In, r = _at.Right - In, t = _at.Y + Down_ + In, b = _at.Bottom + Down_ - In;
                d.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(_at.X - Edge, _at.Y - Edge, _at.Width + 2 * Edge, _at.Height + 2 * Edge)), new RectangleGeometry(_at, Radius, Radius)));
                d.DrawRectangle(Up, null, new Rect(l, t - n, r - l, n)); d.DrawRectangle(Down, null, new Rect(l, b, r - l, n)); d.DrawRectangle(Left, null, new Rect(l - n, t, n, b - t)); d.DrawRectangle(Right, null, new Rect(r, t, n, b - t));
                d.DrawRectangle(TL, null, new Rect(l - n, t - n, n, n)); d.DrawRectangle(TR, null, new Rect(r, t - n, n, n)); d.DrawRectangle(BL, null, new Rect(l - n, b, n, n)); d.DrawRectangle(BR, null, new Rect(r, b, n, n)); d.Pop();
            }
        }

        public void Stop() { if (!_running) return; CompositionTarget.Rendering -= Tick; _running = false; _done = null; }
        void Finish() { var d = _done; _done = null; if (_open) { Rest(); Seal(); } else Opacity = 0; d?.Invoke(); }
        /// 动画停下后把整块画面再画两遍：机器忙的时候最后一帧可能没送到屏幕上，留下半圆的边或者缺阴影
        System.Windows.Threading.DispatcherTimer _seal; int _left;
        void Seal()
        {
            if (_seal == null) { _seal = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) }; _seal.Tick += (s, e) => { if (_running || _left-- <= 0) { _seal.Stop(); if (!_running) _host.Opacity = 1; return; } _host.Opacity = _left % 2 == 1 ? .999 : 1; _shadow.InvalidateVisual(); }; }
            _left = 2; _seal.Stop(); _seal.Start();
        }

        /// 所有动画同一个时长：弹出 480 毫秒，收起 200 毫秒，再按设置里的速度快慢
        double Length => (_open ? 480 : 200) * 100.0 / App.Store.Speed;
        void Tick(object s, EventArgs e)
        {
            // 画出第一帧才开始计时；某一帧卡得太久也最多走五分之一，不会直接跳到结尾
            if (!_clock.IsRunning) { _clock.Start(); return; }
            double now = _clock.Elapsed.TotalMilliseconds; if (now - _last < 1) return;
            if (_style == Morphing)
            {
                double h = Math.Min(34, now - _last) / 1000 * App.Store.Speed / 100; _last = now; Pull(ref _top, ref _vTop, _p.Y, h); Pull(ref _end, ref _vEnd, _p.Bottom, h);
                if (Math.Abs(_top - _p.Y) + Math.Abs(_end - _p.Bottom) < .3 && Math.Abs(_vTop) + Math.Abs(_vEnd) < 8) { CompositionTarget.Rendering -= Tick; _running = false; Finish(); return; }
                Pose(); return;
            }
            _t += Math.Min(Length / 5, now - _last); _last = now; double t = _t / Length;
            if (t >= 1) { CompositionTarget.Rendering -= Tick; _running = false; Finish(); return; }
            Frame(t);
        }

        // ---- 曲线 ----
        static double Clamp(double v) => Math.Max(0, Math.Min(1, v));
        static double Smooth(double v) { v = Clamp(v); return v * v * (3 - 2 * v); }
        static double Out(double v) { v = 1 - Clamp(v); return 1 - v * v * v; }
        static double In(double v) { v = Clamp(v); return v * v * v; }
        static double Mix(double a, double b, double t) => a + (b - a) * t;
        /// 阻尼弹簧，冲过头的部分按 over 缩小
        static double Spring(double t, double damp, double freq, double over) { if (t <= 0) return 0; double v = 1 - Math.Exp(-damp * t) * Math.Cos(freq * t); return v > 1 ? 1 + (v - 1) * over : v; }

        /// 把面板内容按 r 相对面板的比例缩放、移动
        void Fit(Rect r) { _sc.ScaleX = r.Width / _p.Width; _sc.ScaleY = r.Height / _p.Height; _tr.X = r.X - _p.X; _tr.Y = r.Y - _p.Y; }

        public void Frame(double t)
        {
            switch (_style)
            {
                case "bubble": Bubble(t); break;
                case "jelly":
                    if (_open)
                    {
                        double sx = Mix(.72, 1, Spring(t, 6, 15, .55)), sy = Mix(.45, 1, Spring(t - .03, 5.5, 14, .6)), w = _p.Width * sx, h = _p.Height * sy; bool top = _o.Y < _p.Y; // 贴着任务栏那条边不动
                        var r = new Rect(_p.X + (_p.Width - w) / 2, top ? _p.Y : _p.Bottom - h, w, h); Set(r, Radius + 14 * (1 - Smooth(t * 2))); Fit(r); Opacity = Smooth(t * 7); _shadow.Opacity = Smooth((t - .5) * 2);
                    }
                    else Fade(t, .94);
                    break;
                case "ripple":
                    {
                        var c = new Point(Math.Max(_p.X, Math.Min(_p.Right, _o.X)), Math.Max(_p.Y, Math.Min(_p.Bottom, _o.Y)));
                        double far = Math.Max(Math.Max((c - _p.TopLeft).Length, (c - _p.TopRight).Length), Math.Max((c - _p.BottomLeft).Length, (c - _p.BottomRight).Length)) + 30, q = _open ? Out(t) : 1 - In(t), R = far * q;
                        Clip = new EllipseGeometry(c, R, R); _ring.Width = _ring.Height = 2 * R; _ring.Margin = new Thickness(c.X - R, c.Y - R, -9999, -9999); _ring.Opacity = _open ? .9 * (1 - t) : 0; _host.Opacity = _open ? Smooth(t * 2) : 1;
                    }
                    break;
                case "drawer":
                    {
                        double q = _open ? Spring(t, 7, 6.5, .35) : 1 - In(t), h = Math.Max(1, _p.Height * q); bool top = _o.Y < _p.Y;
                        var r = new Rect(_p.X, top ? _p.Y : _p.Bottom - h, _p.Width, h); Set(r, Radius); _tr.Y = top ? r.Bottom - _p.Bottom : r.Y - _p.Y; _host.Clip = new RectangleGeometry(new Rect(0, Math.Max(0, -_tr.Y), _p.Width, h)); _shadow.Opacity = _open ? Smooth((t - .5) * 2) : 0;
                        if (_open ? t > .97 : false) _host.Clip = null;
                    }
                    break;
                case "slide": { double q = _open ? Out(t) : 1 - In(t); Shift((_o.Y < _p.Y ? -1 : 1) * 22 * (1 - q)); Opacity = q; } break;
                case "zoom": if (_open) { double q = Out(t); Zoom(Mix(.88, 1, q)); Opacity = q; } else Fade(t, .92); break;
            }
        }
        void Shift(double dy) { var r = _p; r.Offset(0, dy); Set(r, Radius); _tr.Y = dy; _shadow.Opacity = 0; if (_open) _shadow.Opacity = Smooth((Opacity - .7) * 3); }
        void Zoom(double s) { double w = _p.Width * s, h = _p.Height * s; var r = new Rect(_p.X + (_p.Width - w) / 2, _p.Y + (_p.Height - h) / 2, w, h); Set(r, Radius); Fit(r); _shadow.Opacity = _open ? Smooth((s - .97) * 33) : 0; }
        void Fade(double t, double to) { Zoom(Mix(1, to, Smooth(t))); Opacity = 1 - Smooth(t); }

        void Bubble(double t)
        {
            const double d0 = 30; double W = _p.Width, H = _p.Height; var mid = new Point(_p.X + W / 2, _p.Y + H / 2); double w, h, round, cx, cy;
            if (_open)
            {
                // 先是一颗圆水泡，边升边长大；长到差不多高时表面撑不住，往两边摊开，横竖差半拍地晃两下
                double ball = Mix(d0, H * .96, Spring(t, 7.5, 7.5, .5)), gx = Spring(t - .2, 7, 10.5, .55), gy = Spring(t - .02, 5.8, 9.2, .75);
                w = Mix(ball, W, gx); h = Mix(ball, H * Mix(.96, 1, Smooth(t * 2)) * (1 - .1 * Math.Exp(-7 * Math.Max(0, t - .2)) * Math.Sin(13 * Math.Max(0, t - .2))), gy); double go = Out(t / .4); cx = Mix(_o.X, mid.X, go); cy = Mix(_o.Y, mid.Y, go);
                round = 1 - Smooth((t - .3) / .4); _host.Opacity = Smooth((t - .27) / .26); Opacity = Smooth(t / .07);
                double wet = 1 - Smooth((t - .38) / .4); _gloss.Opacity = wet * Mix(1, .38, Clamp(gx)); _shine.Opacity = wet * .85; _shadow.Opacity = Smooth((t - .78) / .22);
            }
            else
            {
                double q = Smooth(t); w = Mix(W, d0, q); h = Mix(H, d0, q); double go = In(t) * .9 + q * .1; cx = Mix(mid.X, _o.X, go); cy = Mix(mid.Y, _o.Y, go);
                round = Smooth(t / .5); _host.Opacity = 1 - Smooth(t / .4); Opacity = 1 - Smooth((t - .72) / .28); _gloss.Opacity = Smooth(t / .4); _shine.Opacity = _gloss.Opacity * .9; _shadow.Opacity = 0;
            }
            w = Math.Max(4, w); h = Math.Max(4, h); var r = new Rect(cx - w / 2, cy - h / 2, w, h); Set(r, Mix(Radius, Math.Min(w, h) / 2, round)); Fit(r);
            // 左上角的高光点，跟着水泡变大
            double m = Math.Min(w, h), sw = m * .3, sh = m * .15; _shine.Width = sw; _shine.Height = sh; _shine.Margin = new Thickness(r.X + m * .14, r.Y + m * .15, -9999, -9999);
        }

        // ---- 毛玻璃：抓屏 → 缩小 → 模糊 ----
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI b, uint use, out IntPtr bits, IntPtr sec, uint off);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int m);
        [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr p);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint op);
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, Img, XP, YP, Used, Imp, C; }

        /// 抓一整块屏幕当玻璃背景。缩到 1/6 再模糊，又快又匀
        public static BitmapSource Capture(RECT m)
        {
            const int f = 6; int w = Math.Max(1, m.W / f), h = Math.Max(1, m.H / f); IntPtr scr = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(scr), bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                var b = new BMI { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; bmp = CreateDIBSection(dc, ref b, 0, out var bits, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) return null;
                old = SelectObject(dc, bmp); SetStretchBltMode(dc, 4); SetBrushOrgEx(dc, 0, 0, IntPtr.Zero);
                if (!StretchBlt(dc, 0, 0, w, h, scr, m.Left, m.Top, m.W, m.H, 0x00CC0020)) return null;
                var d = new byte[w * h * 4]; Marshal.Copy(bits, d, 0, d.Length); var e = new byte[d.Length];
                for (int i = 0; i < 3; i++) { Box(d, e, w, h, 4); Box(e, d, h, w, 4); } // 每次模糊一个方向并转置，两次一轮
                for (int i = 0; i < d.Length; i += 4) { int y = (d[i] * 29 + d[i + 1] * 150 + d[i + 2] * 77) >> 8; for (int c = 0; c < 3; c++) d[i + c] = (byte)Math.Max(0, Math.Min(255, y + (d[i + c] - y) * 5 / 4)); d[i + 3] = 255; } // 颜色提一点，隔着玻璃才不发灰
                var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, d, w * 4); r.Freeze(); return r;
            }
            catch (Exception x) { App.Log(x); return null; }
            finally { if (old != IntPtr.Zero) SelectObject(dc, old); if (bmp != IntPtr.Zero) Native.DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, scr); }
        }
        static void Box(byte[] s, byte[] o, int w, int h, int r)
        {
            int n = 2 * r + 1;
            for (int y = 0; y < h; y++) for (int c = 0; c < 3; c++)
                {
                    int row = y * w * 4 + c, sum = 0; for (int i = -r; i <= r; i++) sum += s[row + Math.Max(0, Math.Min(w - 1, i)) * 4];
                    for (int x = 0; x < w; x++) { o[(x * h + y) * 4 + c] = (byte)(sum / n); sum += s[row + Math.Min(w - 1, x + r + 1) * 4] - s[row + Math.Max(0, x - r) * 4]; }
                }
        }
    }
}
