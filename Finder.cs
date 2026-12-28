using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DeskFolder
{
    static class Finder
    {
        // Unicode 16.0 Unihan_Readings.txt, kMandarin (first reading, no tones).
        // See Unicode-LICENSE.txt, embedded in the executable.
        static readonly Lazy<Dictionary<char,string>> Readings = new Lazy<Dictionary<char,string>>(() =>
        {
            var map = new Dictionary<char,string>();
            using (var r = new StreamReader(typeof(Finder).Assembly.GetManifestResourceStream("pinyin.txt")))
                while (r.ReadLine() is string s) if (s.Length > 1) map[s[0]] = s.Substring(1);
            return map;
        });

        public static string Key(string name, string alias)
        {
            var s = (name + " " + alias).ToLowerInvariant();
            var initials = new StringBuilder();
            var full = new StringBuilder();
            foreach (char c in s)
            {
                if (!char.IsLetterOrDigit(c)) continue;
                if (c >= 0x3400 && Readings.Value.TryGetValue(c, out var py))
                {
                    initials.Append(py[0]); full.Append(py);
                }
                else { initials.Append(c); full.Append(c); }
            }
            return s + " " + initials + " " + full;
        }

        public static int Score(Item item, string q)
        {
            if (string.Equals(item.Name, q, StringComparison.OrdinalIgnoreCase) ||
                item.Alias.Equals(q, StringComparison.OrdinalIgnoreCase)) return 0;
            if (item.Key.StartsWith(q, StringComparison.Ordinal)) return 1;
            if (item.Key.Contains(q)) return 2;
            if (q.Length < 2 || !q.All(c => c >= 'a' && c <= 'z')) return 99;
            foreach (string word in new[] { Running.Plain(item.Name), Running.Plain(item.Alias) })
            {
                int pos = 0;
                foreach (char c in word) if (c == q[pos] && ++pos == q.Length) return 3;
            }
            return 99;
        }

        public static IEnumerable<Item> Search(IEnumerable<Item> items, string q) =>
            items.Select(i => new { i, rank = Score(i,q) }).Where(x => x.rank < 99)
                .OrderBy(x => x.rank).ThenByDescending(x => x.i.Uses).ThenBy(x => x.i.Name.Length).Select(x => x.i);
    }
}
