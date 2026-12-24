using System;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Hayen
{
    /// <summary>Tells whether GitHub has a newer release. Asked only when the user presses the button, and nothing about the user is sent. The app never replaces itself: the browser downloads the new file.</summary>
    public static class Update
    {
        /// <summary>owner/name of the GitHub page the releases are on. When empty, the button is not shown.</summary>
        public const string Repo = "siatechh6767/Hayen";
        public static string Page { get { return "https://github.com/" + Repo + "/releases/latest"; } }
        public static Version Current { get { return Short(typeof(Update).Assembly.GetName().Version); } }
        static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        public static string Name(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }

        /// <summary>The newest version, or null when this one is up to date.</summary>
        public static Version Look()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var r = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest"); r.UserAgent = "Hayen"; r.Timeout = r.ReadWriteTimeout = 15000;
            string t;
            try { using (var a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream())) t = s.ReadToEnd(); }
            catch (WebException e) { var a = e.Response as HttpWebResponse; if (a != null && a.StatusCode == HttpStatusCode.NotFound) return null; throw; } // nothing released yet
            return Parse(t, Current);
        }
        public static Version Parse(string json, Version now)
        {
            object x; Version v; var o = new JavaScriptSerializer { MaxJsonLength = 5000000 }.DeserializeObject(json) as Dictionary<string, object>;
            if (o == null || !o.TryGetValue("tag_name", out x) || !Version.TryParse(("" + x).TrimStart('v', 'V'), out v)) throw new Exception("업데이트 정보를 확인할 수 없습니다."); v = Short(v); return v > now ? v : null;
        }
    }
}
