using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskFolder
{
    static class Shell
    {
        public static bool IsShortcut(string p)
        {
            var e = Path.GetExtension(p).ToLowerInvariant();
            return e == ".lnk" || e == ".url";
        }

        public static string DisplayName(string p)
        {
            if (Directory.Exists(p)) return Path.GetFileName(p.TrimEnd('\\'));
            string n = IsShortcut(p) ? Path.GetFileNameWithoutExtension(p) : Path.GetFileName(p);
            if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            foreach (var s in new[] { " - Copy", " - 副本", " - 快捷方式", " - Shortcut" })
                if (n.EndsWith(s, StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - s.Length);
            return n.Trim();
        }

        /// 不是磁盘上的文件：商店应用（shell:…）和启动组（set:…）
        public static bool Virtual(string p) => p != null && (p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || p.StartsWith("set:", StringComparison.Ordinal));

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int ev, uint flags, string a, IntPtr b);
        /// 已经固定在任务栏上的分类图标，跟着换成新图标。系统把固定的快捷方式另存了一份，只改我们自己的那些，而且只改图标这一项
        public static void Repin(string exe, System.Collections.Generic.Dictionary<string, string> icons)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.lnk"))
                try
                {
                    var o = new ShellLinkObj();
                    try
                    {
                        ((IPersistFile)o).Load(f, 2); var l = (IShellLinkW)o; var sb = new StringBuilder(2048);
                        l.GetPath(sb, sb.Capacity, IntPtr.Zero, 4); if (!string.Equals(sb.ToString(), exe, StringComparison.OrdinalIgnoreCase)) continue;
                        sb.Clear(); l.GetArguments(sb, sb.Capacity); var a = sb.ToString().Split(' '); string id = a[0] == "--hub" ? "hub" : a[0] == "--open" && a.Length > 1 ? a[1] : null; if (id == null || !icons.TryGetValue(id, out var ico)) continue;
                        sb.Clear(); l.GetIconLocation(sb, sb.Capacity, out _); if (string.Equals(sb.ToString(), ico, StringComparison.OrdinalIgnoreCase)) continue;
                        l.SetIconLocation(ico, 0); ((IPersistFile)o).Save(f, true); SHChangeNotify(0x2000, 0x1005, f, IntPtr.Zero);
                    }
                    finally { Marshal.FinalReleaseComObject(o); }
                }
                catch (Exception e) { App.Log(e); }
        }

        /// 任务栏上固定了我们的哪些图标：分类的编号，总按钮是 hub
        public static System.Collections.Generic.HashSet<string> Pins(string exe)
        {
            var s = new System.Collections.Generic.HashSet<string>(); string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); if (!Directory.Exists(dir)) return s;
            foreach (var f in Directory.GetFiles(dir, "*.lnk"))
                try { if (!string.Equals(Target(f), exe, StringComparison.OrdinalIgnoreCase)) continue; var a = Arguments(f).Split(' '); if (a[0] == "--hub") s.Add("hub"); else if (a.Length > 1 && a[0] == "--open") s.Add(a[1]); }
                catch (Exception e) { App.Log(e); }
            return s;
        }

        /// 快捷方式真正指向的东西：.lnk 的目标路径，或 .url 的网址
        public static string Target(string p)
        {
            try
            {
                if (p.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                    return File.ReadLines(p).Where(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)).Select(l => l.Substring(4)).FirstOrDefault() ?? "";
                if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    var o = new ShellLinkObj();
                    try
                    {
                        ((IPersistFile)o).Load(p, 0);
                        var sb = new StringBuilder(1024);
                        ((IShellLinkW)o).GetPath(sb, sb.Capacity, IntPtr.Zero, 4);
                        return sb.ToString();
                    }
                    finally { Marshal.FinalReleaseComObject(o); }
                }
            }
            catch { }
            return p;
        }

        /// .lnk 里带的启动参数
        public static string Arguments(string p)
        {
            try { var o = new ShellLinkObj(); try { ((IPersistFile)o).Load(p, 0); var sb = new StringBuilder(2048); ((IShellLinkW)o).GetArguments(sb, sb.Capacity); return sb.ToString(); } finally { Marshal.FinalReleaseComObject(o); } } catch { return ""; }
        }

        /// 判断两个快捷方式是不是同一个东西：目标 + 参数；没有路径的（应用商店类）比文件内容
        public static string Identity(string p)
        {
            string t = Target(p), a = "";
            if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                try { var o = new ShellLinkObj(); try { ((IPersistFile)o).Load(p, 0); var sb = new StringBuilder(2048); ((IShellLinkW)o).GetArguments(sb, sb.Capacity); a = sb.ToString(); } finally { Marshal.FinalReleaseComObject(o); } } catch { }
            if (t == "" || t == p) try { t = Convert.ToBase64String(File.ReadAllBytes(p)); } catch { }
            return (t + "|" + a).ToLowerInvariant();
        }

        /// 建任务栏用的快捷方式。每个分类带独立的 AppUserModelID，任务栏才会把它们当成不同的图标。
        public static void CreateLink(string lnk, string exe, string args, string icon, string desc, string appId)
        {
            var o = new ShellLinkObj();
            try
            {
                var l = (IShellLinkW)o;
                l.SetPath(exe); l.SetArguments(args); l.SetIconLocation(icon, 0); l.SetDescription(desc);
                l.SetWorkingDirectory(Path.GetDirectoryName(exe));
                try
                {
                    var key = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
                    var v = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(appId) };
                    try { var s = (IPropertyStore)o; s.SetValue(ref key, ref v); s.Commit(); }
                    finally { Marshal.FreeCoTaskMem(v.p); }
                }
                catch (Exception e) { App.Log(e); }
                ((IPersistFile)o).Save(lnk, true);
            }
            finally { Marshal.FinalReleaseComObject(o); }
        }

        public static IconArt Icon(string path, int px)
        {
            if (path.StartsWith(Store.ItemIconDir + "\\", StringComparison.OrdinalIgnoreCase)) { var own = Ui.Ico(path, 256); return own == null ? null : IconArt.From(Glyph.Fit(own, Math.Min(px, 256))); }
            // 先直接读程序文件里的图标：系统的图标缓存偶尔会坏，给出一张白纸（微信就是这样）
            var b = Direct(path, px); if (b != null) return IconArt.From(b);
            b = Raw(path, px);
            if (Blank(b)) { System.Threading.Thread.Sleep(250); b = Raw(path, px); } // 系统有时来不及取，先给一张白纸；等一下再要
            if (Blank(b)) b = FromFile(path, px) ?? Raw(path, 96) ?? b;
            return b == null ? null : IconArt.From(b);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint PrivateExtractIconsW(string f, int i, int cx, int cy, IntPtr[] h, IntPtr id, uint n, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        // 「白纸」= 系统给不认识的文件用的图标。拿一个真的不认识的文件来比，一样就说明没取到
        static byte[] _blank; static int _blankPx;
        static byte[] Bytes(BitmapSource b) { var d = new byte[b.PixelWidth * b.PixelHeight * 4]; b.CopyPixels(d, b.PixelWidth * 4, 0); return d; }
        static bool Blank(BitmapSource b)
        {
            if (b == null) return true;
            if (_blank == null || _blankPx != b.PixelWidth)
            {
                string f = Path.Combine(Store.IconDir, "blank.dfblank"); try { if (!File.Exists(f)) File.WriteAllText(f, ""); } catch { return false; }
                var r = Raw(f, b.PixelWidth); if (r == null) return false; _blank = Bytes(r); _blankPx = b.PixelWidth;
            }
            var d = Bytes(b); return d.Length == _blank.Length && d.SequenceEqual(_blank);
        }

        /// 快捷方式的图标在哪个文件、第几个
        static void Source(string path, out string file, out int index)
        {
            file = path; index = 0;
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                try { var o = new ShellLinkObj(); try { ((IPersistFile)o).Load(path, 0); var sb = new StringBuilder(1024); ((IShellLinkW)o).GetIconLocation(sb, sb.Capacity, out index); file = Real(Environment.ExpandEnvironmentVariables(sb.ToString())); } finally { Marshal.FinalReleaseComObject(o); } if (!File.Exists(file)) { file = Real(Target(path)); index = 0; } } catch { }
            else if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                try { file = File.ReadLines(path).Where(l => l.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)).Select(l => l.Substring(9)).FirstOrDefault() ?? ""; } catch { }
        }
        // 32 位进程里 Program Files 可能被指到 (x86) 去，找不到就换回来试一次
        static string Real(string f) { if (File.Exists(f)) return f; string x = f.Replace(" (x86)", ""); return File.Exists(x) ? x : f; }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryExW(string f, IntPtr r, uint flags);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr m);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool EnumResourceNamesW(IntPtr m, IntPtr type, EnumRes cb, IntPtr p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindResourceW(IntPtr m, IntPtr name, IntPtr type);
        [DllImport("kernel32.dll")] static extern IntPtr LoadResource(IntPtr m, IntPtr r);
        [DllImport("kernel32.dll")] static extern IntPtr LockResource(IntPtr r);
        [DllImport("kernel32.dll")] static extern uint SizeofResource(IntPtr m, IntPtr r);
        delegate bool EnumRes(IntPtr m, IntPtr type, IntPtr name, IntPtr p);

        /// 程序里自带的图标最大画到多少像素；没有图标返回 0
        static int Biggest(string file, int index)
        {
            var m = LoadLibraryExW(file, IntPtr.Zero, 0x22); if (m == IntPtr.Zero) return 0; // 只当数据读，不运行
            try
            {
                int best = 0, at = 0;
                bool Look(IntPtr name)
                {
                    var res = FindResourceW(m, name, (IntPtr)14); if (res == IntPtr.Zero) return false;
                    int size = (int)SizeofResource(m, res); var d = new byte[size]; Marshal.Copy(LockResource(LoadResource(m, res)), d, 0, size);
                    for (int i = 6; i + 14 <= size; i += 14) best = Math.Max(best, d[i] == 0 ? 256 : d[i]);
                    return false;
                }
                if (index < 0) Look((IntPtr)(-index)); else EnumResourceNamesW(m, (IntPtr)14, (a, t, name, p) => at++ < index || Look(name), IntPtr.Zero);
                return best;
            }
            catch { return 0; }
            finally { FreeLibrary(m); }
        }

        /// 只在程序自带够大的图标时才用；小的交给系统，免得放大发虚
        static BitmapSource Direct(string path, int px)
        {
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            try
            {
                Source(path, out var f, out var i); if (!File.Exists(f) || !(f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))) return null;
                int n = Biggest(f, i); return n < 48 ? null : Extract(f, i, Math.Min(n, px));
            }
            catch (Exception e) { App.Log(e); return null; }
        }

        /// 绕开系统的图标服务，直接从快捷方式指的程序或图标文件里取
        static BitmapSource FromFile(string path, int px)
        {
            Source(path, out var file, out var index);
            if (!File.Exists(file)) return null;
            if (file.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) { var ico = Ui.Ico(file, px); if (ico != null) return Glyph.Fit(ico, Math.Min(px, Math.Max(ico.PixelWidth, ico.PixelHeight))); }
            return Extract(file, index, px);
        }

        static BitmapSource Extract(string file, int index, int px)
        {
            var h = new IntPtr[1];
            try { if (PrivateExtractIconsW(file, index, px, px, h, IntPtr.Zero, 1, 0) == 0 || h[0] == IntPtr.Zero) return null; var b = new FormatConvertedBitmap(System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, null), PixelFormats.Pbgra32, null, 0); b.Freeze(); return b; }
            catch { return null; }
            finally { if (h[0] != IntPtr.Zero) DestroyIcon(h[0]); }
        }

        // 系统给的图标多数是「直通」透明度，WPF 要「预乘」。直接当预乘用，边缘会冒彩色杂点和锯齿。
        // 预乘的图里颜色值不可能超过透明度，只要有一个像素超了，就是直通的，需要换算
        static void Premultiply(byte[] d)
        {
            bool straight = false;
            for (int i = 0; i < d.Length && !straight; i += 4) { int a = d[i + 3] + 1; straight = d[i] > a || d[i + 1] > a || d[i + 2] > a; }
            if (!straight) return;
            for (int i = 0; i < d.Length; i += 4) { int a = d[i + 3]; if (a == 255) continue; d[i] = (byte)((d[i] * a + 127) / 255); d[i + 1] = (byte)((d[i + 1] * a + 127) / 255); d[i + 2] = (byte)((d[i + 2] * a + 127) / 255); }
        }

        static BitmapSource Raw(string path, int px)
        {
            IShellItemImageFactory f = null; IntPtr hb = IntPtr.Zero;
            try
            {
                var iid = typeof(IShellItemImageFactory).GUID;
                Native.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f);
                if (f.GetImage(new SIZE { cx = px, cy = px }, 0x4, out hb) != 0 || hb == IntPtr.Zero) return null; // 0x4 = 只取图标，不触发缩略图/云端下载
                var d = new Native.DIBSECTION();
                Native.GetObject(hb, Marshal.SizeOf(d), ref d);
                if (d.bmBitsPixel != 32 || d.bmBits == IntPtr.Zero) return null;
                int w = d.bmWidth, h = Math.Abs(d.bmHeight), st = w * 4;
                var buf = new byte[st * h];
                for (int y = 0; y < h; y++)
                    Marshal.Copy(IntPtr.Add(d.bmBits, (d.biHeight > 0 ? h - 1 - y : y) * d.bmWidthBytes), buf, y * st, st);
                bool alpha = false;
                for (int i = 3; i < buf.Length; i += 4) if (buf[i] != 0) { alpha = true; break; }
                if (!alpha && Array.TrueForAll(buf, z => z == 0)) return null;
                if (!alpha) for (int i = 3; i < buf.Length; i += 4) buf[i] = 255;
                Premultiply(buf);
                var bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, buf, st);
                bs.Freeze(); return bs;
            }
            catch { return null; }
            finally { if (hb != IntPtr.Zero) Native.DeleteObject(hb); if (f != null) Marshal.ReleaseComObject(f); }
        }
    }

    /// 处理过的图标：去掉系统给小图标套的框、裁掉空边，并记下显示时要怎么修饰
    class IconArt
    {
        public BitmapSource Img;
        public bool Square;      // 四角都是实的方图 → 显示时切圆角
        public bool TooDark, TooLight; // 镂空且整体太暗/太亮 → 在同色背景上看不清，垫一块底

        readonly System.Collections.Generic.Dictionary<int, BitmapSource> _at = new System.Collections.Generic.Dictionary<int, BitmapSource>();

        /// 给出正好 px 个物理像素的图，一次缩放到位，显示时不再二次缩放。
        /// 原图只比目标小一点时原样返回：宁可小一圈，也不拉大发虚
        public BitmapSource At(int px, double dpi)
        {
            int s = Math.Max(Img.PixelWidth, Img.PixelHeight), n = s <= px && s >= px * .7 ? s : px;
            if (_at.TryGetValue(n, out var r)) return r;
            r = Resize(Img, n, dpi); _at[n] = r; return r;
        }

        // Lanczos 缩放（预乘色彩上做），比系统自带的平均缩放更锐利
        static BitmapSource Resize(BitmapSource b, int n, double dpi)
        {
            int w = b.PixelWidth, h = b.PixelHeight; var d = new byte[w * h * 4]; new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0).CopyPixels(d, w * 4, 0);
            if (w != n || h != n)
            {
                var f = new float[d.Length]; for (int i = 0; i < d.Length; i++) f[i] = d[i];
                f = Pass(f, w, h, n); f = Pass(f, h, n, n); // 每趟缩一个方向并转置，两趟后方向复原
                d = new byte[n * n * 4];
                for (int i = 0; i < d.Length; i += 4) { float a = Math.Max(0, Math.Min(255, f[i + 3])); d[i + 3] = (byte)(a + .5f); for (int c = 0; c < 3; c++) d[i + c] = (byte)(Math.Max(0, Math.Min(a, f[i + c])) + .5f); }
            }
            var r = BitmapSource.Create(n, n, dpi, dpi, PixelFormats.Pbgra32, null, d, n * 4); r.Freeze(); return r;
        }
        static float[] Pass(float[] s, int w, int h, int n)
        {
            var o = new float[n * h * 4]; double k = w / (double)n, wide = Math.Max(1, k) * 3;
            for (int x = 0; x < n; x++)
            {
                double c = (x + .5) * k - .5; int a = (int)Math.Ceiling(c - wide), z = (int)Math.Floor(c + wide); var t = new float[z - a + 1]; double sum = 0;
                for (int i = a; i <= z; i++) { double v = (i - c) / Math.Max(1, k), q = Math.PI * v; double g = v == 0 ? 1 : Math.Abs(v) >= 3 ? 0 : 3 * Math.Sin(q) * Math.Sin(q / 3) / (q * q); t[i - a] = (float)g; sum += g; }
                for (int y = 0; y < h; y++) for (int ch = 0; ch < 4; ch++)
                    {
                        double v = 0; for (int i = a; i <= z; i++) if (i >= 0 && i < w) v += t[i - a] * s[(y * w + i) * 4 + ch]; // 图外当透明
                        o[(x * h + y) * 4 + ch] = (float)(v / sum);
                    }
            }
            return o;
        }

        public static IconArt From(BitmapSource b)
        {
            int w = b.PixelWidth, h = b.PixelHeight; var d = new byte[w * h * 4]; b.CopyPixels(d, w * 4, 0);
            bool On(int x, int y) => d[(y * w + x) * 4 + 3] > 40;
            Int32Rect Box(int x0, int y0, int x1, int y1)
            {
                int l = x1, t = y1, r = -1, m = -1;
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (On(x, y)) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > m) m = y; }
                return r < 0 ? new Int32Rect() : new Int32Rect(l, t, r - l + 1, m - t + 1);
            }
            double Ring(Int32Rect q, int k)
            {
                int n = 0, on = 0, l = q.X + k, t = q.Y + k, r = q.X + q.Width - 1 - k, m = q.Y + q.Height - 1 - k;
                for (int x = l; x <= r; x++) { n += 2; if (On(x, t)) on++; if (On(x, m)) on++; }
                for (int y = t; y <= m; y++) { n += 2; if (On(l, y)) on++; if (On(r, y)) on++; }
                return n == 0 ? 0 : on / (double)n;
            }

            var box = Box(0, 0, w, h); if (box.Width == 0) return null;
            // 外圈是一整圈细线、紧挨着里面是空的 → 系统画的框，只取框里的图
            if (box.Width > 24 && box.Height > 24 && Ring(box, 0) > .9)
                for (int k = 1; k <= 6; k++)
                    if (Ring(box, k) < .08) { var inner = Box(box.X + k, box.Y + k, box.X + box.Width - k, box.Y + box.Height - k); if (inner.Width > 8) box = inner; break; }
            int R = box.X + box.Width - 1, M = box.Y + box.Height - 1, s = Math.Max(box.Width, box.Height);
            bool Solid(int x, int y) => d[(y * w + x) * 4 + 3] > 200;
            var a = new IconArt { Square = Math.Abs(box.Width - box.Height) <= 2 && Solid(box.X + 1, box.Y + 1) && Solid(R - 1, box.Y + 1) && Solid(box.X + 1, M - 1) && Solid(R - 1, M - 1) };
            if (s < w * .72 || (a.Square && s < w)) // 图只占一部分：裁出来放大到正常大小
            {
                int x = Math.Max(0, Math.Min(w - s, box.X - (s - box.Width) / 2)), y = Math.Max(0, Math.Min(h - s, box.Y - (s - box.Height) / 2));
                b = new CroppedBitmap(b, new Int32Rect(x, y, s, s)); b.Freeze();
            }
            a.Img = Math.Max(b.PixelWidth, b.PixelHeight) > 128 ? Resize(b, 128, 96) : b; // 128 足够 200% 缩放用，不必常驻 256 的大图
            if (!a.Square)
            {
                long n = 0, dark = 0, light = 0;
                for (int i = 0; i < d.Length; i += 4)
                    if (d[i + 3] > 128) { double l = (.114 * d[i] + .587 * d[i + 1] + .299 * d[i + 2]) * 255 / d[i + 3]; n++; if (l < 70) dark++; if (l > 225) light++; }
                a.TooDark = n > 0 && dark > n * .94; a.TooLight = n > 0 && light > n * .94;
            }
            return a;
        }
    }
}
