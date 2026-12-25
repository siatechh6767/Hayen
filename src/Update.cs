using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace Hayen
{
    /// <summary>
    /// Finds and installs a newer release from Hayen's own GitHub page. Asked only when the user presses the button, installed only after a yes, and nothing about the
    /// user is sent. A file is accepted only from that page, with the SHA-256 GitHub states for it and the version it was announced as.
    /// </summary>
    public class Update
    {
        /// <summary>owner/name of the GitHub page the releases are on. When empty, the button is not shown.</summary>
        public const string Repo = "siatechh6767/Hayen"; const string File = "Hayen.exe"; const int Most = 50000000;
        public static string Page { get { return "https://github.com/" + Repo + "/releases/latest"; } }
        public static Version Current { get { return Short(typeof(Update).Assembly.GetName().Version); } }
        static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        public static string Name(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }

        public Version Version; public string Url, Hash; // Url and Hash are null when the release has no file that can be checked
        /// <summary>The newest release, or null when this one is up to date.</summary>
        public static Update Look()
        {
            try { return Parse(System.Text.Encoding.UTF8.GetString(Get("https://api.github.com/repos/" + Repo + "/releases/latest", 5000000)), Current); }
            catch (WebException e) { var a = e.Response as HttpWebResponse; if (a != null && a.StatusCode == HttpStatusCode.NotFound) return null; throw; } // nothing released yet
        }
        static byte[] Get(string url, int most)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "Hayen"; r.Timeout = r.ReadWriteTimeout = 15000;
            using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream())
            {
                if (a.ResponseUri.Scheme != "https") throw new Exception("업데이트 정보를 확인할 수 없습니다."); var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > most) throw new Exception("업데이트 정보를 확인할 수 없습니다."); } return m.ToArray();
            }
        }
        static string Text(Dictionary<string, object> o, string k) { object x; return o != null && o.TryGetValue(k, out x) ? x as string : null; }
        public static Update Parse(string json, Version now)
        {
            Version v; var o = new JavaScriptSerializer { MaxJsonLength = 5000000 }.DeserializeObject(json) as Dictionary<string, object>; string tag = Text(o, "tag_name");
            if (tag == null || !Version.TryParse(tag.TrimStart('v', 'V'), out v)) throw new Exception("업데이트 정보를 확인할 수 없습니다."); v = Short(v); if (v <= now) return null;
            var u = new Update { Version = v }; object list; if (!o.TryGetValue("assets", out list) || !(list is object[])) return u;
            var f = ((object[])list).OfType<Dictionary<string, object>>().FirstOrDefault(x => Text(x, "name") == File); string url = Text(f, "browser_download_url"), hash = Text(f, "digest");
            if (url == null || hash == null || !url.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase) || hash.Length != 71 || !hash.StartsWith("sha256:")) return u;
            u.Url = url; u.Hash = hash.Substring(7).ToLowerInvariant(); return u;
        }
        public bool Matches(byte[] file) { using (var h = SHA256.Create()) return Hash != null && BitConverter.ToString(h.ComputeHash(file)).Replace("-", "").ToLowerInvariant() == Hash; }
        static string Old(string exe) { return Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + ".old.exe"); }

        /// <summary>Downloads, checks and puts the new program in place of the running one, which is kept as .old.exe until the next start. On any failure the present one stays.</summary>
        public void Install(string exe) { if (Url == null) throw new Exception("업데이트 파일을 확인할 수 없습니다."); Place(exe, Get(Url, Most)); }
        public void Place(string exe, byte[] file)
        {
            if (!Matches(file)) throw new Exception("업데이트 파일을 확인할 수 없습니다."); string fresh = Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + ".new.exe"), old = Old(exe);
            try
            {
                System.IO.File.WriteAllBytes(fresh, file); var n = System.Reflection.AssemblyName.GetAssemblyName(fresh); if (n.Name != "Hayen" || Short(n.Version) != Version) throw new Exception("업데이트 파일을 확인할 수 없습니다.");
                if (System.IO.File.Exists(old)) System.IO.File.Delete(old); System.IO.File.Move(exe, old); try { System.IO.File.Move(fresh, exe); } catch { System.IO.File.Move(old, exe); throw; }
            }
            finally { try { System.IO.File.Delete(fresh); } catch { } }
        }
        /// <summary>Removes the previous version after an update. It may still be closing, so failing is fine: the next start tries again.</summary>
        public static void Tidy(string exe) { try { System.IO.File.Delete(Old(exe)); } catch { } }
    }
}
