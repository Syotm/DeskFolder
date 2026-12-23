using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace DeskFolder
{
    /// 备份 = 把 data 文件夹（分类、规则、图标、快捷方式副本、设置）打成一个文件
    static class Backup
    {
        public const string Ext = ".deskfolder";
        static string Fresh => Store.Data + ".new"; public static string Old => Store.Data + ".old";

        public static void Save(string file)
        {
            App.Store.Save(); string tmp = file + ".part"; if (File.Exists(tmp)) File.Delete(tmp);
            using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create, System.Text.Encoding.UTF8))
                foreach (var f in Directory.GetFiles(Store.Data, "*", SearchOption.AllDirectories)) { string n = f.Substring(Store.Data.Length + 1); if (n == "config.xml" || n.StartsWith("links\\") || n.StartsWith("icons\\") && !n.EndsWith(".dfblank")) z.CreateEntryFromFile(f, n.Replace('\\', '/')); }
            if (File.Exists(file)) File.Delete(file); File.Move(tmp, file);
        }

        /// 先解到旁边、确认能读，再安排重启时换上。返回 false = 这不是备份文件
        public static bool Stage(string file)
        {
            if (Directory.Exists(Fresh)) Directory.Delete(Fresh, true); Directory.CreateDirectory(Fresh); string root = Path.GetFullPath(Fresh) + "\\";
            try
            {
                using (var z = ZipFile.OpenRead(file))
                    foreach (var e in z.Entries.Where(e => e.Name != ""))
                    {
                        string to = Path.GetFullPath(Path.Combine(Fresh, e.FullName.Replace('/', '\\'))); if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(e.FullName); // 不许写到别处去
                        Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true);
                    }
                if (XDocument.Load(Path.Combine(Fresh, "config.xml")).Root.Elements("category").Any()) return true;
            }
            catch (Exception e) { App.Log(e); }
            try { Directory.Delete(Fresh, true); } catch { } return false;
        }

        /// 启动最开始时调用：有准备好的备份就换上，原来的留在 data.old
        public static void Swap()
        {
            if (!Directory.Exists(Fresh)) return;
            try { if (Directory.Exists(Old)) Directory.Delete(Old, true); if (Directory.Exists(Store.Data)) Directory.Move(Store.Data, Old); Directory.Move(Fresh, Store.Data); }
            catch (Exception e) { if (!Directory.Exists(Store.Data) && Directory.Exists(Old)) Directory.Move(Old, Store.Data); App.Log(e); }
        }
    }
}
