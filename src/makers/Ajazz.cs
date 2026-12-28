using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Two unrelated protocols: NJ07 and NJ08 keep one settings block behind report F0, the AJ200 family answers on report 0A or 0B with a table for DPI and one for the rest.</summary>
    public static class AjazzMakers
    {
        public const string Url = "https://www.a-jazz.com/";
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => (d.Vendor == 0xA8A4 || d.Vendor == 0xA8A5) && AjazzNj.Knows(d.Product) && d.Page == 0xFF01 && d.Usage == 0x10 && d.Input == 64 && d.Output == 64, Air = d => d.Vendor == 0xA8A5, Open = (b, d) => new AjazzNj(b, d) },
            // the length of its input report is not documented, so anything that holds the longest answer will do
            new Maker { Owns = d => d.Vendor == 0x363C && AjazzAi.Knows(d.Product) && d.Page == 0xFFA0 && d.Usage == 2 && d.Input >= 68 && d.Output >= 128, Air = d => AjazzAi.Wireless(d.Product), Open = (b, d) => new AjazzAi(b, d) },
        };
    }

    public class AjazzNj : MakerMouse
    {
        static readonly Dictionary<int, string> Models = new Dictionary<int, string> { { 0x2157, "NJ07" }, { 0x2158, "NJ08" }, { 0x2167, "NJ07 MC" }, { 0x2168, "NJ08 MC" }, { 0x2177, "NJ07 MC PRO" }, { 0x2178, "NJ08 MC PRO" } };
        public static bool Knows(int product) { return Models.ContainsKey(product); }
        static readonly int[] Rates = { 125, 250, 500, 1000 }; byte[] block;
        public AjazzNj(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Ajazz " + Models[dev.Product]; } } protected override string Url { get { return AjazzMakers.Url; } } int Max { get { return Name.EndsWith("PRO") ? 24000 : 12800; } }

        byte[] Block()
        {
            for (int i = 0; ; i++) { var q = new byte[64]; new byte[] { 0xF0, 0x0E, 1, 0x0B, 0x2E }.CopyTo(q, 0); pipe.Write(q); try { return Wait(600, b => b[0] == 0xF0 && b[1] == 0x0E); } catch { if (i == 2) throw; } } // the receiver often misses the first request
        }
        protected override MouseProfile Values()
        {
            block = Block(); int count = block[11], stage = block[12] - 1, rate = block[10] - 1; if (rate < 0 || rate > 3 || count < 1 || count > 6 || stage < 0 || stage >= count) throw new Refused();
            for (int i = 0; i < 6; i++) { int v = block[13 + 2 * i] | block[14 + 2 * i] << 8; if (i < count && (v < 50 || v > Max || v % 50 != 0)) throw new Refused(); if (i == stage) X = Y = v; }
            var p = new MouseProfile { DPI = X, Polling = Rates[rate] }; Describe("ajazz-" + dev.Product.ToString("x4"), false, Steps(50, Max, 50), new[] { 125, 500, 1000 }, p.Polling);
            Offer("sleep", block[52] * 60, Extra.Minutes(Extra.Range(0, 100)), v => Store(b => b[52] = (byte)(v / 60))); return p; // 0 is never
        }
        public override Power Battery()
        {
            for (int i = 0; i < 2; i++) { var q = new byte[64]; new byte[] { 0xF0, 0x30, 1 }.CopyTo(q, 0); pipe.Write(q); try { var r = Wait(240, b => b[0] == 0xF0 && b[1] == 0x30 && b[8] != 0); return Power.Of(r[8], r[9] != 0); } catch { } } return null; // an empty one is a notice, not an answer
        }
        /// <summary>Sends the block as it is now with one change in it.</summary>
        void Store(Action<byte[]> change)
        {
            if (block.Skip(25).Take(23).Any(x => x != 0)) throw new Refused(); // the write clears these, so there must be nothing in them
            var q = new byte[64]; new byte[] { 0xF0, 0x0F, 1, 0x0A, 0x2F }.CopyTo(q, 0); Array.Copy(block, 9, q, 9, 16); Array.Copy(block, 48, q, 48, 7); change(q); pipe.Write(q); block = q; Settle.For(250);
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI || w.Polling != now.Polling) Store(b => { b[10] = (byte)(Array.IndexOf(Rates, w.Polling) + 1); int at = 13 + 2 * (b[12] - 1); b[at] = (byte)w.DPI; b[at + 1] = (byte)(w.DPI >> 8); });
        }
    }

    /// <summary>AJ200 and AJ200P with the AI button. Settings and the DPI table are read whole and written back whole, for the profile in use.</summary>
    public class AjazzAi : MakerMouse
    {
        class Model { public string Name; public int Sensor, Max, Slowest = 125, Fastest; public bool Wheel; public int[] Cable, Air; }
        static readonly Model[] Models =
        {
            new Model { Name = "AJ200 NL AI MC", Sensor = 3311, Max = 24000, Fastest = 1000, Cable = new[] { 0xED03 }, Air = new[] { 0xED05 } }, new Model { Name = "AJ200P NL AI MC", Sensor = 3311, Max = 26000, Fastest = 1000, Cable = new[] { 0xED06 }, Air = new[] { 0xED00 } },
            new Model { Name = "AJ200 NL AI PRO+", Sensor = 3395, Max = 32000, Fastest = 4000, Cable = new[] { 0xED07 }, Air = new[] { 0xED08, 0xFC08 } }, new Model { Name = "AJ200P NL AI ULTRA", Sensor = 3950, Max = 42000, Fastest = 4000, Cable = new[] { 0xED09 }, Air = new[] { 0xED0A, 0xFC0A } },
            new Model { Name = "AJ200P NL AI ULTRA+", Sensor = 3950, Max = 42000, Slowest = 250, Fastest = 8000, Wheel = true, Cable = new[] { 0xED0B }, Air = new[] { 0xED0C, 0xFC0C } }, new Model { Name = "AJ200P NL AI ULTRA-3955", Sensor = 3955, Max = 80000, Fastest = 4000, Cable = new[] { 0xED1D }, Air = new[] { 0xED1E } },
            new Model { Name = "AJ200P NL AI ULTRA", Sensor = 3955, Max = 80000, Fastest = 8000, Cable = new int[0], Air = new[] { 0xFC1E } }, new Model { Name = "AJ200P AI MASTER", Sensor = 3955, Max = 80000, Fastest = 8000, Wheel = true, Cable = new[] { 0xED1B }, Air = new[] { 0xED1C, 0xFC1C } },
            new Model { Name = "AJ200P NL AI S ULTRA", Sensor = 3955, Max = 80000, Fastest = 8000, Cable = new[] { 0xED25 }, Air = new[] { 0xED26, 0xFC26 } },
        };
        static Model Find(int product) { return Models.FirstOrDefault(m => m.Cable.Contains(product) || m.Air.Contains(product)); }
        public static bool Knows(int product) { return Find(product) != null; } public static bool Wireless(int product) { return Models.Any(m => m.Air.Contains(product)); }
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }; static readonly byte[] Codes = { 8, 4, 2, 1, 16, 32, 64 };

        readonly Model model; byte[] info, settings, table;
        public AjazzAi(IBus bus, Device d) : base(bus, d, true) { model = Find(d.Product); }
        protected override string Name { get { return "Ajazz " + model.Name; } } protected override string Url { get { return AjazzMakers.Url; } }
        bool Fine { get { return model.Sensor == 3955; } } int FirstLod { get { return model.Sensor == 3395 ? 1 : 0; } } int RateAt { get { return info[16] == 1 ? 0 : 1; } } int StageAt { get { return settings[3] * (Fine ? 8 : 6); } }

        /// <summary>13 tells the state, 17 and 19 read settings and DPI, 18 and 1A write them. Only the DPI answer leaves its status byte out of the length.</summary>
        byte[] Ask(byte command, byte[] v, int answer)
        {
            if (command != 0x13 && command != 0x17 && command != 0x18 && command != 0x19 && command != 0x1A) throw new Exception("Command not allowed"); var q = new byte[dev.Output]; q[0] = 0x0B; q[1] = command; q[2] = (byte)v.Length; v.CopyTo(q, 3); pipe.Write(q);
            var r = Wait(900, b => (b[0] == 0x0A || b[0] == 0x0B) && b[1] == command); if (r[3] != 0 || answer > 0 && r[2] != answer + (command == 0x19 ? 0 : 1)) throw new Refused(); return r.Skip(4).Take(answer).ToArray();
        }
        byte[] State() { var i = Ask(0x13, new byte[0], 54); if (i[17] > 4) throw new Refused(); return i; }
        void Decode(byte[] t, int o, out int x, out int y)
        {
            if (Fine) { x = (t[o] & 15) << 16 | t[o + 2] << 8 | t[o + 1]; y = t[o] >> 4 << 16 | t[o + 4] << 8 | t[o + 3]; } else { x = ((t[o + 2] >> 6 << 8) + t[o] + 1) * 50; y = ((t[o + 2] >> 2 & 3) * 256 + t[o + 1] + 1) * 50; }
        }
        protected override MouseProfile Values()
        {
            info = State(); settings = Ask(0x17, new byte[0], 30 + (model.Sensor == 3311 ? 0 : 1) + (model.Wheel ? 8 : 0)); table = Ask(0x19, new byte[0], Fine ? 64 : 48); if (State()[17] != info[17]) throw new Refused(); // the profile button was pressed in between
            int rate = Array.IndexOf(Codes, settings[RateAt]); if (settings[2] < 1 || settings[2] > 8 || settings[3] >= settings[2] || rate < 0) throw new Refused(); int x, y; Decode(table, StageAt, out x, out y); if (x < 1 || x > model.Max || y < 1 || y > model.Max) throw new Refused(); X = x; Y = y;
            var p = new MouseProfile { DPI = x, Polling = Rates[rate] }; string[] lods = model.Sensor == 3311 ? null : new[] { "Low", "Medium", "High" }.Skip(FirstLod).ToArray(); int lod = settings[6] - FirstLod; if (lods != null && lod >= 0 && lod < lods.Length) p.LOD = lod; else lods = null;
            bool cable = info[16] != 1; Describe("ajazz-" + dev.Product.ToString("x4"), false, Steps(50, model.Max, 50), Rates.Where(r => cable ? r <= (model.Sensor == 3311 ? 1000 : 8000) : r >= model.Slowest && r <= model.Fastest).ToArray(), p.Polling, lods);
            Offer("debounce", settings[7], Extra.Range(0, 20), v => Change(b => b[7] = (byte)v)); Offer("motion", settings[8], Extra.OffOn, v => Change(b => b[8] = (byte)v)); Offer("snap", settings[10], Extra.OffOn, v => Change(b => b[10] = (byte)v));
            Offer("perf", 1 - settings[15], Extra.OffOn, v => Change(b => b[15] = (byte)(1 - v))); // the mouse stores the opposite: 1 lets the sensor save power
            Offer("sleep", settings[25] * 10, new[] { 10, 30, 60, 120, 180, 300, 900, 1800 }, v => Change(b => { b[25] = (byte)(v / 10); b[26] = (byte)(v / 10 + 6); })); return p; // deep sleep follows a minute later, as the maker's program sets it
        }
        /// <summary>The charging flag only means something on the cable.</summary>
        public override Power Battery() { return Power.Of(info[14], info[16] != 1 && info[13] < 2 ? info[13] == 1 && info[14] < 100 : (bool?)null); }
        void Put(byte command, byte[] v) { if (State()[17] != info[17]) throw new Refused(); Ask(command, v, 0); Settle.For(250); }
        void Change(Action<byte[]> change) { var s = (byte[])settings.Clone(); change(s); if (!s.SequenceEqual(settings)) { Put(0x18, s); settings = s; } }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI)
            {
                var t = (byte[])table.Clone(); int o = StageAt, v = w.DPI, c = v / 50 - 1; if (Fine) { t[o] = (byte)((v >> 16) * 17); t[o + 1] = t[o + 3] = (byte)v; t[o + 2] = t[o + 4] = (byte)(v >> 8); } else { t[o] = t[o + 1] = (byte)c; t[o + 2] = (byte)(t[o + 2] & 0x33 | (c >> 8) * 0x44); } Put(0x1A, t);
            }
            Change(s => { if (w.Polling != now.Polling) s[RateAt] = Codes[Array.IndexOf(Rates, w.Polling)]; if (Info.Lods != null && w.LOD != now.LOD) s[6] = (byte)(w.LOD + FirstLod); });
        }
    }

    /// <summary>Simulated Ajazz mice of both kinds.</summary>
    public class SimAjazz : IFake
    {
        public int Vendor = 0xA8A5, Pid = 0x2167, Lost = 1; public byte Cell = 82, Plug; public bool On = true, Deaf; public List<string> Log = new List<string>(); public byte[] Block = new byte[64], State = new byte[54], Settings, Table;
        public SimAjazz() { new byte[] { 0xF0, 0x0E, 1, 0, 0, 0, 0, 0, 0, 3, 4, 6, 2, 0x90, 1, 0x20, 3, 0x40, 6, 0x80, 0x0C, 0x88, 0x13, 0xE0, 0x2E }.CopyTo(Block, 0); new byte[] { 0, 1, 53, 8, 10, 0, 16 }.CopyTo(Block, 48); }
        public static SimAjazz Ai(int pid, int settings, bool fine)
        {
            var s = new SimAjazz { Vendor = 0x363C, Pid = pid, Settings = Enumerable.Range(0, settings).Select(i => (byte)(100 + i)).ToArray(), Table = new byte[fine ? 64 : 48] }; new byte[] { 1, 2, 5, 1, 9, 9, 1, 4, 1, 0, 0, 0 }.CopyTo(s.Settings, 0); s.State[14] = 82; s.State[16] = 1; s.State[17] = 2;
            for (int i = 0; i < 8; i++) if (fine) new byte[] { 0, 0x20, 3, 0x20, 3, 1, 2, (byte)i }.CopyTo(s.Table, 8 * i); else new byte[] { 15, 15, 0x11, 1, 2, (byte)i }.CopyTo(s.Table, 6 * i); return s;
        }
        public Device Device { get { return Vendor == 0x363C ? new Device { Path = "sim-ajazz", Name = "AJAZZ", Vendor = Vendor, Product = Pid, Page = 0xFFA0, Usage = 2, Input = 128, Output = 128 } : new Device { Path = "sim-ajazz", Name = "AJAZZ", Vendor = Vendor, Product = Pid, Page = 0xFF01, Usage = 0x10, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimAjazz s; readonly Queue<byte[]> answers = new Queue<byte[]>(); public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (answers.Count == 0) throw new Exception("HID timeout"); return answers.Dequeue(); }
            public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m)); if (!s.On || m.Length != s.Device.Output) return; var r = new byte[m.Length];
                if (s.Settings == null)
                {
                    if (m[0] != 0xF0) return; if (m[1] == 0x0E) { if (s.Lost-- > 0) return; var note = new byte[64]; note[0] = 0xF0; note[1] = 0x30; answers.Enqueue(note); answers.Enqueue((byte[])s.Block.Clone()); } else if (m[1] == 0x30 && m[2] == 1) { answers.Enqueue(new byte[64]); r[0] = 0xF0; r[1] = 0x30; r[8] = s.Cell; r[9] = s.Plug; answers.Enqueue(r); } else if (m[1] == 0x0F && !s.Deaf) { s.Block = (byte[])m.Clone(); s.Block[1] = 0x0E; s.Block[3] = s.Block[4] = 0; } return;
                }
                if (m[0] != 0x0B) return; r[0] = 0x0A; r[1] = m[1]; byte[] v = m[1] == 0x13 ? s.State : m[1] == 0x17 ? s.Settings : m[1] == 0x19 ? s.Table : new byte[0]; var into = m[1] == 0x18 ? s.Settings : m[1] == 0x1A ? s.Table : null;
                if (into != null) { if (m[2] != into.Length) r[3] = 1; else if (!s.Deaf) Array.Copy(m, 3, into, 0, into.Length); } r[2] = (byte)(v.Length + (m[1] == 0x19 ? 0 : 1)); v.CopyTo(r, 4); answers.Enqueue(new byte[128]); answers.Enqueue(r);
            }
        }
    }
}
