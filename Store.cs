using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using static DeskFolder.L;

namespace DeskFolder
{
    class Item
    {
        public string Name;      // 显示名
        public string Path;      // 实际打开的路径（快捷方式是本软件里的副本，文件/文件夹是原位置）
        public string Source;    // 来自桌面的原始路径；手动添加的为空
        public string Icon;      // 自己换的图标（png），空=用原来的
        public int Uses;         // 打开过几次，「常用」按它排
        public Run Live;         // 正在运行时，对应的软件和窗口；不存档
        public List<string> Set; // 启动组：一次打开的那些东西的路径；普通软件为空
        public bool Found;       // 搜索时从开始菜单里找到的
        public bool Guest;       // 没有快捷方式、只因为正在运行才显示的
        public string IconKey => Icon ?? Path;
        public string Key;       // 搜索用：小写名字 + 拼音首字母
        public void Index() { Key = Name.ToLowerInvariant() + " " + Pinyin.Initials(Name); }
    }

    class Category { public string Id, Name, Icon, Look; /* Look：自选图标 "图案|颜色"，"file"=自己的图片，空=内置 */ public List<Item> Items = new List<Item>(); }
    class Rule { public string To; public string[] Name, Target; }

    class Store
    {
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string Data = System.IO.Path.Combine(Root, "data");
        public static readonly string IconDir = System.IO.Path.Combine(Data, "icons");
        public static readonly string ItemIconDir = System.IO.Path.Combine(IconDir, "items");
        public static readonly string LinkDir = System.IO.Path.Combine(Data, "links");
        public static readonly string TaskbarDir = System.IO.Path.Combine(Root, "任务栏图标");
        static readonly string FilePath = System.IO.Path.Combine(Data, "config.xml");

        public List<Category> Cats = new List<Category>();
        public List<Rule> Rules = new List<Rule>();
        public HashSet<string> Ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // 用户移除过的，不再自动收进来
        public bool FirstRun;
        public string HotkeyText = Hotkey.Default;
        public int Solid = 60;          // 毛玻璃浓度，0 = 完全透明，100 = 不透
        public string Anim = "bubble";  // 弹出动画，见 Stage.Styles
        public int Speed = 100;         // 动画速度，百分比
        public string Style = "folder"; // 分类图标的风格，见 Glyph.Styles
        public string Size = "m";       // 分类窗口里图标的大小：s m l
        public bool Keys;               // Ctrl+Alt+1…9 打开对应的分类
        public bool Check = true;       // 自动检查更新
        public bool Tuck;               // 运行中的软件收进文件夹，任务栏不留它们的按钮

