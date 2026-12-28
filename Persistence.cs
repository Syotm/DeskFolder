using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using static DeskFolder.L;

namespace DeskFolder
{
    partial class Store
    {
        static string[] Versions => new[] { FilePath, FilePath + ".bak", FilePath + ".bak2", FilePath + ".bak3" };
        XDocument loaded, previous, undo;
        bool recovered;
        public bool CanUndo => undo != null;
        public IEnumerable<Item> All => Cats.SelectMany(c => c.Items);

        public static XDocument ReadXml(string path)
        {
            using (var reader = XmlReader.Create(path, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16 * 1024 * 1024
            })) return XDocument.Load(reader);
        }

        static bool Leaf(string s) => !string.IsNullOrWhiteSpace(s) && s != "." && s != ".." &&
            s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !s.EndsWith(".") && s == s.Trim();
        static bool Owned(string path, string dir)
        {
            return !string.IsNullOrEmpty(path) && string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), dir, StringComparison.OrdinalIgnoreCase);
        }
        internal static bool OwnLink(string p) => !Shell.Virtual(p) && Shell.IsShortcut(p) && Owned(p, LinkDir);

        internal static void Validate(XDocument d)
        {
            var root = d.Root;
            if ((int?)root?.Attribute("format") > 2 || root?.Name != "deskfolder" || !root.Elements("category").Any()) throw new InvalidDataException("deskfolder");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var cat in root.Elements("category"))
            {
                string id = (string)cat.Attribute("id"), name = (string)cat.Attribute("name"), ico = (string)cat.Attribute("icon");
                if (!Leaf(id) || id.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_') ||
                    !ids.Add(id) || !Leaf(name) || !names.Add(name) || !Leaf(ico) || !ico.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("category");
                foreach (var item in cat.Elements("item"))
                {
                    string p = (string)item.Attribute("path"), icon = (string)item.Attribute("icon"), uid = (string)item.Attribute("uid");
                    if (string.IsNullOrWhiteSpace((string)item.Attribute("name")) || string.IsNullOrWhiteSpace(p) ||
                        (uid != null && (!Guid.TryParseExact(uid, "N", out _) || !items.Add(uid))) ||
                        (!Shell.Virtual(p) && !Path.IsPathRooted(p) && !OwnLink(Abs(p))) ||
                        (icon != null && (!Owned(Abs(icon), ItemIconDir) || !icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase))))
                        throw new InvalidDataException("item");
                    foreach (var e in item.Elements("open"))
                        if (e.Attribute("ref") == null && string.IsNullOrWhiteSpace((string)e.Attribute("path")))
                            throw new InvalidDataException("open");
                }
            }
            foreach (var e in root.Elements("category").Elements("item").Elements("open"))
                if (e.Attribute("ref") != null && !items.Contains((string)e.Attribute("ref"))) throw new InvalidDataException("ref");
        }

        internal static Store Inspect(XDocument doc)
        {
            string lang = L.Code;
            try { var s = new Store(); s.Read(doc); return s; }
            finally { L.Code = lang; }
        }

        void ResolveMembers()
        {
            var entries = All.Where(i => i.Set == null).ToList();
            var ids = new HashSet<string>(entries.Select(i => i.Id));
            foreach (var group in All.Where(i => i.Set != null))
            {
                group.Set = group.Set.Select(v => ids.Contains(v) ? v :
                    entries.FirstOrDefault(i => string.Equals(i.Path, v, StringComparison.OrdinalIgnoreCase))?.Id)
                    .Where(v => v != null).Distinct().ToList();
            }
        }

        static string CopyLink(string p)
        {
            string file = Path.Combine(LinkDir, Path.GetFileName(p));
            for (int n = 2; File.Exists(file); n++)
                file = Path.Combine(LinkDir, Path.GetFileNameWithoutExtension(p) + " (" + n + ")" + Path.GetExtension(p));
            File.Copy(p, file);
            File.SetAttributes(file, FileAttributes.Normal);
            return file;
        }

        static XElement Structure(XDocument d)
        {
            var root = new XElement("state", d.Root.Elements().Where(x => x.Name == "category" || x.Name == "ignore" || x.Name == "rule"));
            root.Descendants("item").Attributes().Where(a => a.Name == "last" || a.Name == "uses").Remove();
            return root;
        }

        public void RecordUse(Item item, bool increment = true)
        {
            if (item.Guest) return;
            item.Last = DateTime.UtcNow.Ticks;
            if (increment) item.Uses++;
            try
            {
                // Frequent launches should not evict the three organization backups.
                if (loaded == null || recovered || loaded.Root.Attribute("format") == null) { Save(); return; }
                var copy = new XDocument(loaded);
                var entry = copy.Descendants("item").FirstOrDefault(x => (string)x.Attribute("uid") == item.Id);
                if (entry == null) { Save(); return; }
                entry.SetAttributeValue("last",item.Last);
                entry.SetAttributeValue("uses",item.Uses);
                AtomicXml(copy,FilePath);
                previous = loaded = copy;
            }
            catch (Exception e) { App.Log(e); }
        }

        /// 总窗口停在哪个分类。只改这一处，不占用整理备份的位置
        public void RememberHub(string id)
        {
            if (HubAt == id) return; HubAt = id;
            try
            {
                if (loaded == null || recovered || loaded.Root.Attribute("format") == null) return; // 下次保存时一起写
                var copy = new XDocument(loaded); copy.Root.SetAttributeValue("hub", id); AtomicXml(copy, FilePath); previous = loaded = copy;
            }
            catch (Exception e) { App.Log(e); }
        }

        public void Save(bool history = true)
        {
            var doc = Snapshot();
            Validate(doc);
            if (XNode.DeepEquals(doc, previous) && !recovered && loaded != null && XNode.DeepEquals(doc, loaded)) return;
            string tmp = FilePath + ".tmp";
            doc.Save(tmp);
            Inspect(ReadXml(tmp));
            var v = Versions;
            if (loaded != null)
            {
                if (loaded.Root.Attribute("format") == null && !File.Exists(FilePath + ".v1"))
                    AtomicXml(loaded, FilePath + ".v1");
                // Only rotate known-good XML. Keep a readable copy during every replacement.
                for (int k = 3; k >= 2; k--)
                {
                    if (!File.Exists(v[k - 1])) continue;
                    XDocument old;
                    try { old = ReadXml(v[k - 1]); Inspect(old); }
                    catch { continue; }
                    AtomicXml(old, v[k]);
                }
                AtomicXml(loaded, v[1]);
            }
            Replace(tmp, FilePath);
            if (previous != null && !XNode.DeepEquals(Structure(doc), Structure(previous))) undo = history ? previous : null;
            previous = loaded = doc;
            recovered = false;
        }

        static void AtomicXml(XDocument doc, string path)
        {
            doc.Save(path + ".tmp");
            Replace(path + ".tmp", path);
        }
        internal static void Replace(string tmp, string path)
        {
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        public bool Undo()
        {
            if (undo == null) return false;
            var state = Inspect(undo);
            foreach (var i in state.All)
            {
                var now = All.FirstOrDefault(x => x.Id == i.Id);
                if (now != null) { i.Uses = now.Uses; i.Last = now.Last; }
            }
            Cats = state.Cats; Rules = state.Rules; Ignored = state.Ignored;
            undo = null; Save(false);
            return true;
        }

        public bool Reorder(Category cat, List<Item> picked, Item dragged, Item over)
        {
            if (!Cats.Contains(cat) || !cat.Items.Contains(dragged) || (over != null && !cat.Items.Contains(over))) return false;
            var moving = picked.Contains(dragged) ? picked.Distinct().ToList() : new List<Item> { dragged };
            if (moving.Contains(over) || moving.Any(x => !cat.Items.Contains(x))) return false;
            var rest = cat.Items.Except(moving).ToList();
            int at = over == null ? rest.Count : rest.IndexOf(over) + (cat.Items.IndexOf(dragged) < cat.Items.IndexOf(over) ? 1 : 0);
            rest.InsertRange(at, moving);
            cat.Items = rest;
            return true;
        }

        public void MoveTo(IEnumerable<Item> items, Category target)
        {
            if (!Cats.Contains(target)) return;
            foreach (var i in items.Distinct().ToList())
            {
                var owner = Cats.FirstOrDefault(c => c.Items.Contains(i));
                if (owner == null || owner == target || i.Guest) continue;
                owner.Items.Remove(i);
                target.Items.Add(i);
            }
            Save();
        }

        void CollectAssets()
        {
            try
            {
                var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LogoPath };
                void Collect(Store s)
                {
                    keep.Add(s.HubIconPath); foreach (var c in s.Cats) keep.Add(s.IconPath(c));
                    foreach (var i in s.All) { keep.Add(i.Path); keep.Add(i.Icon); }
                }
                Collect(this);
                if (undo != null) Collect(Inspect(undo));
                if (File.Exists(FilePath + ".v1")) Collect(Inspect(ReadXml(FilePath + ".v1")));
                foreach (var v in Versions.Where(File.Exists)) Collect(Inspect(ReadXml(v)));
                foreach (var f in Directory.GetFiles(IconDir,"*.ico").Concat(Directory.GetFiles(ItemIconDir,"*.png")))
                    if (!keep.Contains(f) && File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-7)) File.Delete(f);
            }
            catch (Exception e) { App.Log(e); }
        }
    }
}
