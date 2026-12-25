using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Hayen
{
    /// <summary>RAWM: the mouse describes itself as JSON spread over several reports, and takes all its settings back as one binary record.</summary>
    public static class RawmMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x1915 && d.Product >= 0x2328 && d.Product <= 0x2339 && d.Page == 0xFF00 && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => Receiver(d.Product), Open = (b, d) => new RawmMouse(b, d) } };
        public static bool Receiver(int product) { return product == 0x232A || product == 0x232B || product == 0x2335 || product == 0x2336; }
    }

    public class RawmMouse : MakerMouse
    {
        static readonly Dictionary<int, string> Models = new Dictionary<int, string> { { 0x2328, "Blade 1" }, { 0x2329, "ML01" }, { 0x232C, "MH01" }, { 0x232D, "SL01" }, { 0x232E, "SH01" }, { 0x232F, "SH01" }, { 0x2330, "SH01 Pro" }, { 0x2331, "MH01 Pro" }, { 0x2332, "SH01 Pro" }, { 0x2333, "ES21" }, { 0x2334, "ES21 Pro" }, { 0x2337, "ES21M" }, { 0x2338, "ER21 Pro" }, { 0x2339, "ER21M" } };
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }; Dictionary<string, object> state; string model = "RAWM";
        public RawmMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return model; } } protected override string Url { get { return null; } } bool Air { get { return RawmMakers.Receiver(dev.Product); } }

        /// <summary>One report carries 63 bytes, or 62 when a receiver has to pass it on.</summary>
        void Send(byte[] m)
        {
            if (!(m[0] == 1 && m[2] == 3) && !(m[2] == 0x15 || m[2] == 0x21) && !(m[2] == 0x24 && (m[7] == 0x15 || m[7] == 0x21))) throw new Exception("Command not allowed"); int room = Air ? 62 : 63;
            for (int o = 0; o < m.Length; o += room) { if (o > 0) Settle.For(25); int n = Math.Min(room, m.Length - o), at = 1; var q = new byte[65]; if (Air) q[at++] = 0xC0; q[at++] = (byte)(0x80 | n); Array.Copy(m, o, q, at, n); pipe.Write(q); }
        }
        /// <summary>The answer starts after FF FF FF FF: a length in 12 bits, kind 2, then the text.</summary>
        static string Text(List<byte> s)
        {
            for (int i = 0; i + 6 <= s.Count; i++)
                if (s[i] == 255 && s[i + 1] == 255 && s[i + 2] == 255 && s[i + 3] == 255 && (s[i + 4] & 15) == 2) { int n = (s[i + 4] & 0xF0) << 4 | s[i + 5]; if (n > 2 && s.Count >= i + 4 + n) return Encoding.UTF8.GetString(s.Skip(i + 6).Take(n - 2).ToArray()).TrimEnd('\0'); }
            return null;
        }
        void Query()
        {
            var q = new byte[13]; q[0] = 1; q[1] = 13; q[2] = 3; BitConverter.GetBytes((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds).CopyTo(q, 5); Send(q); var s = new List<byte>(); string text = null;
            Wait(1500, b => { int at = (b[1] & 0xC0) == 0xC0 ? 2 : 1; if ((b[at] & 0xC0) != 0x80) return false; s.AddRange(b.Skip(at + 1).Take(b[at] & 63)); return (text = Text(s)) != null; });
            try { state = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text); } catch { state = null; } if (state == null) throw new Refused();
        }
        bool Has(string k) { return state.ContainsKey(k) && (state[k] is int || state[k] is long); } long Num(string k) { return Convert.ToInt64(state[k]); }
        long[] All(string k) { var a = state.ContainsKey(k) ? state[k] as ArrayList : null; return a == null || a.Count > 32 || a.Cast<object>().Any(v => !(v is int || v is long)) ? null : a.Cast<object>().Select(Convert.ToInt64).ToArray(); }
        /// <summary>Every change sends the whole record, so a mouse that leaves out or stretches any part of it can only be looked at.</summary>
        bool Whole()
        {
            Func<string, long, bool> few = (k, max) => { var a = All(k); return a != null && a.All(v => v >= 0 && v <= max); }; var g = All("gm");
            return new[] { "light", "ob", "pm", "lod", "top", "atp" }.All(k => Has(k) && Num(k) >= 0 && Num(k) < 256) && new[] { "ms", "as", "rctrl" }.All(k => Has(k) && (Num(k) == 0 || Num(k) == 1)) && Has("at") && Num("at") >= -128 && Num("at") < 256 && few("cpi_l", uint.MaxValue) && few("kd", 255) && few("cpi_l_c", 7) && few("bl", 65535) && few("ocs", 255) && g != null && g.Length == 2 && g[1] >= 0 && g[1] < 256;
        }
        protected override MouseProfile Values()
        {
            Query(); if (!Has("cpi") || !Has("polling")) { if (Air) throw new Exception("마우스 응답 없음"); throw new Refused(); } long c = Num("cpi"); X = (int)(c & 0xFFFF); Y = c > 0xFFFF ? (int)(c >> 16) : X; int z = (int)Num("polling"); if (c > uint.MaxValue || X < 50 || X > 42000 || !Rates.Contains(z)) throw new Refused();
            var said = state.ContainsKey("dn") ? state["dn"] as string : null; model = Air ? "RAWM" : "RAWM " + Models[dev.Product]; if (Air && said != null && Regex.IsMatch(said, @"^[\w .+-]{2,30}$")) model = said.StartsWith("RAWM", StringComparison.OrdinalIgnoreCase) ? said : "RAWM " + said;
            var p = new MouseProfile { DPI = X, Polling = z }; bool lod = Has("lod") && Num("lod") >= 0 && Num("lod") <= 2; if (lod) p.LOD = Num("lod") == 2 ? 1 : 0; bool keys = Has("ms") && Has("rctrl") && Has("as"); if (keys) { p.Motion = Num("ms") != 0; p.Hyper = Num("rctrl") != 0; p.Snap = Num("as") != 0; }
            Describe("rawm-" + Regex.Replace(model.ToLowerInvariant(), "[^a-z0-9]", "") + dev.Product.ToString("x4"), false, Steps(50, 42000, 50), Rates, z, lod ? new[] { "Low", "High" } : null, keys ? Three : null, !Whole());
            if (Has("pm")) Offer("mode", (int)Num("pm"), new[] { 1, 2 }, v => { state["pm"] = v; Record(); }, new[] { "Standard", "Performance" }); if (Has("at") && Num("at") >= -128 && Num("at") < 256) Offer("angle", (sbyte)Num("at"), Extra.Range(-30, 30), v => { state["at"] = v; Record(); });
            var kd = All("kd"); if (kd != null && kd.Length > 0 && kd.All(v => v == kd[0]) && kd[0] >= 0 && kd[0] < 256) Offer("debounce", (int)kd[0], Extra.Range(0, 20), v => { state["kd"] = new ArrayList(Enumerable.Repeat((object)v, kd.Length).ToArray()); Record(); }); // one time per button; different ones are left alone
            if (Has("st") && Num("st") >= 0 && Num("st") < 65536) Offer("sleep", (int)Num("st"), Extra.Minutes(Extra.Range(1, 30)), v => Finish(new List<byte> { 3, 0, 0x21, (byte)v, (byte)(v >> 8) })); return p;
        }
        /// <summary>Part of what the mouse says about itself, so it needs no question of its own.</summary>
        public override Power Battery() { if (state == null || !Has("battery") || Num("battery") > 100) return null; long c = Has("chr") ? Num("chr") : -1; return Power.Of((int)Math.Max(0, Num("battery")), c == 1 ? true : c == 0 ? false : (bool?)null); }
        static ushort Crc(IEnumerable<byte> b) { int c = 0xFFFF; foreach (byte v in b) { c ^= v << 8; for (int i = 0; i < 8; i++) c = (c & 0x8000) != 0 ? c << 1 ^ 0x1021 : c << 1; c &= 0xFFFF; } return (ushort)c; }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI == now.DPI && w.Polling == now.Polling && w.LOD == now.LOD && w.Motion == now.Motion && w.Hyper == now.Hyper && w.Snap == now.Snap) return; if (w.DPI != now.DPI) state["cpi"] = w.DPI; state["polling"] = w.Polling; if (w.LOD != now.LOD) state["lod"] = w.LOD + 1; state["ms"] = w.Motion ? 1 : 0; state["rctrl"] = w.Hyper ? 1 : 0; state["as"] = w.Snap ? 1 : 0; Record();
        }
        /// <summary>Sends everything as it stands in state, so changes that follow one another add up.</summary>
        void Record()
        {
            if (!Whole()) throw new Refused(); long dpi = Num("cpi"); var levels = All("cpi_l"); bool wide = dpi > 0xFFFF, big = levels.Any(v => v > 0xFFFF); var m = new List<byte> { 3, 0, 0x15 };
            Action<long, int> add = (v, n) => { for (int i = 0; i < n; i++) m.Add((byte)(v >> 8 * i)); }; Action<long[], int> list = (a, n) => { m.Add((byte)a.Length); foreach (long v in a) add(v, n); };
            add(wide ? 0 : dpi, 2); add(Num("polling"), 2); add(Num("light"), 1); list(big ? new long[0] : levels, 2); add(Num("ob"), 1); add(Num("pm"), 1); add(wide ? dpi : 0, 4); list(big ? levels : new long[0], 4); // the long form is only for values that need it
            add(Num("lod"), 1); list(All("kd"), 1); add(Num("ms"), 1); add(Num("at"), 1); add(Num("as"), 1); add(Num("rctrl"), 1); list(All("cpi_l_c"), 1); add(Num("top"), 1); list(All("bl"), 2); add(Num("atp"), 1); list(All("ocs"), 1); add(All("gm")[1], 1); Finish(m);
        }
        /// <summary>Fills in the length and, where the mouse asks for it, puts a checksum in front.</summary>
        void Finish(List<byte> m)
        {
            m[0] = (byte)(m.Count >> 4 & 0xF0 | 3); m[1] = (byte)m.Count; if (Has("crc") && Num("crc") != 0) { int n = m.Count + 5; ushort c = Crc(m); m.InsertRange(0, new byte[] { (byte)(n >> 4 & 0xF0 | 3), (byte)n, 0x24, (byte)c, (byte)(c >> 8) }); } Send(m.ToArray()); Settle.For(100);
        }
    }

    /// <summary>A simulated RAWM mouse. State is what it says about itself; Sent is the last record it took.</summary>
    public class SimRawm : IFake
    {
        public int Pid = 0x232B; public bool On = true, Deaf; public string Raw; public byte[] Sent; public int Records;
        public Dictionary<string, object> State = new Dictionary<string, object> { { "r", "1.2.0" }, { "dn", "SH01 Pro" }, { "battery", 80 }, { "cpi", 800L }, { "polling", 1000 }, { "light", 48 }, { "cpi_l", new long[] { 400, 800, 1600 } }, { "ob", 0 }, { "pm", 2 }, { "lod", 1 }, { "kd", new long[] { 1, 2 } }, { "ms", 1 }, { "at", -3 }, { "as", 0 }, { "rctrl", 0 }, { "cpi_l_c", new long[] { 1, 2, 3 } }, { "top", 255 }, { "bl", new long[] { 4100, 3900 } }, { "atp", 1 }, { "ocs", new long[] { 132, 130 } }, { "gm", new long[] { 1, 0 } }, { "crc", 1 }, { "st", 600 } };
        public Device Device { get { return new Device { Path = "sim-rawm", Name = "RAWM", Vendor = 0x1915, Product = Pid, Page = 0xFF00, Usage = 1, Input = 65, Output = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimRawm s; readonly Queue<byte[]> answers = new Queue<byte[]>(); readonly List<byte> got = new List<byte>(); public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (answers.Count == 0) throw new Exception("HID timeout"); return answers.Dequeue(); }
            public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public void Write(byte[] m)
            {
                bool air = RawmMakers.Receiver(s.Pid); if (!s.On || m.Length != 65 || air != (m[1] == 0xC0)) return; int at = air ? 2 : 1; got.AddRange(m.Skip(at + 1).Take(m[at] & 63)); if (got.Count < 2 || got.Count < ((got[0] & 0xF0) << 4 | got[1])) return; var a = got.ToArray(); got.Clear();
                if (a[0] == 1)
                {
                    var text = Encoding.UTF8.GetBytes(s.Raw ?? new JavaScriptSerializer().Serialize(s.State)); int n = text.Length + 3; var all = new byte[] { 9, 9, 255, 255, 255, 255, (byte)(n >> 4 & 0xF0 | 2), (byte)n }.Concat(text).Concat(new byte[1]).ToArray();
                    for (int o = 0; o < all.Length; o += 60) { int k = Math.Min(60, all.Length - o); var r = new byte[65]; int t = 1; if (air) r[t++] = 0xC0; r[t++] = (byte)(0x80 | k); Array.Copy(all, o, r, t, k); answers.Enqueue(r); } return;
                }
                s.Sent = a; s.Records++; if (s.Deaf) return; int i = 8; if (a[2] != 0x24) i = 3; if (a[i - 1] == 0x21) { s.State["st"] = a[i] | a[i + 1] << 8; return; } Func<int, long> num = n => { long v = 0; for (int k = 0; k < n; k++) v |= (long)a[i++] << 8 * k; return v; }; Func<int, long[]> list = n => { var v = new long[a[i++]]; for (int k = 0; k < v.Length; k++) v[k] = num(n); return v; };
                long dpi = num(2); s.State["polling"] = num(2); s.State["light"] = num(1); var few = list(2); s.State["ob"] = num(1); s.State["pm"] = num(1); long wide = num(4); s.State["cpi"] = dpi == 0 ? wide : dpi; var big = list(4); s.State["cpi_l"] = big.Length > 0 ? big : few; s.State["lod"] = num(1); s.State["kd"] = list(1); s.State["ms"] = num(1); s.State["at"] = (long)(sbyte)num(1); s.State["as"] = num(1); s.State["rctrl"] = num(1);
                s.State["cpi_l_c"] = list(1); s.State["top"] = num(1); s.State["bl"] = list(2); s.State["atp"] = num(1); s.State["ocs"] = list(1); s.State["gm"] = new long[] { 1, num(1) };
            }
        }
    }
}
