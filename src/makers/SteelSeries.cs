using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// SteelSeries mice take settings but never report them. All of them get short output reports without a number: one command for DPI, one for the polling rate, one to keep both.
    /// The models differ only in those bytes, so there is one engine and a table. Lighting, buttons and sleep timers have commands of their own, which are not in the table and cannot be sent.
    /// </summary>
    public static class SteelSeries
    {
        /// <summary>What a DPI value is on the wire: a line, or the sensor's own table in steps of 100.</summary>
        static Dictionary<int, int> Line(int min, int max, int step, int first) { var t = new Dictionary<int, int>(); for (int v = min; v <= max; v += step) t[v] = first + (v - min) / step; return t; }
        static Dictionary<int, int> Table(int min, string hex) { var t = new Dictionary<int, int>(); for (int i = 0; i < hex.Length / 2; i++) t[min + i * 100] = int.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber); return t; }
        // TrueMove Core is documented twice, one count apart at 23 values. Each model keeps the table documented for it.
        static readonly Dictionary<int, int> Core = Table(200, "0406080b0d0f121416191b1d20222427292b2e30323537393c3e404345474a4c4e515355585a5c5f616366686a6d6f717476787b7d7f828486898b8d90929497999b9ea0a2a5a7a9acaeb0b3b5b7babcbec1c3c5"),
            CoreNew = Table(200, "0406080b0d0f121416191b1d20222427292b2e30323437393b3e40424547494c4e505355575a5c5e616365686a6c6f717376787a7d7f818486888b8d8f929496999b9da0a2a4a7a9abadb0b2b4b7b9bcbec0c3c5"),
            Pixart = CoreNew.Where(x => x.Key <= 7200).ToDictionary(x => x.Key, x => x.Value),
            Air = Table(100, "00020304050607090a0b0c0d0e1011121314161718191a1b1d1e1f20212325262728292a2c2d2e2f30323334353638393a3b3c3e3f40414244454647484a4b4c4d4e5051525354565758595a5c5d5e5f60626364656668696a6b6c6e6f70717274757677787a7b7c7d7e8081828384868788898a8c8d8e8f90929394959698999a9b9c9e9fa0a1a2a4a5a6a7a8aaabacadaeb0b1b2b3b4b5b6b7b8b9babbbcbdbfc0c2c3c4c5c6c7c9cacbcccdcfd0d1d2d3d5d6"),
            By50 = Line(50, 18000, 50, 1), By100 = Line(100, 12000, 100, 0);
        static readonly Dictionary<int, int> Eight = new Dictionary<int, int> { { 250, 8 }, { 500, 7 }, { 1000, 6 }, { 1250, 5 }, { 1500, 4 }, { 1750, 3 }, { 2000, 2 }, { 4000, 1 } };

        /// <summary>
        /// One command set. In the templates v is the DPI code, w the same in two bytes (low first), r the rate code and n the stage in use; the rest is hex.
        /// Stage lists cannot be read back and are replaced as a whole, so the list sent has one stage. Where the message has five fixed places, all five hold the same value and the count is still 1.
        /// </summary>
        public class Kind
        {
            public int Interface = 3, Length; public bool Exact, Stage, Radio; public string Ask, Reply = "any", Dpi, Rate, Save; public int First = 1, Start = 800; public Dictionary<int, int> Codes;
        }
        // First generation: two stages with a command each, 33-byte reports. The mouse tells which stage is in use (16 00), so only that one is changed.
        static Kind Old(Dictionary<int, int> codes, int start) { return new Kind { Interface = 0, Length = 33, Ask = "10 00", Stage = true, Dpi = "03 n v", Rate = "04 00 r", Save = "09 00", Codes = codes, Start = start }; }
        // Wireless Aerox and Prime: over the receiver every command has bit 0x40 set.
        static Kind Wireless(bool exact) { return new Kind { Interface = exact ? -1 : 3, Length = exact ? 65 : 0, Exact = exact, Radio = true, Ask = "92", Reply = "echo", Dpi = "2D 01 00 v", Rate = "2B r", First = 0, Save = "11 00", Codes = Air }; }
        // Two stages with a command each and no known way to ask which is in use: only the first is changed, the second is left alone.
        static Kind Two(string ask, string dpi, string rate, string save) { return new Kind { Interface = 0, Ask = ask, Dpi = dpi, Rate = rate, Save = save, Codes = By100 }; }

        public class Model { public string Name; public Kind Kind; public bool Air; }
        public static readonly Dictionary<int, Model> Models = new Dictionary<int, Model>();
        /// <summary>"id:name|id:name". A star after the id marks the receiver.</summary>
        static void Add(Kind k, string list) { foreach (var x in list.Split('|')) { var p = x.Split(new[] { ':' }, 2); Models[int.Parse(p[0].TrimEnd('*'), NumberStyles.HexNumber)] = new Model { Name = "SteelSeries " + p[1], Kind = k, Air = p[0].EndsWith("*") }; } }
        static SteelSeries()
        {
            Add(Old(Eight, 1000), "1702:Rival 100|1708:Rival 100 PC Bang Edition|170A:Rival 100 Dell China Edition|170B:Rival 100 Dota 2 Edition|170C:Rival 100 Dota 2 Edition|1814:Rival 105");
            Add(Old(Pixart, 800), "1729:Rival 110|1816:Rival 106|1810:Rival 300S");
            Add(Old(Line(50, 6500, 50, 1), 800), "1384:Rival Optical|1710:Rival 300|1392:Rival Dota 2 Edition|1394:Rival 300 CS:GO Fade Edition|1712:Rival 300 Fallout 4 Edition|1714:Rival 300 Acer Predator Edition|1716:Rival 300 CS:GO Fade Edition|1718:Rival 300 HP OMEN Edition|171A:Rival 300 CS:GO Hyper Beast Edition|171C:Rival 300 Evil Geniuses Edition");
            Add(Old(Line(90, 5670, 90, 1), 1620), "1369:Sensei [RAW]|1362:Sensei [RAW] Diablo III Edition|136D:Sensei [RAW] Guild Wars 2 Edition|136F:Sensei [RAW] Call of Duty: Black Ops II Edition|1380:Sensei [RAW] World of Tanks Edition|1390:Sensei [RAW] Heroes of the Storm Edition");
            Add(Two("90 00", "53 00 01 v 00 42", "54 00 r", "59 00"), "1720:Rival 310|171E:Rival 310 CS:GO Howl Edition|1736:Rival 310 PUBG Edition|1722:Sensei 310");
            var k = Two("10 00", "03 00 01 v 00 42", "04 00 r", "09 00"); k.Length = 33; Add(k, "1724:Rival 600|172E:Rival 600 Dota 2 Edition");
            k = Two("AA 01", "15 01 v", "17 r", "09"); k.Reply = "battery"; Add(k, "172B:Rival 650 Wireless|1726*:Rival 650 Wireless");
            Add(new Kind { Interface = 0, Ask = "90 00", Dpi = "55 00 01 01 w", Rate = "54 00 r", Save = "59 00", Codes = By50 }, "1832:Sensei TEN|1834:Sensei TEN CS:GO Neon Rider Edition");
            Add(new Kind { Ask = "10 00", Dpi = "0B 00 01 01 v", Rate = "04 00 r", Save = "09 00", Codes = Core }, "1824:Rival 3|184C:Rival 3");
            Add(new Kind { Length = 65, Ask = "90", Reply = "text", Dpi = "34 01 00 v v v v v v v v v v", Rate = "2B r", Save = "11", Codes = CoreNew }, "1870:Rival 3 Gen 2");
            Add(new Kind { Ask = "AA 01", Reply = "battery", Dpi = "20 01 01 w", Rate = "17 r", First = 0, Save = "09", Codes = Air }, "1830*:Rival 3 Wireless");
            Add(new Kind { Length = 65, Ask = "AA 01", Dpi = "2C 01 01 v v v v v v v v v v", Rate = "17 r", First = 0, Save = "09", Codes = Air }, "1872*:Rival 3 Wireless Gen 2");
            Add(new Kind { Length = 65, Ask = "90", Reply = "text", Dpi = "2D 01 00 v v v v v", Rate = "2B r", Save = "11", Codes = Air }, "183C:Rival 5");
            Add(new Kind { Length = 65, Ask = "90 00", Reply = "text", Dpi = "2D 01 00 w w w w w", Rate = "2B r", Save = "11", Codes = By50 }, "184D:Prime Mini");
            // These three answer nothing at all, so the interface has to be the right one without asking.
            Add(new Kind { Exact = true, Dpi = "2D 01 01 v", Rate = "2B r", Save = "11 00", Codes = Core }, "1836:Aerox 3");
            Add(new Kind { Exact = true, Dpi = "2D 01 00 v", Rate = "2B r", Save = "11 00", Codes = Air }, "1850:Aerox 5");
            Add(new Kind { Exact = true, Interface = 0, Dpi = "61 01 00 w", Rate = "5D r", Save = "59", Codes = By50 }, "182C:Prime+|182E:Prime|182A:Prime Rainbow Six Siege Black Ice Edition|1856:Prime CS:GO Neo Noir Edition");
            Add(Wireless(true), "183A:Aerox 3 Wireless|1838*:Aerox 3 Wireless|187A:Aerox 3 Wireless CS2 Dragon Lore Edition|1878*:Aerox 3 Wireless CS2 Dragon Lore Edition");
            Add(Wireless(false), "1854:Aerox 5 Wireless|1852*:Aerox 5 Wireless|185E:Aerox 5 Wireless Destiny 2 Edition|185C*:Aerox 5 Wireless Destiny 2 Edition|1862:Aerox 5 Wireless Diablo IV Edition|1860*:Aerox 5 Wireless Diablo IV Edition|185A:Aerox 9 Wireless|1858*:Aerox 9 Wireless|1876:Aerox 9 Wireless WOW Edition|1874*:Aerox 9 Wireless WOW Edition|184A:Prime Mini Wireless|1848*:Prime Mini Wireless|1842:Prime Wireless|1840*:Prime Wireless");
        }
        /// <summary>
        /// Page FFC0 and 64 bytes are only confirmed on the Aerox 3 Wireless. For the others the source gives the USB interface number, which Windows puts in the path, and a vendor page is assumed.
        /// Models that cannot be asked anything are held to page FFC0.
        /// </summary>
        public static bool Owns(Device d)
        {
            Model m; if (d.Vendor != 0x1038 || !Models.TryGetValue(d.Product, out m)) return false; var k = m.Kind; if (k.Exact ? d.Page != 0xFFC0 || d.Usage != 1 : d.Page < 0xFF00) return false;
            string p = d.Path.ToLowerInvariant(); if (k.Interface >= 0 && p.Contains("&mi_") && !p.Contains("&mi_0" + k.Interface)) return false; return (k.Length == 0 ? d.Output >= 33 : d.Output == k.Length) && (k.Ask == null || d.Input >= 3);
        }
    }

    // apart from the table, so that using the table first does not start Maker while this class is still being set up
    public static class SteelSeriesMakers { public static readonly Maker[] List = { new Maker { Owns = SteelSeries.Owns, Air = d => SteelSeries.Models[d.Product].Air, Open = (b, d) => new SteelSeriesMouse(b, d) } }; }

    public class SteelSeriesMouse : BlindMouse
    {
        readonly SteelSeries.Model m; readonly SteelSeries.Kind k; Power power; const string Level = "16 00";
        public SteelSeriesMouse(IBus bus, Device d) : base(bus, d, true) { m = SteelSeries.Models[d.Product]; k = m.Kind; }
        protected override string Name { get { return m.Name; } } protected override string Url { get { return "https://steelseries.com/gg"; } }
        static readonly int[] Rates = { 1000, 500, 250, 125 };

        /// <summary>Fills in a template and sends it. Only the templates of this model exist, so nothing else can go out.</summary>
        void Out(string template, int code = 0, int rate = 0, int stage = 0)
        {
            if (template == null || !new[] { k.Ask, k.Dpi, k.Rate, k.Save, k.Stage ? Level : null }.Contains(template)) throw new Exception("Command not allowed");
            var q = new byte[dev.Output]; int n = 1; foreach (var t in template.Split(' ')) { if (t == "w") { q[n++] = (byte)code; q[n++] = (byte)(code >> 8); } else q[n++] = t == "v" ? (byte)code : t == "r" ? (byte)rate : t == "n" ? (byte)stage : Convert.ToByte(t, 16); }
            if (k.Radio && m.Air) q[1] |= 0x40; pipe.Write(q);
        }
        /// <summary>The firmware version or battery level: harmless, and proof that the mouse is there. A sleeping mouse makes its receiver answer 40 FF, which is not taken for an answer.</summary>
        void Greet()
        {
            power = null; if (k.Ask == null) return; Out(k.Ask); byte first = (byte)(Convert.ToByte(k.Ask.Substring(0, 2), 16) | (k.Radio && m.Air ? 0x40 : 0)); var r = Wait(500, x => !(m.Air && x[1] == 0x40 && x[2] == 0xFF) && (k.Reply != "echo" || x[1] == first));
            if (k.Reply == "text" && (r[1] < 0x20 || r[1] > 0x7E) || k.Reply == "battery" && r[1] > 100) throw new Refused();
            if (k.Reply == "echo") { int n = r[2] & 0x7F; power = Power.Of(n == 0x7F ? 100 : (n - 1) * 5, r[2] > 0x7F); } // steps of 5 counted from 1, with 7F for full
            // This reply names no command. Anything behind its three bytes, or a receiver's own notice (40 and a code), is something else.
            else if (k.Reply == "battery" && r.Length > 3 && r.Skip(4).All(x => x == 0) && !(m.Air && r[1] == 0x40 && r[2] != 0)) power = Power.Of(r[1], r[3] < 2 ? r[3] == 1 : (bool?)null);
        }
        /// <summary>From the greeting. The Rival 3 Wireless Gen 2 answers with two bytes whose scale nobody has confirmed, so it is left out.</summary>
        public override Power Battery() { return power; }
        protected override MouseProfile Values() { Greet(); return Start("steelseries-" + dev.Product.ToString("x4"), k.Start, k.Codes.Keys, Rates.OrderBy(x => x).ToArray()); }
        protected override void Send(MouseProfile w)
        {
            int code = k.Codes[w.DPI], rate = Array.IndexOf(Rates, w.Polling), stage = 1; if (rate < 0) throw new Exception("프로필 값이 올바르지 않습니다.");
            if (k.Stage) { Out(Level); stage = Wait(500, x => true)[1]; if (stage != 1 && stage != 2) throw new Refused(); }
            // 50 ms between commands: faster ones have made these mice hang. Over the air the answer to each takes up to 200 ms.
            int gap = m.Air ? 250 : 50; Out(k.Dpi, code, 0, stage); Settle.For(gap); Out(k.Rate, 0, rate + k.First); Settle.For(gap); Out(k.Save); Settle.For(gap);
        }
    }

    /// <summary>A simulated SteelSeries mouse. It only takes notes; the tests compare them with bytes worked out by hand.</summary>
    public class SimSteelSeries : IFake
    {
        public int Pid = 0x1710, Stage = 1, Cell = 80, Plug, Steps = 0x0A, Tail; public bool On = true, Nonsense; public string Mi = ""; public List<string> Log = new List<string>();
        static readonly int[] Small = { 0x1702, 0x1708, 0x170A, 0x170B, 0x170C, 0x1814, 0x1729, 0x1816, 0x1810, 0x1384, 0x1710, 0x1392, 0x1394, 0x1712, 0x1714, 0x1716, 0x1718, 0x171A, 0x171C, 0x1369, 0x1362, 0x136D, 0x136F, 0x1380, 0x1390, 0x1724, 0x172E }, Text = { 0x1870, 0x183C, 0x184D };
        public Device Device { get { int n = Small.Contains(Pid) ? 33 : 65; return new Device { Path = "sim-steelseries" + Mi, Name = "SteelSeries", Vendor = 0x1038, Product = Pid, Page = 0xFFC0, Usage = 1, Input = n, Output = n }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimSteelSeries s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { s.Log.Add("feature"); return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Say(params byte[] a) { var r = new byte[s.Device.Input]; a.CopyTo(r, 1); q.Enqueue(r); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 16)); if (m.Length != s.Device.Output || m[0] != 0) return; int c = m[1]; if (!s.On) { Say(0x40, 0xFF, 1); return; }
                if (c == 0x10 && m[2] == 0) Say(0x25, 0); else if (c == 0x90) { if (Text.Contains(s.Pid)) Say((byte)(s.Nonsense ? 0 : '1'), (byte)'.', (byte)'2'); else Say(1, 5); } else if (c == 0x92 || c == 0xD2) { Say(0x40, 1); Say((byte)c, (byte)s.Steps); } else if (c == 0xAA && m[2] == 1) Say((byte)(s.Nonsense ? 200 : s.Cell), (byte)(s.Cell == 0x40 ? 1 : 0), (byte)s.Plug, (byte)s.Tail); else if (c == 0x16 && m[2] == 0) Say((byte)s.Stage); else if (c == 0x2D || c == 0x6D || c == 0x2B || c == 0x6B) Say((byte)c, 0);
            }
        }
    }
}
