using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Tt eSPORTS Iris Optical RGB, also sold in a Hatsune Miku shell. Every report is 2053 bytes: 0C carries commands, 05 a whole profile of 2048 bytes with a checksum.
    /// View only: a change means rewriting the whole profile, buttons and lighting included, and nobody has confirmed that on a real mouse.
    /// </summary>
    public static class ThermaltakeMakers
    {
        // the interface declares no usable values, so Windows may give any feature length for it: page and usage decide
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x264A && d.Product == 0x1019 && d.Page == 8 && d.Usage == 0x4B, Air = d => false, Open = (b, d) => new ThermaltakeMouse(b, d) } };
    }

    public class ThermaltakeMouse : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public ThermaltakeMouse(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "Tt eSPORTS Iris Optical RGB"; } } protected override string Url { get { return "https://www.thermaltake.com/"; } }
        byte[] Ask(byte report, int ms, params byte[] c)
        {
            if (!(c[0] == 0xDF && c[1] == 0x0D || c[0] == 0xC4 && c[1] == 0x0C)) throw new Exception("Command not allowed"); // read the profile number, choose what report 5 shows
            var q = new byte[2053]; q[0] = 0x0C; c.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep(ms * Pace);
            var r = new byte[2053]; r[0] = report; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); return r;
        }
        protected override MouseProfile Values()
        {
            var a = Ask(0x0C, 20, 0xDF, 0x0D); if (a[0] != 0xB0 && a[0] != 0x0C || a[2] != 0x0D || a[5] >> 4 != 5 || (a[5] & 15) > 4) throw new Refused(); int n = a[5] & 15; // the reply puts its status, B0, over the report number
            var r = Ask(5, 150, 0xC4, 0x0C, (byte)n); if (r[1] != 0xB0 || r[2] != n || (r.Skip(3).Take(2049).Sum(x => x) & 255) != 0) throw new Refused(); var s = r.Skip(4).Take(2048).ToArray();
            int count = s[8] >> 4, at = s[8] & 15, hz = Array.IndexOf(new byte[] { 8, 4, 2, 1, 0x10, 0 }, s[0]); if (count < 1 || count > 4) count = 4; if (at >= count || hz < 0) throw new Refused(); X = Y = s[9 + at] * 100; if (X < 100 || X > 5000) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = new[] { 125, 250, 500, 1000, 1500, 2000 }[hz] }; Describe("thermaltake-1019", false, Steps(100, 5000, 100), new int[0], p.Polling, null, null, true);
            Offer("snap", s[2] >> 7, Extra.OffOn, null); Offer("debounce", s[4] + 7, Extra.Range(8, 32), null); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now) { throw new Exception("Command not allowed"); }
    }

    /// <summary>Simulated Iris with five profiles.</summary>
    public class SimThermaltake : IFake
    {
        public int Active = 2; public bool On = true, Garbled; public List<string> Log = new List<string>(); public byte[][] Profiles = Enumerable.Range(0, 5).Select(i => { var s = new byte[2048]; s[0] = 1; s[2] = 0x80; s[4] = 3; s[8] = 0x41; new byte[] { 4, (byte)(8 + i), 32, 50 }.CopyTo(s, 9); s[2000] = 77; return s; }).ToArray();
        public Device Device { get { return new Device { Path = "sim-thermaltake", Name = "Iris Optical RGB", Vendor = 0x264A, Product = 0x1019, Page = 8, Usage = 0x4B, Feature = 2053 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimThermaltake s; int chosen; bool asked; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool SetFeature(byte[] m) { if (!s.On || m.Length != 2053) return false; s.Log.Add(m[0].ToString("X2") + ":" + BitConverter.ToString(m, 1, 5)); if (m[0] != 0x0C) return true; asked = m[1] == 0xDF && m[2] == 0x0D; if (m[1] == 0xC4 && m[2] == 0x0C) chosen = m[3]; return true; }
            public bool GetFeature(byte[] b)
            {
                if (!s.On || b.Length != 2053) return false; if (b[0] == 0x0C) { if (!asked) return false; b[0] = 0xB0; b[2] = 0x0D; b[5] = (byte)(0x50 | s.Active); return true; }
                if (b[0] != 5) return false; b[1] = 0xB0; b[2] = (byte)chosen; s.Profiles[chosen].CopyTo(b, 4); b[3] = (byte)(-s.Profiles[chosen].Sum(x => x)); if (s.Garbled) b[900] ^= 1; return true;
            }
        }
    }
}
