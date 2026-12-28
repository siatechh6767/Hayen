using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Hitscan. The Hyperlight has a settings memory with an address for each value; the later Hyperlight X and N take pages and commands. Receiver 0300 exists for both, told apart by its reports.</summary>
    public static class HitscanMakers
    {
        public const string Url = "https://control.hitscan.com/";
        static bool Pointer(Device d) { return d.Page == 1 && (d.Usage == 2 || d.Usage == 6); }
        // The usage pages are not documented: the known product and the exact report sizes decide.
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x3770 && (d.Product == 0x100 || d.Product == 0x200 || d.Product == 0x300) && d.Input == 17 && d.Output == 17 && !Pointer(d), Air = d => d.Product != 0x100, Open = (b, d) => new HitscanMouse(b, d) },
            new Maker { Owns = d => d.Vendor == 0x3770 && (d.Product == 0x136 || d.Product == 0x194 || d.Product == 0x300) && d.Feature == 65 && !(d.Input == 17 && d.Output == 17), Air = d => d.Product == 0x300, Shared = Pointer, Open = (b, d) => new HitscanX(b, d) },
        };
    }

    public class HitscanMouse : MakerMouse
    {
        const int Rate = 0, Count = 2, Active = 4, Lift = 0x0A, Table = 0x0C, Motion = 0xAB, Snap = 0xAF, Ripple = 0xB1, Bounce = 0xA9, Doze = 0xB5, Rest = 0xB7; int stage, patience = 500;
        static readonly int[] Hz = { 125, 250, 500, 1000, 2000, 4000, 8000 }; static readonly byte[] Codes = { 8, 4, 2, 1, 16, 32, 64 };
        public HitscanMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Hitscan Hyperlight"; } } protected override string Url { get { return HitscanMakers.Url; } }
        /// <summary>Report 8: command (8 read, 7 write), 0, address high and low byte, length, ten bytes, and a last byte that makes all 17 add up to 55. The answer repeats command, address and length.</summary>
        byte[] Ask(byte command, int at, byte[] data)
        {
            bool dpi = at >= Table && at < Table + 16 && (at - Table) % 4 == 0; if (command != 8 && command != 4 && !(command == 7 && data.Length == (dpi ? 4 : 2) && (dpi || new[] { Rate, Lift, Motion, Snap, Ripple, Bounce, Rest }.Contains(at)))) throw new Exception("Command not allowed");
            var q = new byte[17]; q[0] = 8; q[1] = command; q[3] = (byte)(at >> 8); q[4] = (byte)at; q[5] = (byte)data.Length; if (command == 7) data.CopyTo(q, 6); q[16] = (byte)(0x55 - q.Sum(b => b)); pipe.Write(q);
            var r = Wait(patience, x => x[0] == 8 && x[1] == command && (command == 4 ? x[2] == 0 : x[3] == q[3] && x[4] == q[4] && x[5] == q[5]) && (byte)x.Sum(b => b) == 0x55); if (command == 7 && !r.SequenceEqual(q)) throw new Exception("마우스 응답 없음"); return r.Skip(6).Take(command == 4 ? 4 : data.Length).ToArray();
        }
        /// <summary>Percent, then 1 while charging, then the voltage.</summary>
        public override Power Battery() { var b = Ask(4, 0, new byte[0]); return Power.Of(b[0], b[1] < 2 ? b[1] == 1 : (bool?)null); }
        /// <summary>A value is stored with its complement to 55. -1 when that does not match, as in memory that was never written.</summary>
        int Get(int at) { var b = Ask(8, at, new byte[2]); return (byte)(b[0] + b[1]) == 0x55 ? b[0] : -1; }
        void Set(int at, int v) { Ask(7, at, new[] { (byte)v, (byte)(0x55 - v) }); }
        /// <summary>X, Y, flags, complement. Up to 4050 in steps of 50; above that flags 11 say the steps are 100, and 44 is the ninth bit.</summary>
        static byte[] Pack(int dpi) { bool far = dpi > 4050; int n = dpi / (far ? 100 : 50) - 1; var b = new byte[4]; b[0] = b[1] = (byte)n; b[2] = (byte)((far ? 0x11 : 0) + (n > 255 ? 0x44 : 0)); b[3] = (byte)(0x55 - b[0] - b[1] - b[2]); return b; }
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); int hz = Array.IndexOf(Codes, (byte)Math.Max(0, Get(Rate))), n = Get(Count); stage = Get(Active); if (hz < 0 || n < 1 || n > 4 || stage < 0 || stage >= n) throw new Refused(); p.Polling = Hz[hz];
            var b = Ask(8, Table + stage * 4, new byte[4]); int f = b[2]; if ((byte)b.Sum(v => v) != 0x55 || f != 0 && f != 0x11 && f != 0x55) throw new Refused(); int unit = f == 0 ? 50 : 100, high = f == 0x55 ? 256 : 0; X = (b[0] + high + 1) * unit; Y = (b[1] + high + 1) * unit; if (X > 26000 || Y > 26000 || X == Y && !Pack(X).SequenceEqual(b)) throw new Refused(); p.DPI = X;
            int h = Get(Lift), m = Get(Motion), r = Get(Ripple), s = Get(Snap); bool high1 = h == 1 || h == 2, all = m >= 0 && m < 2 && r >= 0 && r < 2 && s >= 0 && s < 2; if (high1) p.LOD = h - 1; if (all) { p.Motion = m == 1; p.Hyper = r == 1; p.Snap = s == 1; }
            Describe("hitscan-" + dev.Product.ToString("x4"), false, Steps(50, 4050, 50).Concat(Steps(4100, 26000, 100)), Hz.Where(v => v < 8000 || dev.Product == 0x300).ToArray(), p.Polling, high1 ? new[] { "1 mm", "2 mm" } : null, all ? Three : null);
            if (!all) { Offer("motion", m, Extra.OffOn, v => Set(Motion, v)); Offer("ripple", r, Extra.OffOn, v => Set(Ripple, v)); Offer("snap", s, Extra.OffOn, v => Set(Snap, v)); }
            patience = 200; try { Offer("debounce", Get(Bounce), Extra.Range(0, 8), v => Set(Bounce, v)); if (Get(Doze) == 1) Offer("sleep", Get(Rest) * 10, new[] { 10, 30, 60, 120, 300, 600, 900, 1800 }, v => Set(Rest, v / 10)); } catch { } finally { patience = 500; } return p; // the time counts only while automatic sleep is on
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) Ask(7, Table + stage * 4, Pack(w.DPI)); if (w.Polling != now.Polling) { Set(Rate, Codes[Array.IndexOf(Hz, w.Polling)]); Settle.For(200); } if (Info.Lods != null && w.LOD != now.LOD) Set(Lift, w.LOD + 1); if (Info.Toggles.Length == 0) return;
            if (w.Motion != now.Motion) Set(Motion, w.Motion ? 1 : 0); if (w.Hyper != now.Hyper) Set(Ripple, w.Hyper ? 1 : 0); if (w.Snap != now.Snap) Set(Snap, w.Snap ? 1 : 0);
        }
    }

    public class HitscanX : MakerMouse
    {
        int id; byte profile; int stage; byte[] table; public HitscanX(IBus bus, Device d) : base(bus, d, false) { id = d.Product; }
        protected override string Name { get { return id == 0x136 ? "Hitscan Hyperlight X" : id == 0x194 ? "Hitscan Hyperlight N" : "Hitscan"; } } protected override string Url { get { return HitscanMakers.Url; } }
        /// <summary>q[1..2] zero, target (1 pairing, 2 mouse), length, page, command, data. The answer starts with a status: A1 done, A2 refused, 02 the mouse is asleep. Page 0 also resets and page 3 also holds the buttons, so of these only sleep time, click times and the switch signal can be written.</summary>
        byte[] Ask(int target, int page, int command, int length, params byte[] data)
        {
            if (command < 0x80 && !(page == 1 && new[] { 0, 1, 8, 9, 11, 19, 20 }.Contains(command) || page == 0 && (command == 7 || command == 8) || page == 3 && command == 3 && length == 3)) throw new Exception("Command not allowed"); var q = new byte[65]; q[3] = (byte)target; q[4] = (byte)length; q[5] = (byte)page; q[6] = (byte)command; data.CopyTo(q, 7); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
            for (int i = 0; i < tries; i++) { Settle.For(i == 0 ? 8 : i < 5 ? 30 : 150); var r = new byte[65]; if (!pipe.GetFeature(r) || r[5] != page || r[6] != command) continue; if (r[1] == 0xA2) throw new Refused(); if (r[1] == 2) break; if (r[1] == 0xA1) return r.Skip(7).ToArray(); }
            throw new Exception("마우스 응답 없음");
        }
        int tries = 11; bool mute; byte[] times, sides;
        /// <summary>For settings that not every firmware has: null when there is no answer. After one silence the others are not asked, so a mouse that dozes off holds nothing up.</summary>
        byte[] Maybe(int page, int command, int length = 2) { if (mute) return null; tries = 5; try { return Ask(2, page, command, length, profile); } catch (Refused) { return null; } catch { mute = true; return null; } finally { tries = 11; } }
        void Flag(string key, int command) { var r = Maybe(1, command | 0x80); if (r != null && r[0] == profile) Offer(key, r[1], Extra.OffOn, v => Ask(2, 1, command, 2, profile, (byte)v)); }
        void Extras()
        {
            mute = false; Flag("hyper", 11); Flag("comp", 19); Flag("motion", 9); var a = Maybe(1, 0x94); if (a != null) Offer("angle", (sbyte)a[1], Extra.Range(-30, 30), v => Ask(2, 1, 20, 2, profile, (byte)v));
            var s = Maybe(0, 0x87, 3); if (s != null) { int n = s[1] << 8 | s[2]; Offer("sleep", n == 0xFF00 || n == 0xFFFF ? 0 : n, new[] { 0, 10, 30, 60, 300, 600 }, v => { if (v == 0) v = 0xFFFF; Ask(2, 0, 7, 3, profile, (byte)(v >> 8), (byte)v); }); }
            // left and right travel together, and so do the four click times (before press and release, after press and release; the maker ends them with a 3)
            sides = Maybe(3, 0x83, 3); if (sides != null && sides[1] < 2 && sides[2] < 2) for (int i = 1; i < 3; i++) { int k = i; Offer(k == 1 ? "clickL" : "clickR", sides[k], Extra.OffOn, v => { sides[k] = (byte)v; Ask(2, 3, 3, 3, profile, sides[1], sides[2]); }, new[] { "Standard", "SPDT Speed" }); }
            times = Maybe(0, 0x88, 6); if (times != null && times.Skip(1).Take(4).All(t => t <= 50)) for (int i = 1; i < 3; i++) { int k = i; Offer(k == 1 ? "debounce" : "release", times[k], Extra.Range(0, 50), v => { times[k] = (byte)v; Ask(2, 0, 8, 6, profile, times[1], times[2], times[3], times[4], 3); }); }
        }
        /// <summary>1 while charging, then percent. Any other first byte means the reply is something else.</summary>
        public override Power Battery() { tries = 7; try { var b = Ask(2, 0, 0x83, 2); return b[0] > 1 ? null : Power.Of(b[1], b[0] == 1); } finally { tries = 11; } }
        static readonly byte[] Codes = { 2, 1, 0x20, 0x40, 0x80 }, Heights = { 0x87, 1, 2 }; static readonly int[] Hz = { 500, 1000, 2000, 4000, 8000 };
        int Word(int at) { return table[at] << 8 | table[at + 1]; }
        protected override MouseProfile Values()
        {
            if (dev.Product == 0x300) { var a = Ask(1, 0, 0x8B, 6, 2); id = a[4] << 8 | a[5]; if (id != 0x136 && id != 0x194) throw new Refused(); }
            var p = new MouseProfile(); profile = Ask(2, 0, 0x85, 1)[0]; if (profile < 1 || profile > 10) throw new Refused(); table = Ask(2, 1, 0x81, 10, profile, 6); int n = table[1]; stage = Ask(2, 1, 0x82, 2, profile)[1]; if (table[0] != profile || n < 1 || n > 4 || stage < 1 || stage > n) throw new Refused();
            bool split = true; try { split = Ask(2, 1, 0x8D, 2, profile)[1] != 0; } catch (Refused) { } int at = stage * 4 - 2; X = Word(at); Y = split ? Word(at + 2) : X; if (X < 50 || X > 30000 || Y < 50 || Y > 30000) throw new Refused(); p.DPI = X; // with split axes off the mouse does not use Y
            int z = Ask(2, 1, 0x80, 2, profile)[1]; p.Polling = z == 8 ? 125 : z == 4 ? 250 : z == 0x10 ? 1000 : Array.IndexOf(Codes, (byte)z) >= 0 ? Hz[Array.IndexOf(Codes, (byte)z)] : 0; if (p.Polling == 0) throw new Refused(); int h = Array.IndexOf(Heights, Ask(2, 1, 0x88, 2, profile)[1]); if (h >= 0) p.LOD = h;
            Describe("hitscan-" + dev.Product.ToString("x4") + (id == dev.Product ? "" : "-" + id.ToString("x4")), false, Steps(50, 30000, 50), Hz, p.Polling, h < 0 ? null : new[] { "0.7 mm", "1 mm", "2 mm" }); Extras(); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var t = table.Take(26).ToArray(); int at = stage * 4 - 2; t[at] = t[at + 2] = (byte)(w.DPI >> 8); t[at + 1] = t[at + 3] = (byte)w.DPI; Ask(2, 1, 1, 26, t); } // always the whole table, unused stages as they were read
            if (Info.Lods != null && w.LOD != now.LOD) Ask(2, 1, 8, 2, profile, Heights[w.LOD]); if (w.Polling == now.Polling) return;
            int i = Array.IndexOf(Hz, w.Polling); if (i < 0) throw new Exception("Command not allowed"); Ask(2, 1, 0, 2, profile, Codes[i]); Settle.For(200); // 125 and 250 are shown when set, but their codes are only known from reading
        }
    }

    /// <summary>A simulated Hyperlight. Mem is its settings memory.</summary>
    public class SimHitscan : IFake
    {
        public int Pid = 0x200, Cell = 60, Plug = 1; public bool On = true, Deaf; public byte[] Mem = Fresh(); public List<string> Log = new List<string>();
        static byte[] Fresh() { var m = Enumerable.Repeat((byte)0xFF, 256).ToArray(); new byte[] { 1, 0x54, 3, 0x52, 1, 0x54 }.CopyTo(m, 0); new byte[] { 1, 0x54, 7, 7, 0, 0x47, 15, 15, 0, 0x37, 0x3F, 0x3F, 0x11, 0xC6 }.CopyTo(m, 10); foreach (var i in new[] { 0xAB, 0xAF, 0xB1 }) { m[i] = (byte)(i == 0xAB ? 1 : 0); m[i + 1] = (byte)(0x55 - m[i]); } new byte[] { 4, 0x51 }.CopyTo(m, 0xA9); new byte[] { 1, 0x54, 12, 0x49 }.CopyTo(m, 0xB5); return m; }
        public Device Device { get { return new Device { Path = "sim-hit", Name = "Hitscan", Vendor = 0x3770, Product = Pid, Page = 0xFF02, Usage = 2, Input = 17, Output = 17 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimHitscan s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            static int Add(byte[] m) { int v = 0; foreach (var b in m) v += b; return v & 255; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1)); if (!s.On || m.Length != 17 || m[0] != 8 || Add(m) != 0x55 || m[5] > 10) return; var note = new byte[17]; note[0] = 8; note[1] = 10; note[16] = 0x43; q.Enqueue(note); // a report nobody asked for
                var r = (byte[])m.Clone(); if (m[1] == 7) { if (!s.Deaf) Array.Copy(m, 6, s.Mem, m[4], m[5]); } else if (m[1] == 4 || m[1] == 8) { if (m[1] == 4) { r[6] = (byte)s.Cell; r[7] = (byte)s.Plug; r[8] = 0x0F; r[9] = 0xA3; } else Array.Copy(s.Mem, m[4], r, 6, m[5]); r[16] = 0; r[16] = (byte)(0x55 - Add(r)); } else return; q.Enqueue(r);
            }
        }
    }

    /// <summary>A simulated Hyperlight X or N.</summary>
    public class SimHitscanX : IFake
    {
        public int Pid = 0x300, Paired = 0x136, Rate = 1, Lod = 1, Stage = 2, Split = 0, Cell = 82, Plug = 0, Hush = -1; /* More: by page and command, what is stored after the profile number. Hush: a command that gets no answer at all */ public Dictionary<int, byte[]> More = new Dictionary<int, byte[]> { { 0x007, new byte[] { 0, 60 } }, { 0x008, new byte[] { 2, 3, 4, 5, 3 } }, { 0x109, new byte[] { 1 } }, { 0x10B, new byte[] { 0 } }, { 0x113, new byte[] { 1 } }, { 0x114, new byte[] { 0xFB } }, { 0x303, new byte[] { 1, 0 } } }; public bool On = true, Asleep, Deaf; public byte[] Table = { 1, 3, 1, 0x90, 1, 0x90, 3, 0x20, 3, 0x20, 6, 0x40, 6, 0x40, 0x0C, 0x80, 0x0C, 0x80, 9, 9, 9, 9, 8, 8, 8, 8 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-hitx", Name = "Hitscan", Vendor = 0x3770, Product = Pid, Page = 1, Usage = 2, Input = 8, Feature = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimHitscanX s; byte[] last = new byte[65]; public void Dispose() { } public void Write(byte[] m) { throw new Exception("no"); } public byte[] Read(int n) { throw new Exception("no"); } public byte[] Read(int n, int ms) { throw new Exception("no"); } public bool GetFeature(byte[] b) { if (s.On) last.CopyTo(b, 0); return s.On; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 14)); if (m[6] == s.Hush) return s.On; var r = (byte[])m.Clone(); r[1] = 0xA1; last = r; int g = m[5], c = m[6]; byte[] more;
                if (m[3] == 1 && g == 0 && c == 0x8B) { r[9] = 0x37; r[10] = 0x70; r[11] = (byte)(s.Paired >> 8); r[12] = (byte)s.Paired; } else if (s.Asleep) r[1] = 2; else if (m[3] != 2) r[1] = 0xA2; else if (g == 0 && c == 0x85) r[7] = s.Table[0]; else if (g == 0 && c == 0x83 && m[4] == 2) { r[7] = (byte)s.Plug; r[8] = (byte)s.Cell; } else if (s.More.TryGetValue(g << 8 | c & 0x7F, out more) && m[7] == s.Table[0] && m[4] == 1 + more.Length) { if (c >= 0x80) more.CopyTo(r, 8); else if (!s.Deaf) Array.Copy(m, 8, more, 0, more.Length); } else if (g != 1 || m[7] != s.Table[0]) r[1] = 0xA2;
                else if (c == 0x81) s.Table.CopyTo(r, 7); else if (c == 1 && m[4] == 26) { if (!s.Deaf) Array.Copy(m, 7, s.Table, 0, 26); } else if (c == 0x82) r[8] = (byte)s.Stage; else if (c == 0x80) r[8] = (byte)s.Rate; else if (c == 0) s.Rate = m[8]; else if (c == 0x88) r[8] = (byte)s.Lod; else if (c == 8) s.Lod = m[8]; else if (c == 0x8D) r[8] = (byte)s.Split; else r[1] = 0xA2; return s.On;
            }
        }
    }
}
