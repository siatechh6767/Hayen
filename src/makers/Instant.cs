using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Two cable mice with Instant and similar chips: Sades Kaze (Instant A825), whose settings are a memory read and written byte by byte, and Redgear X13 Pro, one 40-byte block.</summary>
    public static class InstantMakers
    {
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x30FA && d.Product == 0x1440 && d.Page == 0xFF01 && d.Usage == 1 && d.Feature >= 8, Air = d => false, Open = (b, d) => new InstantA825(b, d) },
            new Maker { Owns = d => d.Vendor == 0x1B80 && d.Product == 0xB412 && d.Page == 0xFF00 && d.Usage == 1 && d.Feature >= 40, Air = d => false, Open = (b, d) => new RedgearX13(b, d) },
        };
    }

    public class InstantA825 : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public InstantA825(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "Instant A825 (Sades Kaze)"; } } protected override string Url { get { return null; } }
        static readonly int[] Gears = { 200, 400, 600, 800, 1000, 1200, 1400, 1600, 1800, 2000, 2400, 3200, 4000, 4800, 5600, 6400, 7200, 8000, 8800, 9600, 10400, 11200, 12800 }, Rates = { 125, 250, 500, 1000 };
        static readonly byte[] RateCodes = { 7, 3, 1, 0 };
        static int Gear(int code) { return code >= 1 && code <= 10 ? Gears[code - 1] : code >= 12 && code <= 24 ? Gears[code - 2] : 0; } // 11 is not used
        void Send(byte what, byte a = 0, byte b = 0, byte c = 0, byte v = 0)
        {
            if (what != 0 && what != 3 && what != 5 && what != 9 && what != 0x10) throw new Exception("Command not allowed"); var q = new byte[Math.Max(8, dev.Feature)]; new byte[] { 7, 0x18, what, a, b, c, v, 0 }.CopyTo(q, 0); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        /// <summary>Reading opens a window on one address, which is closed again whatever happens.</summary>
        byte Get(byte at)
        {
            Send(3, 0, at); Send(0, 0, at); try { Send(5, 0, at); var r = new byte[Math.Max(8, dev.Feature)]; r[0] = 7; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); return r[1]; } finally { Send(0, 0, at); }
        }
        byte high, low, stage;
        protected override MouseProfile Values()
        {
            int on = Get(0x19) & 0x3F, n = 0, act = Get(0x18) & 7, r = Array.IndexOf(RateCodes, Get(0x1E)); for (int i = 0; i < 6; i++) if ((on >> i & 1) == 1) n = i + 1; if (n == 0 || act >= n || r < 0) throw new Refused();
            stage = (byte)act; high = Get(0x13); low = Get((byte)(0x15 + act / 2)); X = Y = Gear((high >> act & 1) << 4 | (act % 2 == 0 ? low >> 4 : low & 15)); if (X == 0) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[r] }; Describe("instant-a825", false, Gears, Rates, p.Polling); return p;
        }
        void Put(byte at, byte v) { if (at != 0x13 && at != 0x1E && (at < 0x15 || at > 0x17)) throw new Exception("Command not allowed"); Send(3, 0, at, 0, v); Send(9, 0, at); Thread.Sleep(12 * Pace); Send(0, 0, at); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { int i = Array.IndexOf(Gears, w.DPI), code = i < 10 ? i + 1 : i + 2; var h = (byte)(high & ~(1 << stage) | code >> 4 << stage); var l = (byte)(stage % 2 == 0 ? low & 15 | (code & 15) << 4 : low & 0xF0 | code & 15); if (h != high) Put(0x13, h); if (l != low) Put((byte)(0x15 + stage / 2), l); } // two stages share each byte
            if (w.Polling != now.Polling) Put(0x1E, RateCodes[Array.IndexOf(Rates, w.Polling)]); Send(0x10); Thread.Sleep(5 * Pace); Send(0); Thread.Sleep(50 * Pace);
        }
    }

    public class RedgearX13 : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public RedgearX13(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "Redgear X13 Pro"; } } protected override string Url { get { return null; } }
        static readonly int[] Dpis = { 400, 800, 1200, 2400, 3200, 4000, 4800 }, Rates = { 125, 250, 500, 1000 }; byte[] block;
        /// <summary>Report 3 holds DPI, rate and the light colours. Report 4 on the same interface holds buttons and is never touched.</summary>
        protected override MouseProfile Values()
        {
            var r = new byte[40]; r[0] = 3; if (!pipe.GetFeature(r)) { r = new byte[dev.Feature]; r[0] = 3; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); } // some systems want room for the longest report
            block = r.Take(40).ToArray(); if (block[0] != 3 || block[1] > 6 || block[2] > 3 || block.Skip(1).All(b => b == 0)) throw new Refused(); X = Y = Dpis[block[1]];
            var p = new MouseProfile { DPI = X, Polling = Rates[block[2]] }; Describe("redgear-b412", false, Dpis, Rates, p.Polling); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now) { var q = (byte[])block.Clone(); q[1] = (byte)Array.IndexOf(Dpis, w.DPI); q[2] = (byte)Array.IndexOf(Rates, w.Polling); if (q.SequenceEqual(block)) return; if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep(100 * Pace); }
    }

    /// <summary>Simulated A825 (Mem is its memory) and, with Redgear set, X13 Pro (Block).</summary>
    public class SimInstant : IFake
    {
        public bool Redgear, On = true, Deaf, Window, Saved; public List<string> Log = new List<string>(); public byte[] Mem = new byte[64], Block = Enumerable.Range(0, 40).Select(i => Convert.ToByte("0305033100ff00000102030405060700ff000000ff000000ffffff0000ffffff00ffffffff000000".Substring(2 * i, 2), 16)).ToArray();
        public SimInstant() { for (int i = 0; i < 64; i++) Mem[i] = (byte)(0x80 + i); Mem[0x13] = 0xE0; Mem[0x15] = 0x24; Mem[0x16] = 0x8D; Mem[0x17] = 0x1F; Mem[0x18] = 2; Mem[0x19] = 0x1F; Mem[0x1E] = 0; }
        public Device Device { get { return Redgear ? new Device { Path = "sim-instant", Name = "X13 Pro", Vendor = 0x1B80, Product = 0xB412, Page = 0xFF00, Usage = 1, Feature = 2049 } : new Device { Path = "sim-instant", Name = "Gaming Mouse", Vendor = 0x30FA, Product = 0x1440, Page = 0xFF01, Usage = 1, Feature = 33 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimInstant s; readonly byte[] buf = new byte[8]; byte got; int at = -1; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (!s.On) return false; if (s.Redgear) { if (b[0] != 3) return false; s.Block.CopyTo(b, 0); return true; } if (b.Length != 33 || b[0] != 7) return false; b[1] = got; return true; }
            public bool SetFeature(byte[] m)
            {
                if (!s.On) return false; s.Log.Add(BitConverter.ToString(m, 0, 8)); if (s.Redgear) { if (m.Length != 40 || m[0] != 3) return false; if (!s.Deaf) s.Block = (byte[])m.Clone(); return true; }
                if (m.Length != 33 || m[0] != 7 || m[1] != 0x18) return false; int a = m[4] | m[5] << 8; if (a >= 64 && m[2] != 0 && m[2] != 0x10) return false;
                if (m[2] == 3) { buf[m[3]] = m[6]; at = a; } else if (m[2] == 9) { if (!s.Deaf) for (int i = 0; i <= m[7]; i++) s.Mem[a + i] = buf[i]; } else if (m[2] == 5) { got = s.Mem[a + m[3]]; s.Window = true; } else if (m[2] == 0) s.Window = false; else if (m[2] == 0x10) s.Saved = true; return true;
            }
        }
    }
}
