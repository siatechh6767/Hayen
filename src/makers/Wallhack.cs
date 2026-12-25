using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Wallhack M-001 through its receiver. The settings are a small memory: one message reads some bytes at an address, another writes them.</summary>
    public static class WallhackMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x3879 && d.Product == 0x1110 && d.Page == 0xFF1C && d.Input == 64 && d.Output == 64, Air = d => true, Open = (b, d) => new WallhackMouse(b, d) } };
    }

    public class WallhackMouse : MakerMouse
    {
        public WallhackMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Wallhack M-001"; } } protected override string Url { get { return "https://wallhack.com/"; } }
        const int Dpi = 77, Rate = 104, Lod = 110, Snap = 111, Ripple = 112, Motion = 113, Sleep = 105, Awake = 114, Turn = 115, Scan = 116;
        /// <summary>q[3] command, q[4] byte count, q[5..6] address, data from q[8]. The reply repeats command and address and has 0 in place 7 when all is well.</summary>
        byte[] Ask(byte command, int at, int n, byte[] v, int ms = 700)
        {
            if (command != 0xA4 && !(command == 0xA5 && (at == Dpi && n == 9 || at == Sleep && n == 2 || (at == Rate || at >= Lod && at <= Scan) && n == 1))) throw new Exception("Command not allowed"); // reset and pairing are neighbours of these two
            var q = new byte[64]; q[0] = 4; q[3] = command; q[4] = (byte)n; q[5] = (byte)at; q[6] = (byte)(at >> 8); if (v != null) v.CopyTo(q, 8);
            pipe.Write(q); var r = Wait(ms, x => x[0] == 4 && x[3] == command && (x[5] | x[6] << 8) == at); if (r[7] != 0) throw new Refused(); return r.Skip(8).Take(n).ToArray();
        }
        byte[] Get(int at, int n) { return Ask(0xA4, at, n, null); }
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }, Ranks = { 0, 1, 2, 3, 5, 9, 17 };
        byte[] stage;
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); stage = Get(Dpi, 9); X = Y = stage[2] | stage[3] << 8; if (X < 100 || X > 30000) throw new Refused(); p.DPI = X;
            int r = Get(Rate, 1)[0], h = Get(Lod, 1)[0], a = Get(Motion, 1)[0], b = Get(Ripple, 1)[0], c = Get(Snap, 1)[0]; if (r > 17 || h > 2 || a > 1 || b > 1 || c > 1) throw new Refused();
            p.Polling = r < 3 ? 125 << r : (r - 1) * 500; p.LOD = h; p.Motion = a == 1; p.Hyper = b == 1; p.Snap = c == 1; // above 1000 Hz the mouse counts in steps of 500
            Describe("wallhack-1110", false, Steps(100, 30000, 50), Rates, p.Polling, new[] { "0.7 mm", "1 mm", "2 mm" }, Three); More(r, h, a, b, c); return p;
        }
        /// <summary>Older firmware answers the places of the later settings with an error or with noise. So the whole stretch is read at once and counts only when everything in it is right, the values already known included.</summary>
        void More(int r, int h, int a, int b, int c)
        {
            byte[] m; try { m = Ask(0xA4, Rate, 16, null, 200); } catch { return; } int time = m[1] | m[2] << 8, off = m[Awake - Rate]; if (m[0] != r || m[Lod - Rate] != h || m[Motion - Rate] != a || m[Ripple - Rate] != b || m[Snap - Rate] != c || time < 60 || time > 1800 || off > 1 || m[Turn - Rate] > 60 || m[Scan - Rate] > 1) return;
            Offer("sleep", off == 1 ? 0 : time, Extra.Minutes(Extra.Range(0, 30)), v => { Set(Awake, v == 0 ? 1 : 0); if (v > 0) { Ask(0xA5, Sleep, 2, new[] { (byte)v, (byte)(v >> 8) }); Settle.For(20); } }); Offer("angle", m[Turn - Rate] - 30, Extra.Range(-30, 30), v => Set(Turn, v + 30)); Offer("perf", m[Scan - Rate], Extra.OffOn, v => Set(Scan, v));
        }
        void Set(int at, int v) { Ask(0xA5, at, 1, new[] { (byte)v }); Settle.For(20); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var s = (byte[])stage.Clone(); s[2] = (byte)w.DPI; s[3] = (byte)(w.DPI >> 8); Ask(0xA5, Dpi, 9, s); Settle.For(20); } // the colour of the stage is in the same record and goes back as read
            if (w.Polling != now.Polling) Set(Rate, Ranks[Array.IndexOf(Rates, w.Polling)]); if (w.LOD != now.LOD) Set(Lod, w.LOD);
            if (w.Motion != now.Motion) Set(Motion, w.Motion ? 1 : 0); if (w.Hyper != now.Hyper) Set(Ripple, w.Hyper ? 1 : 0); if (w.Snap != now.Snap) Set(Snap, w.Snap ? 1 : 0);
        }
    }

    /// <summary>Simulated M-001: Mem is its settings memory.</summary>
    public class SimWallhack : IFake
    {
        public bool On = true, Deaf, Old; public List<string> Log = new List<string>(); public byte[] Mem = new byte[256];
        public SimWallhack() { new byte[] { 1, 0, 0x20, 3, 0x90, 1, 0xAA, 0xBB, 0 }.CopyTo(Mem, 77); new byte[] { 1, 0, 0x40, 6, 0x90, 1, 0xCC, 0xDD, 0 }.CopyTo(Mem, 86); Mem[104] = 3; Mem[105] = 0x2C; Mem[106] = 1; Mem[107] = 9; Mem[109] = 4; Mem[115] = 30; Mem[110] = 1; Mem[113] = 1; }
        public Device Device { get { return new Device { Path = "sim-wallhack", Name = "Wallhack", Vendor = 0x3879, Product = 0x1110, Page = 0xFF1C, Usage = 0x92, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimWallhack s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 16)); if (!s.On || m.Length != 64 || m[0] != 4 || m[3] != 0xA4 && m[3] != 0xA5) return; int at = m[5] | m[6] << 8, n = m[4]; var r = new byte[64]; Array.Copy(m, r, 7); q.Enqueue(new byte[64]);
                if (at + n > 256 || s.Old && at < 105 && at + n > 114) r[7] = 1; else if (m[3] == 0xA4) Array.Copy(s.Mem, at, r, 8, n); else if (!s.Deaf) Array.Copy(m, 8, s.Mem, at, n); q.Enqueue(r);
            }
        }
    }
}
