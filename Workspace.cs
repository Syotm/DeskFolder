using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using static DeskFolder.L;

namespace DeskFolder
{
    partial class Store
    {
        public bool Single, Wheel, NoLabels, Minimal;
        public string Theme = "auto", Exclude = "", Active = "";
        public int Gap;
        public int MaxRows;             // 分类窗口最多显示几行，0 = 全部
        public bool Glide = true;       // 总窗口里，鼠标移到分类上就切换
        public string HubAt = "";       // 总窗口上次停在哪个分类
        public string HubLook = "", HubIcon = ""; // 总按钮的图标："logo:编号"、"图案|颜色"、"file"=自己的图片，空 = 软件标志；HubIcon 是画好的文件名
        public string HubIconPath { get { string f = HubIcon == "" ? null : Path.Combine(IconDir, HubIcon); return f != null && File.Exists(f) ? f : LogoPath; } }
        /// 软件自己的标志。文件名和 v1 的 app.ico 不同，不然任务栏会一直用缓存里的旧图
        public static string LogoPath => Path.Combine(IconDir, "logo.ico");
        /// 总按钮可选的十个图标：编号、中文名、英文名。第一个就是软件标志（icons/app.ico），其余在 icons/logo-*.ico，都由 icons/logos.py 画
        public static readonly string[][] Logos = { new[]{"","标签夹","Tabs"}, new[]{"pocket","卡片夹","Cards"}, new[]{"drawer","抽屉","Drawers"}, new[]{"stack","叠片","Layers"}, new[]{"tiles","四格","Tiles"}, new[]{"popup","弹窗","Popup"}, new[]{"tray","收纳盒","Tray"}, new[]{"fan","展开的卡片","Fan"}, new[]{"desk","干净桌面","Desktop"}, new[]{"rack","文件架","Rack"} };

        public void SetHubIcon(string look, System.Windows.Media.Imaging.BitmapSource picture = null)
        {
            DrawHub(look, picture); Save(false); WriteTaskbarLinks(); Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        // 和分类图标一样，每次换一个新文件名，系统才不会拿旧的缓存来用
        void DrawHub(string look, System.Windows.Media.Imaging.BitmapSource picture)
        {
            if (picture == null && look == "") { HubLook = HubIcon = ""; return; }
            string file = "hub-" + DateTime.Now.ToString("yyMMddHHmmssfff") + ".ico", to = Path.Combine(IconDir, file);
            if (picture != null) Glyph.WriteIco(to, n => Glyph.Fit(picture, n));
            else if (look.StartsWith("logo:")) using (var r = typeof(Store).Assembly.GetManifestResourceStream("logo-" + look.Substring(5) + ".ico")) using (var f = File.Create(to)) r.CopyTo(f);
            else Glyph.WriteIco(to, n => Glyph.Render(look, L.AppName, n));
            HubLook = picture != null ? "file" : look; HubIcon = file;
        }

        public Category HubCat => Find(HubAt) ?? Cats[0];
        public List<XElement> Modes = new List<XElement>();
        public List<XElement> Layouts = new List<XElement>();
        public static string Display(POINT p) => System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X,p.Y)).DeviceName;

        public bool Excluded(string exe) => Exclude.Split(',', '，', ';', '\n')
            .Any(x => x.Trim().Length > 0 && (string.Equals(x.Trim(), Path.GetFileName(exe), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Trim(), exe, StringComparison.OrdinalIgnoreCase)));

        XElement Options() => new XElement("options",
            new XAttribute("theme", Theme), new XAttribute("gap", Gap), new XAttribute("exclude", Exclude),
            new XAttribute("single", Single), new XAttribute("wheel", Wheel), new XAttribute("noLabels", NoLabels),
            new XAttribute("minimal", Minimal), new XAttribute("rows", MaxRows), new XAttribute("glide", Glide), new XAttribute("size", Size), new XAttribute("solid", Solid),
            Layouts.Select(x => new XElement(x)));

        void ApplyOptions(XElement o)
        {
            if (o == null) return;
            var theme = (string)o.Attribute("theme");
            Theme = theme == "light" || theme == "dark" ? theme : "auto";
            Gap = Math.Max(0, Math.Min(32, (int?)o.Attribute("gap") ?? 0));
            Exclude = (string)o.Attribute("exclude") ?? "";
            Single = (bool?)o.Attribute("single") ?? false;
            Wheel = (bool?)o.Attribute("wheel") ?? false;
            NoLabels = (bool?)o.Attribute("noLabels") ?? false;
            Minimal = (bool?)o.Attribute("minimal") ?? false;
            MaxRows = Math.Max(0, Math.Min(10, (int?)o.Attribute("rows") ?? 0)); Glide = (bool?)o.Attribute("glide") ?? true;
            string size = (string)o.Attribute("size");
            Size = size == "s" || size == "l" ? size : "m";
            Solid = Math.Max(0, Math.Min(100, (int?)o.Attribute("solid") ?? 60));
            Layouts = o.Elements("layout").Select(x => new XElement(x)).ToList();
        }

