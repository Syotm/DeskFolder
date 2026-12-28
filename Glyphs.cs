using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskFolder
{
    /// 图标库。glyphs.txt 每行一个图案：id|名称|关键词|默认颜色|后层|前层|挖空；
    /// 每层由 ~ 分隔的笔画组成，F=填充 R=填充并加圆角描边 S=只描边，数字是线宽。
    class Glyph
    {
        public string Id, Name, Tint; public string[] Keys; Tuple<char, double, Geometry>[] _back, _front, _cut;
        // 色板：名字 → 上浅下深两种颜色。前 9 个给「猜颜色」用，不要动顺序
        static readonly string[][] Swatch = {
            new[]{"紫","#8A63FF","#5227D6"}, new[]{"蓝","#3B95FF","#1150CC"}, new[]{"青","#16A5B8","#0B6B80"}, new[]{"绿","#34C46B","#0B8344"}, new[]{"琥珀","#E89A10","#B06A00"},
            new[]{"橙粉","#FF8748","#E22E70"}, new[]{"红","#F05A52","#B3261E"}, new[]{"玫红","#E0559F","#A8246B"}, new[]{"棕","#A67C55","#6B4A30"}, new[]{"灰","#7E8CA6","#47536B"},
            new[]{"樱花粉","#FF9EBB","#E0608A"}, new[]{"珊瑚","#FF7F6B","#D94A3A"}, new[]{"橙","#FF9330","#D95F00"}, new[]{"柠檬黄","#FFD84A","#E0A800"}, new[]{"草绿","#93CC3A","#5B8F12"},
            new[]{"薄荷","#4FD8B4","#159A7C"}, new[]{"天蓝","#5CC8FA","#1B8FD0"}, new[]{"靛蓝","#5B6CF0","#2F3BB0"}, new[]{"薰衣草","#B79CF5","#7F5FD0"}, new[]{"葡萄紫","#A24BD8","#6A1F9C"},
            new[]{"酒红","#A83250","#661528"}, new[]{"墨绿","#2F7D62","#134636"}, new[]{"藏青","#33528F","#14274F"}, new[]{"石墨","#4A4F5A","#1E2128"}, new[]{"珍珠白","#F4F6FA","#C3CAD6"},
            new[]{"极光","#3FE0B0","#3A6FE8"}, new[]{"日落","#FFB347","#E0407A"}, new[]{"霓虹","#FF5FA2","#6A3DF0"} };
        /// 界面上的排列：先走一圈彩虹，再是中性色和双色
        public static readonly string[] Shown = "红 珊瑚 橙 琥珀 柠檬黄 草绿 绿 墨绿 薄荷 青 天蓝 蓝 靛蓝 藏青 紫 薰衣草 葡萄紫 玫红 樱花粉 酒红 棕 灰 石墨 珍珠白 橙粉 日落 霓虹 极光".Split(' ');
        public static readonly string[] Colors = Swatch.Select(a => a[0]).ToArray();
        static readonly Dictionary<string, string[]> Pal = Swatch.ToDictionary(a => a[0], a => new[] { a[1], a[2] });
        public const string Letter = "letter";
        static List<Glyph> _all;

        public static List<Glyph> All
        {
            get
            {
                if (_all != null) return _all;
                using (var r = new StreamReader(typeof(Glyph).Assembly.GetManifestResourceStream("glyphs.txt")))
                    _all = r.ReadToEnd().Split('\n').Where(l => l.Contains("|")).Select(l => l.Trim('\r').Split('|')).Select(a => new Glyph
                    { Id = a[0], Name = a[1], Keys = a[2].ToLowerInvariant().Split(','), Tint = a[3], _back = Parse(a[4]), _front = Parse(a[5]), _cut = Parse(a[6]) }).ToList();
                return _all;
            }
        }

        static Tuple<char, double, Geometry>[] Parse(string s) => s.Split(new[] { '~' }, StringSplitOptions.RemoveEmptyEntries).Select(x =>
        {
            int i = x.IndexOf(':'); var g = Geometry.Parse(x.Substring(i + 1)); g.Freeze();
            return Tuple.Create(x[0], double.Parse(x.Substring(1, i - 1), System.Globalization.CultureInfo.InvariantCulture), g);
        }).ToArray();

        /// color 可以是色板里的名字，也可以是 "#RRGGBB"。i：0 上面的颜色，1 下面的颜色
        public static Color C(string color, int i)
        {
            string x = Hex(color); if (x == null || Pal.ContainsKey(color)) return (Color)ColorConverter.ConvertFromString((Pal.TryGetValue(color ?? "", out var p) ? p : Pal["灰"])[i]);
            var c = (Color)ColorConverter.ConvertFromString(x); return i == 0 ? c : Deep(c);
        }

        /// 认出色号：#07C160、07c160、#0C6 都行；认不出返回 null
        public static string Hex(string s)
        {
            s = (s ?? "").Trim().TrimStart('#', '＃'); if (s.Length == 3) s = string.Concat(s.Select(c => new string(c, 2)));
            return s.Length == 6 && s.All(Uri.IsHexDigit) ? "#" + s.ToUpperInvariant() : null;
        }

        /// 给界面显示用的色号
        public static string HexOf(string color) { var c = C(color, 0); return $"#{c.R:X2}{c.G:X2}{c.B:X2}"; }

        // 自选颜色的下半截：压暗；越浅的颜色压得越少，黄色压暗时往橙偏，免得发脏
        static Color Deep(Color c)
        {
            double m = Light(c), k = .6 + .25 * m * m; double g = c.R > 180 && c.G > 130 && c.B < 120 ? .9 : 1;
            return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k * g), (byte)(c.B * k));
        }
        static double Light(Color c) => (.299 * c.R + .587 * c.G + .114 * c.B) / 255;

        /// 按分类名猜一个合适的图案；猜不到就用名字的第一个字
        public static string Suggest(string name)
        {
            string n = name.ToLowerInvariant();
            var hit = All.SelectMany(g => g.Keys.Select(k => new { g, k })).Where(x => Store.Hit(n, x.k)).OrderByDescending(x => x.k == n).ThenByDescending(x => x.k.Length).FirstOrDefault(); // 英文按整词比，免得 "ai" 撞上 "mail"
            return hit == null ? Letter + "|" + Colors[Math.Abs(n.Aggregate(7, (a, c) => a * 31 + c)) % 9] : hit.g.Id + "|" + hit.g.Tint;
        }

        static readonly Geometry Fb = Geometry.Parse("M36 62 A24 24 0 0 1 60 38 H100 C108 38 114 41 119 47 L128 58 H196 A24 24 0 0 1 220 82 V192 H36 Z"), Ff = Geometry.Parse("M48 88 H208 A28 28 0 0 1 236 116 V190 A30 30 0 0 1 206 220 H50 A30 30 0 0 1 20 190 V116 A28 28 0 0 1 48 88 Z"),
            FbS = Geometry.Parse("M26 56 A26 26 0 0 1 52 30 H100 C109 30 116 34 121 41 L130 54 H204 A26 26 0 0 1 230 80 V170 H26 Z"), FfS = Geometry.Parse("M42 74 H214 A30 30 0 0 1 244 104 V196 A32 32 0 0 1 212 228 H44 A32 32 0 0 1 12 196 V104 A30 30 0 0 1 42 74 Z");

        // ---- 图标风格：换一种，全部分类一起换 ----
        public static readonly string[][] Styles = { new[]{"folder","文件夹","Folder"}, new[]{"flat","扁平","Flat"}, new[]{"tile","方块","Tile"}, new[]{"circle","圆形","Circle"}, new[]{"glass","毛玻璃","Glass"}, new[]{"line","线条","Line"} };
        /// 五个内置分类没有自选过图标时用的样子
        static readonly Dictionary<string, string> Builtin = new Dictionary<string, string> { {"game","game|紫"}, {"ai","ai|橙粉"}, {"work","work|蓝"}, {"social","social|绿"}, {"other","other|灰"} };
        public static string LookOf(Category c) => c.Look ?? (Builtin.TryGetValue(c.Id, out var l) ? l : Suggest(c.Name));

        /// look = "图案id|颜色"
        public static BitmapSource Render(string look, string name, int n, string style = null)
        {
            var a = look.Split('|'); var g = All.FirstOrDefault(x => x.Id == a[0]); string color = a.Length > 1 ? a[1] : g?.Tint; bool small = n <= 40; style = style ?? App.Store.Style;
            Color c0 = C(color, 0), c1 = C(color, 1); Brush deep = new SolidColorBrush(c1), white = Brushes.White; bool pale = Light(c0) * .5 + Light(c1) * .5 > .74; // 底色太浅，白图案看不见，换成深色图案
            if (pale) { white = new SolidColorBrush(Color.FromRgb((byte)(c1.R * .38), (byte)(c1.G * .38), (byte)(c1.B * .4))); deep = new SolidColorBrush(c0); }
            var fill = new LinearGradientBrush(c0, c1, 90); double s = small ? .8 : .66, y = small ? 150 : 154, back = small ? .7 : .6, text = small ? 112 : 96; var v = new DrawingVisual();
            using (var c = v.RenderOpen())
            {
                c.PushTransform(new ScaleTransform(n / 256.0, n / 256.0));
                switch (style)
                {
                    case "flat": // 一个颜色画到底：后片压暗一档，图案用同色系的浅色
                        c.DrawGeometry(new SolidColorBrush(Mix(c0, c1, .85)), null, small ? FbS : Fb); c.DrawGeometry(new SolidColorBrush(Mix(c0, c1, .12)), null, small ? FfS : Ff);
                        if (!pale) white = new SolidColorBrush(Mix(System.Windows.Media.Colors.White, c0, .1)); deep = new SolidColorBrush(Mix(c0, c1, .12)); back = .55; break;
                    case "tile": c.DrawRoundedRectangle(fill, null, small ? new Rect(12, 12, 232, 232) : new Rect(20, 20, 216, 216), small ? 54 : 52, small ? 54 : 52); y = 128; s = small ? .92 : .82; text = small ? 140 : 124; break;
                    case "circle": c.DrawEllipse(fill, null, new Point(128, 128), small ? 120 : 112, small ? 120 : 112); y = 128; s = small ? .8 : .72; text = small ? 124 : 112; break;
                    case "glass":
                        {
                            var r = small ? new Rect(12, 12, 232, 232) : new Rect(20, 20, 216, 216); double q = small ? 54 : 52;
                            c.PushClip(new RectangleGeometry(r, q, q));
                            c.DrawRectangle(new LinearGradientBrush(A(c0, 150), A(c1, 175), 90), null, r); // 半透的底，任务栏的颜色会透上来
                            c.DrawEllipse(new RadialGradientBrush(A(Mix(c0, System.Windows.Media.Colors.White, .45), 190), A(c0, 0)), null, new Point(r.X + 58, r.Y + 34), 150, 120); // 左上的光
                            c.DrawEllipse(new RadialGradientBrush(A(c1, 170), A(c1, 0)), null, new Point(r.Right - 30, r.Bottom - 10), 140, 110); c.Pop();
                            c.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(Color.FromArgb(210, 255, 255, 255), Color.FromArgb(50, 255, 255, 255), 70), small ? 9 : 6), Rect.Inflate(r, -4, -4), q - 4, q - 4); y = 128; s = small ? .86 : .78; text = small ? 134 : 120; back = .55; break;
                        }
                    case "line":
                        {
                            // 只有轮廓。后面那层被前面挡住的部分不画，线条才不打架
                            var ink = new SolidColorBrush(Light(c0) < .42 ? Mix(c0, System.Windows.Media.Colors.White, (.42 - Light(c0)) * 1.6 + .1) : c0); double w = small ? 17 : 12, z = small ? 1.06 : 1.02; Pen P(double k) => new Pen(ink, k) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                            if (g == null) { c.DrawEllipse(null, P(w), new Point(128, 128), 108, 108); Letter_(c, name, 124, 128, ink); goto done; }
                            Geometry front = Geometry.Empty; foreach (var x in g._front) front = Geometry.Combine(front, x.Item1 == 'F' ? x.Item3 : x.Item1 == 'R' ? Geometry.Combine(x.Item3, x.Item3.GetWidenedPathGeometry(P(x.Item2)), GeometryCombineMode.Union, null) : x.Item3.GetWidenedPathGeometry(P(x.Item2)), GeometryCombineMode.Union, null);
                            Geometry rear = Geometry.Empty; foreach (var x in g._back) rear = Geometry.Combine(rear, x.Item1 == 'S' ? x.Item3.GetWidenedPathGeometry(P(x.Item2)) : x.Item3, GeometryCombineMode.Union, null);
                            c.PushTransform(new MatrixTransform(z, 0, 0, z, 128 - 128 * z, 128 - 128 * z)); var keep = Geometry.Combine(new RectangleGeometry(new Rect(-40, -40, 336, 336)), Geometry.Combine(front, front.GetWidenedPathGeometry(P(w * 2.6)), GeometryCombineMode.Union, null), GeometryCombineMode.Exclude, null);
                            c.PushClip(keep); c.PushOpacity(.65); c.DrawGeometry(null, P(w), rear); c.Pop(); c.Pop(); Geometry shape = Geometry.Empty; foreach (var x in g._front) if (x.Item1 == 'S') c.DrawGeometry(null, P(Math.Min(x.Item2, w * 1.2)), x.Item3); else shape = Geometry.Combine(shape, x.Item1 == 'F' ? x.Item3 : Geometry.Combine(x.Item3, x.Item3.GetWidenedPathGeometry(P(x.Item2)), GeometryCombineMode.Union, null), GeometryCombineMode.Union, null);
                            c.DrawGeometry(null, P(w), shape); // 本来就是笔画的直接画，不再描边
                            foreach (var x in g._cut) c.DrawGeometry(x.Item1 == 'S' ? null : ink, x.Item1 == 'F' ? null : P(Math.Min(x.Item2, w)), x.Item3); c.Pop(); goto done;
                        }
                    default:
                        c.DrawGeometry(new SolidColorBrush(c1), null, small ? FbS : Fb);
                        if (!small) c.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(217, 255, 255, 255)), null, new Rect(58, 66, 140, 80), 14, 14);
                        c.DrawGeometry(fill, null, small ? FfS : Ff); break;
                }
                if (g == null) Letter_(c, name, text, y - 2, white);
                else { c.PushTransform(new MatrixTransform(s, 0, 0, s, 128 - 128 * s, y - 128 * s)); c.PushOpacity(back); Draw(c, g._back, white); c.Pop(); Draw(c, g._front, white); Draw(c, g._cut, deep); }
                done:;
            }
            var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
        static void Letter_(DrawingContext c, string name, double size, double y, Brush b)
        {
            string ch = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, name.Length > 1 && char.IsSurrogatePair(name, 0) ? 2 : 1);
            var ft = new FormattedText(ch, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, b, 1.0); c.DrawText(ft, new Point((256 - ft.Width) / 2, y - ft.Height / 2));
        }

        static void Draw(DrawingContext c, Tuple<char, double, Geometry>[] l, Brush b)
        {
            foreach (var x in l) c.DrawGeometry(x.Item1 == 'S' ? null : b, x.Item1 == 'F' ? null : new Pen(b, x.Item2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, x.Item3);
        }

        public static void WriteIco(string file, Func<int, BitmapSource> at)
        {
            var sizes = new[] { 16, 20, 24, 32, 36, 40, 48, 64, 96, 256 };
            var png = sizes.Select(n => { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(at(n))); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }).ToArray();
            var mem = new MemoryStream();
            using (var w = new BinaryWriter(mem))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int off = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++) { byte s = (byte)(sizes[i] % 256); w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png[i].Length); w.Write(off); off += png[i].Length; }
                foreach (var p in png) w.Write(p);
            }
            File.WriteAllBytes(file, mem.ToArray());
        }

        /// 用户自己的图片：等比缩放到正方形里
        /// 软件自带的图标，取最接近的尺寸
        public static BitmapSource Embedded(string name, int px)
        {
            using (var r = typeof(Glyph).Assembly.GetManifestResourceStream(name)) { var d = BitmapDecoder.Create(r, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); return d.Frames.OrderBy(f => f.PixelWidth).FirstOrDefault(f => f.PixelWidth >= px) ?? d.Frames.OrderBy(f => f.PixelWidth).Last(); }
        }

        public static BitmapSource Fit(BitmapSource src, int n)
        {
            double k = n / (double)Math.Max(src.PixelWidth, src.PixelHeight), w = src.PixelWidth * k, h = src.PixelHeight * k; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var c = v.RenderOpen()) c.DrawImage(src, new Rect((n - w) / 2, (n - h) / 2, w, h));
            var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
    }
}
