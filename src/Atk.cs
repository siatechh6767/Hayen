using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// ATK and VXE mice. Two generations: 17-byte reports that read and write memory rows (page FF02), and 64-byte reports with one command per setting (page FF05).
    /// The mouse's own identity decides the model, never the USB number, because receivers are shared. Models nobody has confirmed are read only, and unknown identities are left alone.
    /// </summary>
    public class AtkSession : IMouse, IPowered
    {
        public class Model { public bool V2, Safe, Known; public int Cid, Mid, Rate, Min, Max; public string Name; public bool Ultra, Low, Wide, Direct, Slow, Om, Held, Se, Coarse, Tried; public int[] Usb, Lods; public string Url = "https://hub.atk.pro/"; }
        /// <summary>An identity Hayen has no settings for. Name is null when it is entirely unknown.</summary>
        public class Unknown : Exception { public readonly string Name, Url; public Unknown(string name, string url = "https://hub.atk.pro/") : base("연결된 마우스 모델 미확인") { Name = name; Url = name == null ? null : url; } }

        // sensor: a = PAW3395, b = 3395SE, c = 3950 or 3950DM, d = 3950Ultra, e = 3955, f = HyperCore 26K, g = 3311, h = 3315. "!" = settings confirmed by owners of that exact variant.
        const string First = "2,47 c8 ATK MAD R MAJOR|2,49 a8 ATK MAD R|2,54 a8! ATK MAD R+|2,55 c8 ATK MAD R MAJOR+|2,133 d8 ATK MAD R+|2,7 a8 VXE R1 Pro|2,8 a8! VXE R1 Pro|2,11 a8 VXE R1|2,12 a8 VXE R1|2,27 a8 VXE R1 Pro Max|2,28 a8 VXE R1 Pro Max|2,125 d8 VXE R1 Pro|2,126 d8 VXE R1 Pro Max|2,127 d8 VXE R1|2,39 c8 ATK X1 Pro Max|2,83 a1 ATK A9 Plus NearLink|2,31 b1 VXE R1 SE+|2,32 b1 VXE R1 SE+|2,67 b1! VXE R1 NK|1,3 d8! ATK A9 Ultimate|1,37 d8! ATK A9 Ultra Max 2.0|2,115 d8 ATK A9 NB Ultra|1,62 e8 ATK F1 V3 Ultimate+|2,114 a8 VXE R1 Ultra|1,8 d8! ATK F1 Ultimate 2.0|1,52 e8! ATK A9 Mini+|2,29 b1! VXE R1 SE";
        const string Second = "2,1 a8 ATK A9 Pro Max 2.0|2,14 d8 ATK A9 Pro Max 2.0|2,27 c8 ATK A9 Pro Max 2.0|2,34 d1! ATK A9 Plus 3.0|2,22 f1! VXE R1 SE+ HyperCore|2,8 b1 VXE R1 NK";
        // Named in ATK HUB with their sensor. The older kind stores everything the same way as the mice above, so it can be changed once the owner agrees; nobody has confirmed these exact variants.
        // The newer kind (View2) differs from model to model: values are shown and never written. A digit is the fastest rate, where published.
        const string View1 = "1,2 d ATK Duckbill Ultra|1,4 d ATK ZERO EX|1,5 d ATK Y9 Ultimate|1,6 a ATK A9 Ultra Max 2.0|1,7 d ATK F1 Extreme 2.0|1,9 d ATK X1 Extreme 2.0|1,10 d ATK X1 Ultimate 2.0|1,11 a ATK X1 Ultra Max 2.0|1,12 a ATK F1 Ultra Max 2.0|1,13 d ATK F1 Leviatan 2.0|1,15 a ATK A9 Ultra Max 2.0 Tri-Mode|1,16 d ATK U2 Ultimate 2.0|1,17 d ATK U2 Mini 2.0|1,18 a ATK U2 Ultra Max 2.0|1,19 d ATK Z1 Ultimate 2.0|1,20 a VXE R1 Ultra|1,21 d ATK A9 Air|1,22 d ATK X1 Extreme GT|1,23 d ATK Ghost Extreme|1,24 d ATK Ghost Ultimate|1,25 d ATK Duckbill Extreme|1,26 d ATK ZERO|1,27 d ATK A9 Mini|1,28 d ATK A9 Mini|1,30 e ATK Phantom Extreme|1,31 e ATK A9 Mini+|1,32 d ATK X1 Ultra Max 2.0|1,33 d ATK F1 Ultra Max 2.0|1,38 d ATK A9 Ultra Max 2.0|1,39 e ATK A9 Ultimate+|1,40 e ATK A9 Air+|1,42 e ATK X1 Air+|1,45 e ATK X1 Extreme 2.0+|1,46 e ATK X1 Ultimate 2.0+|1,47 e ATK ZERO EX+|1,48 e ATK Ghost Extreme+|1,49 e ATK Ghost Ultimate+|1,50 e ATK U2 Ultimate 2.0+|1,51 e ATK U2 Mini 2.0+|1,53 e ATK A9 Ultimate+|1,54 e ATK A9 Air+|1,55 e ATK Phantom Ultimate|1,58 e ATK F1 V3 Extreme+|1,59 e ATK F1 Ultimate 2.0+|1,60 e ATK F1 V3 Leviatan+|1,61 e ATK X1 Air+|1,63 e ATK F1 V3 Ultimate+|1,64 e ATK F1 V3 Ultimate+|1,66 e ATK Y9 Ultimate+|1,67 e ATK Z1 Ultimate 2.0+|1,71 e ATK A9 Wireless Charging|1,75 e ATK A9 Ultimate Silent|1,76 e ATK X1 Ultimate 2.0 Silent|1,80 e ATK ARC 01 Ultimate+|1,85 d ATK F1 V3 Ultimate|1,87 c ATK X1 Ultra Max 2.0|1,90 e ATK F1 V3 Pikachu Edition|1,91 e ATK A9 Mini Sprigatito Edition|2,1 a ATK Dragonfly F1 Pro|2,2 a ATK Dragonfly F1 Pro|2,3 a ATK Dragonfly F1 Pro Max|2,4 a ATK Dragonfly F1 Pro Max|2,5 a ATK Dragonfly F1 MOBA|2,6 a ATK Dragonfly F1 MOBA|2,19 a ATK Dragonfly F1S|2,20 a ATK Dragonfly F1S|2,30 b VXE R1 SE|2,33 a ATK Dragonfly F1 MOBA|2,34 a VXE R1 Pro Max|2,36 c8 ATK F1 Pro|2,37 c8 ATK F1 Pro Max|2,38 c8 ATK X1 Pro|2,40 c8 ATK Z1 Pro|2,41 c8 ATK Z1 Pro Max|2,42 d8 ATK F1 Ultimate|2,43 d8 ATK X1 Ultra|2,44 d ATK Fierce X|2,45 d8 ATK F1 Ultra|2,46 d8 ATK X1 Ultimate|2,48 a ATK Dragonfly F1 Pro Max Elden|2,50 d8 ATK F1 Extreme|2,52 a ATK Dragonfly F1 Pro Max JOJO|2,53 d8 ATK Z1 Ultra|2,56 d ATK F1 Leviatan|2,57 b VXE R1 NK|2,63 g1 VXE R1S+|2,64 c8 ATK U2 Mini|2,65 d8 ATK U2 Ultimate|2,66 c8 ATK U2 Ultra|2,70 d ATK X1 Extreme|2,72 g1 VXE V3 NK|2,73 b1 VXE V3 Pro NK|2,76 a ATK X1 S NK|2,77 b1 ATK X1 SE NK|2,78 a ATK U2 Plus NK|2,79 b ATK U2 NK|2,84 b ATK A9 NK|2,85 a1 ATK A9 Pro Max|2,87 d8 ATK A9 Ultra|2,88 g ATK A9 SE NK|2,89 a ATK X1 Lite|2,90 b ATK X1E|2,92 g ATK U2 SE NK|2,93 a Dragonfly F1 V2 Plus NK|2,94 b Dragonfly F1 V2 NK|2,95 g Dragonfly F1 V2 SE NK|2,96 a ATK Y9 Plus NK|2,97 b ATK Y9 NK|2,98 g ATK Y9 SE NK|2,99 b1 ATK A9|2,100 a8 ATK U2 Pro Max|2,104 a ATK Dragonfly F1 Pro|2,105 a ATK Dragonfly F1 Pro Max|2,106 a ATK Dragonfly F1 MOBA|2,107 b ATK A9 X|2,108 c ATK Y9 Pro Max|2,109 b ATK U2|2,110 a Dragonfly F1 V2 Pro Max|2,116 b VXE R1 SE+|2,117 g VXE R1 S NK|2,120 b ATK A9 NB|2,121 h1 VXE X3|2,122 b1 VXE X3 Pro|2,123 b1 VXE X3 Turbo|2,124 d ATK U2 Plus NK|2,128 d ATK U2 Pro Max|2,129 e ATK A9 NB Ultra+|2,130 b VXE R1 SE+ Silent|2,131 d Flow 7|2,132 d ATK X1 S NK|2,134 e ATK A9 MAG|2,135 e ATK X1 MAG|2,136 f VXE R1 SE+|2,137 f VXE R1 SE+ Silent";
        const string View2 = "1,1 d ATK ZERO|1,2 d ATK A9 Ultimate 3.0|1,3 d ATK Ghost Ultimate|1,4 e ATK A9 Mini+|1,6 e ATK A9 Air+|1,7 d ATK A9 Ultra Max 2.0|1,8 e ATK ZERO+|1,9 e ATK A9 Ultimate+|1,10 e ATK Phantom Ultimate|1,12 e ATK X1 Ultimate 2.0+|1,13 e ATK X1 Ultra Max 2.0+ Tri-Mode|1,14 e ATK X1 Air+|1,15 e ATK A9 Ultimate+|1,16 d ATK A9 Mini|1,17 e ATK F1 V3 Ultimate+|1,18 e ATK F1 V3 Ultimate+|1,19 d ATK F1 V3 Ultra Max|1,21 e ATK Phantom Ultimate|1,22 d ATK A9 Ultimate|1,24 e ATK ZERO+ Gengar Edition|1,26 d ATK A9 Air|1,27 d ATK F1 V3 Ultimate|1,28 e ATK F1 V3 Ultimate+|1,35 e ATK Flux 9|1,36 e ATK Phantom Ultimate|1,42 e ATK Flux 9 EX|2,2 g ATK A9 SE NK|2,3 b ATK A9 2.0 NK|2,4 a ATK A9 Plus NK|2,5 g VXE V3 NK|2,6 b VXE V3 Pro NK|2,7 a VXE V3 Plus|2,9 g VXE R1 S NK|2,13 d ATK A9 Plus NK|2,15 f VXE V3 Pro Max|2,16 b ATK X1 SE Nearlink|2,17 d VXE R1 Pro Max 2.0 NK|2,19 h1 VXE R2 SE NK|2,20 d ATK A9 NB Ultra|2,21 h VXE V3 NK|2,25 d ATK U2 Plus NK|2,26 c ATK A9 Plus NK|2,28 f VXE R1 NK|2,29 f ATK A9 3.0 NK|2,30 f VXE V3 Pro NK|2,31 h VXE R1 S NK|2,32 h ATK A9 SE 3.0 NK|2,33 f ATK X1 SE NK|2,35 d ATK A9 Pro Max 3.0 NK|2,38 f ATK A9 3.0 NK|2,39 h ATK A9 SE 3.0 NK|2,40 d ATK A9 Plus 3.0 NK|2,41 d ATK A9 Pro Max 3.0 NK|2,42 f VXE R1 SE+|2,43 f VXE R1 NK|2,44 h VXE R1 S NK|2,45 h VXE V3 NK|2,46 f VXE V3 Pro NK|2,48 h VXE V3 Silent NK|2,49 f VXE V3 Pro Silent NK|2,50 f ATK X1 V3 SE NK|2,51 h VXE V3 Silent NK|2,52 f VXE V3 Pro Tact NK|8,1 e ATK ZERO+";
        static readonly List<Model> Models = Load();
        static List<Model> Load()
        {
            var l = new List<Model>(); Action<string, bool, bool> add = (s, v2, known) =>
            {
                foreach (var x in s.Split('|'))
                {
                    var p = x.Split(new[] { ' ' }, 3); var id = p[0].Split(','); var m = new Model { V2 = v2, Known = known, Cid = int.Parse(id[0]), Mid = int.Parse(id[1]), Name = p.Last() }; l.Add(m); char c = p[1][0]; m.Rate = p[1].Length > 1 ? (p[1][1] - '0') * 1000 : 0; m.Safe = p[1].EndsWith("!"); m.Ultra = c == 'd'; m.Low = c == 'c'; m.Wide = c == 'e' && !v2; m.Se = c == 'b' && !v2; m.Coarse = c >= 'g' && !v2; m.Tried = s != View1; m.Min = c >= 'g' ? 200 : m.Se ? 200 : c == 'a' || c == 'b' ? 100 : c == 'd' ? 10 : 50; m.Max = c == 'a' ? 30000 : c == 'b' ? 18000 : c == 'c' ? 36000 : c == 'd' ? 42000 : c == 'e' ? v2 ? 50000 : 40000 : c == 'f' ? 26000 : c == 'g' ? 15000 : 16000;
                    if (v2 && known) m.Usb = m.Mid == 34 ? new[] { 0x1216, 0x1337 } : m.Mid == 8 ? new[] { 0x1216, 0x124C } : m.Mid == 22 ? new[] { 0x12DC, 0x133F } : new[] { 0x11DC, 0x1264 };
                }
            };
            add(First, false, true); add(Second, true, true); add(View1, false, true); add(View2, true, false); return l;
        }
        /// <summary>Other makers' mice on the same chip and memory layout. They do not answer the ATK identity question, but their USB numbers are their own.</summary>
        static readonly Dictionary<int, Model> Cousins = new Dictionary<int, Model>
        {
            { 0xF50F, Kin("LAMZU Atlantis", 1000, 26000, true, "https://www.lamzu.net/", 1, 2) }, { 0xF50D, Kin("LAMZU Atlantis", 1000, 26000, false, "https://www.lamzu.net/", 1, 2) }, { 0xF510, Kin("LAMZU Atlantis 4K", 4000, 26000, false, "https://www.lamzu.net/", 1, 2) },
            { 0xFB36, Kin("Redragon M933-ULT", 1000, 45000, false, "https://redragon.com/", 1, 2) },
            { 0xFB56, Kin("VGN Dragonfly F2 Master+", 8000, 26000, false, "https://hub.atk.pro/", 3, 1, 2) }, { 0xFB57, Kin("VGN Dragonfly F2 Master+", 8000, 26000, false, "https://hub.atk.pro/", 3, 1, 2) },
        };
        static Model Kin(string name, int rate, int max, bool safe, string url, params int[] lods) { return new Model { Name = name, Rate = rate, Min = 50, Max = max, Known = true, Direct = true, Safe = safe, Wide = max >= 50000, Om = max == 45000, Slow = rate == 1000 && name.StartsWith("LAMZU"), Lods = lods, Url = url }; }
        // These say who they are in a handshake. Several makers share a USB number here, so nothing else settles it.
        static bool Pulsar(Device d) { return d.Vendor == 0x3710 || d.Vendor == 0x3554 && d.Product >= 0xF507 && d.Product <= 0xF509; }
        static readonly int[] Shared = { 0xF507, 0xF508, 0xF509, 0xF50D, 0xF50F, 0xF510, 0xF515, 0xF517, 0xF51A, 0xF51B, 0xF520, 0xF521, 0xF522, 0xF523, 0xF524, 0xF526, 0xF527, 0xF548, 0xF549, 0xF54B, 0xF575, 0xF576, 0xF577, 0xF5BB, 0xF5F6, 0xF5F7, 0xFB35 };
        /// <summary>An older build of the same controller takes requests as feature reports and answers on a second interface. Several makers share its two numbers.</summary>
        public static bool Split(Device d) { return d.Vendor == 0x25A7 && (d.Product == 0xFA7B || d.Product == 0xFA7C) && d.Page == 0xFF02 && d.Usage == 2 && d.Feature == 17; }
        /// <summary>Makes the two interfaces look like one: requests go out on the first, answers come from the second under report 9.</summary>
        class TwoWay : IPipe
        {
            readonly IPipe mouth, ear;
            public TwoWay(IBus bus, Device d)
            {
                var l = bus.List().Where(x => x.Vendor == d.Vendor && x.Product == d.Product && x.Page == 0xFF01 && x.Input == 17).ToList(); if (l.Count > 1) l = l.Where(x => Unit(x) == Unit(d)).ToList(); if (l.Count != 1) throw new Exception("마우스 응답 없음");
                mouth = bus.Open(d, false); try { ear = bus.Open(l[0], true); } catch { mouth.Dispose(); throw; }
            }
            static string Unit(Device d) { var m = System.Text.RegularExpressions.Regex.Match(d.Path, @"^(.*?)(&col\w\w)?#([^&#]+&[^&#]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return (m.Groups[1].Value + m.Groups[3].Value).ToLowerInvariant(); }
            public void Write(byte[] q) { if (!mouth.SetFeature(q)) throw new Exception("마우스 응답 없음"); } public byte[] Read(int n) { return Read(n, 900); }
            public byte[] Read(int n, int ms) { var r = ear.Read(n, ms); if (r[0] == 9) { if (Sound(r)) r[16]++; r[0] = 8; } else r[0] = 0; return r; } // the sum counts the report number too
            public bool SetFeature(byte[] q) { return false; } public bool GetFeature(byte[] r) { return false; } public void Dispose() { mouth.Dispose(); ear.Dispose(); }
        }
        static bool Greets(Device d) { return d.Page != 0xFF05 && (d.Vendor == 0x379A || Split(d) || d.Vendor == 0x3710 || d.Vendor == 0x3554 && Shared.Contains(d.Product)); }
        static readonly int[] Low3 = { 3, 1, 2 }, Low2 = { 1, 2 };
        /// <summary>The model a handshake names, or null when Hayen does not know that pair.</summary>
        static Model Meet(Device d, int cid, int mid, int type)
        {
            int hz = type == 1 ? 4000 : type == 3 || type == 5 ? 8000 : type == 4 ? 2000 : 1000; Model m = null; string s;
            if (Split(d)) { if (cid == 8 && mid == 7) { m = Kin("ARDOR GAMING Ulta", 1000, 26000, false, null, Low2); m.Held = true; } }
            else if (d.Vendor == 0x379A) { if (cid == 40 && mid == 9) m = Kin("Hator Quasar 3 Ultra 8K", hz, 30000, false, "https://hator.io/", Low3); }
            else if (d.Product == 0xF51A || d.Product == 0xF51B) { if (cid == 0x11 && mid == 1) m = Kin("Ninjutso Sora 4K", d.Product == 0xF51B ? 4000 : 1000, 26000, false, "https://ninjutso.com/pages/download", Low2); }
            else if (cid == 0x29) { if (mid == 8 && (d.Product == 0xF515 || d.Product == 0xF517)) m = Kin("EWEADN Z7", 8000, 30000, false, "https://www.eweadn.com/", new int[0]); } // what its height codes mean is not known
            else if (cid == 0x7C && mid == 5) m = Kin("Attack Shark V8", hz, 42000, false, "https://attackshark.com/", new int[0]); // likewise
            else if (Pulsar(d)) { bool newer = d.Vendor == 0x3710; s = cid == (newer ? 0x57 : 6) ? PulsarMakers.Named(cid, mid) : null; if (s == null) return null; m = Kin(s, hz, newer ? 32000 : 26000, false, PulsarMakers.Url, newer ? Low3 : Low2); m.Ultra = newer; if (newer) m.Min = 10; m.Held = true; }
            else if (cid == 0x3E) { s = d.Product == 0xF515 || d.Product == 0xF517 ? "V8S" : new[] { 1, 10, 11 }.Contains(mid) ? "V8" : new[] { 2, 12, 13 }.Contains(mid) ? "V6" : null; if (s != null) m = s == "V8S" ? Kin("Scyrox V8S", 8000, 50000, false, "https://www.scyrox.net/", 1, 2, 3, 4, 5) : Kin("Scyrox " + s, hz, 30000, false, "https://www.scyrox.net/", Low3); }
            else if (cid == 0x7C) { if (mid == 0x0E || mid == 0x13) m = Kin(mid == 0x0E ? "Attack Shark RS3 Ultra" : "Attack Shark V2 Air", hz, mid == 0x0E ? 52000 : 60000, false, "https://attackshark.com/", 1, 2, 3, 4, 5); }
            else if (cid == 7) { bool top = mid >= 4 && mid <= 6; s = mid == 1 ? "Z1 PRO" : mid == 2 || mid == 11 ? "Z2" : mid == 3 ? "Z2 mini" : mid == 4 ? "Z1 PRO MAX" : mid == 5 ? "Z2 MAX" : mid == 6 ? "Z2 mini MAX" : null; if (s != null) m = Kin("Zaopin " + s, hz, top ? 30000 : 26000, mid == 1 && d.Product != 0xF527, null, top ? Low3 : Low2); }
            else if (cid == 0x12) { if (mid >= 1 && mid <= 5) { m = Kin("GravaStar Mercury", hz, mid < 3 ? 26000 : 32000, false, "https://www.gravastar.com/", mid < 3 ? Low2 : Low3); m.Held = true; } }
            else if (cid == 14) { m = Kin("Teevolution Terra Pro", hz, 42000, false, "https://www.teevolution.gg/", Low3); m.Held = true; }
            else if (cid == 0x17) { if (mid == 0x2F) m = Kin("Redragon M933-ULT", 8000, 45000, false, "https://redragon.com/", Low2); }
            else if (cid == 0x0B) { var names = new Dictionary<int, string> { { 1, "Atlantis OG V2" }, { 2, "Atlantis Mini" }, { 3, "Thorn" }, { 4, "Maya" }, { 5, "Paro" }, { 9, "Atlantis Nordic-R'lyeh" } }; var k = Cousins.ContainsKey(d.Product) ? Cousins[d.Product] : null; if (k != null) m = Kin(names.TryGetValue(mid, out s) ? "LAMZU " + s : k.Name, k.Rate, k.Max, k.Safe, k.Url, k.Lods); }
            else if (d.Product == 0xF521) { m = Kin("Fantech Helios II Pro", 4000, 26000, false, "https://fantechworld.com/", Low2); m.Held = true; }
            if (m != null) { m.Cid = cid; m.Mid = mid; } return m;
        }
        void Hello(out int c, out int m, out int type) { var r = new byte[4]; new Random().NextBytes(r); r = Trade(Row(1, 0, 8, r), 600, x => Sound(x) && x[1] == 1); if (r[2] != 0) throw new Exception("마우스가 요청을 거부함"); c = r[10]; m = r[11]; type = r[12]; }
        void Hold(bool on)
        {
            for (int i = 0; i < 20; i++) { var q = Row(3, 0, 0, null); q[6] = (byte)(on ? 1 : 0); q[16] = 0; q[16] = (byte)(0x55 - q.Sum(x => x)); var r = Trade(q, 600, x => Sound(x) && x[1] == 3); if (r[2] != 0) break; if (r[10] == 1) { Settle.For(10); continue; } held = on; if (on && r[6] != 1) break; return; }
            throw new Exception("마우스 응답 없음");
        }
        static Model Cousin(Device d) { Model m; return d.Vendor == 0x3554 && d.Page == 0xFF02 && Cousins.TryGetValue(d.Product, out m) ? m : null; }
        public static int Count { get { return Models.Count; } } public static Model Find(bool v2, int cid, int mid) { return Models.Find(x => x.V2 == v2 && x.Cid == cid && x.Mid == mid); }
        // receivers and the fastest rate each can carry
        static readonly int[] R8 = {  0xF517, 0xF5F7, 0xFB56, 0x1040, 0x101B, 0x1031, 0x111A, 0x111B, 0x1159, 0x115E, 0x11A7, 0x11C8, 0x11CD, 0x11DC, 0x11CE, 0x11D8, 0x11D9, 0x11F4, 0x11FD, 0x11FE, 0x1278, 0x1279, 0x127A, 0x127B, 0x12CC, 0x12E9, 0x1303 }, R4 = {  0xF510, 0x11A9, 0xF505, 0xF58D }, R1 = {  0xF50D, 0x101A, 0x104D, 0x1085, 0x10C9, 0x1216, 0x133F, 0xF400, 0xF50B, 0xF58A, 0xF58E };
        public static bool Wireless(Device d) { return Greets(d) ? !new[] { 0xFA7B, 0xF51A, 0xF507, 0xF50F, 0xF515, 0xF526, 0xF549, 0xF576, 0xF5F6 }.Contains(d.Product) : R8.Contains(d.Product) || R4.Contains(d.Product) || R1.Contains(d.Product) || new[] { "dongle", "receiver", "8k", "4k" }.Any(w => d.Name.ToLowerInvariant().Contains(w)); }

        readonly IPipe pipe; readonly Device dev; readonly int wide, deep; readonly bool v2, air; bool loose, held, single; int cid, mid, profile, stage; Model model; public MouseInfo Info { get; private set; }
        public AtkSession(IBus bus, Device d) { if (d == null || !d.IsAtk) throw new Exception("연결된 마우스 모델 미확인"); dev = d; v2 = d.Page == 0xFF05; air = Wireless(d); bool split = Split(d); wide = split ? 17 : d.Output; deep = split ? 17 : d.Input; pipe = split ? new TwoWay(bus, d) : bus.Open(d, true); }
        public void Dispose() { if (held) try { Hold(false); } catch { } pipe.Dispose(); }

        // ---- transport ----
        /// <summary>Sends a request and waits for the reply that belongs to it. Other reports on the interface are skipped.</summary>
        byte[] Trade(byte[] q, int ms, Func<byte[], bool> mine)
        {
            if (quick) ms = 200; for (int n = 0; n < (quick ? 1 : 2); n++)
            {
                pipe.Write(q); var until = DateTime.UtcNow.AddMilliseconds(ms);
                for (int i = 0; i < 400; i++) { int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; byte[] r; try { r = pipe.Read(deep, left); } catch { break; } if (r[0] == 8 && mine(r)) return r; }
            }
            throw new Exception("마우스 응답 없음");
        }
        bool quick; readonly HashSet<int> sure = new HashSet<int>();
        /// <summary>Asks for something the mouse may not have: once and briefly, unless it has answered before. Null when there is no answer.</summary>
        byte[] Maybe(int key, Func<byte[]> ask) { quick = !sure.Contains(key); try { var r = ask(); sure.Add(key); return r; } catch { return null; } finally { quick = false; } }
        byte[] Row(byte cmd, int at, int len, byte[] data)
        {
            var q = new byte[wide]; q[0] = 8; q[1] = cmd; q[3] = (byte)(at >> 8); q[4] = (byte)at; q[5] = (byte)len; if (data != null) data.CopyTo(q, 6); q[16] = (byte)(0x55 - q.Take(16).Sum(x => x)); return q; // all 17 bytes add up to 0x55
        }
        static bool Sound(byte[] r) { return (r.Take(17).Sum(x => x) & 255) == 0x55; }
        byte[] Ask(byte cmd, int ms = 600) { return Trade(Row(cmd, 0, 0, null), ms, r => Sound(r) && r[1] == cmd && r[2] == 0).Skip(5).ToArray(); } // length, then data
        byte[] Get(int at, int len) { return Trade(Row(8, at, len, null), 600, r => Sound(r) && r[1] == 8 && r[2] == 0 && r[3] == (byte)(at >> 8) && r[4] == (byte)at && r[5] >= len).Skip(6).Take(len).ToArray(); }
        void Put(int at, params byte[] data)
        {
            if (!(at == 0 && data.Length == 2 || at == 10 && data.Length == 2 || at >= 12 && at < 44 && at % 4 == 0 && data.Length == 4 || model.Wide && at >= Far && at < Far + 48 && (at - Far) % 6 == 0 && data.Length == 6 || at == 0xA9 && data.Length == 10 || (model.Direct ? data.Length == 2 && Cells.Contains(at) : at == 0xB5 && data.Length == 6 || at == 0xBD && data.Length == 4))) throw new Exception("Command not allowed");
            pipe.Write(Row(7, at, data.Length, data)); Settle.For(at == 0 ? 120 : 40); if (!Get(at, data.Length).SequenceEqual(data)) throw new Exception("설정 적용 확인 실패");
        }
        static byte[] Pair(int v) { return new[] { (byte)v, (byte)(0x55 - v) }; }
        static int Value(byte[] b, int i) { return (b[i] + b[i + 1] & 255) == 0x55 ? b[i] : -1; }

        byte[] Tell(byte cmd, byte param, byte len, params byte[] data)
        {
            var q = new byte[dev.Output]; q[0] = 8; q[2] = 0x72; q[3] = param; q[5] = (byte)(air ? 1 : 0); q[6] = cmd; q[7] = len; data.CopyTo(q, 8); q[1] = (byte)q.Skip(2).Sum(x => x);
            var r = Trade(q, cmd == 0x4A ? 450 : 600, x => x[1] == 0x72 && x[5] == cmd && x[2] != 0x73 && x[6] <= 57 && (x[4] == q[5] || dev.Product == 0x1216 && x[4] == 0 && x[2] == 0)); // 0x73: a notice, not an answer
            if (r[2] != 0) throw new Exception("마우스가 요청을 거부함"); if (r[4] != q[5]) loose = true; return r.Skip(7).Take(r[6]).ToArray();
        }
        byte[] Memory(int at, int n) { var r = Tell(0x17, 10, 13, (byte)at, (byte)(at >> 8), (byte)n); if (r.Length < 3 + n || r[0] != (byte)at || r[1] != (byte)(at >> 8) || r[2] < n) throw new Exception("마우스 응답 없음"); return r.Skip(3).Take(n).ToArray(); }
        byte[] Config() { var c = Tell(9, 20, 18); if (c.Length < 18 || c[0] > 3) throw new Exception("프로필 값 미확인"); return c; }

        const int Far = 0x1B00; // the 3955 sensor keeps its stages here, six bytes each. The usual place still holds factory values

        // ---- identity ----
        void Who(out int c, out int m)
        {
            if (v2) { var r = Tell(0x4A, 8, 6); if (r.Length != 6 || r[0] != 0) throw new Exception("마우스 응답 없음"); c = r[1]; m = r[2] | r[3] << 8 | r[4] << 16 | r[5] << 24; }
            else { var r = Ask(0x10, 450); if (r[0] < 2) throw new Exception("마우스 응답 없음"); c = r[1]; m = r[2]; }
        }
        int Bank() { if (single) return 0; if (v2) return Config()[0]; if (held) try { return Slot(); } catch { single = true; return 0; } return Slot(); } // some Pulsar mice have no profiles
        int Slot() { var r = Ask(0x0E); if (r[0] < 1 || r[1] > 3) throw new Exception("프로필 값 미확인"); return r[1]; }
        public void Prepare()
        {
            var fixedOne = Cousin(dev);
            if (Greets(dev))
            {
                int t; bool met = true; try { Hello(out cid, out mid, out t); } catch { if (fixedOne == null || Wireless(dev)) throw; met = false; cid = mid = t = 0; } // an Atlantis on its cable may skip the greeting
                if (met) { if (cid == 0 && mid == 0) throw new Exception("마우스 응답 없음"); model = Meet(dev, cid, mid, t); if (model == null) throw new Unknown(dev.Vendor == 0x3710 ? "Pulsar" : null, PulsarMakers.Url); if (model.Held) Hold(true); return; }
            }
            if (fixedOne != null) { model = fixedOne; try { Bank(); } catch { if (Wireless(dev)) throw; throw new Unknown(model.Name, model.Url); } return; }
            Who(out cid, out mid); model = Find(v2, cid, mid); if (model == null) throw new Unknown(null);
            if (loose && (model.Usb == null || !model.Usb.Contains(dev.Product))) throw new Unknown(model.Name); // this receiver does not say which side answered, so the pair must be a known one
        }
        /// <summary>Stops before a write when another mouse was paired or another profile was selected meanwhile.</summary>
        void Still() { int c = cid, m = mid; int t; if (cid + mid > 0 && Greets(dev)) Hello(out c, out m, out t); else if (!model.Direct) Who(out c, out m); if (c != cid || m != mid || Bank() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요."); }

        /// <summary>Four models are known to report a level that means nothing.</summary>
        public Power Battery()
        {
            if (cid == 2 && (mid == 72 || mid == 73) || cid == 1 && (mid == 58 || mid == 60)) return null;
            if (v2) { var n = Tell(7, 2, 1); bool? on = null; try { byte c = Tell(0x0F, 2, 1)[0]; on = c == 1 || c == 0x3B; } catch { } return n.Length < 1 ? null : Power.Of(n[0], on); }
            var r = Ask(4); return r[0] < 1 ? null : Power.Of(r[1], r[0] < 2 ? (bool?)null : r[2] != 0);
        }

        // ---- values ----
        static readonly int[] Hz = { 125, 250, 500, 1000, 2000, 4000, 8000 }; static readonly byte[] Code1 = { 8, 4, 2, 1, 0x10, 0x20, 0x40 }, Code2 = { 3, 2, 1, 0, 6, 5, 4 };
        int[] lods; int x, y; bool toggles;
        public MouseProfile Read()
        {
            extras.Clear();
            if (model.Known && (model.Tried || model.Direct)) return Values(); try { return Values(); } catch { throw new Unknown(model.Name); } // a mouse nobody has checked: show its values only if all of them make sense
        }
        MouseProfile Values()
        {
            var p = new MouseProfile(); int lod, a, b, c; byte[] head, row = null; profile = Bank(); int rate;
            if (v2)
            {
                var s = head = Config(); rate = Array.IndexOf(Code2, s[2]); lod = s[5] + 1; a = s[6]; b = s[8]; c = s[7]; var h = Memory(1, 2); stage = h[0]; if (h[1] < 1 || h[1] > 8 || stage >= h[1]) throw new Exception("DPI 단계 미확인"); var d = Memory(3 + stage * 8, 4); x = d[0] | d[1] << 8; y = d[2] | d[3] << 8;
            }
            else
            {
                var s = head = Get(0, 10); int r = Value(s, 0), n = Value(s, 2); if (model.Slow && r == 0x10) r = 1; /* the 1K receiver writes 1000 Hz this way too */  rate = r < 0 ? -1 : Array.IndexOf(Code1, (byte)r); stage = Value(s, 4); if (n < 1 || n > 8 || stage < 0 || stage >= n) throw new Exception("DPI 단계 미확인");
                var d = model.Wide ? Get(Far + stage * 6, 6) : Get(12 + stage * 4, 4); if ((d.Sum(v => v) & 255) != 0x55) throw new Exception("DPI 값 미확인"); if (model.Wide) { x = Fine(d[0], d[1], d[4] & 15); y = Fine(d[2], d[3], d[4] >> 4); } else { x = Dpi(d[0], d[2] & 15); y = Dpi(d[1], d[2] >> 4); } lod = Value(Get(10, 2), 0); var e = row = Get(0xA9, 10); a = Value(e, 2); b = Value(e, 8); c = Value(e, 6);
            }
            if (rate < 0) throw new Exception("폴링레이트 미확인"); if (Bank() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
            p.Polling = Hz[rate]; p.DPI = x; lods = model.Lods ?? (model.Wide ? new int[0] : model.Low ? new[] { 3, 1, 2 } : new[] { 1, 2 }); if (!lods.Contains(lod)) lods = null; else p.LOD = Array.IndexOf(lods, lod); // an unmapped level cannot be put back, so it is not offered
            toggles = a >= 0 && a < 2 && b >= 0 && b < 2 && c >= 0 && c < 2; if (toggles) { p.Motion = a == 1; p.Hyper = b == 1; p.Snap = c == 1; }
            int most = model.Known && model.Rate == 0 ? 1000 : model.Rate, top = !air ? most : Math.Min(most, R8.Contains(dev.Product) ? 8000 : R4.Contains(dev.Product) ? 4000 : 1000); if (!air) top = Math.Min(top, 1000); if (!model.Known || model.Direct) top = model.Rate; top = Math.Max(top, p.Polling);
            var dpis = Steps(model); if ((model.Wide || model.Se) && x >= 50 && x <= 60000) dpis = dpis.Union(new[] { x }).OrderBy(v => v).ToArray(); if (!dpis.Contains(x)) throw new Exception("DPI 값 미확인"); // the 3955 takes any whole number
            Info = new MouseInfo { Kind = "atk " + (model.Direct ? dev.Product : 0) + "," + cid + "," + mid + (v2 ? "b" : "a") + top + (lods == null ? 0 : lods.Length) + toggles, Name = model.Name, Url = model.Url, Photo = false, Safe = model.Safe, View = !model.Known, Sub = model.Known ? "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다." : "이 모델은 현재 값 보기만 됩니다. 센서 정보로 해석한 값이라 실제와 다를 수 있습니다.", Trust = Pulsar(dev) ? "pulsar-" + cid + "-" + mid : model.Direct ? "compx-" + dev.Product.ToString("x4") + (cid + mid > 0 ? "-" + cid + "-" + mid : "") : "atk-" + (v2 ? 2 : 1) + "-" + cid + "-" + mid, Allowed = dpis, Min = dpis[0], Max = dpis.Last(), Rates = model.Rate == 0 ? new[] { p.Polling } : Hz.Where(v => v <= top).ToArray(), Presets = new[] { 400, 800, 1600, 3200 }, Lods = lods == null ? null : lods.Select(v => lods.Length == 5 ? new[] { "0.7", "0.9", "1.2", "1.4", "1.6" }[v - 1] + " mm" : v == 3 ? "0.7 mm" : v + " mm").ToArray(), Toggles = toggles ? new[] { "Motion Sync", "Ripple", "Angle Snap" } : new string[0] };
            if (v2) Newer(head); else if (model.Direct) Others(head, row); else Older(row); return extras.Put(p, Info);
        }

        // ---- extra settings ----
        readonly Extras extras = new Extras(); static readonly string[] Modes = { "Basic", "Competitive", "Competitive Max" };
        static readonly int[] Naps = { 30, 60, 120, 300, 600, 1800 }, NapsR1 = { 30, 60, 120, 180, 300, 1200, 1500, 1800 }, NapsPulsar = { 10, 30, 60, 120, 300, 600, 1800 }, BounceR1 = { 0, 1, 2, 4, 8, 15, 20 };
        /// <summary>Single settings the other makers keep as a value and its complement. Address 8 and E1 mean this on one model each.</summary>
        IEnumerable<int> Cells { get { return new[] { 0xA9, 0xAD, 0xB5, 0xB7, 0xB9, 0xBD, 0xBF }.Concat(model.Name == "Scyrox V8S" ? new[] { 8 } : TurboE1 ? new[] { 0xE1 } : new int[0]); } }
        bool TurboE1 { get { return model.Name == "Attack Shark V2 Air" || model.Name == "Attack Shark V8"; } }
        static int Signed(int v) { return v > 127 ? v - 256 : v; }
        /// <summary>Where any time in the given steps is allowed, the current one joins the list.</summary>
        static int[] With(int[] list, int now, int min, int step) { return now >= min && now % step == 0 ? list.Union(new[] { now }).OrderBy(v => v).ToArray() : list; }
        void Change(int at, int len, Action<byte[]> edit) { var b = Get(at, len); edit(b); Put(at, b); } // always from the row as it is now
        /// <summary>The angle in degrees, or null when the row makes no sense. Switched off counts as 0.</summary>
        int? Turn(byte[] b, int at, int on) { int d = Value(b, at), o = Value(b, on); if (d < 0 || o < 0 || o > 1 || Math.Abs(Signed(d)) > 30) return null; return o == 0 ? 0 : Signed(d); }

        void Older(byte[] row)
        {
            // the R1 family has its own steps, and behind two of its receivers debounce takes another way that cannot be confirmed
            bool atk = dev.Vendor == 0x373B, r1 = atk && dev.Product == 0x1085 || dev.Vendor == 0x3554 && new[] { 0xF58A, 0xF58C, 0xF58E, 0xF58F }.Contains(dev.Product), live = dev.Product == 0x1085 || dev.Product == 0xF58E, max = cid == 2 && (mid == 27 || mid == 28), top = cid == 1 && (mid == 3 || mid == 8), few = r1 && !live || cid == 2 && (mid == 39 || mid == 83);
            bool one = cid == 1 && new[] { 6, 15, 37, 38 }.Contains(mid) || cid == 2 && mid == 132; int nap = Value(row, 4) * 10;
            if (!r1 || !live) Offer("debounce", Value(row, 0), few ? BounceR1 : Extra.Range(one ? 1 : 0, top ? 20 : 15), v => Change(0xA9, 10, b => Pair(v).CopyTo(b, 0)));
            Offer("sleep", nap, few ? NapsR1 : r1 ? Naps : With(Naps, nap, 10, 10), v => Change(0xA9, 10, b => Pair(v / 10).CopyTo(b, 4)));
            bool three = atk && top, two = cid == 2 && (mid == 83 && atk || !atk && (max && (dev.Product == 0xF58A || dev.Product == 0xF58C) || mid == 32 && dev.Product == 0xF58F));
            if (three || two) { var b5 = Maybe(0xB5, () => Get(0xB5, 6)); if (b5 != null) Offer(three ? "mode" : "comp", Value(b5, 4), three ? new[] { 0, 1, 2 } : Extra.OffOn, v => Change(0xB5, 6, b => Pair(v).CopyTo(b, 4)), three ? Modes : null); }
            if (atk && cid == 1 && mid == 3) { var bd = Maybe(0xBD, () => Get(0xBD, 4)); var d = bd == null ? null : Turn(bd, 0, 2); if (d != null) Offer("angle", d.Value, Extra.Range(-30, 30), v => Put(0xBD, Pair(v & 255).Concat(Pair(v == 0 ? 0 : 1)).ToArray())); }
            if (atk ? cid == 1 && mid == 3 && air : cid == 2 && (dev.Product == 0xF58A && (max || mid == 8) || dev.Product == 0xF58C && max || dev.Product == 0xF58F && mid == 32)) { var far = Maybe(0x17, Reach); if (far != null) Offer("range", far[0], Extra.OffOn, Reach); }
        }
        byte[] Reach() { return Trade(Row(0x17, 0, 0, null), 600, r => Sound(r) && r[1] == 0x17 && r[2] == 0 && r[5] >= 1).Skip(6).Take(1).ToArray(); }
        /// <summary>Long range is told to the radio and takes a moment.</summary>
        void Reach(int on)
        {
            pipe.Write(Row(0x16, 0, 10, new[] { (byte)on })); for (int i = 0; i < 6; i++) { Settle.For(i == 0 ? 30 : 150); try { if (Reach()[0] == on) return; } catch { } } throw new Exception("설정 적용 확인 실패");
        }

        /// <summary>The other makers. Same addresses, but not every maker uses each of them the same way.</summary>
        void Others(byte[] head, byte[] row)
        {
            Func<string, bool> by = s => model.Name.StartsWith(s); bool pulsar = Pulsar(dev), nordic = pulsar && dev.Vendor == 0x3554, scyrox = by("Scyrox"), shark = by("Attack Shark"), tee = by("Teevolution"), grava = by("GravaStar"), v8s = model.Name == "Scyrox V8S", z7 = by("EWEADN"), sora = by("Ninjutso"), ulta = by("ARDOR"), hator = by("Hator"), v8 = model.Name == "Attack Shark V8";
            Offer("debounce", Value(row, 0), Extra.Range(0, scyrox && !v8s || by("VGN") ? 30 : tee || hator || by("Zaopin") ? 20 : 15), v => Put(0xA9, Pair(v)));
            if (by("Zaopin")) return; // keeps its other settings elsewhere
            var b = Maybe(0xB5, () => Get(0xB5, 10)); int peak = b == null ? -1 : Value(b, 0);
            // older Pulsar mice sleep by the second timer. Some makers' own tools always set both alike
            int nap = nordic ? b == null ? -1 : Value(b, 2) * 10 : Value(row, 4) * 10; bool twin = pulsar || scyrox || shark && !v8 || z7 || ulta || by("Fantech");
            Offer("sleep", nap, grava ? new[] { 10, 30, 60, 120, 180, 300, 600, 900 } : scyrox || shark || z7 || sora || hator || by("LAMZU") || by("Redragon") ? With(new[] { 10, 30, 60, 300, 600, 1800 }, nap, 10, 10) : NapsPulsar, v => { if (!nordic) Put(0xAD, Pair(v / 10)); if (twin) Put(0xB7, Pair(v / 10)); });
            if (v8s)
            {
                // 20,000 scans a second only work in competitive mode, so the two are one choice
                int fast = head[8] == 0 ? 0 : Value(head, 8); if (fast >= 0 && fast < 2 && peak >= 0 && peak < 2) Offer("mode", peak == 0 ? 0 : 1 + fast, new[] { 0, 1, 2 }, v => { if (v < 2) Put(8, Pair(0)); Put(0xB5, Pair(v == 0 ? 0 : 1)); if (v == 2) Put(8, Pair(1)); }, new[] { "Basic", "Competitive", "Competitive 20K" });
            }
            else Offer(scyrox || shark || z7 ? "comp" : "perf", peak, Extra.OffOn, v => Put(0xB5, Pair(v)));
            if ((by("LAMZU") || sora) && b != null) Offer("hyper", Value(b, 4), Extra.OffOn, v => Put(0xB9, Pair(v)));
            if (TurboE1) { var t = Maybe(0xE1, () => Get(0xE1, 2)); if (t != null) Offer("turbo", t[0] == 0 ? 0 : Value(t, 0), Extra.OffOn, v => Put(0xE1, Pair(v))); }
            if (sora && b != null)
            {
                // from the factory both places are empty, which is 0 degrees and off
                var on = Maybe(0xBF, () => Get(0xBF, 2)); bool empty = on != null && on.All(v => v == 255) && (b[8] == 255 && b[9] == 255 || Value(b, 8) == 0); var d = on == null ? null : empty ? 0 : Turn(b.Skip(8).Concat(on).ToArray(), 0, 2);
                if (d != null) Offer("angle", d.Value, Extra.Range(-5, 5), v => { if (Value(Get(0xBF, 2), 0) != 1) { Put(0xBD, Pair(0)); Put(0xBF, Pair(1)); } Put(0xBD, Pair(v & 255)); });
            }
            if ((scyrox || shark || z7) && b != null) { var on = Maybe(0xBF, () => Get(0xBF, 2)); var d = on == null ? null : Turn(b.Skip(8).Concat(on).ToArray(), 0, 2); if (d != null) Offer("angle", d.Value, Extra.Range(-30, 30), v => { if (Value(Get(0xBF, 2), 0) != 1) Put(0xBF, Pair(1)); Put(0xBD, Pair(v & 255)); }); }
        }

        void Newer(byte[] c)
        {
            if (model.Known && mid == 8) return; // its settings are not confirmed
            int nap = c[9] | c[10] << 8;
            Offer("debounce", c[11], Extra.Range(model.Known && mid != 34 ? 1 : 0, 15), v => Tell(0x16, 3, 1, (byte)v)); Offer("sleep", nap, With(Naps, nap, 30, 1), v => Tell(0x15, 5, 2, (byte)v, (byte)(v >> 8)));
            var m = Maybe(74, () => Memory(74, 1)); if (m != null) Offer("mode", m[0], model.Known && mid == 22 ? new[] { 0, 4 } : new[] { 0, 4, 5 }, v => Tell(0x1F, 3, 1, (byte)v), model.Known && mid == 22 ? Modes.Take(2).ToArray() : Modes);
            if (cid == 1 && mid != 27 && mid != 28) { var far = Maybe(75, () => Memory(75, 1)); if (far != null) Offer("range", far[0], Extra.OffOn, null); } // these are all view only
        }
        void Offer(string key, int value, int[] values, Action<int> set, string[] names = null) { extras.Offer(key, value, values, set, names); }
        public static int[] Steps(Model m) { if (m.Coarse) return Enumerable.Range(2, m.Max / 100 - 1).Select(v => v * 100).ToArray(); if (m.Se) return Enumerable.Range(4, 197).Select(v => v * 50).Concat(Enumerable.Range(101, 80).Select(v => v * 100)).ToArray(); if (m.Om) return Enumerable.Range(1, 1000).Select(v => v * 10).Concat(Enumerable.Range(101, 200).Select(v => v * 100)).Concat(Enumerable.Range(151, 75).Select(v => v * 200)).ToArray(); int fine = m.Ultra ? 10 : 50; var l = new List<int>(); for (int v = m.Min; v <= m.Max; v += v < 10000 ? fine : v < 30000 ? 50 : 100) l.Add(v); return l.ToArray(); }
        // The 3395SE skips these codes: every step after one of them is counted one lower than its code.
        static readonly int[] Gaps = { 7, 13, 20, 26, 33, 40, 46, 53, 60, 66, 73, 80, 86, 93, 100, 106, 113, 120, 126, 133, 140, 146, 153, 160, 166, 173, 180, 186, 193, 200, 206, 213, 220, 226, 233 };
        static readonly int[] SeCodes = Enumerable.Range(1, 235).Except(Gaps).ToArray();
        // A stage holds a 10-bit count per axis: eight bits in its own byte, two in a shared nibble together with "doubled" (1) and, on the Ultra sensor, "coarse" (2).
        int Dpi(int low, int nib) { if (model.Se) { int k = Array.IndexOf(SeCodes, low); return k < 0 || (nib & ~2) != 0 ? 0 : (k + 1) * (nib == 2 ? 100 : 50); } if (model.Coarse) return (nib & 3) != 0 ? 0 : 200 + (low | nib >> 2 << 8) * 100; if (model.Om) { int r = low | (nib >> 2 & 3) << 8, band = nib & 3; return band == 0 && r < 1000 ? (r + 1) * 10 : band == 2 && r > 100 && r <= 300 ? r * 100 : band == 3 && r > 150 && r <= 225 ? r * 200 : 0; } int n = low | (nib >> 2 & 3) << 8, v = !model.Ultra ? (n + 1) * 50 : (nib & 2) != 0 ? 10050 + n * 50 : (n + 1) * 10; return (nib & 1) != 0 ? v * 2 : v; }
        static int Fine(int low, int high, int nib) { int n = ((nib >> 2 & 3) << 16 | high << 8 | low) + 1; if ((nib & 1) != 0) n *= 2; if ((nib & 2) != 0) n *= 2; return n; }
        byte[] Stage(int v)
        {
            if (model.Wide) { bool half = v > 42000; int m = (half ? v / 2 : v) - 1; var f = new[] { (byte)m, (byte)(m >> 8), (byte)m, (byte)(m >> 8), (byte)(half ? 0x11 : 0), (byte)0 }; f[5] = (byte)(0x55 - f.Sum(k => k)); return f; }
            if (model.Om) { int r = v <= 10000 ? v / 10 - 1 : v <= 30000 ? v / 100 : v / 200, k = r >> 8 << 2 | (v <= 10000 ? 0 : v <= 30000 ? 2 : 3); var f = new[] { (byte)r, (byte)r, (byte)(k << 4 | k), (byte)0 }; f[3] = (byte)(0x55 - f.Sum(j => j)); return f; }
            if (model.Se || model.Coarse) { int r = model.Coarse ? (v - 200) / 100 : SeCodes[(v > 10000 ? v / 2 : v) / 50 - 1], k = model.Coarse ? r >> 8 << 2 : v > 10000 ? 2 : 0; var f = new[] { (byte)r, (byte)r, (byte)(k << 4 | k), (byte)0 }; f[3] = (byte)(0x55 - f.Sum(j => j)); return f; }
            int twice = v > 30000 ? 1 : 0; if (twice == 1) v /= 2; int n, coarse = 0; if (!model.Ultra) n = v / 50 - 1; else if (v <= 10000) n = v / 10 - 1; else { n = (v - 10050) / 50; coarse = 2; }
            int nib = n >> 8 << 2 | coarse | twice; var b = new byte[4]; b[0] = b[1] = (byte)n; b[2] = (byte)(nib << 4 | nib); b[3] = (byte)(0x55 - b[0] - b[1] - b[2]); return b;
        }

        /// <summary>Writes what changed, checks each value, then has the mouse keep it.</summary>
        public void Apply(MouseProfile w, MouseProfile now)
        {
            if (!model.Known) throw new Exception("Command not allowed"); if (!Info.Fits(w)) throw new Exception("프로필 값이 올바르지 않습니다."); w = Info.Fill(w, now); if (w.DPI != now.DPI && x != y) throw new Exception("가로와 세로 DPI가 다르게 설정된 마우스입니다. DPI는 공식 프로그램에서 바꾸세요."); Still();
            if (v2) { Second2(w, now); return; }
            if (w.Polling != now.Polling) Put(0, Pair(Code1[Array.IndexOf(Hz, w.Polling)]));
            if (w.DPI != now.DPI) { if (Value(Get(0, 10), 4) != stage) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요."); Put(model.Wide ? Far + stage * 6 : 12 + stage * 4, Stage(w.DPI)); }
            if (lods != null && w.LOD != now.LOD) Put(10, Pair(lods[w.LOD]));
            if (toggles && (w.Motion != now.Motion || w.Hyper != now.Hyper || w.Snap != now.Snap)) { var e = Get(0xA9, 10); Pair(w.Motion ? 1 : 0).CopyTo(e, 2); Pair(w.Snap ? 1 : 0).CopyTo(e, 6); Pair(w.Hyper ? 1 : 0).CopyTo(e, 8); Put(0xA9, e); }
            extras.Send(w, now);
            if (model.Direct) { if (Bank() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요."); } else Keep(); // the other makers' own tools write straight to storage
        }
        void Second2(MouseProfile w, MouseProfile now)
        {
            if (w.Polling != now.Polling) Tell(1, 3, 1, Code2[Array.IndexOf(Hz, w.Polling)]);
            if (w.DPI != now.DPI) { if (Memory(1, 1)[0] != stage) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요."); var c = Memory(3 + stage * 8, 8); byte l = (byte)w.DPI, h = (byte)(w.DPI >> 8); Tell(2, 12, 10, (byte)stage, l, h, l, h, c[4], c[5], c[6], 0, 1); } // the stage keeps its colour
            if (lods != null && w.LOD != now.LOD) Tell(3, 4, 2, 0, (byte)(lods[w.LOD] - 1)); if (toggles) { if (w.Motion != now.Motion) Tell(0x0D, 3, 1, (byte)(w.Motion ? 1 : 0)); if (w.Snap != now.Snap) Tell(0x0B, 3, 1, (byte)(w.Snap ? 1 : 0)); if (w.Hyper != now.Hyper) Tell(0x0C, 3, 1, (byte)(w.Hyper ? 1 : 0)); }
            extras.Send(w, now); Settle.For(60); if (Bank() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
        }
        void Switch(int to) { Trade(Row(0x0F, 0, 1, new[] { (byte)to }), 600, r => Sound(r) && r[1] == 0x0F && r[2] == 0); Settle.For(200); if (Bank() != to) throw new Exception("프로필 값 미확인"); }
        /// <summary>This generation stores a profile only when another one is selected: go to a neighbour and come back.</summary>
        void Keep()
        {
            Still(); int other = profile == 0 ? 1 : 0; try { Switch(other); Switch(profile); }
            catch { try { if (Bank() == other) Switch(profile); } catch { } throw new Exception("저장 확인 실패 · 마우스를 끄면 이전 값으로 돌아갈 수 있습니다"); }
        }
    }

    /// <summary>Simulated ATK or VXE mouse of either generation. Like the real one, the older kind forgets changes that were never stored.</summary>
    public class SimAtk : IPipe
    {
        /// <summary>The older build with two interfaces, as a bus of its own. Lone leaves the answering one out.</summary>
        public class Pair : IBus
        {
            public readonly State S; readonly SimAtk mouse; public bool Lone; public Pair(State s) { S = s; mouse = new SimAtk(s); }
            Device At(int page, string col) { return new Device { Path = @"\\?\hid#vid_25a7&mi_01&" + col + @"#8&1a&0&0004#x", Name = "2.4G Wireless Receiver", Vendor = 0x25A7, Product = S.Pid, Page = page, Usage = page == 0xFF01 ? 0 : 2, Input = page == 0xFF01 ? 17 : 0, Feature = page == 0xFF01 ? 0 : 17 }; }
            public List<Device> List() { var l = new List<Device> { At(0xFF02, "col05") }; if (!Lone) l.Add(At(0xFF01, "col04")); return l; } public IPipe Open(Device d, bool overlapped) { return new Half { mouse = mouse, ear = d.Page == 0xFF01 }; }
            class Half : IPipe
            {
                public SimAtk mouse; public bool ear; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public bool GetFeature(byte[] r) { return false; }
                public bool SetFeature(byte[] q) { if (ear || q.Length != 17) return false; mouse.Write(q); return true; } public byte[] Read(int n) { return Read(n, 900); }
                public byte[] Read(int n, int ms) { if (!ear) throw new Exception("HID timeout"); var r = mouse.Read(n, ms); if (r[0] == 8) { r[0] = 9; r[16]--; } return r; }
            }
        }
        public class State
        {
            public int Cell = 82, Plug, Far; public bool Gated = true, V2, On = true, FailSwitch, Mute, Held, Offline, NoBank; public int Type = -1; public int Cid = 2, Mid = 54, Pid = 0x1040, Vendor = 0x373B, Bank; public byte[][] Live = new byte[4][], Flash = new byte[4][]; public byte[] Config = { 0, 0, 0, 0, 0, 0, 1, 0, 0, 30, 0, 4, 0, 0, 0, 0, 0, 0 }, Mem = new byte[120]; public List<string> Log = new List<string>(); public byte Target = 255; public string Name = "Wireless Dongle";
            public State(bool v2 = false)
            {
                V2 = v2; Action<byte[], int, int> two = (m, at, v) => { m[at] = (byte)v; m[at + 1] = (byte)(0x55 - v); };
                for (int b = 0; b < 4; b++) { var m = new byte[8192]; two(m, 0, 1); two(m, 2, 4); two(m, 4, 1); two(m, 10, 1); int i = 0; foreach (int n in new[] { 7, 15, 31, 63 }) { m[12 + i] = m[13 + i] = (byte)n; m[15 + i] = (byte)(0x55 - 2 * n); i += 4; } two(m, 0xA9, 4); two(m, 0xAB, 1); two(m, 0xAD, 6); two(m, 0xAF, 0); two(m, 0xB1, 0); two(m, 0xB5, 0); two(m, 0xB7, 12); two(m, 0xB9, 0); two(m, 0xBD, 0); two(m, 0xBF, 0); two(m, 0xE1, 0); int j = 0x1B00; foreach (int f in new[] { 500, 1600, 3200, 6400 }) { m[j] = m[j + 2] = (byte)(f - 1); m[j + 1] = m[j + 3] = (byte)(f - 1 >> 8); m[j + 5] = (byte)(0x55 - 2 * m[j] - 2 * m[j + 1]); j += 6; } Live[b] = m; Flash[b] = (byte[])m.Clone(); }
                if (v2) { Cid = 2; Mid = 34; Pid = 0x1216; Mem[1] = 1; Mem[2] = 8; int i = 3; foreach (int d in new[] { 400, 800, 1600 }) { Mem[i] = Mem[i + 2] = (byte)d; Mem[i + 1] = Mem[i + 3] = (byte)(d >> 8); Mem[i + 4] = 10; Mem[i + 5] = 20; Mem[i + 6] = 30; i += 8; } }
            }
            public Device Device { get { return new Device { Path = "sim-atk", Name = Name, Vendor = Vendor, Product = Pid, Page = V2 ? 0xFF05 : 0xFF02, Usage = 2, Input = V2 ? 64 : 17, Output = V2 ? 64 : 17 }; } }
            public void PowerCycle() { for (int i = 0; i < 4; i++) Live[i] = (byte[])Flash[i].Clone(); }
        }
        readonly State s; readonly Queue<byte[]> q = new Queue<byte[]>(); public SimAtk(State s) { this.s = s; } public void Dispose() { } public bool SetFeature(byte[] r) { return false; } public bool GetFeature(byte[] r) { return false; }
        public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
        public void Write(byte[] m)
        {
            s.Log.Add(BitConverter.ToString(m, 0, 17)); if (!s.On) return; if (s.V2) { Newer(m); return; } if (m.Length != 17 || m[0] != 8 || (m.Sum(x => x) & 255) != 0x55) return;
            var r = new byte[17]; Array.Copy(m, r, 6); int at = m[3] << 8 | m[4]; var bank = s.Live[s.Bank]; q.Enqueue(new byte[17]); // an unrelated report first
            if (s.Type >= 0 && m[1] == 1) { r[10] = (byte)s.Cid; r[11] = (byte)s.Mid; r[12] = (byte)s.Type; } else if (s.Type >= 0 && m[1] == 3) { s.Held = m[6] == 1; r[6] = (byte)(s.Offline ? 0 : 1); } else if (s.Type >= 0 && s.Gated && !s.Held || s.NoBank && m[1] == 0x0E || m[1] == 0x10 && s.Mute) return; else if (m[1] == 8) Array.Copy(bank, at, r, 6, m[5]); else if (m[1] == 7) { Array.Copy(m, 6, bank, at, m[5]); Array.Copy(m, 6, r, 6, m[5]); } else if (m[1] == 0x10) { r[5] = 2; r[6] = (byte)s.Cid; r[7] = (byte)s.Mid; } else if (m[1] == 0x0E) { r[5] = 1; r[6] = (byte)s.Bank; }
            else if (m[1] == 4) { r[5] = 2; r[6] = (byte)s.Cell; r[7] = (byte)s.Plug; } else if (m[1] == 0x0F) { if (s.FailSwitch) return; s.Flash[s.Bank] = (byte[])bank.Clone(); s.Bank = m[6]; } else if (m[1] == 0x17 && s.Far >= 0) { r[5] = 1; r[6] = (byte)s.Far; } else if (m[1] == 0x16 && s.Far >= 0 && m[5] == 10) s.Far = m[6]; else return;
            r[16] = (byte)(0x55 - r.Take(16).Sum(x => x)); q.Enqueue(r);
        }
        void Newer(byte[] m)
        {
            if (m.Length != 64 || m[0] != 8 || m[2] != 0x72 || m[1] != (byte)m.Skip(2).Sum(x => x)) return; var note = new byte[64]; note[0] = 8; note[1] = 0x72; note[2] = 0x73; note[5] = m[6]; q.Enqueue(note);
            var r = new byte[64]; r[0] = 8; r[1] = 0x72; r[4] = s.Target == 255 ? m[5] : s.Target; r[5] = m[6]; Action<byte[]> put = b => { r[6] = (byte)b.Length; b.CopyTo(r, 7); };
            if (m[6] == 0x4A) put(new byte[] { 0, (byte)s.Cid, (byte)s.Mid, (byte)(s.Mid >> 8), 0, 0 }); else if (m[6] == 7) put(new byte[] { (byte)s.Cell, 0xC6, 0x0F }); else if (m[6] == 0x0F) put(new[] { (byte)s.Plug }); else if (m[6] == 9) put(s.Config); else if (m[6] == 0x17) put(m.Skip(8).Take(3).Concat(s.Mem.Skip(m[8]).Take(m[10])).ToArray());
            else if (m[6] == 1) s.Config[2] = m[8]; else if (m[6] == 3) s.Config[5] = m[9]; else if (m[6] == 0x15) { s.Config[9] = m[8]; s.Config[10] = m[9]; } else if (m[6] == 0x16) s.Config[11] = m[8]; else if (m[6] == 0x1F) s.Mem[74] = m[8]; else if (m[6] == 0x0D) s.Config[6] = m[8]; else if (m[6] == 0x0B) s.Config[7] = m[8]; else if (m[6] == 0x0C) s.Config[8] = m[8]; else if (m[6] == 2) { Array.Copy(m, 9, s.Mem, 3 + m[8] * 8, 7); if (m[17] == 1) s.Mem[1] = m[8]; } else r[2] = 0xFF;
            q.Enqueue(r);
        }
    }
}