        void ReadOptions(XElement root)
        {
            Modes = root.Elements("workspace").Select(x => new XElement(x)).ToList();
            foreach (var m in Modes) { ApplyOptions(m.Element("options")); if (string.IsNullOrWhiteSpace((string)m.Attribute("name"))) throw new InvalidDataException("workspace"); }
            ApplyOptions(root.Element("options"));
            Active = (string)root.Attribute("active") ?? ""; HubAt = (string)root.Attribute("hub") ?? "";
            HubLook = (string)root.Attribute("hubLook") ?? ""; HubIcon = (string)root.Attribute("hubIcon") ?? ""; if (HubIcon != "" && (!Leaf(HubIcon) || !HubIcon.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))) HubLook = HubIcon = "";
        }

        void WriteOptions(XElement root)
        {
            root.SetAttributeValue("active", Active); if (HubAt != "") root.SetAttributeValue("hub", HubAt);
            if (HubIcon != "") { root.SetAttributeValue("hubLook", HubLook); root.SetAttributeValue("hubIcon", HubIcon); }
            root.Add(Options(), Modes.Select(m => new XElement(m)));
        }

        public (int cols, int rows) Layout(string id, string screen)
        {
            var l = Layouts.FirstOrDefault(x => (string)x.Attribute("category") == id && (string)x.Attribute("screen") == screen);
            int Value(string key, int min, int max)
            {
                int.TryParse((string)l?.Attribute(key), out var n);
                return n >= min && n <= max ? n : 0;
            }
            return (Value("cols", 3, 12), Value("rows", 1, 10));
        }

        public void SetLayout(string id, string screen, int cols, int rows)
        {
            Layouts.RemoveAll(x => (string)x.Attribute("category") == id && (string)x.Attribute("screen") == screen);
            if (cols != 0 || rows != 0) Layouts.Add(new XElement("layout", new XAttribute("category", id),
                new XAttribute("screen", screen), new XAttribute("cols", cols), new XAttribute("rows", rows)));
            Save();
        }

        // Layouts refer to live IDs. Newly added items survive a profile change.
        public void Remember(string name)
        {
            Modes.RemoveAll(m => (string)m.Attribute("name") == name);
            Modes.Add(new XElement("workspace", new XAttribute("name", name), Options(), Cats.Select(c =>
                new XElement("folder", new XAttribute("id", c.Id), c.Items.Select(i => new XElement("entry", i.Id))))));
            Active = name;
            Save();
        }

        public void Activate(XElement m)
        {
            var items = All.ToDictionary(i => i.Id);
            var order = new List<Category>();
            var arrangement = Cats.ToDictionary(c => c, c => new List<Item>());
            foreach (var f in m.Elements("folder"))
            {
                var c = Find((string)f.Attribute("id"));
                if (c == null || order.Contains(c)) continue;
                order.Add(c);
                foreach (var e in f.Elements("entry"))
                    if (items.TryGetValue(e.Value, out var item)) { arrangement[c].Add(item); items.Remove(e.Value); }
            }
            foreach (var c in Cats)
            {
                arrangement[c].AddRange(c.Items.Where(i => items.ContainsKey(i.Id)));
                c.Items = arrangement[c];
            }
            Cats = order.Concat(Cats.Except(order)).ToList();
            ApplyOptions(m.Element("options"));
            Active = (string)m.Attribute("name");
            Save();
        }

        public static bool Broken(Item i)
        {
            if (Shell.Virtual(i.Path)) return false;
            if (!File.Exists(i.Path) && !Directory.Exists(i.Path)) return true;
            if (!i.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
            var t = Environment.ExpandEnvironmentVariables(Shell.Target(i.Path));
            return !string.IsNullOrEmpty(t) && Path.IsPathRooted(t) && !File.Exists(t) && !Directory.Exists(t);
        }

        public void RepairItem(Item i, string path)
        {
            if (!All.Contains(i) || (!File.Exists(path) && !Directory.Exists(path))) return;
            string dest = Shell.IsShortcut(path) ? CopyLink(path) : path;
            if (i.Source != null) Ignored.Add(i.Source);
            i.Source = null; i.Path = dest; i.Index(); Save();
        }
    }
}
