using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using static DeskFolder.L;

namespace DeskFolder
{
    /// 任务栏上的分类图标亮红点。
    /// 固定的图标只是个快捷方式，不能直接画红点；放一个看不见的小窗口、和它用同一个编号，任务栏就会把两者合在一起，窗口的角标也就画到了那个图标上。
    /// 点图标时激活的是这个小窗口，它随即关掉自己、打开对应的分类
    static class Beacon
    {
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        static readonly Dictionary<string, Window> _on = new Dictionary<string, Window>(); static readonly HashSet<string> _ack = new HashSet<string>(); /* 点开看过的，这一轮不再亮 */ static ImageSource _dot;

        public static void Update()
        {
            var news = Running.News(); _ack.RemoveWhere(k => !news.Any(x => x.Item1.Id == k));
            var want = news.Where(x => !_ack.Contains(x.Item1.Id)).GroupBy(x => App.Current.InHub(x.Item1) ? "hub" : x.Item1.Id).ToDictionary(g => g.Key, g => g.ToList()); // 没有单独固定的分类，红点亮在总按钮上
            foreach (var id in _on.Keys.Where(k => !want.ContainsKey(k)).ToList()) { var w = _on[id]; _on.Remove(id); w.Close(); }
            foreach (var p in want) { string note = string.Join(T("、", ", "), p.Value.Select(x => x.Item2.Name)) + T(" 有新消息", ": new activity"); if (_on.TryGetValue(p.Key, out var w)) { w.Title = note; continue; } try { _on[p.Key] = Light(p.Key, p.Value[0].Item1, note); } catch (Exception e) { App.Log(e); } }
        }

        static Window Light(string id, Category c, string note)
        {
            if (_dot == null) { var g = new GeometryDrawing(new SolidColorBrush(Color.FromRgb(255, 69, 58)), new Pen(Brushes.White, 1.2), new EllipseGeometry(new Point(8, 8), 6, 6)); _dot = new DrawingImage(g); _dot.Freeze(); }
            var w = new Window { Title = note, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Width = 1, Height = 1, Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = true, Icon = Ui.Ico(id == "hub" ? App.Store.HubIconPath : App.Store.IconPath(c), 48), TaskbarItemInfo = new TaskbarItemInfo { Overlay = _dot, Description = note } };
            w.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(w).Handle; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08040000); // 别的窗口收起时系统不会自动切到它，只有真的点了任务栏才会
                var iid = typeof(IPropertyStore).GUID; if (SHGetPropertyStoreForWindow(new WindowInteropHelper(w).Handle, ref iid, out var ps) != 0 || ps == null) return;
                var k = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 }; var v = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni("DeskFolder." + id) };
                try { ps.SetValue(ref k, ref v); ps.Commit(); } finally { Marshal.FreeCoTaskMem(v.p); Marshal.ReleaseComObject(ps); }
            };
            w.Activated += (s, e) => w.Dispatcher.BeginInvoke(new Action(() => { if (!_on.Remove(id)) return; foreach (var x in Running.News()) if (id == "hub" ? App.Current.InHub(x.Item1) : x.Item1.Id == id) _ack.Add(x.Item1.Id); w.Close(); Native.GetCursorPos(out var at); App.Current.OpenCategory(c, at); }));
            w.Show(); return w;
        }
    }
}
