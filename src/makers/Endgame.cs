using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Endgame Gear. OP1 8K, XM2 8K, EL1 and the 4K wireless mice hand over all settings as one block. OP1we and XM2we keep them in memory rows, asked on one interface and answered on another.
    /// Left out: XM1r and the first OP1 and OP1 RGB. They have to be unlocked before reading, and nothing is known that locks them again.
    /// </summary>
    public static class EndgameMakers
    {
        static readonly int[] Rows = { 0x1960, 0x1961, 0x1962, 0x1968, 0x1970, 0x1972, 0x1982 };
        public static readonly Maker[] List =
        {
            // some USB numbers were used for both kinds; report A1 marks the block kind. Its usage page is not published
            new Maker { Owns = d => d.Vendor == 0x3367 && EndgameBlock.Knows(d.Product) && d.Feature >= 1041 && d.FeatureIds.Contains(0xA1), Air = d => d.Product == EndgameBlock.Dongle, Shared = d => d.Page == 1 && (d.Usage == 2 || d.Usage == 6), Open = (b, d) => new EndgameBlock(b, d) },
            new Maker { Owns = d => d.Vendor == 0x3367 && Rows.Contains(d.Product) && d.Page == 0xFF02 && d.Feature == 17 && d.FeatureIds.Contains(8), Air = d => d.Product != 0x1962 && d.Product != 0x1972, Open = (b, d) => new EndgameRows(b, d) },
        };
    }

    public class EndgameBlock : MakerMouse
    {
        public const int Dongle = 0x1970;
        class Model { public string Name; public int Max = 30000; public bool V2, Glass, Air, El1, Sync8k = true; }
        static readonly Dictionary<int, Model> Models = new Dictionary<int, Model>
        {
            { 0x1964, new Model { Name = "OP1 8K", Max = 26000, Sync8k = false } }, { 0x1966, new Model { Name = "XM2 8K", Max = 26000, Sync8k = false } }, { 0x1976, new Model { Name = "OP1 8K Purple Frost", Glass = true } },
            { 0x1978, new Model { Name = "OP1 8K v2", V2 = true, Glass = true } }, { 0x1980, new Model { Name = "XM2 8K v2", V2 = true, Glass = true } }, { 0x1988, new Model { Name = "EL1", Max = 40000, V2 = true, El1 = true } },
            { 0x1972, new Model { Name = "OP1w 4K", Max = 26000, Air = true } }, { 0x1968, new Model { Name = "XM2w 4K", Max = 26000, Air = true } }, { 0x1984, new Model { Name = "OP1w 4K v2", V2 = true, Glass = true, Air = true } }, { 0x1982, new Model { Name = "XM2w 4K v2", V2 = true, Glass = true, Air = true } },
        };
        public static bool Knows(int product) { return product == Dongle || Models.ContainsKey(product); }
        Model model; int number; byte[] block, heights;
        public EndgameBlock(IBus bus, Device d) : base(bus, d, false) { number = d.Product; Models.TryGetValue(number, out model); }
        protected override string Name { get { return "Endgame Gear " + (model == null ? "OP1w/XM2w 4K" : model.Name); } } protected override string Url { get { return "https://www.endgamegear.com/"; } }
        static void Nap(int ms) { Thread.Sleep(ms * MouseSession.Pace); }

        /// <summary>Report A1: 0E asks who the mouse is, 12 loads its settings, 14 and 15 change the sensor and the power part. Next to these is a factory reset, so nothing else goes through.</summary>
        void Tell(byte command, int len = 0, byte[] data = null)
        {
            if (command != 0x0E && command != 0x12 && !(model != null && model.Air && data != null && (command == 0x14 || command == 0x15))) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; q[0] = 0xA1; q[1] = command; if (data != null) { q[2] = 0x0F; q[3] = (byte)len; data.CopyTo(q, 16); } if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        byte[] Hear(byte id) { var r = new byte[dev.Feature]; r[0] = id; return pipe.GetFeature(r) ? r : null; } // byte 1: 1 done, 3 busy, 7 refused, 8 mouse out of reach
        void Done()
        {
            for (int i = 0, pause = 60; i < 8; i++) { var r = Hear(0xA1); if (r != null && r[1] == 1) return; if (r != null && r[1] != 3 && i > 1) { if (r[1] == 7) throw new Refused(); break; } Nap(pause); pause = Math.Min(pause * 2, 400); }
            throw new Exception("마우스 응답 없음");
        }
        static int Word(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        bool Sane(int dpi) { return dpi >= (model.El1 ? 1 : 10) && dpi <= model.Max; }
        /// <summary>The receiver has the same USB number whichever mouse is paired, and the two generations store their values differently.</summary>
        void Meet()
        {
            Tell(0x0E); Nap(150);
            for (int i = 0; i < 3; i++) { var r = Hear(0xA1); if (r != null && r[1] == 1 && Word(r, 16) == 0x3367) { number = Word(r, 18); if (!Models.TryGetValue(number, out model) || !model.Air) { model = null; throw new Refused(); } return; } if (r == null || r[1] != 1 && r[1] != 3) break; Nap(200 * (i + 1)); }
            throw new Exception("마우스 응답 없음");
        }
        byte[] Load()
        {
            bool heard = false;
            for (int turn = 0; turn < 3; turn++)
            {
                Tell(0x12); Nap(80);
                for (int i = 0, pause = 60; i < 4; i++) { foreach (byte id in new byte[] { 0xA1, 0xA0 }) { var r = Hear(id); if (r == null || r[1] != 1) continue; heard = true; if (r[30] >= 1 && r[30] <= 4 && r[21] != 0 && Sane(Word(r, 52))) return r; } Nap(pause); pause = Math.Min(pause * 2, 400); }
            }
            if (heard) throw new Refused(); throw new Exception("마우스 응답 없음");
        }

        static readonly string[] Tenths = Enumerable.Range(7, 11).Select(i => "" + i / 10 + "." + i % 10 + " mm").ToArray();
        protected override MouseProfile Values()
        {
            if (dev.Product == Dongle) Meet(); var b = block = Load(); int levels = b[30];
            for (int i = 0; i < levels; i++) if (!Sane(Word(b, 52 + i * 5)) || !Sane(Word(b, 54 + i * 5))) throw new Refused();
            X = Word(b, 52); Y = Word(b, 54); int hz = model.Air && b[21] == 0x80 ? 1000 : 8000 / b[21]; // 80: 1000 Hz with power saving
            if (model.Air && !new[] { 1000, 2000, 4000 }.Contains(hz) && !(model.V2 && hz == 125)) throw new Refused();
            bool glass = model.Glass && b[127] != 0; string[] names;
            if (glass) { names = new[] { "1.0 mm", "2.0 mm" }; heights = model.Air ? new byte[] { 1, 2 } : new byte[] { 0, 1 }; }
            else if (model.El1) { names = new[] { "0.7 mm", "1.0 mm", "1.2 mm", "1.5 mm", "1.7 mm" }; heights = new byte[] { 0xC2, 0xC7, 0xCE, 0xD2, 0xD9 }; }
            else if (model.V2) { names = Tenths; heights = Enumerable.Range(0, 11).Select(i => (byte)i).ToArray(); }
            else if (model.Air) { names = new[] { "1 mm", "2 mm" }; heights = new byte[] { 1, 2 }; }
            else { names = new[] { "0.7 mm", "1 mm", "2 mm" }; heights = new byte[] { 0, 1, 2 }; }
            int h = Array.IndexOf(heights, b[25]); var p = new MouseProfile { DPI = X, Polling = hz, LOD = Math.Max(h, 0) }; bool sw = !model.El1 && b[28] < 2 && b[27] < 2 && b[26] < 2; if (sw) { p.Motion = b[28] == 1; p.Hyper = b[27] == 1; p.Snap = b[26] == 1; } // on the EL1 the ripple byte is something else
            // glass mode sets the rate by itself
            var rates = glass ? new int[0] : model.Air ? model.V2 ? new[] { 125, 1000, 2000, 4000 } : new[] { 1000, 2000, 4000 } : new[] { 125, 250, 500, 1000, 2000, 4000, 8000 };
            // the mouse does not say which DPI stage is in use. One stage: known. All alike: the value is known, but not which one to change. Otherwise the first is shown and nothing can be changed
            bool one = levels == 1, alike = Enumerable.Range(0, levels).All(i => Word(b, 52 + i * 5) == X && Word(b, 54 + i * 5) == Y);
            var steps = !one ? new int[0] : model.V2 ? Steps(10, 10000, 10).Concat(Steps(10050, model.Max, 50)) : Steps(50, model.Max, 50);
            Describe("endgame-" + number.ToString("x4"), false, steps, rates, hz, h < 0 ? null : names, sw ? Three : null, !one && !alike); Extras(!sw); return p;
        }
        static readonly byte[] Clicks = { 8, 0xF0, 0xF1 };
        /// <summary>22 holds filters bit by bit: 1 slam click, 10 jitter, on the second 4K mice 40 for the highest frame rate, which the others keep in 129. 77 and 84 are how the left and right button are read: F0 and F1 are the two GX modes, a small number is a filter time.</summary>
        void Extras(bool loose)
        {
            Action<int> sent = v => { }; Offer("slam", block[22] & 1, Extra.OffOn, sent); if (Jitter) Offer("jitter", block[22] >> 4 & 1, Extra.OffOn, sent); if (model.V2) Offer("perf", model.Air ? block[22] >> 6 & 1 : block[129], Extra.OffOn, sent); // Write puts all of these into the block at once
            foreach (int at in new[] { 77, 84 }) { int v = block[at]; Offer(at == 77 ? "clickL" : "clickR", v <= 25 ? 0 : Array.IndexOf(Clicks, (byte)v), new[] { 0, 1, 2 }, sent, new[] { "Standard", "GX Safe", "GX Speed" }); }
            if (!loose) return; Offer("motion", block[28], Extra.OffOn, sent); if (!model.El1) Offer("ripple", block[27], Extra.OffOn, sent); Offer("snap", block[26], Extra.OffOn, sent);
        }
        bool Jitter { get { return !model.El1 && !(model.Air && model.V2); } }
        static void Bit(byte[] b, int mask, int v) { if (v >= 0) b[22] = (byte)(v == 1 ? b[22] | mask : b[22] & ~mask); }
        void Put(byte[] b, MouseProfile w, MouseProfile now)
        {
            Func<string, int> fresh = k => { int v = w.Ask(k, -1); return v == now.Ask(k, -1) ? -1 : v; }; // -1: leave it as it is
            Bit(b, 1, fresh("slam")); Bit(b, 0x10, fresh("jitter")); int perf = fresh("perf"), l = fresh("clickL"), r = fresh("clickR"), m = fresh("motion"), n = fresh("ripple"), s = fresh("snap"); if (model.Air) Bit(b, 0x40, perf); else if (perf >= 0) b[129] = (byte)perf;
            if (l >= 0) b[77] = Clicks[l]; if (r >= 0) b[84] = Clicks[r]; if (m >= 0) b[28] = (byte)m; if (n >= 0) b[27] = (byte)n; if (s >= 0) b[26] = (byte)s;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (!model.Sync8k && (w.Motion || w.Ask("motion", 0) == 1) && w.Polling == 8000) throw new Exception("프로필 값이 올바르지 않습니다."); // the first 8K mice cannot do both at once
            var b = (byte[])block.Clone(); if (w.DPI != now.DPI) { b[51] = 0; b[52] = b[54] = (byte)w.DPI; b[53] = b[55] = (byte)(w.DPI >> 8); } if (w.Polling != now.Polling) b[21] = (byte)(8000 / w.Polling); if (Info.Lods != null && w.LOD != now.LOD) b[25] = heights[w.LOD];
            if (Info.Toggles.Length > 0) { if (w.Motion != now.Motion) b[28] = (byte)(w.Motion ? 1 : 0); if (w.Hyper != now.Hyper) b[27] = (byte)(w.Hyper ? 1 : 0); if (w.Snap != now.Snap) b[26] = (byte)(w.Snap ? 1 : 0); } Put(b, w, now);
            if (!model.Air) { b[0] = 0xA0; b[1] = 0x11; if (!pipe.SetFeature(b)) throw new Exception("마우스 응답 없음"); Nap(300); Done(); return; }
            // the 4K mice take parts of the block; only a part that changed is sent, and the buttons never are
            foreach (byte part in new byte[] { 0x14, 0x15 }) { var d = Part(b, part); if (d.SequenceEqual(Part(block, part))) continue; Tell(part, part == 0x14 ? 28 : 10, d); Nap(150); Done(); }
        }
        byte[] Part(byte[] b, byte part)
        {
            if (part == 0x14) return new[] { 23, 24, 25, 26, 27, 17, 30, 29 }.Select(i => b[i]).Concat(b.Skip(51).Take(20)).ToArray();
            return new[] { 28, 21, 22, 20, 77, 84, 91, 98, 105, 19 }.Concat(model.Glass ? new[] { 127 } : new int[0]).Select(i => b[i]).ToArray();
        }
    }

    public class EndgameRows : MakerMouse
    {
        readonly Device ear; readonly IPipe hear; int stage; byte[] row;
        public EndgameRows(IBus bus, Device d) : base(bus, d, false)
        {
            // answers come on a second interface of the same mouse. With two equal mice there is no telling whose is whose
            try { var all = bus.List().Where(x => x.Vendor == d.Vendor && x.Product == d.Product).ToArray(); var ears = all.Where(x => x.Page == 0xFF01 && x.Input == 17).ToArray(); if (ears.Length != 1 || all.Any(x => x.FeatureIds.Contains(0xA1))) throw new Exception("마우스 응답 없음"); ear = ears[0]; hear = bus.Open(ear, true); }
            catch { pipe.Dispose(); throw; }
        }
        public override void Dispose() { hear.Dispose(); base.Dispose(); }
        protected override string Name { get { return dev.Product == 0x1960 || dev.Product == 0x1968 || dev.Product == 0x1982 ? "Endgame Gear XM2we" : "Endgame Gear OP1we"; } } protected override string Url { get { return "https://www.endgamegear.com/"; } }
        /// <summary>4 asks for the level and a charging flag. Once only, and an empty one is a notice, not an answer.</summary>
        public override Power Battery() { var r = Trade(4, 0, 0, null); return Power.Of(r[6], r[7] != 0); }
        /// <summary>Report 8: command, 0, address, length, data; all 17 bytes add up to 0x55. The answer is report 9 in the same order.</summary>
        byte[] Trade(byte cmd, int at, int len, byte[] data)
        {
            if (cmd != 8 && cmd != 4 && !(cmd == 7 && (at == 0 || at == 10) && len == 2 || cmd == 7 && at >= 12 && at < 44 && at % 4 == 0 && len == 4)) throw new Exception("Command not allowed");
            var q = new byte[17]; q[0] = 8; q[1] = cmd; q[4] = (byte)at; q[5] = (byte)len; if (data != null) data.CopyTo(q, 6); q[16] = (byte)(0x55 - q.Sum(x => x));
            for (int turn = cmd == 4 ? 1 : 0; turn < 2; turn++)
            {
                if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); var until = DateTime.UtcNow.AddMilliseconds(cmd == 4 ? 450 : 900);
                while (true) { int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; byte[] r; try { r = hear.Read(ear.Input, left); } catch { break; } if (r[0] != 9 || r[1] != cmd || cmd == 4 && r[2] == 0 && r[6] == 0 || cmd == 8 && (r[4] != q[4] || r[5] != q[5])) continue; if (r[2] != 0) throw new Refused(); Thread.Sleep(35 * MouseSession.Pace); return r; }
            }
            throw new Exception("마우스 응답 없음");
        }
        byte[] Get(int at, int len) { return Trade(8, at, len, null).Skip(6).Take(len).ToArray(); }
        static int Value(byte[] b, int i) { return (b[i] + b[i + 1] & 255) == 0x55 ? b[i] : -1; }
        void Put(int at, int v) { Trade(7, at, 2, new[] { (byte)v, (byte)(0x55 - v) }); Thread.Sleep((at == 0 ? 120 : 40) * MouseSession.Pace); }
        protected override MouseProfile Values()
        {
            var a = Get(0, 6); int code = Value(a, 0), count = Value(a, 2), h = Value(Get(10, 2), 0) - 1; stage = Value(a, 4); if (!new[] { 1, 2, 4, 8 }.Contains(code) || count < 1 || count > 8 || stage < 0 || stage >= count) throw new Refused();
            row = Get(12 + stage * 4, 4); if ((row.Sum(x => x) & 255) != 0x55 || row[2] != 0) throw new Refused(); // what the third byte means is not known, so a mouse that uses it is left alone
            X = row[0] * 50 + 50; Y = row[1] * 50 + 50; bool known = h == 0 || h == 1; Describe("endgame-we-" + dev.Product.ToString("x4"), false, Steps(50, 12800, 50), new[] { 125, 250, 500, 1000 }, 1000 / code, known ? new[] { "Medium", "High" } : null); return new MouseProfile { DPI = X, Polling = 1000 / code, LOD = known ? h : 0 };
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { byte v = (byte)(w.DPI / 50 - 1); Trade(7, 12 + stage * 4, 4, new byte[] { v, v, 0, (byte)(0x55 - v - v) }); Thread.Sleep(40 * MouseSession.Pace); }
            if (w.Polling != now.Polling) Put(0, 1000 / w.Polling); if (Info.Lods != null && w.LOD != now.LOD) Put(10, w.LOD + 1);
        }
    }

    /// <summary>Simulated mice of the block kind. Log holds the first bytes of each request.</summary>
    public class SimEndgame : IFake
    {
        public int Pid = 0x1964, Paired = 0x1984, Busy = 1; public bool On = true, Deaf; public byte[] Block = new byte[1041], Sent; public List<string> Log = new List<string>();
        public SimEndgame() { for (int i = 16; i < 1041; i++) Block[i] = (byte)(i * 5 + 1); Block[0] = 0xA0; Block[1] = 1; Block[21] = 8; Block[22] = 1; new byte[] { 1, 1, 0, 0, 1, 0, 1 }.CopyTo(Block, 24); for (int i = 0; i < 4; i++) Stage(i, 400 << i); Stage(0, 800); Block[127] = Block[129] = 0; Block[77] = 4; Block[84] = 0xF0; } // 1000 Hz, second height, Motion Sync, one stage
        public void Stage(int i, int v) { Block[51 + i * 5] = 0; Block[52 + i * 5] = Block[54 + i * 5] = (byte)v; Block[53 + i * 5] = Block[55 + i * 5] = (byte)(v >> 8); }
        public Device Device { get { return new Device { Path = "sim-endgame", Name = "Endgame Gear", Vendor = 0x3367, Product = Pid, Page = 0xFF01, Usage = 2, Feature = 1041, FeatureIds = new[] { 0xA0, 0xA1 } }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimEndgame s; byte[] last; int busy; public void Dispose() { } public void Write(byte[] m) { throw new Exception(); } public byte[] Read(int n) { throw new Exception(); } public byte[] Read(int n, int ms) { throw new Exception(); }
            public bool GetFeature(byte[] b) { if (last == null) return false; if (busy > 0) { busy--; b[1] = 3; return true; } if (b[0] == 0xA1 && last == s.Block) { b[1] = 1; return true; } last.CopyTo(b, 0); return true; } // the block itself comes on A0
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 8)); if (m.Length != 1041) return false; busy = s.Busy; last = new byte[1041]; last[0] = 0xA1; last[1] = (byte)(s.On ? 1 : 8); if (!s.On) return true; int pid = s.Pid == 0x1970 ? s.Paired : s.Pid; bool air = pid == 0x1984 || pid == 0x1972 || pid == 0x1968 || pid == 0x1982;
                if (m[0] == 0xA1 && m[1] == 0x12) last = s.Block; else if (m[0] == 0xA1 && m[1] == 0x0E) { last[16] = 0x67; last[17] = 0x33; last[18] = (byte)s.Paired; last[19] = (byte)(s.Paired >> 8); }
                else if (m[0] == 0xA0 && m[1] == 0x11 && !air) { s.Sent = m; if (!s.Deaf) Array.Copy(m, 16, s.Block, 16, 1025); }
                else if (m[0] == 0xA1 && air && m[2] == 0x0F && (m[1] == 0x14 && m[3] == 28 || m[1] == 0x15 && m[3] == 10)) { s.Sent = m; if (s.Deaf) return true; int[] to = m[1] == 0x14 ? new[] { 23, 24, 25, 26, 27, 17, 30, 29 }.Concat(Enumerable.Range(51, 20)).ToArray() : new[] { 28, 21, 22, 20, 77, 84, 91, 98, 105, 19, 127 }; for (int i = 0; i < to.Length; i++) if (to[i] != 127 || pid == 0x1984 || pid == 0x1982) s.Block[to[i]] = m[16 + i]; }
                else last[1] = 7; return true;
            }
        }
    }

    /// <summary>A simulated OP1we or XM2we: a bus of its own, because one interface takes requests and another answers.</summary>
    public class SimEndgameRows : IBus
    {
        public int Pid = 0x1962; public byte Cell = 82, Plug; public bool On = true, Deaf; public byte[] Memory = new byte[256]; public List<string> Log = new List<string>(); readonly Queue<byte[]> q = new Queue<byte[]>(); public readonly List<Device> More = new List<Device>();
        public SimEndgameRows() { for (int i = 0; i < 256; i++) Memory[i] = (byte)(i * 3); new byte[] { 1, 0x54, 4, 0x51, 1, 0x54 }.CopyTo(Memory, 0); new byte[] { 2, 0x53, 7, 7, 0, 0x47, 15, 15, 0, 0x37, 63, 63, 0, 0xD7 }.CopyTo(Memory, 10); }
        public Device Device { get { return new Device { Path = "sim-we-ask", Name = "OP1we", Vendor = 0x3367, Product = Pid, Page = 0xFF02, Usage = 2, Feature = 17, FeatureIds = new[] { 8 } }; } } public Device Ear { get { return new Device { Path = "sim-we-hear", Name = "OP1we", Vendor = 0x3367, Product = Pid, Page = 0xFF01, Usage = 1, Input = 17 }; } }
        public List<Device> List() { return new[] { Device, Ear }.Concat(More).ToList(); } public IPipe Open(Device d, bool ov) { return new P { s = this, asks = d.Page == 0xFF02 }; }
        class P : IPipe
        {
            public SimEndgameRows s; public bool asks; public void Dispose() { } public void Write(byte[] m) { throw new Exception(); } public bool GetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (asks || s.q.Count == 0) throw new Exception("HID timeout"); return s.q.Dequeue(); }
            public bool SetFeature(byte[] m)
            {
                if (!asks || m.Length != 17) return false; s.Log.Add(BitConverter.ToString(m, 1)); if (!s.On || m[0] != 8 || (m.Sum(x => x) & 255) != 0x55) return true; var note = new byte[17]; note[0] = 9; note[1] = 4; s.q.Enqueue(note); var r = (byte[])m.Clone(); r[0] = 9; if (m[1] == 4) { r[6] = s.Cell; r[7] = s.Plug; } else if (m[1] == 8) Array.Copy(s.Memory, m[4], r, 6, m[5]); else if (m[1] == 7 && !s.Deaf) Array.Copy(m, 6, s.Memory, m[4], m[5]); s.q.Enqueue(r); return true;
            }
        }
    }
}
