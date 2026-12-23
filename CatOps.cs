using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DeskFolder
{
    /// 对分类本身的操作。分类窗口和设置窗口共用
    static class CatOps
    {
        const string App_ = "桌面管理软件";
        static Store St => App.Store;
        static string Safe(string n) { foreach (var x in Path.GetInvalidFileNameChars()) n = n.Replace(x, ' '); return n.Trim(); }
        static string Lnk(Category c) => Path.Combine(Store.TaskbarDir, c.Name + ".lnk");
        static bool NameOk(string n, Category self)
        {
            if (n != "" && !St.Cats.Any(x => x != self && string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) return true;
            MessageBox.Show("这个名字用不了，可能已经有同名的分类。", App_); return false;
        }

        public static Category New(Window owner)
        {
            var n = Ui.Ask(owner, "新建分类", "", "下一步"); if (n == null) return null; n = Safe(n); if (!NameOk(n, null)) return null;
            string id = "c" + DateTime.Now.ToString("yyMMddHHmmss"); var c = new Category { Id = id, Name = n, Icon = id + ".ico" };
            var p = IconPicker.Ask(n, Glyph.Suggest(n)); if (p == null) return null;
            int at = St.Cats.IndexOf(St.Fallback); if (at != St.Cats.Count - 1) at = St.Cats.Count; // 「其他」在最后就插在它前面
            St.Cats.Insert(at, c); St.SetIcon(c, p.Look, p.Picture); St.WriteTaskbarLinks(); App.Current.Changed();
            // 打开文件夹并选中新图标，接着右键就能固定到任务栏
            Process.Start("explorer.exe", "/select,\"" + Lnk(c) + "\""); return c;
        }

        public static bool ChangeIcon(Category c)
        {
            var p = IconPicker.Ask(c.Name, c.Look != null && c.Look != "file" ? c.Look : Glyph.Suggest(c.Name)); if (p == null) return false;
            try { St.SetIcon(c, p.Look, p.Picture); App.Current.Changed(); return true; }
            catch (Exception e) { App.Log(e); MessageBox.Show("图标没换成。\n" + e.Message, App_); return false; }
        }

        public static bool Rename(Window owner, Category c)
        {
            var n = Ui.Ask(owner, "重命名分类", c.Name, "保存"); if (n == null) return false; n = Safe(n); if (n == c.Name || !NameOk(n, c)) return false;
            try { File.Delete(Lnk(c)); } catch { }
            c.Name = n; if (c.Look != null && c.Look.StartsWith(Glyph.Letter + "|")) St.SetIcon(c, c.Look, null); else St.Save();
            St.WriteTaskbarLinks(); App.Current.Changed(); return true;
        }

        public static bool Delete(Category c)
        {
            if (St.Cats.Count < 2) return false; var to = St.Fallback != c ? St.Fallback : St.Cats.Last(x => x != c);
            string msg = "删除分类「" + c.Name + "」？\n" + (c.Items.Count == 0 ? "" : "里面的 " + c.Items.Count + " 项会移到「" + to.Name + "」，不会丢。\n") + "任务栏上的图标要自己右键取消固定。";
            if (MessageBox.Show(msg, App_, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return false;
            to.Items.AddRange(c.Items); St.Cats.Remove(c); St.Rules.RemoveAll(r => r.To == c.Id); St.Save();
            try { File.Delete(Lnk(c)); } catch { }
            if (c.Look != null) try { File.Delete(St.IconPath(c)); } catch { }
            App.Current.Changed(); return true;
        }

        public static void Shift(Category c, int by)
        {
            int i = St.Cats.IndexOf(c), j = i + by; if (j < 0 || j >= St.Cats.Count) return;
            St.Cats.RemoveAt(i); St.Cats.Insert(j, c); St.Save(); App.Current.Changed();
        }

        // ---- 自动归类 ----
        public static void EditRules(Window owner, Category c)
        {
            var w = Dialog(owner, "「" + c.Name + "」自动收哪些", 440); bool fb = c == St.Fallback;
            var tip = Ui.Text(fb ? "哪条都不中的新快捷方式，本来就会进「" + c.Name + "」。下面写的会优先进来。" : "桌面上新出现的快捷方式，名字里带下面任何一个词，就自动放进「" + c.Name + "」。用逗号或换行隔开。", 12.5, "Sub"); tip.LineHeight = 19;
            var box = new TextBox { Style = Ui.S("Input"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 120, Padding = new Thickness(8, 7, 8, 7), VerticalContentAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 12), Text = string.Join("，", St.Rules.Where(r => r.To == c.Id).SelectMany(r => r.Name)) };
            var now = new CheckBox { Style = Ui.S("Switch"), Content = Ui.Text("已经收进来的，也按这些词搬一次", 13) };
            bool ok = false; var row = Buttons(w, "保存", () => { ok = true; w.Close(); });
            w.Content = new StackPanel { Margin = new Thickness(20), Children = { tip, box, now, row } }; w.Loaded += (s, e) => { w.Activate(); box.Focus(); box.CaretIndex = box.Text.Length; }; w.ShowDialog();
            if (!ok) return;
            St.SetWords(c, box.Text.Replace('\r', ',').Replace('\n', ','));
            if (now.IsChecked == true) St.Pull(c);
            St.Save(); App.Current.Changed();
        }

        // ---- 找回移除的 ----
        public static void Restore(Window owner)
        {
            var w = Dialog(owner, "找回移除的项目", 460); var list = new StackPanel(); var empty = Ui.Text("没有可以找回的。", 13, "Sub");
            void Fill()
            {
                list.Children.Clear(); var gone = St.Removed.ToList(); if (gone.Count == 0) { list.Children.Add(empty); return; }
                foreach (var p in gone)
                {
                    var to = St.Classify(p); var b = Ui.Button("放回「" + to.Name + "」", () => { St.Ignored.Remove(p); St.Add(to, p, true); St.Save(); App.Current.Changed(); Fill(); }, true); DockPanel.SetDock(b, Dock.Right);
                    var t = Ui.Text(Shell.DisplayName(p), 13); t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = p;
                    list.Children.Add(new DockPanel { Margin = new Thickness(0, 3, 0, 3), Children = { b, t } });
                }
            }
            Fill();
            var scroll = new ScrollViewer { MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Margin = new Thickness(0, 10, 0, 0) };
            var tip = Ui.Text("桌面上还在、但被你从软件里移除的东西。", 12.5, "Sub"); var done = Ui.Button("完成", w.Close, true); done.IsCancel = true; done.HorizontalAlignment = HorizontalAlignment.Right; done.Margin = new Thickness(0, 14, 0, 0);
            w.Content = new StackPanel { Margin = new Thickness(20), Children = { tip, scroll, done } }; w.Loaded += (s, e) => w.Activate(); w.ShowDialog();
        }

        static Window Dialog(Window owner, string title, double width)
        {
            var w = new Window { Title = title, Width = width, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            if (owner != null && owner.IsVisible && owner is SettingsWindow) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            Ui.Base(w); w.SetResourceReference(Control.BackgroundProperty, "Page"); Ui.DarkTitle(w); return w;
        }
        static UIElement Buttons(Window w, string yes, Action act)
        {
            var no = Ui.Button("取消", w.Close, true); no.IsCancel = true; no.Margin = new Thickness(0, 0, 8, 0);
            return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0), Children = { no, Ui.Button(yes, act, true) } };
        }

        public static MenuItem Item(string h, Action a, bool on = true) { var m = new MenuItem { Header = h, IsEnabled = on }; m.Click += (s, e) => a(); return m; }
        /// 分类图标上的菜单（设置窗口里点图标时弹出）
        public static ContextMenu Menu(Window owner, Category c)
        {
            var m = new ContextMenu { FontFamily = Ui.Font, FontSize = 13 }; int i = St.Cats.IndexOf(c);
            foreach (var x in new[] { Item("更换图标…", () => ChangeIcon(c)), Item("重命名…", () => Rename(owner, c)), Item("自动归类…", () => EditRules(owner, c)), Item("往前移", () => Shift(c, -1), i > 0), Item("往后移", () => Shift(c, 1), i < St.Cats.Count - 1), Item("删除分类…", () => Delete(c), St.Cats.Count > 1) }) m.Items.Add(x);
            return m;
        }
    }
}
