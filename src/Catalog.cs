using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Web.Script.Serialization;

namespace Hayen
{
    public class BoardKey { public int Row, Col; public string Label; public double X, Y, W = 1, H = 1, R, RX, RY; public int Opt = -1, Choice; }

    /// <summary>A keyboard layout. Reads VIA's published format and the KLE-style JSON that makers hand out.</summary>
    public class Definition
    {
        public string Name = "VIA Keyboard"; public int Vendor, Product, Rows, Cols; public bool Builtin, Safe; // Safe: the model the protocol was checked on by its authors, so editing needs no confirmation of the layout
        public double Units, Height;
        public List<BoardKey> Keys = new List<BoardKey>(); List<BoardKey> all = new List<BoardKey>(); public List<int> Choices = new List<int>(); // choices per layout option
        public object[] Menus = new object[0]; public string Lighting = ""; // the lighting part of a VIA file: menus, or one word in older files
        public string Model = ""; // set when several models share one USB number
        public string Id { get { return string.Format("{0:x4}{1:x4}", Vendor, Product) + (Model == "" ? "" : "-" + Model); } }
        static readonly string[][] Labels = new[] { @"Esc 1 2 3 4 5 6 7 8 9 0 - = Backspace", @"Tab Q W E R T Y U I O P [ ] \", @"Caps A S D F G H J K L ; ' Enter", @"Shift Z X C V B N M , . / Shift", @"Ctrl Win Alt Space Alt Menu Ctrl Fn" }.Select(s => s.Split(' ')).ToArray();
        static double Num(Dictionary<string, object> o, string k, double d) { object v; return o.TryGetValue(k, out v) && v != null ? Convert.ToDouble(v) : d; }

        public static Definition Load(string json, bool builtin = false)
        {
            var j = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.DeserializeObject(json); var d = new Definition { Builtin = builtin }; object v;
            if (j.TryGetValue("name", out v) && v is string && ((string)v).Trim() != "") d.Name = ((string)v).Trim();
            if (j.TryGetValue("vendorProductId", out v)) { long id = Convert.ToInt64(v); d.Vendor = (int)(id >> 16 & 0xFFFF); d.Product = (int)(id & 0xFFFF); }
            else { d.Vendor = Convert.ToInt32((string)j["vendorId"], 16); d.Product = Convert.ToInt32((string)j["productId"], 16); }
            var m = (Dictionary<string, object>)j["matrix"]; d.Rows = Convert.ToInt32(m["rows"]); d.Cols = Convert.ToInt32(m["cols"]);
            if (d.Vendor == 0 || d.Rows < 1 || d.Rows > 64 || d.Cols < 1 || d.Cols > 64) throw new Exception("키보드 정보가 올바르지 않습니다.");
            var lay = (Dictionary<string, object>)j["layouts"];
            if (lay.ContainsKey("keys")) d.Compiled(lay); else d.Kle((IEnumerable)lay["keymap"]);
            if (lay.TryGetValue("labels", out v) && v is IEnumerable && !(v is string)) foreach (var l in (IEnumerable)v) { var a = l as object[]; d.Choices.Add(a == null ? 2 : Math.Max(1, a.Length - 1)); }
            d.all.RemoveAll(k => k.Row < 0 || k.Col < 0); if (d.all.Count == 0 || d.all.Any(k => k.Row >= d.Rows || k.Col >= d.Cols)) throw new Exception("키보드 정보가 올바르지 않습니다.");
            if (j.TryGetValue("menus", out v) && v is object[]) d.Menus = (object[])v; if (j.TryGetValue("lighting", out v) && v is string) d.Lighting = (string)v;
            d.Arrange(0); return d;
        }
        /// <summary>Draws a keyboard that reports only which key sits at which number, using the usual ANSI positions.</summary>
        public static Definition Standard(string name, Device dev, int cols, Dictionary<int, int> use)
        {
            var d = new Definition { Name = string.IsNullOrWhiteSpace(name) ? "USB Keyboard" : name.Trim(), Vendor = dev.Vendor, Product = dev.Product, Rows = 1, Cols = cols }; bool top = use.ContainsValue(58); double spare = 0;
            var taken = new HashSet<int>(use.Values);
            foreach (var p in use.OrderBy(x => x.Key))
            {
                double[] at; int c = p.Value; if (c == Codes.Fn) at = !taken.Contains(231) ? Places[231] : !taken.Contains(101) ? Places[101] : !taken.Contains(228) ? Places[228] : null; else if (c == 41 && !top && !taken.Contains(53)) at = Places[53]; else Places.TryGetValue(c, out at);
                if (at == null) { at = new[] { spare, 6.5, 1 }; spare++; } d.all.Add(new BoardKey { Row = 0, Col = p.Key, X = at[0], Y = at[1], W = at[2], Label = Codes.Short(c) });
            }
            if (d.all.Count < 30) throw new Exception("키보드 정보가 올바르지 않습니다."); d.Arrange(0); return d;
        }
        static readonly Dictionary<int, double[]> Places = Ansi();
        static Dictionary<int, double[]> Ansi()
        {
            var t = new Dictionary<int, double[]>(); Action<double, double, string> row = (x, y, s) => { foreach (var k in s.Split(' ')) { var q = k.Split(':'); double w = q.Length > 1 ? double.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) : 1; if (q[0] != "") t[int.Parse(q[0])] = new[] { x, y, w }; x += w; } };
            row(0, 0, "41 :1 58 59 60 61 :.5 62 63 64 65 :.5 66 67 68 69 :.25 70 71 72"); row(0, 1.25, "53 30 31 32 33 34 35 36 37 38 39 45 46 42:2 :.25 73 74 75 :.25 83 84 85 86"); row(0, 2.25, "43:1.5 20 26 8 21 23 28 24 12 18 19 47 48 49:1.5 :.25 76 77 78 :.25 95 96 97 87");
            row(0, 3.25, "57:1.75 4 22 7 9 10 11 13 14 15 51 52 40:2.25 :3.5 92 93 94"); row(0, 4.25, "225:2.25 29 27 6 25 5 17 16 54 55 56 229:2.75 :1.25 82 :1.25 89 90 91 88"); row(0, 5.25, "224:1.25 227:1.25 226:1.25 44:6.25 230:1.25 231:1.25 101:1.25 228:1.25 :.25 80 81 79 :.25 98:2 99"); return t;
        }
        void Compiled(Dictionary<string, object> lay)
        {
            foreach (Dictionary<string, object> k in (IEnumerable)lay["keys"]) Take(k, -1, 0);
            object o; if (lay.TryGetValue("optionKeys", out o) && o is Dictionary<string, object>)
                foreach (var g in (Dictionary<string, object>)o) foreach (var c in (Dictionary<string, object>)g.Value) foreach (Dictionary<string, object> k in (IEnumerable)c.Value) Take(k, int.Parse(g.Key), int.Parse(c.Key));
        }
        void Take(Dictionary<string, object> k, int opt, int choice)
        {
            object x; if (k.TryGetValue("d", out x) && x is bool && (bool)x) return;
            all.Add(new BoardKey { Row = (int)Num(k, "row", -1), Col = (int)Num(k, "col", -1), X = Num(k, "x", 0), Y = Num(k, "y", 0), W = Num(k, "w", 1), H = Num(k, "h", 1), R = Num(k, "r", 0), RX = Num(k, "rx", 0), RY = Num(k, "ry", 0), Opt = opt, Choice = choice });
        }
        void Kle(IEnumerable rows)
        {
            double x = 0, y = 0, r = 0, rx = 0, ry = 0; int ri = 0;
            foreach (var row in rows)
            {
                if (!(row is IEnumerable) || row is string || row is Dictionary<string, object>) continue; double w = 1, h = 1; bool decal = false; int ci = 0;
                foreach (var it in (IEnumerable)row)
                {
                    var o = it as Dictionary<string, object>;
                    if (o != null)
                    {
                        r = Num(o, "r", r); if (o.ContainsKey("rx") || o.ContainsKey("ry")) { rx = Num(o, "rx", rx); ry = Num(o, "ry", ry); x = rx; y = ry; }
                        x += Num(o, "x", 0); y += Num(o, "y", 0); w = Num(o, "w", w); h = Num(o, "h", h); object dv; if (o.TryGetValue("d", out dv) && dv is bool) decal = (bool)dv; continue;
                    }
                    var part = ((string)it).Split('\n'); var p = part[0].Split(','); int a, b, g = -1, c = 0; if (part.Length > 3 && part[3].Contains(",")) { var q = part[3].Split(','); if (!int.TryParse(q[0], out g) || !int.TryParse(q[1], out c)) { g = -1; c = 0; } }
                    if (!decal && p.Length == 2 && int.TryParse(p[0], out a) && int.TryParse(p[1], out b))
                        all.Add(new BoardKey { Row = a, Col = b, X = x, Y = y, W = w, H = h, R = r, RX = rx, RY = ry, Opt = g, Choice = c, Label = Builtin && ri < Labels.Length && ci < Labels[ri].Length ? Labels[ri][ci] : null });
                    x += w; w = h = 1; decal = false; ci++;
                }
                y++; x = rx; ri++;
            }
            // alternatives are drawn off to the side in KLE; move each onto the default it replaces
            foreach (var g in all.Where(k => k.Opt >= 0).GroupBy(k => k.Opt)) { var zero = g.Where(k => k.Choice == 0).ToList(); if (zero.Count == 0) continue; foreach (var c in g.Where(k => k.Choice != 0).GroupBy(k => k.Choice)) { double dx = zero.Min(k => k.X) - c.Min(k => k.X), dy = zero.Min(k => k.Y) - c.Min(k => k.Y); foreach (var k in c) { k.X += dx; k.Y += dy; } } }
        }
        /// <summary>Applies the layout options stored in the keyboard (first option in the highest bits).</summary>
        public void Arrange(uint bits)
        {
            var pick = new int[Choices.Count]; for (int i = Choices.Count - 1; i >= 0; i--) { int n = 0; while (1 << n < Choices[i]) n++; pick[i] = Math.Min(Choices[i] - 1, (int)(bits & (1u << n) - 1)); bits >>= n; }
            Keys = all.Where(k => k.Opt < 0 || k.Choice == (k.Opt < pick.Length ? pick[k.Opt] : 0)).ToList();
            double l = 1e9, t = 1e9, rr = -1e9, b = -1e9;
            foreach (var k in Keys) foreach (var c in new[] { new[] { k.X, k.Y }, new[] { k.X + k.W, k.Y }, new[] { k.X, k.Y + k.H }, new[] { k.X + k.W, k.Y + k.H } })
                { double a = k.R * Math.PI / 180, px = c[0] - k.RX, py = c[1] - k.RY, qx = k.RX + px * Math.Cos(a) - py * Math.Sin(a), qy = k.RY + px * Math.Sin(a) + py * Math.Cos(a); l = Math.Min(l, qx); t = Math.Min(t, qy); rr = Math.Max(rr, qx); b = Math.Max(b, qy); }
            foreach (var k in all) { k.X -= l; k.RX -= l; k.Y -= t; k.RY -= t; } Units = rr - l; Height = b - t;
        }
    }

