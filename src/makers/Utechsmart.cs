using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>UtechSmart Venus MMO. The settings are a memory with five profiles: feature report 2 asks for an address, the answer waits in report 2 (up to 8 bytes) or 3.</summary>
    public static class UtechsmartMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x04D9 && d.Product == 0xFC55 && d.Page == 0xFFA0 && d.Usage == 1 && d.Feature >= 64, Air = d => false, Open = (b, d) => new UtechsmartMouse(b, d) } };
    }

    public class UtechsmartMouse : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public UtechsmartMouse(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "UtechSmart Venus MMO"; } } protected override string Url { get { return "https://www.utechsmart.com/"; } }
        static readonly int[] Profiles = { 0x40, 0x100, 0x1B0, 0x260, 0x310 };
        // code of 200, 300, ... 6200 DPI. Higher values reuse these with range 1 (twice) and range 4 (three times).
        static readonly byte[] Codes = { 4, 6, 9, 11, 13, 15, 18, 20, 22, 24, 27, 29, 31, 33, 36, 38, 40, 43, 45, 47, 49, 52, 54, 56, 58, 61, 63, 65, 67, 70, 72, 74, 77, 79, 81, 83, 86, 88, 90, 92, 95, 97, 99, 102, 104, 106, 108, 111, 113, 115, 117, 120, 122, 124, 127, 129, 131, 133, 135, 138, 140 };
        static readonly int[] Choices = Steps(200, 6200, 100).Concat(Steps(6400, 12400, 200)).Concat(Steps(12600, 16200, 300)).Concat(new[] { 16400 }).ToArray();
        static byte[] Encode(int dpi) { if (dpi == 16400) return new byte[] { 124, 4 }; int by = dpi <= 6200 ? 1 : dpi <= 12400 ? 2 : 3; return new[] { Codes[dpi / by / 100 - 2], (byte)(by == 3 ? 4 : by - 1) }; }
        static int Decode(int code, int range) { if (code == 124 && range == 4) return 16400; int i = Array.IndexOf(Codes, (byte)code); return i < 0 || range != 0 && range != 1 && range != 4 ? 0 : (i + 2) * 100 * (range == 0 ? 1 : range == 1 ? 2 : 3); }
        void Send(int ms, params byte[] c)
        {
            bool dpi = c[0] == 0xF3 && c[3] == 2 && Profiles.Any(b => { int o = (c[1] | c[2] << 8) - b - 5; return o >= 0 && o < 60 && o % 6 == 0; }), rate = c[0] == 0xF3 && c[3] == 2 && c[2] == 0 && c[1] >= 0x32 && c[1] <= 0x3A && c[1] % 2 == 0;
            if (c[0] != 0xF2 && !dpi && !rate && !(c[0] == 0xF5 && c[1] < 2) && !(c[0] == 0xF1 && c[1] == 2 && c[2] == 8)) throw new Exception("Command not allowed");
            var q = new byte[16]; q[0] = 2; c.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep(ms * Pace);
        }
        /// <summary>The answer repeats the length and the high part of the address; every question here has its own length, so answers cannot be mixed up.</summary>
        byte[] Get(int at, byte n) { Send(5, 0xF2, (byte)at, (byte)(at >> 8), n); var r = new byte[16]; r[0] = 2; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); if (r[1] != 8 || r[3] != 0x60 + (at >> 8) || r[4] != n || r[6] != 0xFA || r[7] != 0xFA) throw new Refused(); return r.Skip(8).Take(n).ToArray(); }
        int stage, rate; byte keep;
        protected override MouseProfile Values()
        {
            int n = Get(0x2C, 1)[0]; if (n > 4) throw new Refused(); var h = Get(Profiles[n], 4); if (h[0] < 1 || h[0] > 10 || h[2] >= h[0]) throw new Refused(); stage = Profiles[n] + 4 + 6 * h[2]; var s = Get(stage, 6); rate = 0x32 + 2 * n; var z = Get(rate, 2); keep = z[1];
            X = Y = Decode(s[1], s[2]); if (X == 0 || !new byte[] { 1, 2, 4, 8 }.Contains(z[0])) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = 1000 / z[0] };
            Describe("utechsmart-fc55", true, Choices, new[] { 125, 250, 500, 1000 }, p.Polling); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var e = Encode(w.DPI); Send(8, 0xF3, (byte)(stage + 1), (byte)((stage + 1) >> 8), 2, 0, 0, 0, e[0], e[1]); }
            if (w.Polling != now.Polling) try { Send(100, 0xF5, 0); Send(8, 0xF3, (byte)rate, 0, 2, 0, 0, 0, (byte)(1000 / w.Polling), keep); Send(100, 0xF1, 2, 8); } finally { Send(100, 0xF5, 1); } // the rate counts only inside this pair
        }
    }

    /// <summary>Simulated Venus: Mem is its memory. Addresses outside what is known make it hang, as the real one can.</summary>
    public class SimUtechsmart : IFake
    {
        public bool On = true, Deaf, Hung, Open5; public List<string> Log = new List<string>(); public byte[] Mem = new byte[0x400]; int pending;
        public SimUtechsmart() { Mem[0x2C] = 1; foreach (int b in new[] { 0x40, 0x100, 0x1B0, 0x260, 0x310 }) { new byte[] { 5, 9, 2, 9 }.CopyTo(Mem, b); for (int i = 0; i < 10; i++) new byte[] { 1, (byte)(i == 2 ? 18 : 4), 0, 7, 8, 9 }.CopyTo(Mem, b + 4 + 6 * i); } for (int i = 0; i < 5; i++) { Mem[0x32 + 2 * i] = 1; Mem[0x33 + 2 * i] = 0x55; } }
        public Device Device { get { return new Device { Path = "sim-utechsmart", Name = "Venus MMO", Vendor = 0x04D9, Product = 0xFC55, Page = 0xFFA0, Usage = 1, Feature = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimUtechsmart s; byte[] last; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (!s.On || last == null || b[0] != 2 || b.Length != 16) return false; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                if (!s.On || m.Length != 16 || m[0] != 2) return false; s.Log.Add(BitConverter.ToString(m, 1, 9)); int at = m[2] | m[3] << 8, n = m[4];
                if (m[1] == 0xF2) { if (at < 0x2C || at + n > 0x34C || n > 8) { s.Hung = true; return false; } last = new byte[16]; last[0] = 2; last[1] = 8; last[2] = (byte)at; last[3] = (byte)(0x60 + (at >> 8)); last[4] = (byte)n; last[6] = last[7] = 0xFA; Array.Copy(s.Mem, at, last, 8, n); }
                else if (m[1] == 0xF5) { s.Open5 = m[2] == 0; if (!s.Open5 && s.pending > 0) { s.Mem[s.pending & 0xFFF] = (byte)(s.pending >> 12); s.pending = 0; } }
                else if (m[1] == 0xF3 && !s.Deaf) { if (at < 0x40) { if (s.Open5) { s.pending = at | m[8] << 12; s.Mem[at + 1] = m[9]; } } else Array.Copy(m, 8, s.Mem, at, n); } return true;
            }
        }
    }
}
