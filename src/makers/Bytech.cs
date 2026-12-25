using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// IPI Float 88 (Bytech). Shown only: its DPI command always repaints the stage in white and nothing tells which colour was there,
    /// and its polling command changes the cable and the receiver together.
    /// </summary>
    public static class BytechMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x372E && (d.Product == 0x1014 || d.Product == 0x1015) && d.Page == 0xFF00 && d.Usage == 1 && d.Feature == 64, Air = d => d.Product == 0x1014, Open = (b, d) => new BytechMouse(b, d) } };
    }

    public class BytechMouse : MakerMouse
    {
        static readonly int[] Rates = { 1000, 500, 250, 125, 8000, 4000, 2000 };
        public BytechMouse(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "IPI Float 88"; } } protected override string Url { get { return null; } }
        /// <summary>50 00 asks; block 0A holds the sensor settings, block 0 the DPI stages in parts, block 2 the battery. The answer repeats only the block, at byte 4.</summary>
        byte[] Ask(byte block, byte part)
        {
            var q = new byte[64]; new byte[] { 3, 0, 0x50, 0, block, 0x4F, part }.CopyTo(q, 0); q[1] = (byte)q.Skip(2).Sum(x => x); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
            for (int i = 0; i < 6; i++) { Settle.For(i == 0 ? 30 : 40); var r = new byte[64]; r[0] = 3; if (pipe.GetFeature(r) && r[4] == block && !r.SequenceEqual(q)) return r; } throw new Exception("마우스 응답 없음");
        }
        protected override MouseProfile Values()
        {
            var s = Ask(0x0A, 0x40); int rate = dev.Product == 0x1014 ? s[7] & 7 : s[7] >> 4 & 7, stage = (s[8] >> 4) - 1, count = s[8] & 15; if (rate > 6 || count < 1 || count > 6 || stage < 0 || stage >= count || s[9] != 1 && s[9] != 2) throw new Refused();
            var d = Ask(0, 0x41).Skip(7).Take(9).ToList(); if (stage > 3) { Ask(0x0A, 0x40); d.AddRange(Ask(0, 0x42).Skip(6).Take(10)); } // the question in between makes sure the second part is not the first one again
            int v = d[2 * stage] | d[2 * stage + 1] << 8; X = Y = v >= 30000 ? v : (v + 1) * 50; if (X > 42000) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[rate], LOD = s[9] - 1, Snap = (s[11] & 1) != 0, Hyper = (s[11] & 0x10) != 0, Motion = (s[11] & 0x20) != 0 };
            Describe("bytech-float88", false, new int[0], new int[0], p.Polling, new[] { "Low", "High" }, Three, true);
            Offer("mode", s[11] >> 6, new[] { 0, 1, 2 }, null, new[] { "Normal", "High Speed", "Game" }); Offer("glass", s[11] >> 1 & 1, Extra.OffOn, null); Offer("debounce", s[10], Extra.Range(0, 60), null); Offer("sleep", s[14] * 30, Extra.Range(30, 1800, 30), null); return p;
        }
        /// <summary>E4 is how a full battery is told. The mouse does not say whether it charges.</summary>
        public override Power Battery() { int v = Ask(2, 0x81)[6]; return Power.Of(v == 0xE4 ? 100 : v); }
        protected override void Write(MouseProfile w, MouseProfile now) { throw new Exception("Command not allowed"); }
    }

    /// <summary>A simulated Float 88.</summary>
    public class SimBytech : IFake
    {
        public int Pid = 0x1014; public bool On = true; public byte Rate = 0x34, Stage = 0x26, Lod = 2, Flags = 0x21, Cell = 82, Bounce = 2, Rest = 4; public int[] Stages = { 7, 15, 31, 63, 127, 42000 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-bytech", Name = "IPI", Vendor = 0x372E, Product = Pid, Page = 0xFF00, Usage = 1, Feature = 64 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimBytech s; byte[] last = new byte[64], next; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (b.Length != 64 || b[0] != 3) return false; last.CopyTo(b, 0); if (next != null) { last = next; next = null; } return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 8)); if (m.Length != 64 || m[0] != 3 || m[1] != (byte)m.Skip(2).Sum(x => x)) return false; last = s.On ? last : (byte[])m.Clone(); if (!s.On) return true; var r = new byte[64]; r[0] = 3; r[2] = 0x50; r[4] = m[4];
                if (m[4] == 0x0A) new byte[] { s.Rate, s.Stage, s.Lod, s.Bounce, s.Flags, 0, 0, s.Rest }.CopyTo(r, 7); else if (m[4] == 2) { if (m[6] != 0x81) return true; r[6] = s.Cell; } else { var all = s.Stages.SelectMany(v => new[] { (byte)v, (byte)(v >> 8) }).Concat(new byte[10]).ToArray(); if (m[6] == 0x41) Array.Copy(all, 0, r, 7, 9); else Array.Copy(all, 9, r, 6, 10); } next = r; return true;
            }
        }
    }
}
