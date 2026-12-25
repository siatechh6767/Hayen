using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>The known MCHOSE mice. Receivers are shared by many models, so the mouse behind them has to say what it is.</summary>
    public static class MchoseModels
    {
        public class Model { public string Name; public int[] Ids; public int Max, First, Top = 8000; public string[] Lods; public bool Two, Apart; }
        static readonly string[] L2 = { "1 mm", "2 mm" }, L3 = { "0.7 mm", "1 mm", "2 mm" }, L5 = { "0.7 mm", "0.9 mm", "1.2 mm", "1.4 mm", "1.7 mm" };
        static Model M(string name, int max, string[] lods, params int[] ids) { return new Model { Name = name, Max = max, Lods = lods, Ids = ids }; }
        /// <summary>First: the number of the lowest lift-off step. Two: separate X and Y tables.</summary>
        public static readonly Model[] Old =
        {
            new Model { Name = "A7 V2 Pro", Max = 26000, Lods = L2, First = 1, Ids = new[] { 0x4018 } }, M("A7 V2 Pro+", 26000, L2, 0x4023), M("A7 V2 Ultra", 42000, L3, 0x4019), M("A7 V2 Ultra+", 42000, L3, 0x4021), M("A7 Ultra", 42000, L3, 0x1011, 0x0011), M("L7 Pro", 26000, L2, 0x00B0),
            new Model { Name = "L7 Pro+", Max = 26000, Lods = L2, First = 1, Ids = new[] { 0x4015 } }, new Model { Name = "L7 Ultra", Max = 42000, Lods = L3, Two = true, Ids = new[] { 0x00B1 } }, new Model { Name = "L7 Ultra+", Max = 42000, Lods = L3, Two = true, Ids = new[] { 0x4016 } },
        };
        /// <summary>Apart: the lift-off step has its own command.</summary>
        public static readonly Model[] New = Load();
        static Model[] Load()
        {
            var l = new[] { M("A5 V3 Pro", 26000, L2, 0x4035), M("A5 V3 Ultra+", 42000, L3, 0x4026), M("A5 V3 Ultra+ (3955)", 50000, L5, 0x4034), M("K7 V2 Pro+", 42000, L3, 0x4027), M("K7 V2 Ultra+", 50000, L5, 0x4028), M("A7 V3", 26000, L2, 0x4030), M("A7 V3 Pro", 42000, L3, 0x4031), M("A7 V3 Pro+", 42000, L3, 0x4032), M("A7 V3 Ultra+", 50000, L5, 0x4033), M("K5 Pro", 26000, L2, 0x4037), M("K5 Ultra", 50000, L5, 0x4038), M("R7 Ultra", 50000, L5, 0x4036), M("V7", 26000, L2, 0x402A), M("G3 V3", 12000, L2, 0x4029) };
            foreach (var m in l) m.Apart = m.Lods == L5; return l;
        }
        public static Model ById(Model[] l, int id) { return l.FirstOrDefault(m => m.Ids.Contains(id)); }
        /// <summary>The longest name first, so that "A7 V2 Ultra+" is not taken for "A7 V2 Ultra".</summary>
        public static Model ByName(Model[] l, string name) { return l.OrderByDescending(m => m.Name.Length).FirstOrDefault(m => name.IndexOf(m.Name, StringComparison.OrdinalIgnoreCase) >= 0); }
        static readonly int[] OldLinks = { 0x100B, 0x100A, 0x1020 }, Older = { 0x1020, 0x0011, 0x1011, 0x00B1 }, NewLinks = { 0x1014, 0x1018, 0x1016 };
        public static bool IsOld(Device d) { return d.Page == 0xFF01 && d.Usage == 1 && d.Feature >= 65 && (d.Vendor == 0x3837 && (OldLinks.Contains(d.Product) || d.Product >= 0x4000 && ById(Old, d.Product) != null) || d.Vendor == 0x5253 && Older.Contains(d.Product)); }
        public static bool IsNew(Device d) { return d.Vendor == 0x3837 && d.Page == 0xFF01 && d.Usage == 1 && d.Input == 64 && d.Output == 64 && (NewLinks.Contains(d.Product) || ById(New, d.Product) != null); }
        public static bool IsA5(Device d) { return d.Vendor == 0x2023 && (d.Product == 0xF013 || d.Product == 0xF015 || d.Product == 0xF019) && d.Page == 0xFFFF && d.Feature == 65 && d.FeatureIds.Length < 2; }
        /// <summary>Scales the waits, so that tests do not have to sit through them.</summary>
        public static double Pace = 1; public static void Nap(int ms) { Thread.Sleep((int)(ms * Pace)); }
    }

    /// <summary>MCHOSE has used three protocols: the first A5 Pro Max, the A7 V2 and L7 generation, and the A7 V3 generation, of which only reading is proven.</summary>
    public static class MchoseMakers
    {
        public const string Url = "https://mchose.com/"; public static readonly string[] Modes = { "Performance", "eSports", "Ultra" };
        public static readonly Maker[] List =
        {
            new Maker { Owns = MchoseModels.IsOld, Air = d => MchoseModels.ById(MchoseModels.Old, d.Product) == null, Open = (b, d) => new MchoseMouse(b, d) },
            new Maker { Owns = MchoseModels.IsNew, Air = d => MchoseModels.ById(MchoseModels.New, d.Product) == null, Open = (b, d) => new MchoseV3(b, d) },
            new Maker { Owns = MchoseModels.IsA5, Air = d => d.Product != 0xF019, Open = (b, d) => new MchoseA5(b, d) },
        };
    }

    public class MchoseMouse : MakerMouse
    {
        readonly bool wired; MchoseModels.Model model; byte[] block, cell; int link, stage;
        public MchoseMouse(IBus bus, Device d) : base(bus, d, false) { model = MchoseModels.ById(MchoseModels.Old, d.Product); wired = model != null; }
        protected override string Name { get { return model == null ? "MCHOSE" : "MCHOSE " + model.Name; } } protected override string Url { get { return MchoseMakers.Url; } }
        /// <summary>Report 11 carries 20 bytes and report 12 carries 64; every bit is inverted, and what lies beyond stays zero. Buttons (52) and profiles (58) have commands of their own that are never sent.</summary>
        void Send(byte report, params byte[] c)
        {
            if (!(report == 0x11 ? new byte[] { 6, 0x42, 0x0A } : new byte[] { 0x67, 0x57, 0x40 }).Contains(c[0])) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; q[0] = report; for (int i = 0; i < (report == 0x11 ? 20 : 64); i++) q[i + 1] = (byte)~(i < c.Length ? c[i] : 0); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        /// <summary>All commands share one reply buffer and it may be read half filled, so an answer counts once it came twice the same. Null when the mouse stays silent.</summary>
        byte[] Ask(byte report, byte command, Func<byte[], bool> fits, int tries = 10)
        {
            byte[] before = null;
            for (int i = 0; i < tries; i++)
            {
                Send(report, command); MchoseModels.Nap(90); var r = new byte[dev.Feature]; r[0] = report; if (!pipe.GetFeature(r) || (byte)~r[1] != command) continue;
                var a = r.Skip(2).Take(63).Select(x => (byte)~x).ToArray(); if (a.Take(report == 0x11 ? 19 : 63).All(x => x == 0) || !fits(a)) continue; if (before != null && a.SequenceEqual(before)) return a; before = a;
            }
            return null;
        }
        static int Word(byte[] a, int at) { return a[at] | a[at + 1] << 8; }
        byte[] Config() { var a = Ask(0x12, 0x67, x => Word(x, 4) >= 50 && Word(x, 4) <= 42000); if (a == null) throw new Exception("마우스 응답 없음"); return a; }
        /// <summary>Block: profile, then rate (high half) and DPI stage (low half) for cable and for wireless, six DPI values from 4, stages in use at 16, sensor byte at 17, buttons from 20; on the L7 Ultra Y values from 51.</summary>
        protected override MouseProfile Values()
        {
            if (!wired)
            {
                var id = cell = Ask(0x11, 6, Named); model = id == null ? MchoseModels.ByName(MchoseModels.Old, dev.Name) : MchoseModels.ById(MchoseModels.Old, Word(id, 2));
                if (model == null) { if (id == null) throw new Exception("마우스 응답 없음"); throw new Refused(); }
            }
            var p = new MouseProfile(); block = Config(); link = wired ? 1 : 2; stage = block[link] & 15; var rates = dev.Product == 0x100A ? new[] { 125, 500, 1000 } : new[] { 125, 500, 1000, 2000, 4000, 8000 }; int z = block[link] >> 4; if (block[0] > 2 || stage > 5 || z >= rates.Length || block[16] < 1 || block[16] > 6) throw new Refused();
            X = Word(block, 4 + stage * 2); Y = model.Two ? Word(block, 51 + stage * 2) : X; if (X < 50 || X > model.Max || Y < 50 || Y > model.Max) throw new Refused(); p.DPI = X; p.Polling = rates[z];
            int s = block[17], h = (s & 3) - model.First; bool high = h >= 0 && h < model.Lods.Length; if (high) p.LOD = h; p.Motion = (s & 16) != 0; p.Hyper = (s & 4) != 0; p.Snap = (s & 8) != 0;
            Describe("mchose-" + model.Ids[0].ToString("x4") + (wired ? "" : "-air"), false, Steps(50, model.Max, 50), rates, p.Polling, high ? model.Lods : null, Three);
            Offer("mode", s >> 6 == 0 ? 1 : s >> 6 == 1 ? -1 : s >> 6, new[] { 1, 2, 3 }, v => Tune(x => x[17] >> 6 == (v == 1 ? 0 : v), 0, 0, 0, 0, 0, (byte)v, 0, 0), MchoseMakers.Modes); Offer("angle", (sbyte)block[49], Extra.Range(-30, 30), v => Tune(x => (sbyte)x[49] == v, 0, 0, 0, 0, 0, 0, 1, (byte)v));
            Offer("debounce", block[18], Extra.Range(0, 20), v => { block[18] = (byte)v; Store(); }); Offer("sleep", block[19] * 60, Extra.Minutes(Extra.Range(0, 30)), v => { Send(0x11, 0x0A, (byte)(v > 0 ? 1 : 0), (byte)(v / 60)); MchoseModels.Nap(1500); block = Config(); }); return p;
        }
        /// <summary>Sends the whole block as it is now; everything that was not changed goes back as it was read.</summary>
        void Store() { Send(0x12, new byte[] { 0x57 }.Concat(block).ToArray()); MchoseModels.Nap(400); }
        /// <summary>The sensor command, which is slow to take effect. Its first byte, the lift-off step, always counts; zeros in the rest leave things alone.</summary>
        void Tune(Func<byte[], bool> done, params byte[] rest) { Tune((byte)(block[17] & 3), done, rest); }
        void Tune(byte lod, Func<byte[], bool> done, byte[] rest) { for (int i = 0; i < 3; i++) { Send(0x11, new byte[] { 0x42, lod }.Concat(rest).ToArray()); MchoseModels.Nap(2000); block = Config(); if (done(block)) return; } }
        static bool Named(byte[] x) { return Word(x, 2) != 0 && x[9] <= 100 && (Word(x, 0) == 0x3837 || Word(x, 0) == 0x5253); }
        /// <summary>The level stands next to the model number, so behind a receiver it is known already. The two L7 Ultra also say whether the mouse is there at all.</summary>
        public override Power Battery()
        {
            var a = wired ? Ask(0x11, 6, Named, 5) : cell; if (a == null) return null; int id = Word(a, 2); if (!wired && (id == 0x00B1 || id == 0x4016) && (a[8] & 8) == 0) return null; return Power.Of(a[9], a[10] < 2 ? a[10] == 1 : (bool?)null);
        }
        static void Put(byte[] b, int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            bool dpi = w.DPI != now.DPI;
            if (dpi && model.Two) // the L7 Ultra takes both axes together: link bytes, X, stages in use, FF, Y
            {
                Put(block, 4 + stage * 2, w.DPI); Put(block, 51 + stage * 2, w.DPI); Send(0x12, new byte[] { 0x40, (byte)(block[1] & 15), (byte)(block[2] & 15), block[3] }.Concat(block.Skip(4).Take(13)).Concat(new byte[] { 0xFF }).Concat(block.Skip(51).Take(12)).ToArray()); MchoseModels.Nap(400); dpi = false; if (w.Polling != now.Polling) block = Config();
            }
            if (dpi || w.Polling != now.Polling)
            {
                if (dpi) Put(block, 4 + stage * 2, w.DPI); block[link] = (byte)(Array.IndexOf(new[] { 125, 500, 1000, 2000, 4000, 8000 }, w.Polling) << 4 | stage); Store();
            }
            if (!(Info.Lods != null && w.LOD != now.LOD) && w.Motion == now.Motion && w.Hyper == now.Hyper && w.Snap == now.Snap) return;
            // the lift-off step is always part of this command; for the switches 1 is on, 2 off, 0 unchanged
            byte lod = (byte)(Info.Lods == null ? block[17] & 3 : w.LOD + model.First); Func<bool, bool, byte> sw = (a, b) => (byte)(a == b ? 0 : a ? 1 : 2);
            Tune(lod, b => (b[17] & 3) == lod && (b[17] & 16) != 0 == w.Motion && (b[17] & 4) != 0 == w.Hyper && (b[17] & 8) != 0 == w.Snap, new[] { sw(w.Hyper, now.Hyper), sw(w.Snap, now.Snap), sw(w.Motion, now.Motion) });
        }
    }

    /// <summary>The A7 V3 generation. Reading was confirmed on a real mouse, changing never was and rewrites whole tables, so this only shows the values.</summary>
    public class MchoseV3 : MakerMouse
    {
        MchoseModels.Model model;
        public MchoseV3(IBus bus, Device d) : base(bus, d, true) { model = MchoseModels.ByName(MchoseModels.New, d.Name) ?? MchoseModels.ById(MchoseModels.New, d.Product); } // the number the mouse itself reports is that of another model
        protected override string Name { get { return model == null ? "MCHOSE" : "MCHOSE " + model.Name; } } protected override string Url { get { return MchoseMakers.Url; } }
        /// <summary>Report 4D: 1, 1 (with checksum), data length, command low and high byte, two zeros, data, then all bytes from the second one on combined with XOR.</summary>
        byte[] Ask(int command, params byte[] data) { return Ask(command, 2, 1500, data); }
        byte[] Ask(int command, int tries, int ms, byte[] data)
        {
            if (command != 2 && command != 3 && command != 9 && command != 0x0900) throw new Exception("Command not allowed"); var q = new byte[dev.Output]; q[0] = 0x4D; q[1] = 1; q[2] = 1; q[3] = (byte)data.Length; q[4] = (byte)command; q[5] = (byte)(command >> 8); data.CopyTo(q, 8); q[8 + data.Length] = Sum(q);
            for (int i = 0; i < tries; i++)
            {
                pipe.Write(q); var r = Wait(ms, x => x[4] == q[4] && x[5] == q[5] && x[3] < 56 && (x[2] != 1 || x[8 + x[3]] == Sum(x)) || x[2] == 0 && x[3] == 0 && x[4] == 0 && x[5] == 0 && x[1] == 1); if (r[4] == 0 && r[5] == 0) throw new Refused();
                if (r[3] != 1 || r[8] != 0xFF) return r.Skip(8).Take(r[3]).ToArray(); Thread.Sleep(30); // a lone FF: the mouse behind the receiver cannot be reached
            }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>Byte 10 says whether the mouse is there behind its receiver.</summary>
        public override Power Battery()
        {
            var d = Ask(0x0900, 1, 500, new byte[0]); return d.Length < 14 || Air && d[10] == 0 ? null : Power.Of(d[12], d[11] < 2 ? d[11] == 1 : (bool?)null);
        }
        bool Air { get { return MchoseModels.ById(MchoseModels.New, dev.Product) == null; } }
        static byte Sum(byte[] b) { int v = 0; for (int i = 2; i < 8 + b[3]; i++) v ^= b[i]; return (byte)v; }
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); var s = Ask(2); if (s.Length < 9) throw new Refused(); var t = Ask(3, s[0], 0); if (t.Length < 17 || t[0] != s[0] || t[1] != 0 || t[2] < 1 || t[2] > 6 || t[3] >= t[2]) throw new Refused();
            X = Y = t[5 + t[3] * 2] | t[6 + t[3] * 2] << 8; if (X < 50 || X > (model == null ? 50000 : model.Max)) throw new Refused(); p.DPI = X;
            int z = s[Air ? 2 : 1] >> 4; p.Polling = z == 0 ? 125 : z > 1 && z < 7 ? new[] { 500, 1000, 2000, 4000, 8000 }[z - 2] : 0; // what 1 stands for is not known
            int h = model == null ? -1 : model.Apart ? Ask(9, s[0]).DefaultIfEmpty((byte)255).First() : s[5] >> 5 & 3; bool high = h >= 0 && h < (model == null ? 0 : model.Lods.Length); if (high) p.LOD = h; p.Motion = (s[5] & 16) != 0; p.Hyper = (s[5] & 4) != 0; p.Snap = (s[5] & 8) != 0;
            Describe("mchose-v3-" + (model == null ? dev.Product : model.Ids[0]).ToString("x4"), false, new int[0], new int[0], p.Polling, high ? model.Lods : null, Three, true);
            Offer("mode", s[5] & 3, new[] { 0, 1, 2 }, null, MchoseMakers.Modes); Offer("glass", s[5] >> 7, Extra.OffOn, null); Offer("angle", (sbyte)s[6], Extra.Range(-30, 30), null); Offer("debounce", s[7] == s[8] ? s[7] : -1, Extra.Range(0, 20), null); Offer("sleep", (s[4] & 1) == 0 || s[3] == 0 ? s[3] * 60 : -1, Extra.Minutes(Extra.Range(0, 60)), null); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now) { throw new Exception("Command not allowed"); }
    }

    /// <summary>The first A5 Pro Max: page and command in one 64-byte feature report.</summary>
    public class MchoseA5 : MakerMouse
    {
        byte profile; int stage; byte[] table;
        public MchoseA5(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "MCHOSE A5 Pro Max"; } } protected override string Url { get { return MchoseMakers.Url; } }
        int looks = 8;
        byte[] Ask(int page, int command, int length, params byte[] data)
        {
            if (command < 0x80 && !(page == 1 && new[] { 0, 1, 2, 4, 8, 9, 10 }.Contains(command)) && !(page == 0 && (command == 7 || command == 8))) throw new Exception("Command not allowed"); byte id = (byte)(dev.FeatureIds.Length == 0 ? 0 : dev.FeatureIds[0]);
            var q = new byte[65]; q[0] = id; q[3] = 2; q[4] = (byte)length; q[5] = (byte)page; q[6] = (byte)command; data.CopyTo(q, 7); bool no = false;
            for (int i = 0; i < looks; i++) { if (i % 4 == 0 && !pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); MchoseModels.Nap(34); var r = new byte[65]; r[0] = id; if (!pipe.GetFeature(r) || r[5] != page || r[6] != command) continue; if (r[1] == 0xA1) return r.Skip(7).ToArray(); no = r[1] == 0xA2; }
            if (no) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        int Flag(int command) { try { int v = Ask(1, command, 1)[0]; return v < 2 ? v : -1; } catch (Refused) { return -1; } }
        static readonly byte[] Codes = { 8, 4, 2, 1 }; static readonly int[] Hz = { 125, 250, 500, 1000 };
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); profile = Ask(0, 0x85, 1)[0]; if (profile == 0) profile = 1; if (profile > 3) throw new Refused(); table = Ask(1, 0x81, 10, profile, 6); int n = table[1]; stage = Ask(1, 0x82, 2, profile)[1]; if (n < 1 || n > 6 || stage < 1 || stage > n) throw new Refused();
            int at = stage * 4 - 2; X = table[at] << 8 | table[at + 1]; Y = table[at + 2] << 8 | table[at + 3]; if (X < 50 || X > 26000 || Y < 50 || Y > 26000) throw new Refused(); p.DPI = X; int z = Array.IndexOf(Codes, Ask(1, 0x80, 1)[0]); p.Polling = z < 0 ? 0 : Hz[z]; // the 4K receiver's faster rates are not documented
            int h = Ask(1, 0x88, 1)[0]; bool high = h == 1 || h == 2; if (high) p.LOD = h - 1; int a = Flag(0x89), b = Flag(0x8A), c = Flag(0x84); p.Motion = a == 1; p.Hyper = b == 1; p.Snap = c == 1;
            Describe("mchose-a5-" + dev.Product.ToString("x4"), false, Steps(50, 26000, 50), dev.Product == 0xF019 ? new[] { 125, 500, 1000 } : Hz, p.Polling, high ? new[] { "Low", "High" } : null, a < 0 || b < 0 || c < 0 ? null : Three);
            int rest = -1, ms = -1; looks = 3; try { try { var r = Ask(0, 0x87, 2); rest = r[0] << 8 | r[1]; } catch { } try { ms = Ask(0, 0x88, 2, profile)[1]; } catch { } } finally { looks = 8; }
            Offer("sleep", rest, new[] { 0, 60, 120, 300, 600, 900, 1800 }, v => Ask(0, 7, 2, (byte)(v >> 8), (byte)v)); Offer("debounce", ms, Extra.Range(0, 15), v => Ask(0, 8, 2, profile, (byte)v)); return p;
        }
        public override Power Battery() { var r = Ask(0, 0x83, 2); return Power.Of(r[1], r[0] < 2 ? r[0] == 1 : (bool?)null); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var t = table.Take(2 + table[1] * 4).ToArray(); t[0] = profile; int at = stage * 4 - 2; t[at] = t[at + 2] = (byte)(w.DPI >> 8); t[at + 1] = t[at + 3] = (byte)w.DPI; Ask(1, 1, t.Length, t); Ask(1, 2, 2, profile, (byte)stage); } // choosing the stage again makes it take effect
            if (w.Polling != now.Polling) { Ask(1, 0, 1, Codes[Array.IndexOf(Hz, w.Polling)]); MchoseModels.Nap(200); } if (Info.Lods != null && w.LOD != now.LOD) Ask(1, 8, 1, (byte)(w.LOD + 1)); if (Info.Toggles.Length == 0) return;
            if (w.Motion != now.Motion) Ask(1, 9, 1, (byte)(w.Motion ? 1 : 0)); if (w.Hyper != now.Hyper) Ask(1, 10, 1, (byte)(w.Hyper ? 1 : 0)); if (w.Snap != now.Snap) Ask(1, 4, 1, (byte)(w.Snap ? 1 : 0));
        }
    }

    /// <summary>A simulated A7 V2 or L7. Log holds the requests already turned back from inverted. Lazy: how many performance commands it ignores first.</summary>
    public class SimMchose : IFake
    {
        public int Vendor = 0x3837, Pid = 0x100B, Mouse = 0x4021, Lazy, Cell = 80, Plug, Link = 0x30; public string Label = "MCHOSE Receiver"; public bool On = true, Mute, Deaf; public List<string> Log = new List<string>(); public byte[] Block = Fresh();
        static byte[] Fresh() { var b = new byte[63]; for (int i = 20; i < 63; i++) b[i] = (byte)(i * 3); b[0] = 1; b[1] = 0x10; b[2] = 0x21; b[3] = 7; var d = new[] { 400, 800, 1600, 3200, 6400, 26000 }; for (int i = 0; i < 6; i++) { b[4 + i * 2] = b[51 + i * 2] = (byte)d[i]; b[5 + i * 2] = b[52 + i * 2] = (byte)(d[i] >> 8); } b[16] = 4; b[17] = 0xB1; b[18] = 4; b[19] = 5; b[49] = 0xFB; return b; }
        public int Dpi(int i) { return Block[4 + i * 2] | Block[5 + i * 2] << 8; }
        public Device Device { get { return new Device { Path = "sim-mchose", Name = Label, Vendor = Vendor, Product = Pid, Page = 0xFF01, Usage = 1, Feature = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimMchose s; byte[] last = new byte[65]; int late; public void Dispose() { } public void Write(byte[] m) { throw new Exception("no"); } public byte[] Read(int n) { throw new Exception("no"); } public byte[] Read(int n, int ms) { throw new Exception("no"); }
            public bool GetFeature(byte[] b) { if (!s.On) return false; last.CopyTo(b, 0); if (late-- > 0) for (int i = 40; i < 65; i++) b[i] = 0xFF; return true; }
            public bool SetFeature(byte[] m)
            {
                int n = m[0] == 0x11 ? 20 : 64; var c = m.Skip(1).Take(n).Select(x => (byte)~x).ToArray(); s.Log.Add(m[0].ToString("X2") + ":" + BitConverter.ToString(c, 0, 20)); if (!s.On || m.Length != 65 || m.Skip(1 + n).Any(x => x != 0)) return s.On; var r = new byte[64]; r[0] = c[0];
                if (c[0] == 6 && m[0] == 0x11) { if (!s.Mute) { r[1] = 0x37; r[2] = 0x38; r[3] = (byte)s.Mouse; r[4] = (byte)(s.Mouse >> 8); r[9] = (byte)s.Link; r[10] = (byte)s.Cell; r[11] = (byte)s.Plug; } } else if (c[0] == 0x67) { if (last[1] != (byte)~c[0]) late = 1; s.Block.CopyTo(r, 1); }
                else if (c[0] == 0x57) { if (!s.Deaf) Array.Copy(c, 1, s.Block, 0, 63); } else if (c[0] == 0x40) { if (!s.Deaf) { s.Block[1] = (byte)(s.Block[1] & 0xF0 | c[1]); s.Block[2] = (byte)(s.Block[2] & 0xF0 | c[2]); Array.Copy(c, 3, s.Block, 3, 14); if (c[17] == 0xFF) Array.Copy(c, 18, s.Block, 51, 12); } }
                else if (c[0] == 0x42) { if (s.Lazy-- <= 0) { int v = s.Block[17] & ~3 | c[1]; var bit = new[] { 4, 8, 16 }; for (int i = 0; i < 3; i++) if (c[2 + i] == 1) v |= bit[i]; else if (c[2 + i] == 2) v &= ~bit[i]; if (c[7] > 0) v = v & 0x3F | (c[7] == 1 ? 0 : c[7] << 6); if (c[8] == 1) s.Block[49] = c[9]; s.Block[17] = (byte)v; } } else if (c[0] == 0x0A && m[0] == 0x11) s.Block[19] = (byte)(c[1] == 1 ? c[2] : 0);
                last = new[] { m[0] }.Concat(r.Select(x => (byte)~x)).ToArray(); return true;
            }
        }
    }

    /// <summary>A simulated A7 V3.</summary>
    public class SimMchoseV3 : IFake
    {
        public int Pid = 0x1018, Rate = 3, Dpi = 1600, Height = 2, Cell = 45, Plug = 1, Linked = 1, Sensor = 0x54, Rest = 5, Never, Turn = 0xF6, Right = 4; public string Label = "MCHOSE A7 V3 Ultra+"; public bool On = true, Asleep, Refuse; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-mchose3", Name = Label, Vendor = 0x3837, Product = Pid, Page = 0xFF01, Usage = 1, Input = 64, Output = 64 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimMchoseV3 s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            static byte Xor(byte[] b) { int v = 0; for (int i = 2; i < 8 + b[3]; i++) v ^= b[i]; return (byte)v; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 12)); if (!s.On || m.Length != 64 || m[0] != 0x4D || m[1] != 1 || m[8 + m[3]] != Xor(m)) return; q.Enqueue(new byte[64]); // a movement report first
                var d = s.Asleep ? new byte[] { 0xFF } : m[5] == 9 ? new byte[] { 0x37, 0x38, 0x33, 0x40, 4, 0, 0, 0, 0, 0, (byte)s.Linked, (byte)s.Plug, (byte)s.Cell, 0 } : m[4] == 2 ? new byte[] { 1, 0x21, (byte)(s.Rate << 4 | 1), (byte)s.Rest, (byte)s.Never, (byte)s.Sensor, (byte)s.Turn, 4, (byte)s.Right, 9, 9 } : m[4] == 3 ? new byte[] { m[8], m[9], 4, 1, 0, 0x90, 1, (byte)s.Dpi, (byte)(s.Dpi >> 8), 0x40, 6, 0x80, 12, 0, 25, 0x90, 101 } : new[] { (byte)s.Height };
                var r = new byte[64]; r[0] = 0x4D; r[1] = 1; if (!s.Refuse) { r[2] = 1; r[3] = (byte)d.Length; r[4] = m[4]; r[5] = m[5]; d.CopyTo(r, 8); r[8 + d.Length] = Xor(r); } q.Enqueue(r);
            }
        }
    }

    /// <summary>A simulated first A5 Pro Max.</summary>
    public class SimMchoseA5 : IFake
    {
        public int Pid = 0xF013, Rate = 1, Lod = 1, Stage = 2, Cell = 39, Plug, Rest = 600, Delay = 6; public bool On = true, Deaf; public byte[] Flags = { 1, 0, 0 }, Table = { 1, 3, 1, 0x90, 1, 0x90, 3, 0x20, 3, 0x20, 6, 0x40, 6, 0x40, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-mchose5", Name = "A5", Vendor = 0x2023, Product = Pid, Page = 0xFFFF, Usage = 1, Feature = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimMchoseA5 s; byte[] last = new byte[65]; public void Dispose() { } public void Write(byte[] m) { throw new Exception("no"); } public byte[] Read(int n) { throw new Exception("no"); } public byte[] Read(int n, int ms) { throw new Exception("no"); } public bool GetFeature(byte[] b) { if (s.On) last.CopyTo(b, 0); return s.On; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 14)); var r = (byte[])m.Clone(); r[1] = 0xA1; last = r; int g = m[5], c = m[6], f = new[] { 9, 10, 4 }.ToList().IndexOf(c & 0x7F); if (m[3] != 2) { r[1] = 0xA2; return s.On; }
                if (g == 0) { if (c == 0x85) r[7] = 1; else if (c == 0x83) { r[7] = (byte)s.Plug; r[8] = (byte)s.Cell; } else if (c == 0x87 && s.Rest >= 0) { r[7] = (byte)(s.Rest >> 8); r[8] = (byte)s.Rest; } else if (c == 0x88 && m[7] == 1) r[8] = (byte)s.Delay; else if (c == 7) s.Rest = m[7] << 8 | m[8]; else if (c == 8 && m[7] == 1) s.Delay = m[8]; else r[1] = 0xA2; } else if (c == 0x81) s.Table.CopyTo(r, 7); else if (c == 1) { if (!s.Deaf) Array.Copy(m, 7, s.Table, 0, m[4]); } else if (c == 0x82) r[8] = (byte)s.Stage; else if (c == 2) s.Stage = m[8]; else if (c == 0x80) r[7] = (byte)s.Rate; else if (c == 0) s.Rate = m[7]; else if (c == 0x88) r[7] = (byte)s.Lod; else if (c == 8) s.Lod = m[7]; else if (f < 0) r[1] = 0xA2; else if (c > 0x80) r[7] = s.Flags[f]; else s.Flags[f] = m[7]; return s.On;
            }
        }
    }
}
