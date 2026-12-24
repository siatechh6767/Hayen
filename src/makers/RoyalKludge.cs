using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// VortexSeries IGNIX F3 Pro on its cable. The Royal Kludge M30 shares its USB numbers with the LEOBOG GM3 and is in Leobog.cs; the Fater mouse only tells its polling rate and is left out.
    /// The receiver of the F3 Pro carries the number of the Attack Shark X3's, which another driver owns.
    /// </summary>
    public static class RoyalKludgeMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x1D57 && d.Product == 0x211B && d.Page == 0x0B && d.Feature >= 59, Air = d => false, Open = (b, d) => new VortexMouse(b, d) } };
    }

    public class VortexMouse : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public VortexMouse(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "VortexSeries IGNIX F3 Pro"; } } protected override string Url { get { return null; } }
        /// <summary>Every report must have its own exact length: longer ones cut the answer short or reset the mouse. The mouse also turns down a message now and then and takes the same one a moment later.</summary>
        void Put(byte[] q)
        {
            if (!(q[0] == 0xA0 && q.Length == 8 || q[0] == 4 && q.Length == 52 || q[0] == 6 && q.Length == 9)) throw new Exception("Command not allowed"); for (int i = 0; i < 8; i++) { if (pipe.SetFeature(q)) return; Thread.Sleep(60 * Pace); } throw new Exception("마우스 응답 없음");
        }
        /// <summary>Report A0 says which report is wanted; when it shows 1 the answer lies ready.</summary>
        byte[] Get(byte id, int n, byte flag = 1)
        {
            for (int k = 0; k < 2; k++)
            {
                Put(new byte[] { 0xA0, id, (byte)n, 0, flag, 0, 0, 0 }); bool ready = false; for (int i = 0; i < 12 && !ready; i++) { Thread.Sleep((i == 0 ? 35 : 20) * Pace); var a = new byte[8]; a[0] = 0xA0; ready = pipe.GetFeature(a) && a[1] == 1; }
                if (!ready) continue; var r = new byte[n]; r[0] = id; if (pipe.GetFeature(r) && r[0] == id && r[1] == n) return r;
            }
            throw new Exception("마우스 응답 없음");
        }
        static int Sum(byte[] b) { return b.Skip(3).Take(47).Sum(x => x); }
        static readonly int[] Rates = { 125, 250, 500, 1000 }; byte[] sensor; byte rate;
        protected override MouseProfile Values()
        {
            if (Get(0x0B, 8, 0)[2] != 0xBC) throw new Refused(); var s = Get(4, 56); int at = s[24] - 1; if (s[2] != 1 || Sum(s) != (s[50] << 8 | s[51]) || at < 0 || at > 5 || (s[5] >> at & 1) == 0 || s[3] >> 4 > 1 || (s[3] & 15) > 1 || s[4] >> 4 > 1 || (s[4] & 15) > 1) throw new Refused(); // BC is the F3 Pro
            sensor = s; X = Y = ((s[8 + at] | s[16 + at] << 8) + 1) * ((s[6] >> at & 1) == 1 ? 100 : 50); var z = Get(6, 9); rate = z[3]; int r = rate & 15; if (X > 40000 || z[2] != 1 || (z[3] ^ z[4]) != 0xFF || r < 1 || r > 4) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[r - 1], LOD = s[3] >> 4, Hyper = (s[3] & 1) == 1, Snap = s[4] >> 4 == 1, Motion = (s[4] & 1) == 1 };
            Describe("vortex-211b", true, Steps(50, 26000, 50).Concat(Steps(26100, 40000, 100)), Rates, p.Polling, new[] { "1 mm", "2 mm" }, Three); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = sensor.Take(52).ToArray(); int at = b[24] - 1; if (w.DPI != now.DPI) { bool big = w.DPI > 26000; int v = w.DPI / (big ? 100 : 50) - 1; b[8 + at] = (byte)v; b[16 + at] = (byte)(v >> 8); b[6] = (byte)(big ? b[6] | 1 << at : b[6] & ~(1 << at)); }
            b[3] = (byte)(w.LOD << 4 | (w.Hyper ? 1 : 0)); b[4] = (byte)((w.Snap ? 16 : 0) | (w.Motion ? 1 : 0)); if (!b.SequenceEqual(sensor.Take(52))) { int sum = Sum(b); b[50] = (byte)(sum >> 8); b[51] = (byte)sum; Put(b); Thread.Sleep(100 * Pace); }
            if (w.Polling != now.Polling) { var v = (byte)(rate & 0xF0 | Array.IndexOf(Rates, w.Polling) + 1); Put(new byte[] { 6, 9, 1, v, (byte)~v, 0, 0, 0, 0 }); Thread.Sleep(100 * Pace); } // the upper half is the rate without the cable
        }
    }

    /// <summary>Simulated F3 Pro. It turns down the first message of every kind, as the real one does.</summary>
    public class SimRoyalKludge : IFake
    {
        public int Model = 0xBC, Resets; public bool On = true, Deaf; public List<string> Log = new List<string>(); public byte[] Sensor = new byte[56], Rate = { 6, 9, 1, 0x44, 0xBB, 0, 0, 0, 0 };
        public SimRoyalKludge() { new byte[] { 4, 0x38, 1, 0, 1, 0x3F, 0x20, 0, 0x0F, 0x2F, 0x3F, 0x6F, 0x9F, 0x8F }.CopyTo(Sensor, 0); Sensor[21] = 1; Sensor[24] = 1; for (int i = 25; i < 50; i++) Sensor[i] = (byte)(i * 6); Seal(); }
        public void Seal() { int n = 0; for (int i = 3; i < 50; i++) n += Sensor[i]; Sensor[50] = (byte)(n >> 8); Sensor[51] = (byte)n; }
        public Device Device { get { return new Device { Path = "sim-vortex", Name = "USB Gaming Mouse", Vendor = 0x1D57, Product = 0x211B, Page = 0x0B, Usage = 0, Feature = 262 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimRoyalKludge s; int want = -1, wait; readonly HashSet<int> met = new HashSet<int>(); public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool SetFeature(byte[] m)
            {
                if (!s.On || met.Add(m[0])) return false; s.Log.Add(BitConverter.ToString(m, 0, Math.Min(m.Length, 24))); if (m[0] == 0xA0 && m.Length == 8) { want = m[1]; wait = 2; return true; } if (m[0] == 4 && m.Length == 52) { int n = 0; for (int i = 3; i < 50; i++) n += m[i]; if (!s.Deaf && n == (m[50] << 8 | m[51])) Array.Copy(m, s.Sensor, 52); return true; }
                if (m[0] == 6 && m.Length == 9) { if (!s.Deaf && (m[3] ^ m[4]) == 0xFF) s.Rate = (byte[])m.Clone(); return true; } s.Resets++; return false;
            }
            public bool GetFeature(byte[] b)
            {
                if (!s.On) return false; if (b[0] == 0xA0) { if (b.Length != 8) { s.Resets++; return false; } b[1] = (byte)(--wait < 0 ? 1 : 0); return true; } if (b[0] != want || wait >= 0) return false; var r = want == 4 ? s.Sensor : want == 6 ? s.Rate : want == 0x0B ? new byte[] { 0x0B, 8, (byte)s.Model, 0x7B, 0xDD, 0x87, 0x51, 0 } : null; if (r == null || b.Length != r.Length) { s.Resets++; return false; } r.CopyTo(b, 0); return true;
            }
        }
    }
}
