using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using static DeskFolder.L;

namespace DeskFolder
{
    partial class SettingsWindow
    {
        readonly StackPanel _modes = new StackPanel();
        void FillModes()
        {
            var st = App.Store;
            _modes.Children.Clear();
            _modes.Children.Add(Side(T("工作空间", "Workspaces"),
                Ui.Text(T("保存当前分类顺序、项目位置、显示器布局和偏好。可分别保存工作、游戏等布局。", "Save folder order, item positions, monitor layouts and preferences for work or play."),12,"Sub"),
                Ui.Button(T("另存为…","Save as…"), () => { if (CatOps.SaveMode(this)) FillModes(); }, true)));
            foreach (var mode in st.Modes)
            {
                string name = (string)mode.Attribute("name");
                var remove = Ui.Button(T("删除","Delete"), () =>
                {
                    if (MessageBox.Show(this,T("只删除布局，保留所有项目。","Delete this layout? All items will stay."), name, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
                    st.Modes.Remove(mode);
                    if (name == st.Active) st.Active = "";
                    st.Save(); FillModes();
                });
                _modes.Children.Add(Side(name, Ui.Text(name == st.Active ? T("上次选择","Last selected") : "",12,"Sub"),
                    Buttons(Ui.Button(T("应用","Apply"), () => App.Current.UseMode(mode), true),remove)));
            }
        }

        UIElement Option(string title, string note, bool value, Action<bool> apply)
        {
            return Row(title, note, value, on => { apply(on); App.Store.Save(); App.Current.Changed(); return true; },true);
        }

        UIElement ExceptionsRow()
        {
            var st = App.Store;
            var sub = Ui.Text(st.Exclude == "" ? T("按程序文件名排除，例如 WeChat.exe。","Exclude by file name, e.g. WeChat.exe.") : st.Exclude,12,"Sub");
            return Side(T("始终保留任务栏按钮","Always keep taskbar buttons"), sub, Ui.Button(T("编辑…","Edit…"), () =>
            {
                var value = Ui.Ask(this,T("程序文件名，逗号分隔","Executable names, separated by commas"),st.Exclude,T("保存","Save"),true);
                if (value == null) return;
                st.Exclude = value; st.Save(); Running.UpdateExclusions();
                sub.Text = value == "" ? T("未设置","None") : value;
            },true));
        }

        UIElement Choose(string title, string note, string[] values, int current, Action<int> set)
        {
            Button b = null;
            b = Ui.Button(values[current]+"  ▾", () =>
            {
                var m = new ContextMenu { FontFamily = Ui.Font, FontSize = 13, PlacementTarget = b, Placement = PlacementMode.Bottom };
                for (int k=0; k<values.Length; k++)
                {
                    int pos = k;
                    var it = CatOps.Item(values[k], () =>
                    {
                        current = pos; b.Content = values[pos]+"  ▾"; set(pos);
                        App.Store.Save(); App.Current.Changed();
                    });
                    it.IsChecked = current == k;
                    m.Items.Add(it);
                }
                m.IsOpen = true;
            },true);
            return Side(title,Ui.Text(note,12,"Sub"),b);
        }

        UIElement ThemeRow()
        {
            var names = new[] { "auto", "dark", "light" };
            return Choose(T("主题","Theme"),T("设置和分类窗口的颜色。","Settings and folder colors."),
                new[] { T("跟随系统","System"), T("深色","Dark"), T("浅色","Light") },Array.IndexOf(names,App.Store.Theme),
                idx => { App.Store.Theme = names[idx]; App.Current.ApplyTheme(); });
        }
        /// 总按钮的图标：点一下就换上，任务栏上马上能看到
        UIElement HubRow()
        {
            var img = new Image { Width = 40, Height = 40, Margin = new Thickness(0, 0, 12, 0) }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            void Show() => img.Source = Ui.Ico(App.Store.HubIconPath, 96); Show();
            var b = Ui.Button(T("更换…", "Change…"), () => { HubDialog(Show); Show(); }, true); b.VerticalAlignment = VerticalAlignment.Center;
            return Side(T("总按钮图标", "Main button icon"), Ui.Text(T("任务栏上打开全部分类的那个按钮。", "The taskbar button that opens every category."), 12, "Sub"), new StackPanel { Orientation = Orientation.Horizontal, Children = { img, b } });
        }

        void HubDialog(Action changed)
        {
            var w = CatOps.Dialog(this, T("总按钮图标", "Main button icon"), 596); var st = App.Store; var grid = new WrapPanel { Margin = new Thickness(-4, 14, -8, 6) }; var tiles = new List<Tuple<string, Button>>();
            void Mark() { foreach (var t in tiles) { bool on = t.Item1 == st.HubLook; t.Item2.SetResourceReference(BackgroundProperty, on ? "Pick" : "Field"); } }
            void Use(string look, System.Windows.Media.Imaging.BitmapSource pic = null)
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try { st.SetHubIcon(look, pic); Mark(); changed(); }
                catch (Exception e) { App.Log(e); MessageBox.Show(w, T("图标没换成。\n", "Couldn't change the icon.\n") + e.Message, L.AppName); }
                finally { Mouse.OverrideCursor = null; }
            }
            void Tile(string look, string name, System.Windows.Media.ImageSource src)
            {
                var img = new Image { Source = src, Width = 56, Height = 56 }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                var t = Ui.Text(name, 12); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0);
                var b = Ui.Button(new StackPanel { Children = { img, t } }, () => Use(look)); b.Width = 102; b.Padding = new Thickness(4, 12, 4, 9); b.Margin = new Thickness(4); System.Windows.Automation.AutomationProperties.SetName(b, name);
                tiles.Add(Tuple.Create(look, b)); grid.Children.Add(b);
            }
            foreach (var l in Store.Logos) Tile(l[0] == "" ? "" : "logo:" + l[0], l[L.En ? 2 : 1], Glyph.Embedded(l[0] == "" ? "app.ico" : "logo-" + l[0] + ".ico", 96));
            Mark();
            var lib = Ui.Button(T("从图标库选…", "Choose from the library…"), () => { var p = IconPicker.Ask(L.AppName, st.HubLook.Contains("|") ? st.HubLook : "archive|蓝"); if (p != null) Use(p.Look, p.Picture); }, true);
            var own = Ui.Button(T("用自己的图片…", "Use my own image…"), () =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = T("选一张图片", "Choose an image"), Filter = T("图片", "Images") + "|*.png;*.ico;*.jpg;*.jpeg;*.bmp" }; if (d.ShowDialog(w) != true) return;
                var pic = Ui.Ico(d.FileName, 256); if (pic == null) { MessageBox.Show(w, T("这张图片打不开，换一张试试。", "Couldn't open that image. Try another one."), L.AppName); return; } Use("", pic);
            }, true);
            var done = Ui.Button(T("完成", "Done"), w.Close, true); done.IsCancel = true; done.HorizontalAlignment = HorizontalAlignment.Right; var left = Buttons(lib, own); left.Margin = new Thickness(0); DockPanel.SetDock(left, Dock.Left);
            w.Content = new StackPanel { Margin = new Thickness(24, 20, 24, 20), Children = { Ui.Text(T("点一下就换上，直接看任务栏上的效果。", "Click one to try it. The taskbar updates right away."), 13, "Sub"), grid, new DockPanel { Margin = new Thickness(0, 10, 0, 0), Children = { left, done } } } };
            w.ShowDialog();
        }

        UIElement RowsRow() => Choose(T("最多显示几行", "Rows to show"), T("超出的用滚轮往下翻。", "Scroll to see the rest."),
            new[] { T("全部显示", "All") }.Concat(Enumerable.Range(1, 10).Select(n => T(n + " 行", n == 1 ? "1 row" : n + " rows"))).ToArray(), App.Store.MaxRows,
            n => { App.Store.MaxRows = n; App.Current.PreviewSize(this, true); });
        UIElement GapRow()
        {
            int[] options = {0,4,8,12,16,24,32};
            return Choose(T("图标间距","Icon spacing"),T("在原有间距上增加。","Extra space between icons."),
                options.Select(x => x+" px").ToArray(),Math.Max(0,Array.IndexOf(options,App.Store.Gap)),
                idx => { App.Store.Gap = options[idx]; App.Current.PreviewSize(this); });
        }

        async void ScanLinks()
        {
            var w = CatOps.Dialog(this,T("检查失效项目","Check broken links"),510);
            var body = new StackPanel { Margin = new Thickness(18) };
            var note = Ui.Text(T("正在检查…","Scanning…"));
            var list = new StackPanel();
            body.Children.Add(note);
            body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            w.Content = body;
            var items = App.Store.All.ToList();
            w.Loaded += async (s,e) =>
            {
                var missing = await Task.Run(() => items.Where(i =>
                {
                    try { return Store.Broken(i); } catch { return true; }
                }).ToList());
                if (!w.IsVisible) return;
                void Count() => note.Text = T("待检查的项目  ","Items to review  ") + list.Children.Count;
                foreach (var item in missing)
                {
                    UIElement row = null;
                    void Repair(bool folder)
                    {
                        string target;
                        if (folder)
                        {
                            using (var d = new System.Windows.Forms.FolderBrowserDialog())
                            {
                                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                                target = d.SelectedPath;
                            }
                        }
                        else
                        {
                            var d = new Microsoft.Win32.OpenFileDialog { DereferenceLinks = false };
                            if (d.ShowDialog(w) != true) return;
                            target = d.FileName;
                        }
                        try
                        {
                            App.Store.RepairItem(item,target);
                            if (!Store.Broken(item)) list.Children.Remove(row);
                            Count(); App.Current.Changed();
                        }
                        catch (Exception ex) { MessageBox.Show(w,ex.Message); }
                    }
                    row = Side(item.Name, Ui.Text(item.Path,11,"Sub"),
                        Buttons(Ui.Button(T("文件","File"),() => Repair(false), true),Ui.Button(T("文件夹","Folder"),() => Repair(true),true)));
                    list.Children.Add(row);
                }
                Count();
            };
            await Task.Yield();
            if (IsVisible) w.ShowDialog();
        }
    }
}
