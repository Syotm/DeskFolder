using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace DeskFolder
{
    /// 从 GitHub 的发布页看有没有新版。只读公开信息，不上传任何东西
    static class Online
    {
        public const string Repo = "Syotm/DeskFolder";
        const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";
        public const string Page = "https://github.com/" + Repo;
        class Hit { public Version V; public string Url, Sha; public long Size; }
        static Hit _hit;
        public static bool Ready => _hit != null;
        public static string NewVersion => _hit == null ? "" : Short(_hit.V);
        public static Version Now => Trim(Assembly.GetExecutingAssembly().GetName().Version);
        static Version Trim(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        public static string Short(Version v) => v.ToString(v.Build > 0 ? 3 : 2);

        static HttpWebRequest Ask(string url, int ms)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "DeskFolder/" + Short(Now); r.Timeout = r.ReadWriteTimeout = ms; return r;
        }

        /// 1 有新版，0 已经最新，-1 看不到发布页，-2 网络不通
        public static Task<int> Check() => Task.Run(() =>
        {
            try
            {
                string s; var q = Ask(Api, 15000); q.Accept = "application/vnd.github+json"; using (var a = q.GetResponse()) using (var r = new StreamReader(a.GetResponseStream())) s = r.ReadToEnd();
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(s);
                if (!Version.TryParse(((string)d["tag_name"]).TrimStart('v', 'V') is var t && t.Contains(".") ? t : t + ".0", out var v)) return 0; v = Trim(v);
                var f = ((System.Collections.ArrayList)d["assets"]).Cast<Dictionary<string, object>>().FirstOrDefault(x => string.Equals((string)x["name"], "DeskFolder.exe", StringComparison.OrdinalIgnoreCase));
                if (v <= Now || f == null) { _hit = null; return 0; }
                string g = f.TryGetValue("digest", out var o) ? o as string : null;
                _hit = new Hit { V = v, Url = (string)f["browser_download_url"], Size = Convert.ToInt64(f["size"]), Sha = g != null && g.StartsWith("sha256:") ? g.Substring(7) : null }; return 1;
            }
            catch (WebException e) when ((e.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound) { return -1; }
            catch (Exception e) { if (!(e is WebException)) App.Log(e); return -2; }
        });

        /// 下载到「新版」文件夹，核对过大小和校验值才算数
        public static Task Download() => Task.Run(() =>
        {
            var h = _hit; string to = Updater.NewPath, tmp = to + ".part"; Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (h == null || h.Sha == null || !h.Url.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(L.T("无法验证更新来源或校验值。", "Unable to verify the update source or checksum."));
            using (var a = Ask(h.Url, 60000).GetResponse()) using (var i = a.GetResponseStream()) using (var o = File.Create(tmp)) i.CopyTo(o);
            bool ok = new FileInfo(tmp).Length == h.Size;
            if (ok && h.Sha != null) using (var x = SHA256.Create()) using (var f = File.OpenRead(tmp)) ok = string.Equals(string.Concat(x.ComputeHash(f).Select(b => b.ToString("x2"))), h.Sha, StringComparison.OrdinalIgnoreCase);
            if (!ok) { File.Delete(tmp); throw new InvalidDataException(L.T("下载的文件不完整，请再试一次。", "The download was incomplete. Please try again.")); }
            if (File.Exists(to)) File.Delete(to); File.Move(tmp, to); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); _hit = null;
        });
    }
}
