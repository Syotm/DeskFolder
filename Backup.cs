using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;

namespace DeskFolder
{
    static class Backup
    {
        public const string Ext = ".deskfolder";
        static string Fresh => Store.Data + ".new";
        public static string Old => Store.Data + ".old";
        const string Ready = ".restore-ready";

        public static void Save(string file)
        {
            App.Store.Save();
            string tmp = file + "." + Guid.NewGuid().ToString("N") + ".part";
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(Store.Data, "config.xml") };
            files.Add(App.Store.HubIconPath); foreach (var c in App.Store.Cats) files.Add(App.Store.IconPath(c));
            foreach (var i in App.Store.All)
            {
                if (Store.OwnLink(i.Path)) files.Add(i.Path);
                if (i.Icon != null) files.Add(i.Icon);
            }
            try
            {
                using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create, System.Text.Encoding.UTF8))
                {
                    var source = new XElement("locations");
                    foreach (var type in Portable)
                    {
                        string folder = Location(type);
                        if (!string.IsNullOrEmpty(folder)) source.Add(new XElement("folder", new XAttribute("id", type), folder));
                    }
                    using (var stream = z.CreateEntry("locations.xml").Open()) source.Save(stream);
                    foreach (var f in files)
                    {
                        if (!File.Exists(f) && f.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) &&
                            !App.Store.Cats.Any(c => c.Look == "file" && App.Store.IconPath(c) == f)) continue;
                        z.CreateEntryFromFile(f, f.Substring(Store.Data.Length + 1).Replace('\\', '/'));
                    }
                }
                Store.Replace(tmp, file);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        static readonly Environment.SpecialFolder[] Portable =
        {
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
            Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos
        };
        static string Location(Environment.SpecialFolder folder) =>
            Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

        // Rebase only recorded Windows folders and only when the new file exists.
        internal static void Rebase(XDocument doc, XElement locations)
        {
            var roots = Portable.Select(type => new
            {
                prior = locations.Elements("folder").FirstOrDefault(f => (string)f.Attribute("id") == type.ToString())?.Value,
                current = Location(type)
            }).Where(pair => !string.IsNullOrEmpty(pair.prior) && !string.IsNullOrEmpty(pair.current))
              .OrderByDescending(pair => pair.prior.Length).ToList();
            string Map(string p)
            {
                if (string.IsNullOrEmpty(p) || Shell.Virtual(p) || !Path.IsPathRooted(p) || File.Exists(p) || Directory.Exists(p)) return p;
                foreach (var pair in roots)
                {
                    string root = pair.prior.TrimEnd('\\');
                    if (!p.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) && !string.Equals(p,root,StringComparison.OrdinalIgnoreCase)) continue;
                    var path = Path.GetFullPath(pair.current + p.Substring(root.Length));
                    if ((path.StartsWith(pair.current + "\\",StringComparison.OrdinalIgnoreCase) || path == pair.current) &&
                        (File.Exists(path) || Directory.Exists(path))) return path;
                }
                return p;
            }
            foreach (var attr in doc.Descendants().Attributes().Where(a => a.Name == "source" || a.Name == "path"))
                attr.Value = Map(attr.Value);
            foreach (var ignore in doc.Root.Elements("ignore")) ignore.Value = Map(ignore.Value);
        }

        static void Check(string dir)
        {
            var s = Store.Inspect(Store.ReadXml(Path.Combine(dir, "config.xml")));
            void Require(string path)
            {
                var file = Path.Combine(dir, path.Substring(Store.Data.Length + 1));
                if (!File.Exists(file) || new FileInfo(file).Length == 0) throw new InvalidDataException(Path.GetFileName(path));
            }
            foreach (var i in s.All)
            {
                if (Store.OwnLink(i.Path)) Require(i.Path);
                if (i.Icon != null) Require(i.Icon);
            }
            foreach (var c in s.Cats.Where(c => c.Look == "file")) Require(s.IconPath(c));
        }

        public static bool Stage(string file)
        {
            string dir = Store.Data + ".stage-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(dir);
            try
            {
                long total = 0;
                using (var z = ZipFile.OpenRead(file))
                {
                    if (z.Entries.Count > 50000) throw new InvalidDataException();
                    foreach (var e in z.Entries.Where(e => e.Name != ""))
                    {
                        string n = e.FullName.Replace('/', '\\');
                        var parent = Path.GetDirectoryName(n);
                        if (!(n == "config.xml" || n == "locations.xml" || parent == "links" && Shell.IsShortcut(n) ||
                            parent == "icons" && n.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ||
                            parent == @"icons\items" && n.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
                            throw new InvalidDataException(n);
                        if (n.Contains(":") || e.Length > 64L * 1024 * 1024 || (total += e.Length) > 512L * 1024 * 1024)
                            throw new InvalidDataException(n);
                        var to = Path.GetFullPath(Path.Combine(dir, n));
                        if (!to.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(n);
                        Directory.CreateDirectory(Path.GetDirectoryName(to));
                        e.ExtractToFile(to, false);
                    }
                }
                var locations = Path.Combine(dir, "locations.xml");
                if (File.Exists(locations))
                {
                    var config = Path.Combine(dir,"config.xml");
                    var doc = Store.ReadXml(config);
                    Rebase(doc, Store.ReadXml(locations).Root);
                    doc.Save(config);
                    File.Delete(locations);
                }
                Check(dir);
                File.WriteAllText(Path.Combine(dir, Ready), "2");
                if (Directory.Exists(Fresh)) Directory.Move(Fresh, Fresh + "." + Guid.NewGuid().ToString("N"));
                Directory.Move(dir, Fresh);
                return true;
            }
            catch (Exception e) { App.Log(e); return false; }
            finally { if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch { } }
        }

        public static void Swap()
        {
            if (!File.Exists(Path.Combine(Fresh, Ready))) return;
            try
            {
                Check(Fresh);
                if (Directory.Exists(Store.Data))
                {
                    if (Directory.Exists(Old)) Directory.Move(Old, Old + "." + Guid.NewGuid().ToString("N"));
                    Directory.Move(Store.Data, Old);
                }
                Directory.Move(Fresh, Store.Data);
            }
            catch (Exception e)
            {
                if (!Directory.Exists(Store.Data) && Directory.Exists(Old)) Directory.Move(Old, Store.Data);
                if (Directory.Exists(Fresh)) Directory.Move(Fresh, Fresh + ".failed-" + Guid.NewGuid().ToString("N"));
                throw new InvalidDataException(L.T("恢复失败，保留原有数据。", "Restore failed. Original data retained."), e);
            }
            File.Delete(Path.Combine(Store.Data, Ready));
        }
    }
}
