using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static DeskFolder.L;

namespace DeskFolder
{
    /// 对分类本身的操作。分类窗口和设置窗口共用
    static class CatOps
    {
        static string App_ => L.AppName;
        static Store St => App.Store;
        static string Safe(string n) { foreach (var x in Path.GetInvalidFileNameChars()) n = n.Replace(x, ' '); return n.Trim(); }
        static string Lnk(Category c) => Path.Combine(Store.TaskbarDir, c.Name + ".lnk");
        static bool NameOk(string n, Category self)
        {
            if (n != "" && !St.Cats.Any(x => x != self && string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) return true;
            MessageBox.Show(T("这个名字用不了，可能已经有同名的分类。", "That name can't be used. There may already be a category with it."), App_); return false;
        }

        public static Category New(Window owner)
        {
            var n = Ui.Ask(owner, T("新建分类", "New category"), "", T("下一步", "Next")); if (n == null) return null; n = Safe(n); if (!NameOk(n, null)) return null;
            string id = "c" + Guid.NewGuid().ToString("N"); var c = new Category { Id = id, Name = n, Icon = id + ".ico" };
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
            catch (Exception e) { App.Log(e); MessageBox.Show(T("图标没换成。\n", "Couldn't change the icon.\n") + e.Message, App_); return false; }
        }

        public static bool Rename(Window owner, Category c)
        {
            var n = Ui.Ask(owner, T("重命名分类", "Rename category"), c.Name, T("保存", "Save")); if (n == null) return false; n = Safe(n); if (n == c.Name || !NameOk(n, c)) return false;
            try { File.Delete(Lnk(c)); } catch { }
            c.Name = n; if (c.Look != null && c.Look.StartsWith(Glyph.Letter + "|")) St.SetIcon(c, c.Look, null); else St.Save();
            St.WriteTaskbarLinks(); App.Current.Changed(); return true;
        }

        public static bool Delete(Category c)
        {
            if (St.Cats.Count < 2) return false; var to = St.Fallback != c ? St.Fallback : St.Cats.Last(x => x != c);
            string msg = T("删除分类「" + c.Name + "」？\n", "Delete the category \"" + c.Name + "\"?\n") + (c.Items.Count == 0 ? "" : T("里面的 " + c.Items.Count + " 项会移到「" + to.Name + "」，不会丢。\n", "Its " + L.Items(c.Items.Count) + " will move to \"" + to.Name + "\". Nothing is lost.\n")) + T("任务栏上的图标要自己右键取消固定。", "To clear its taskbar icon, right-click it and choose Unpin.");
            if (MessageBox.Show(msg, App_, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return false;
            to.Items.AddRange(c.Items); St.Cats.Remove(c); St.Rules.RemoveAll(r => r.To == c.Id); St.Save();
            try { File.Delete(Lnk(c)); } catch { }
            // Keep the previous icon for undo and rotated backups.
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
            var w = Dialog(owner, T("「" + c.Name + "」自动收哪些", "What goes into \"" + c.Name + "\""), 440); bool fb = c == St.Fallback;
            var tip = Ui.Text(fb ? T("哪条都不中的新快捷方式，本来就会进「" + c.Name + "」。下面写的会优先进来。", "New shortcuts that match nothing already land in \"" + c.Name + "\". Words listed here take priority.") : T("桌面上新出现的快捷方式，名字里带下面任何一个词，就自动放进「" + c.Name + "」。用逗号或换行隔开。", "A new desktop shortcut goes into \"" + c.Name + "\" if its name contains any of these words. Separate them with commas or new lines."), 12.5, "Sub"); tip.LineHeight = 19;
            var box = new TextBox { Style = Ui.S("Input"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 120, Padding = new Thickness(8, 7, 8, 7), VerticalContentAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 12), Text = string.Join(T("，", ", "), St.Rules.Where(r => r.To == c.Id).SelectMany(r => r.Name)) };
            var now = new CheckBox { Style = Ui.S("Switch"), Content = Ui.Text(T("已经收进来的，也按这些词搬一次", "Apply these words to existing items too"), 13) };
            bool ok = false; var row = Buttons(w, T("保存", "Save"), () => { ok = true; w.Close(); });
            w.Content = new StackPanel { Margin = new Thickness(20), Children = { tip, box, now, row } }; w.Loaded += (s, e) => { w.Activate(); box.Focus(); box.CaretIndex = box.Text.Length; }; w.ShowDialog();
            if (!ok) return;
            St.SetWords(c, box.Text.Replace('\r', ',').Replace('\n', ','));
            if (now.IsChecked == true) St.Pull(c);
            St.Save(); App.Current.Changed();
        }

        // ---- 启动组 ----
        /// set 为空 = 新建；pick 是新建时预先勾上的
        public static bool EditSet(Window owner, Category to, Item set, List<Item> pick)
        {
            var w = Dialog(owner, set == null ? T("新建启动组", "New launch set") : T("编辑启动组", "Edit launch set"), 440); bool ok = false; if (to == null || !St.Cats.Contains(to)) to = St.Fallback;
            var order = set?.Set ?? pick?.Where(i => i.Set == null).Select(i => i.Id).ToList() ?? new List<string>();
            var name = new TextBox { Style = Ui.S("Input"), Padding = new Thickness(8, 7, 8, 7), Text = set?.Name ?? "" }; var tip = Ui.Text(T("起个名字，比如「上班」。双击它，下面勾上的会一起打开。", "Give it a name, like \"Work day\". Double-clicking it opens everything ticked below."), 12.5, "Sub"); tip.LineHeight = 19; tip.Margin = new Thickness(0, 0, 0, 10);
            var list = new StackPanel();
            var boxes = new List<CheckBox>();
            var delay = new TextBox { Style = Ui.S("Input"), Text = (set?.Delay ?? 600).ToString(), Margin = new Thickness(0,6,0,6) };
            void Rebuild()
            {
                foreach (DockPanel old in list.Children) old.Children.Clear();
                list.Children.Clear();
                foreach (var b in boxes)
                {
                    var row = new DockPanel { Margin = new Thickness(0,2,0,2) };
                    void Move(int by)
                    {
                        int k = boxes.IndexOf(b);
                        if (k+by < 0 || k+by >= boxes.Count) return;
                        boxes.RemoveAt(k); boxes.Insert(k+by,b); Rebuild(); b.BringIntoView();
                    }
                    foreach (var step in new[] {1,-1})
                    {
                        var btn = Ui.Button(step == 1 ? "↓" : "↑", () => Move(step));
                        DockPanel.SetDock(btn,Dock.Right); row.Children.Add(btn);
                    }
                    row.Children.Add(b); list.Children.Add(row);
                }
            }
            foreach (var i in St.All.Where(x => x.Set == null).OrderBy(x => order.Contains(x.Id) ? order.IndexOf(x.Id) : int.MaxValue))
            {
                var t = Ui.Text(i.Name + "  ·  " + St.Cats.First(c => c.Items.Contains(i)).Name);
                t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
                boxes.Add(new CheckBox { Style = Ui.S("Tick"), Content = t, Tag = i.Id, IsChecked = order.Contains(i.Id), ToolTip = i.Path });
            }
            Rebuild();
            var scroll = new ScrollViewer { Height = Math.Min(300, SystemParameters.WorkArea.Height * .36), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list };
            var row = Buttons(w, T("保存", "Save"), () => { if (name.Text.Trim() == "") { name.Focus(); return; } if (boxes.All(b => b.IsChecked != true)) { tip.Text = T("请至少勾选一项。", "Select at least one item."); return; }
                if (!int.TryParse(delay.Text, out int ms) || ms < 0 || ms > 60000) { delay.Focus(); delay.SelectAll(); return; } ok = true; w.Close(); });
            w.Content = new StackPanel { Margin = new Thickness(20), Children = { tip, name, scroll, Ui.Text(T("按列表顺序启动，间隔毫秒数（0–60000）", "Launch in list order. Delay in ms (0–60000)"), 12, "Sub"), delay, row } }; w.Loaded += (s, e) => { w.Activate(); name.Focus(); name.SelectAll(); boxes.FirstOrDefault(b => b.IsChecked == true)?.BringIntoView(); }; w.ShowDialog(); if (!ok) return false;
            bool fresh = set == null; if (fresh) { set = St.Add(to, "set:" + DateTime.Now.ToString("yyMMddHHmmssfff"), false); }
            set.Delay = int.Parse(delay.Text); set.Name = name.Text.Trim(); set.Set = boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Tag).ToList(); set.Index();
            if (fresh) { string look = Glyph.Suggest(set.Name); St.SetItemIcon(set, new System.Windows.Media.Imaging.CroppedBitmap(Glyph.Render(look, set.Name, 304, "tile"), new Int32Rect(24, 24, 256, 256))); /* 切掉留白，和别的软件图标一样大 */ } else St.Save();
            App.Current.Changed(); return true;
        }

        // ---- 找回移除的 ----
        public static void Restore(Window owner)
        {
            var w = Dialog(owner, T("找回移除的项目", "Restore removed items"), 460); var list = new StackPanel(); var empty = Ui.Text(T("没有可以找回的。", "Nothing to restore."), 13, "Sub");
            void Fill()
            {
                list.Children.Clear(); var gone = St.Removed.ToList(); if (gone.Count == 0) { list.Children.Add(empty); return; }
                foreach (var p in gone)
                {
                    var to = St.Classify(p); var b = Ui.Button(T("放回「" + to.Name + "」", "Back to " + to.Name), () => { St.Ignored.Remove(p); St.Add(to, p, true); St.Save(); App.Current.Changed(); Fill(); }, true); DockPanel.SetDock(b, Dock.Right);
                    var t = Ui.Text(Shell.DisplayName(p), 13); t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = p;
                    list.Children.Add(new DockPanel { Margin = new Thickness(0, 3, 0, 3), Children = { b, t } });
                }
            }
            Fill();
            var scroll = new ScrollViewer { MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Margin = new Thickness(0, 10, 0, 0) };
            var tip = Ui.Text(T("桌面上还在、但被你从软件里移除的东西。", "Things still on your desktop that you removed from the app."), 12.5, "Sub"); var done = Ui.Button(T("完成", "Done"), w.Close, true); done.IsCancel = true; done.HorizontalAlignment = HorizontalAlignment.Right; done.Margin = new Thickness(0, 14, 0, 0);
            w.Content = new StackPanel { Margin = new Thickness(20), Children = { tip, scroll, done } }; w.Loaded += (s, e) => w.Activate(); w.ShowDialog();
        }

        public static bool SaveMode(Window owner)
        {
            var name = Ui.Ask(owner, T("保存工作空间", "Save workspace"), St.Active, T("保存", "Save"));
            if (name == null) return false;
            if (St.Modes.Any(m => (string)m.Attribute("name") == name) &&
                MessageBox.Show(T("覆盖已有布局？", "Replace the saved layout?"), name, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return false;
            St.Remember(name); return true;
        }

        internal static Window Dialog(Window owner, string title, double width)
        {
            var w = new Window { Title = title, Width = width, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
            if (owner != null && owner.IsVisible && owner is SettingsWindow) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            Ui.Base(w); w.SetResourceReference(Control.BackgroundProperty, "Page"); Ui.DarkTitle(w); return w;
        }
        internal static UIElement Buttons(Window w, string yes, Action act)
        {
            var no = Ui.Button(T("取消", "Cancel"), w.Close, true); no.IsCancel = true; no.Margin = new Thickness(0, 0, 8, 0);
            return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0), Children = { no, Ui.Button(yes, act, true) } };
        }

        public static MenuItem Item(string h, Action a, bool on = true) { var m = new MenuItem { Header = h, IsEnabled = on }; m.Click += (s, e) => a(); return m; }
        /// 分类图标上的菜单（设置窗口里点图标时弹出）
        public static ContextMenu Menu(Window owner, Category c)
        {
            var m = new ContextMenu { FontFamily = Ui.Font, FontSize = 13 }; int i = St.Cats.IndexOf(c);
            foreach (var x in new[] { Item(T("更换图标…", "Change icon…"), () => ChangeIcon(c)), Item(T("重命名…", "Rename…"), () => Rename(owner, c)), Item(T("自动归类…", "Auto-sort rules…"), () => EditRules(owner, c)), Item(T("往前移", "Move left"), () => Shift(c, -1), i > 0), Item(T("往后移", "Move right"), () => Shift(c, 1), i < St.Cats.Count - 1), Item(T("删除分类…", "Delete category…"), () => Delete(c), St.Cats.Count > 1) }) m.Items.Add(x);
            return m;
        }
    }
}