    /// <summary>Finds a layout: built in, added by the user, cached, then VIA's public list (one keyboard at a time).</summary>
    public class Catalog
    {
        const string Site = "https://usevia.app/definitions/", Launcher = "https://launcher.keychron.com/static/device/"; readonly string dir; readonly List<Definition> builtin = new List<Definition>(); readonly Dictionary<string, DateTime> missed = new Dictionary<string, DateTime>();
        public Func<bool> Online = () => true; public Func<string, string> Fetch = Download;
        public Catalog(string dir) { this.dir = Path.Combine(dir, "keyboards"); Directory.CreateDirectory(this.dir); foreach (var f in new[] { "qk61.json", "qk61v2.json" }) builtin.Add(Definition.Load(Res.Text(f), true)); }
        public Definition Default { get { return builtin[0]; } }
        string UserFile(string id) { return Path.Combine(dir, "user-" + id + ".json"); }
        public bool Added(Device d) { return File.Exists(UserFile(Id(d))); }
        static string Id(Device d) { return string.Format("{0:x4}{1:x4}", d.Vendor, d.Product); }
        public void Forget() { missed.Clear(); }

        public Definition Find(Device d)
        {
            var b = builtin.FirstOrDefault(x => x.Vendor == d.Vendor && x.Product == d.Product); if (b != null) return b;
            string id = Id(d); foreach (var f in new[] { UserFile(id), Path.Combine(dir, "via-" + id + ".json") }) try { if (File.Exists(f)) return Check(Definition.Load(File.ReadAllText(f)), id); } catch { }
            DateTime at; if (!Online() || missed.TryGetValue(id, out at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(5)) return null;
            try
            {
                string set = Index((long)d.Vendor << 16 | (uint)d.Product); string n = ((long)d.Vendor << 16 | (uint)d.Product).ToString(), from = set != null ? Site + set + "/" + n + ".json" : Keychron.Vendors.Contains(d.Vendor) ? Launcher + n + "/json/v3.json" : null; // Keychron publishes its newer boards, the HE ones among them, only on its own page
                if (from != null) { string t = Fetch(from); var x = Check(Definition.Load(t), id); File.WriteAllText(Path.Combine(dir, "via-" + id + ".json"), t); return x; }
            }
            catch { }
            missed[id] = DateTime.UtcNow; return null;
        }
        static Definition Check(Definition d, string id) { if (d.Id != id) throw new Exception("키보드 정보가 올바르지 않습니다."); return d; }
        string Index(long id)
        {
            string f = Path.Combine(dir, "via-index.json"), t = null; if (File.Exists(f) && DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromDays(7)) t = File.ReadAllText(f);
            if (t == null) { try { t = Fetch(Site + "supported_kbs.json"); Look(t, id); File.WriteAllText(f, t); } catch { if (!File.Exists(f)) throw; t = File.ReadAllText(f); } }
            return Look(t, id);
        }
        static string Look(string json, long id)
        {
            var j = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.DeserializeObject(json); var sets = (Dictionary<string, object>)j["vendorProductIds"];
            foreach (var s in new[] { "v3", "v2" }) if (sets.ContainsKey(s) && ((IEnumerable)sets[s]).Cast<object>().Any(x => Convert.ToInt64(x) == id)) return s; return null;
        }
        public Definition Add(string file)
        {
            if (new FileInfo(file).Length > 4 << 20) throw new Exception("키보드 정보가 올바르지 않습니다.");
            string t = File.ReadAllText(file); Definition d; try { d = Definition.Load(t); } catch { throw new Exception("VIA용 키보드 JSON 파일이 아닙니다."); }
            File.WriteAllText(UserFile(d.Id), t); return d;
        }
        static string Download(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 8000; q.UserAgent = "Mozilla/5.0"; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var r = (HttpWebResponse)q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream()))
            {
                var b = new System.Text.StringBuilder(); var c = new char[8192]; int n; while ((n = s.Read(c, 0, c.Length)) > 0) { b.Append(c, 0, n); if (b.Length > 4 << 20) throw new Exception("too large"); }
                string t = b.ToString(); if (!t.TrimStart().StartsWith("{")) throw new Exception("not found"); return t; // the site answers unknown paths with its home page
            }
        }
    }
}
