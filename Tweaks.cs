using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DeskFolder
{
    /// Windows 自己的几处显示：快捷方式箭头、管理员盾牌、「- 快捷方式」后缀。只改显示，都能改回来
    static class Tweaks
    {
        // 系统在「Shell Icons」里按编号找叠加图案：29 是快捷方式箭头，77 是盾牌。换成一张全透明的图标就看不见了
        public const string Arrow = "29", Shield = "77";
        const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";
        static string Blank => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "DeskFolder", "blank.ico"); // 放在公共位置，软件挪了地方也不影响
        static RegistryKey Machine => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default);

        public static bool Hidden(string id) { try { using (var m = Machine) using (var k = m.OpenSubKey(Key)) return IsOurValue(k, id, Blank + ",0"); } catch (Exception e) { App.Log(e); return false; } }

        const string Saved = @"Software\DeskFolder\PreviousValues";
        static bool IsOurValue(RegistryKey key, string id, string value) =>
            string.Equals(key?.GetValue(id, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string, value, StringComparison.OrdinalIgnoreCase);

        // Save in the same hive as the setting, retaining both the raw data and its original type.
        internal static void Change(RegistryKey hive, RegistryKey key, string id, string value, bool on)
        {
            bool ours = IsOurValue(key, id, value);
            if (ours == on) return;
            using (var saved = hive.CreateSubKey(Saved))
            {
                if (on)
                {
                    var prior = key.GetValue(id, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (prior == null) saved.DeleteValue(id, false);
                    else saved.SetValue(id, prior, key.GetValueKind(id));
                    saved.SetValue(id + ".owned", 1, RegistryValueKind.DWord);
                    saved.Flush();
                    key.SetValue(id, value);
                }
                else
                {
                    if (id == "ShortcutNameTemplate" && saved.GetValue(id + ".owned") == null) return;
                    var old = saved.GetValue(id, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (old == null) key.DeleteValue(id, false);
                    else key.SetValue(id, old, saved.GetValueKind(id));
                    saved.DeleteValue(id, false);
                    saved.DeleteValue(id + ".owned", false);
                }
            }
        }

        /// 有些优化软件是删掉系统里的 IsShortcut 标记来去箭头的。那种改法不归这里管，只显示状态
        public static bool ArrowGoneAnotherWay { get { try { if (Hidden(Arrow)) return false; using (var k = Registry.ClassesRoot.OpenSubKey("lnkfile")) return k != null && k.GetValue("IsShortcut") == null; } catch { return false; } } }

        /// 这两项是整台电脑的设置，要管理员权限：以管理员身份再开一个自己，改完就退。用户点了「否」就什么都不变
        public static bool Hide(string id, bool on)
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Updater.ExePath, "--shell-icon " + id + (on ? " on" : " off")) { UseShellExecute = true, Verb = "runas" })) p?.WaitForExit(30000); }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return false; }
            return Hidden(id) == on;
        }

        /// 管理员那一份执行的部分，只认这两个编号
        public static int Elevated(string[] a)
        {
            if (a.Length != 3 || a[1] != Arrow && a[1] != Shield) return 2;
            try
            {
                using (var m = Machine)
                {
                    if (a[2] == "on") { Directory.CreateDirectory(Path.GetDirectoryName(Blank)); File.WriteAllBytes(Blank, Clear()); using (var k = m.CreateSubKey(Key)) Change(m, k, a[1], Blank + ",0", true); }
                    else using (var k = m.OpenSubKey(Key, true)) { if (k != null) Change(m, k, a[1], Blank + ",0", false); if (k == null || !k.GetValueNames().Any(n => (k.GetValue(n) as string ?? "").StartsWith(Blank, StringComparison.OrdinalIgnoreCase))) try { File.Delete(Blank); } catch { } }
                }
                return 0;
            }
            catch { return 1; }
        }

        /// 全透明的图标，各种尺寸都有；缺尺寸的话系统会拿别的来放大，有时会变成黑块
        static byte[] Clear()
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 }; var all = new List<byte[]>();
            foreach (int n in sizes)
            {
                int row = (n + 31) / 32 * 4; var o = new MemoryStream(); var w = new BinaryWriter(o);
                w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(n * n * 4 + row * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                var px = new byte[n * n * 4]; px[3] = 1; w.Write(px); // 留一个几乎看不见的点，系统才会按透明度来画
                var mask = new byte[row * n]; for (int i = 0; i < mask.Length; i++) mask[i] = 255; w.Write(mask); all.Add(o.ToArray());
            }
            var f = new MemoryStream(); var h = new BinaryWriter(f); h.Write((short)0); h.Write((short)1); h.Write((short)sizes.Length); int off = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { byte s = (byte)(sizes[i] % 256); h.Write(s); h.Write(s); h.Write((short)0); h.Write((short)1); h.Write((short)32); h.Write(all[i].Length); h.Write(off); off += all[i].Length; }
            foreach (var b in all) h.Write(b); return f.ToArray();
        }

        // ---- 「- 快捷方式」后缀：只管当前用户，不要管理员 ----
        const string Names = @"Software\Microsoft\Windows\CurrentVersion\Explorer\NamingTemplates";

        public static bool ExternalTemplate
        {
            get
            {
                if (!Plain) return false;
                try { using (var saved = Registry.CurrentUser.OpenSubKey(Saved)) return saved?.GetValue("ShortcutNameTemplate.owned") == null; }
                catch { return true; }
            }
        }

        public static bool Plain
        {
            get { try { using (var k = Registry.CurrentUser.OpenSubKey(Names)) return IsOurValue(k, "ShortcutNameTemplate", "\"%s.lnk\""); } catch { return false; } }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Names))
                    Change(Registry.CurrentUser, k, "ShortcutNameTemplate", "\"%s.lnk\"", value);
            }
        }

        static readonly Regex Tail = new Regex(@"^(.+?) - (?:Shortcut|快捷方式|捷徑)(?: ?\(\d+\))?$", RegexOptions.IgnoreCase);
        /// 桌面上名字带后缀的快捷方式：原路径 → 去掉后缀的路径。会和别的文件重名的不算
        public static Dictionary<string, string> Tailed()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dir in Store.Desktops.Where(Directory.Exists)) foreach (var f in Directory.GetFiles(dir, "*.lnk").Concat(Directory.GetFiles(dir, "*.url")))
                {
                    var m = Tail.Match(Path.GetFileNameWithoutExtension(f)); if (!m.Success) continue; string to = Path.Combine(dir, m.Groups[1].Value + Path.GetExtension(f));
                    if (!File.Exists(to) && taken.Add(to)) d[f] = to;
                }
            return d;
        }
        /// 返回没改成的个数（公共桌面上的要管理员权限，会改不动）
        public static int Rename(Dictionary<string, string> l) { int bad = 0; foreach (var p in l) try { File.Move(p.Key, p.Value); } catch (Exception e) { App.Log(e); bad++; } return bad; }
    }
}
