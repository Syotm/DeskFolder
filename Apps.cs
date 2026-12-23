using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace DeskFolder
{
    /// 电脑上装的全部软件（开始菜单「所有应用」里那些），给搜索用。后台读，读好了才替换
    static class Apps
    {
        static volatile List<Item> _all = new List<Item>(); static int _at; static int _busy;
        // 卸载程序、说明文档、网页链接，搜出来只会碍事
        static readonly Regex Junk = new Regex(@"uninstall|卸载|readme|read me|release notes|what's new|user guide|manual|documentation|使用说明|帮助文档|website|官网|访问网站|license|许可", RegexOptions.IgnoreCase);

        /// 超过十分钟就在后台重读一遍，新装的软件也能搜到
        public static void Refresh()
        {
            if (_all.Count > 0 && unchecked(Environment.TickCount - _at) < 600000 || Interlocked.Exchange(ref _busy, 1) == 1) return;
            var t = new Thread(() => { try { var l = Shelf(); if (l.Count == 0) l = Menu(); if (l.Count > 0) _all = l; _at = Environment.TickCount; } catch (Exception e) { App.Log(e); } finally { _busy = 0; } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        static Item Make(string name, string path) { var i = new Item { Name = name, Path = path, Guest = true, Found = true }; i.Index(); return i; }

        // 系统的「应用」文件夹：普通软件和商店应用都在，名字也是系统显示的那个
        static List<Item> Shelf()
        {
            var l = new List<Item>(); var type = Type.GetTypeFromProgID("Shell.Application"); if (type == null) return l;
            object Get(object o, string n, params object[] a) => o.GetType().InvokeMember(n, a.Length > 0 || n == "Items" ? BindingFlags.InvokeMethod : BindingFlags.GetProperty, null, o, a);
            try
            {
                var dir = Get(Activator.CreateInstance(type), "NameSpace", "shell:AppsFolder"); if (dir == null) return l;
                var items = Get(dir, "Items"); int n = Convert.ToInt32(Get(items, "Count"), CultureInfo.InvariantCulture);
                for (int i = 0; i < n; i++) { var x = Get(items, "Item", i); if (x == null) continue; string name = Get(x, "Name") as string, path = Get(x, "Path") as string; if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrEmpty(path) && !Junk.IsMatch(name) && path.IndexOf("://", StringComparison.Ordinal) < 0) l.Add(Make(name.Trim(), "shell:AppsFolder\\" + path)); }
            }
            catch (Exception e) { App.Log(e); }
            return l;
        }

        // 上面那个读不到时，直接翻开始菜单里的快捷方式
        static List<Item> Menu()
        {
            var l = new List<Item>();
            foreach (var d in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }.Select(Environment.GetFolderPath).Where(Directory.Exists))
                try { foreach (var f in Directory.GetFiles(d, "*.lnk", SearchOption.AllDirectories)) { string n = Shell.DisplayName(f); if (!Junk.IsMatch(n)) l.Add(Make(n, f)); } } catch (Exception e) { App.Log(e); }
            return l;
        }

        /// 搜到的、而且没有放进任何分类的
        public static IEnumerable<Item> Find(string q, HashSet<string> have)
        {
            if (q.Length < 2 && q[0] < 128) return Enumerable.Empty<Item>(); // 只打一个字母时太多，先不列
            return _all.Where(i => i.Key.Contains(q) && !have.Contains(Running.Plain(i.Name))).GroupBy(i => i.Name).Select(g => g.First()).OrderBy(i => i.Key.StartsWith(q, StringComparison.Ordinal) ? 0 : 1).ThenBy(i => i.Name.Length).Take(12);
        }
    }
}