        public static string[] Desktops => new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) }.Where(Directory.Exists).Distinct().ToArray();

        public static Store Load()
        {
            Directory.CreateDirectory(IconDir); Directory.CreateDirectory(ItemIconDir); Directory.CreateDirectory(LinkDir); Directory.CreateDirectory(TaskbarDir);
            var s = new Store();
            foreach (var f in new[] { FilePath, FilePath + ".bak" })
                if (File.Exists(f)) try { s.Read(XDocument.Load(f)); return s; } catch (Exception e) { App.Log(e); s = new Store(); }
            s.FirstRun = true; s.Defaults(); return s;
        }

        void Defaults()
        {
            void C(string id, string name) => Cats.Add(new Category { Id = id, Name = name, Icon = id + ".ico" });
            L.Code = L.System; // 第一次用，跟着系统语言走
            C("game", T("游戏", "Games")); C("ai", "AI"); C("work", T("工作", "Work")); C("social", T("社交", "Social")); C("other", T("其他", "Other"));
            void R(string to, string name, string target = "") => Rules.Add(new Rule { To = to, Name = Split(name), Target = Split(target) });
            // 从上往下匹配，先中先得；都不中就进最后一个分类
            R("other", "wallpaper engine,壁纸引擎");
            R("ai", "chatgpt,claude,codex,gemini,copilot,cursor,deepseek,豆包,kimi,元宝,通义,千问,文心,perplexity,ollama,lm studio,comfyui,midjourney");
            R("social", "wechat,微信,qq,discord,telegram,whatsapp,messenger,line,signal,微博,小红书,bilibili,哔哩哔哩", "\\weixin.exe,\\wechat.exe");
            R("work", "bluebeam,revit,autocad,navisworks,easypower,skm,etap,dialux,agi32,word,excel,powerpoint,outlook,onenote,teams,zoom,腾讯会议,acrobat,钉钉,飞书,wps");
            R("game", "steam,league of legends,riot,teamfight,valorant,apex,epic games,battle.net,战网,ubisoft,ea app,gog,mumu,模拟器,小黑盒,加速器,黑夜君临,艾尔登,nightreign,bbchannel,chaldea,8bitdo,minecraft,原神,崩坏,米哈游,wegame",
                "steam://,com.epicgames,\\steamapps\\,riot games");
        }

        static string[] Split(string s) => (s ?? "").Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim().ToLowerInvariant()).Where(x => x != "").ToArray();

        void Read(XDocument d)
        {
            foreach (var c in d.Root.Elements("category"))
            {
                var cat = new Category { Id = (string)c.Attribute("id"), Name = (string)c.Attribute("name"), Icon = (string)c.Attribute("icon"), Look = (string)c.Attribute("look") };
                foreach (var i in c.Elements("item"))
                {
                    var it = new Item { Name = (string)i.Attribute("name"), Path = Abs((string)i.Attribute("path")), Source = (string)i.Attribute("source"), Icon = i.Attribute("icon") == null ? null : Abs((string)i.Attribute("icon")), Uses = (int?)i.Attribute("uses") ?? 0, Set = i.Element("open") == null ? null : i.Elements("open").Select(x => Abs((string)x.Attribute("path"))).ToList() };
                    if (it.Icon != null && !File.Exists(it.Icon)) it.Icon = null;
                    it.Index(); cat.Items.Add(it);
                }
                Cats.Add(cat);
            }
            L.Code = (string)d.Root.Attribute("lang") ?? "zh"; HotkeyText = (string)d.Root.Attribute("hotkey") ?? Hotkey.Default; int? old = (int?)d.Root.Attribute("glass"); /* 旧版存的是反过来的透明度 */ Solid = Math.Max(0, Math.Min(100, (int?)d.Root.Attribute("solid") ?? (old == null ? 60 : 100 - old.Value)));
            Anim = (string)d.Root.Attribute("anim"); if (!Stage.Styles.Any(s => s[0] == Anim)) Anim = "bubble";
            Speed = Math.Max(50, Math.Min(200, (int?)d.Root.Attribute("speed") ?? 100)); Tuck = (string)d.Root.Attribute("tuck") == "1"; Keys = (string)d.Root.Attribute("keys") == "1"; Check = (string)d.Root.Attribute("check") != "0";
            Style = (string)d.Root.Attribute("style"); if (!Glyph.Styles.Any(s => s[0] == Style)) Style = "folder"; Size = (string)d.Root.Attribute("size"); if (Size != "s" && Size != "l") Size = "m";
            if (Cats.Count == 0) throw new InvalidDataException("config.xml 里没有分类");
            foreach (var r in d.Root.Elements("rule")) Rules.Add(new Rule { To = (string)r.Attribute("to"), Name = Split((string)r.Attribute("name")), Target = Split((string)r.Attribute("target")) });
            foreach (var g in d.Root.Elements("ignore")) Ignored.Add(g.Value);
        }

        // 软件自己的副本存相对路径，整个文件夹搬家也不会断
        static string Abs(string p) => Shell.Virtual(p) ? p : System.IO.Path.IsPathRooted(p) ? p : System.IO.Path.Combine(Data, p);
        static string Rel(string p) => p.StartsWith(Data + "\\", StringComparison.OrdinalIgnoreCase) ? p.Substring(Data.Length + 1) : p;

        public void Save()
        {
            var d = new XDocument(new XElement("deskfolder", new XAttribute("lang", L.Code), new XAttribute("hotkey", HotkeyText), new XAttribute("solid", Solid), new XAttribute("anim", Anim), new XAttribute("speed", Speed), Tuck ? new XAttribute("tuck", "1") : null, Keys ? new XAttribute("keys", "1") : null, Check ? null : new XAttribute("check", "0"), new XAttribute("style", Style), new XAttribute("size", Size),
                Cats.Select(c => new XElement("category", new XAttribute("id", c.Id), new XAttribute("name", c.Name), new XAttribute("icon", c.Icon), c.Look == null ? null : new XAttribute("look", c.Look),
                    c.Items.Select(i => new XElement("item", new XAttribute("name", i.Name), new XAttribute("path", Rel(i.Path)), i.Source == null ? null : new XAttribute("source", i.Source), i.Icon == null ? null : new XAttribute("icon", Rel(i.Icon)), i.Uses == 0 ? null : new XAttribute("uses", i.Uses), i.Set?.Select(x => new XElement("open", new XAttribute("path", Rel(x)))))))),
                new XComment(" 自动归类规则：从上往下匹配。name 对名字，target 对快捷方式指向的路径或网址 "),
                Rules.Select(r => new XElement("rule", new XAttribute("to", r.To), new XAttribute("name", string.Join(",", r.Name)), new XAttribute("target", string.Join(",", r.Target)))),
                Ignored.Select(g => new XElement("ignore", g))));
            string tmp = FilePath + ".tmp"; d.Save(tmp);
            if (File.Exists(FilePath)) { File.Copy(FilePath, FilePath + ".bak", true); File.Delete(FilePath); }
            File.Move(tmp, FilePath);
        }

        public Category Find(string id) => Cats.FirstOrDefault(c => c.Id == id);
        public string IconPath(Category c) => System.IO.Path.Combine(IconDir, c.Icon);

        public Category Classify(string path)
        {
            string n = System.IO.Path.GetFileName(path).ToLowerInvariant();
            if (Shell.IsShortcut(path))
            {
                string t = Shell.Target(path).ToLowerInvariant();
                foreach (var r in Rules)
                    if (r.Name.Any(k => Hit(n, k)) || r.Target.Any(t.Contains)) { var c = Find(r.To); if (c != null) return c; }
            }
            return Fallback;
        }

        /// 给没有快捷方式的软件猜一个分类：规则和桌面快捷方式用的是同一套
        public Category ClassifyApp(string name, string exe)
        {
            string n = name.ToLowerInvariant(), e = System.IO.Path.GetFileNameWithoutExtension(exe).ToLowerInvariant(), t = exe.ToLowerInvariant();
            foreach (var r in Rules) if (r.Name.Any(k => Hit(n, k) || Hit(e, k)) || r.Target.Any(t.Contains)) { var c = Find(r.To); if (c != null) return c; }
            return e == "explorer" ? Cats.FirstOrDefault(c => c.Name.Contains("文件") || c.Name.IndexOf("file", StringComparison.OrdinalIgnoreCase) >= 0) ?? Fallback : Fallback;
        }

        /// 兜底分类：「其他」；它被删了就用最后一个
        public Category Fallback => Find("other") ?? Cats.Last();

        /// 设定某个分类的关键词。同一个词只归一个分类，新写的说了算
        public void SetWords(Category c, string words)
        {
            var w = Split(words).Distinct().ToArray(); var mine = Rules.FirstOrDefault(r => r.To == c.Id);
            var added = w.Except(Rules.Where(r => r.To == c.Id).SelectMany(r => r.Name)).ToList();
            foreach (var r in Rules.Where(r => r.To != c.Id)) r.Name = r.Name.Except(added).ToArray();
            var target = Rules.Where(r => r.To == c.Id).SelectMany(r => r.Target).Distinct().ToArray(); int at = mine == null ? 0 : Rules.IndexOf(mine);
            Rules.RemoveAll(r => r.To == c.Id); Rules.Insert(Math.Min(at, Rules.Count), new Rule { To = c.Id, Name = w, Target = target }); // 新分类的规则排最前
            Rules.RemoveAll(r => r.Name.Length == 0 && r.Target.Length == 0);
        }

        /// 把别的分类里命中本分类关键词的快捷方式搬过来
        public int Pull(Category c)
        {
            var words = Rules.Where(r => r.To == c.Id).SelectMany(r => r.Name).ToArray(); int n = 0;
            foreach (var o in Cats.Where(x => x != c))
                foreach (var i in o.Items.Where(i => Shell.IsShortcut(i.Path) && words.Any(k => Hit(System.IO.Path.GetFileName(i.Path).ToLowerInvariant(), k) || Hit(i.Name.ToLowerInvariant(), k))).ToList()) { o.Items.Remove(i); c.Items.Add(i); n++; }
            return n;
        }

        /// 移除过、但桌面上还在的
        public IEnumerable<string> Removed => Ignored.Where(p => (File.Exists(p) || Directory.Exists(p))).OrderBy(p => Shell.DisplayName(p), StringComparer.CurrentCultureIgnoreCase);

        // 纯英文关键词按整词匹配，免得 "line" 命中 "online"、"word" 命中 "password"
        internal static bool Hit(string s, string k)
        {
            for (int i = s.IndexOf(k, StringComparison.Ordinal); i >= 0; i = s.IndexOf(k, i + 1, StringComparison.Ordinal))
            {
                bool A(int x) => x >= 0 && x < s.Length && s[x] < 128 && char.IsLetter(s[x]);
                if (!(A(i) && A(i - 1)) && !(A(i + k.Length - 1) && A(i + k.Length))) return true;
            }
            return false;
        }

        /// 把桌面上的新东西收进来。只读桌面，绝不移动或删除桌面上的任何文件。
        public bool SyncDesktop()
        {
            bool changed = false;
            var known = Cats.SelectMany(c => c.Items).Where(i => i.Source != null).GroupBy(i => i.Source, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            foreach (var desk in Desktops)
            {
                string[] entries; try { entries = Directory.GetFileSystemEntries(desk); } catch { continue; }
                foreach (var p in entries.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
                {
                    try
                    {
                        if (Ignored.Contains(p) || (File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        if (known.TryGetValue(p, out var old))
                        {
                            if (Shell.IsShortcut(p) && old.Path != p && (!File.Exists(old.Path) || File.GetLastWriteTimeUtc(p) > File.GetLastWriteTimeUtc(old.Path))) File.Copy(p, old.Path, true);
                            continue;
                        }
                        // 桌面快捷方式只是改了名：接着用原来那条，不重复收
                        if (Shell.IsShortcut(p))
                        {
                            string id = Shell.Identity(p); var moved = Cats.SelectMany(c => c.Items).FirstOrDefault(i => i.Source != null && Shell.IsShortcut(i.Path) && !File.Exists(i.Source) && string.Equals(System.IO.Path.GetExtension(i.Source), System.IO.Path.GetExtension(p), StringComparison.OrdinalIgnoreCase) && Shell.Identity(i.Path) == id);
                            if (moved != null) { if (moved.Name == Shell.DisplayName(moved.Source)) { moved.Name = Shell.DisplayName(p); moved.Index(); } moved.Source = p; changed = true; continue; }
                        }
                        Add(Classify(p), p, true); changed = true;
                    }
                    catch (Exception e) { App.Log(e); }
                }
            }
            // 桌面上的普通文件/文件夹没有副本；原文件被删掉后，这里也跟着去掉
            foreach (var c in Cats)
                changed |= c.Items.RemoveAll(i => i.Source != null && i.Path == i.Source && !File.Exists(i.Path) && !Directory.Exists(i.Path) && Directory.Exists(System.IO.Path.GetDirectoryName(i.Path))) > 0;
            if (changed) Save();
            return changed;
        }

        public Item Add(Category c, string p, bool fromDesktop)
        {
            if (Shell.Virtual(p)) { if (c.Items.Any(i => i.Path == p)) return null; var v = new Item { Name = p, Path = p }; c.Items.Add(v); v.Index(); return v; } // 商店应用、启动组：没有文件，直接记地址
            string open = p;
            if (Shell.IsShortcut(p))
            {
                string b = System.IO.Path.GetFileNameWithoutExtension(p), e = System.IO.Path.GetExtension(p);
                open = System.IO.Path.Combine(LinkDir, b + e);
                for (int n = 2; File.Exists(open); n++) open = System.IO.Path.Combine(LinkDir, b + " (" + n + ")" + e);
                File.Copy(p, open);
                File.SetAttributes(open, FileAttributes.Normal);
            }
            else if (!fromDesktop && c.Items.Any(i => string.Equals(i.Path, p, StringComparison.OrdinalIgnoreCase))) return null;
            var it = new Item { Name = Shell.DisplayName(p), Path = open, Source = fromDesktop ? p : null };
            it.Index(); c.Items.Add(it); return it;
        }

        public void Remove(Category c, Item i)
        {
            c.Items.Remove(i);
            if (i.Source != null) Ignored.Add(i.Source);
            if (i.Path.StartsWith(LinkDir + "\\", StringComparison.OrdinalIgnoreCase)) try { File.Delete(i.Path); } catch { } // 只删自己的副本
            if (i.Icon != null) try { File.Delete(i.Icon); } catch { }
            Save();
        }

        public void WriteTaskbarLinks()
        {
            string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            bool fresh = false;
            fresh |= Unpack("app.ico"); foreach (var c in Cats) if (!File.Exists(IconPath(c)) && c.Look != "file") { Draw(c); Save(); fresh = true; }
            foreach (var c in Cats)
            {
                string ico = IconPath(c);
                try { Shell.CreateLink(System.IO.Path.Combine(TaskbarDir, c.Name + ".lnk"), exe, "--open " + c.Id, ico, c.Name, "DeskFolder." + c.Id); }
                catch (Exception e) { App.Log(e); }
            }
            Shell.Repin(exe, Cats.ToDictionary(c => c.Id, IconPath)); if (fresh) Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // 图标换了，让系统刷新图标缓存
            Sweep();
        }

        public void SetIcon(Category c, string look, System.Windows.Media.Imaging.BitmapSource picture)
        {
            c.Look = picture != null ? "file" : look; Draw(c, picture); Save(); WriteTaskbarLinks(); Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        /// 换图标风格：除了用自己图片的，全部重画
        public void SetStyle(string style)
        {
            Style = style; foreach (var c in Cats) if (c.Look != "file") Draw(c); Save(); WriteTaskbarLinks(); Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        // 每次画都换一个新文件名。系统按文件名缓存图标，名字不变就一直显示旧的
        void Draw(Category c, System.Windows.Media.Imaging.BitmapSource picture = null)
        {
            string file = c.Id + "-" + DateTime.Now.ToString("yyMMddHHmmssfff") + ".ico", to = System.IO.Path.Combine(IconDir, file);
            byte[] own = null; if (picture == null && c.Look == null && Style == "folder") using (var r = typeof(Store).Assembly.GetManifestResourceStream(c.Id + ".ico")) if (r != null) { var m = new MemoryStream(); r.CopyTo(m); own = m.ToArray(); }
            if (own != null) File.WriteAllBytes(to, own); else { string look = Glyph.LookOf(c); Glyph.WriteIco(to, n => picture != null ? Glyph.Fit(picture, n) : Glyph.Render(look, c.Name, n)); }
            c.Icon = file;
        }

        /// 没有分类在用的旧图标文件，清掉
        void Sweep()
        {
            var use = new HashSet<string>(Cats.Select(c => c.Icon).Concat(new[] { "app.ico" }), StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.GetFiles(IconDir, "*.ico")) if (!use.Contains(System.IO.Path.GetFileName(f)) && File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddMinutes(-10)) try { File.Delete(f); } catch { }
        }

        /// 给单个软件换图标。picture 为空 = 恢复原来的
        public void SetItemIcon(Item i, System.Windows.Media.Imaging.BitmapSource picture)
        {
            string old = i.Icon, file = null;
            if (picture != null)
            {
                file = System.IO.Path.Combine(ItemIconDir, DateTime.Now.ToString("yyMMddHHmmssfff") + ".png"); // 每次用新文件名，不会读到旧缓存
                var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(Glyph.Fit(picture, 256)));
                using (var m = new MemoryStream()) { e.Save(m); File.WriteAllBytes(file, m.ToArray()); }
            }
            i.Icon = file; Save(); if (old != null) try { File.Delete(old); } catch { }
        }

        /// 释放内置图标；软件更新后图标有变化时会覆盖旧的。自己新建的分类没有内置图标，不受影响
        static bool Unpack(string name)
        {
            using (var r = typeof(Store).Assembly.GetManifestResourceStream(name))
            {
                if (r == null) return false;
                var m = new MemoryStream(); r.CopyTo(m); var b = m.ToArray(); string f = System.IO.Path.Combine(IconDir, name);
                if (File.Exists(f) && File.ReadAllBytes(f).SequenceEqual(b)) return false;
                try { File.WriteAllBytes(f, b); return true; } catch (Exception e) { App.Log(e); return false; }
            }
        }
    }

    static class Pinyin
    {
        // GB2312 一级汉字按拼音排序，用区间就能查首字母，不需要字库
        static readonly int[] B = { 0xB0A1, 0xB0C5, 0xB2C1, 0xB4EE, 0xB6EA, 0xB7A2, 0xB8C1, 0xB9FE, 0xBBF7, 0xBFA6, 0xC0AC, 0xC2E8, 0xC4C3, 0xC5B6, 0xC5BE, 0xC6DA, 0xC8BB, 0xC8F6, 0xCBFA, 0xCDDA, 0xCEF4, 0xD1B9, 0xD4D1, 0xD7FA };
        const string L = "abcdefghjklmnopqrstwxyz";
        static Encoding _gb;
        public static string Initials(string s)
        {
            try { _gb = _gb ?? Encoding.GetEncoding(936); } catch { return ""; }
            var sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch < 128) { if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch)); continue; }
                var b = _gb.GetBytes(new[] { ch }); if (b.Length != 2) continue;
                int v = b[0] << 8 | b[1];
                for (int i = 0; i < L.Length; i++) if (v >= B[i] && v < B[i + 1]) { sb.Append(L[i]); break; }
            }
            return sb.ToString();
        }
    }
}
