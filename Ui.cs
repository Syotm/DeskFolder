using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static DeskFolder.L;

namespace DeskFolder
{
    static class Ui
    {
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        public static Style S(string k) => (Style)Application.Current.Resources[k];

        public static void Base(Window w)
        {
            w.FontFamily = Font; w.FontSize = 13; w.UseLayoutRounding = true;
            w.SetResourceReference(Control.ForegroundProperty, "Text");
            TextOptions.SetTextRenderingMode(w, TextRenderingMode.Grayscale);
        }

        public static TextBlock Text(string s, double size = 13, string color = "Text", bool bold = false)
        {
            var t = new TextBlock { Text = s, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
            t.SetResourceReference(TextBlock.ForegroundProperty, color); return t;
        }

        public static Button Button(object content, Action click, bool filled = false)
        {
            var b = new Button { Content = content, Style = S("Flat"), Padding = filled ? new Thickness(14, 7, 14, 7) : new Thickness(7) };
            if (filled) b.SetResourceReference(Control.BackgroundProperty, "Field");
            b.Click += (s, e) => click(); return b;
        }

        public static System.Windows.Shapes.Path Glyph(string data)
        {
            var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(data), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            p.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Text"); return p;
        }

        public static BitmapSource Ico(string file, int px)
        {
            try
            {
                using (var f = new MemoryStream(File.ReadAllBytes(file))) // 先读进内存，不占住文件，换图标时才写得进去
                {
                    var d = BitmapDecoder.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); BitmapFrame best = null;
                    foreach (var x in d.Frames) if (best == null || (best.PixelWidth < px ? x.PixelWidth > best.PixelWidth : x.PixelWidth >= px && x.PixelWidth < best.PixelWidth)) best = x;
                    return best;
                }
            }
            catch { return null; }
        }

        public static string Ask(Window owner, string title, string value, string ok, bool blank = false)
        {
            var w = new Window { Title = title, Width = 340, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            if (owner != null && owner.IsVisible) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            Base(w); w.SetResourceReference(Control.BackgroundProperty, "Page"); DarkTitle(w);
            var t = new TextBox { Text = value, Style = S("Input"), Padding = new Thickness(8, 7, 8, 7) }; string r = null;
            void Done() { if (blank || t.Text.Trim() != "") { r = t.Text.Trim(); w.Close(); } }
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var no = Button(T("取消", "Cancel"), w.Close, true); no.IsCancel = true; no.Margin = new Thickness(0, 0, 8, 0);
            var yes = Button(ok, Done, true); yes.IsDefault = true;
            row.Children.Add(no); row.Children.Add(yes);
            w.Content = new StackPanel { Margin = new Thickness(18), Children = { t, row } };
            w.Loaded += (s, e) => { w.Activate(); t.Focus(); t.SelectAll(); };
            w.ShowDialog(); return r;
        }

        public static void DarkTitle(Window w) => w.SourceInitialized += (s, e) =>
        {
            int d = App.Dark ? 1 : 0; try { Native.DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref d, 4); } catch { }
        };
    }
}
