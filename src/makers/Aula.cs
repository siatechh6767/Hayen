using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>AULA SC590 Pro, on its cable or behind its receiver. The SC380 Pro shares its receiver with LEOBOG and is driven there.</summary>
    public static class AulaMakers
    {
        public const string Url = "https://hub.aulacn.com/";
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0xB6A4 && (d.Product == 0x4000 || d.Product == 0x4001) && d.Page == 0xFF01 && d.Usage == 1 && d.Feature == 41, Air = d => d.Product == 0x4001, Open = (b, d) => new AulaSc590(b, d) },
        };
    }

    public class AulaSc590 : MakerMouse
    {
        // sensor code for 100, 200 ... 12000 DPI; the sixth stage doubles it
        static readonly byte[] Codes = { 0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 16, 17, 18, 19, 20, 22, 23, 24, 25, 26, 27, 29, 30, 31, 32, 33, 35, 37, 38, 39, 40, 41, 42, 44, 45, 46, 47, 48, 50, 51, 52, 53, 54, 56, 57, 58, 59, 60, 62, 63, 64, 65, 66, 68, 69, 70, 71, 72, 74, 75, 76, 77, 78, 80, 81, 82, 83, 84, 86, 87, 88, 89, 90, 92, 93, 94, 95, 96, 98, 99, 100, 101, 102, 104, 105, 106, 107, 108, 110, 111, 112, 113, 114, 116, 117, 118, 119, 120, 122, 123, 124, 125, 126, 128, 129, 130, 131, 132, 134, 135, 136, 137, 138, 140, 141, 142, 143 };
        byte turn; byte[] stages; int cell;
        public AulaSc590(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "AULA SC590 Pro"; } } protected override string Url { get { return AulaMakers.Url; } }

        /// <summary>81 reads the sensor kind, 83 and 86 read polling and DPI, 03 and 06 write them. The answer repeats the first eight bytes of the request.</summary>
        byte[] Ask(byte command, int n, byte[] v = null)
        {
            if (command != 0x81 && command != 0x83 && command != 0x86 && command != 3 && command != 6) throw new Exception("Command not allowed");
            for (int i = 0; i < 3; i++)
            {
                var q = new byte[41]; q[0] = 6; q[3] = command; q[4] = turn++; q[8] = (byte)n; if (v != null) v.CopyTo(q, 9); if (!pipe.SetFeature(q)) continue; Settle.For(180); var r = new byte[41]; r[0] = 6;
                if (pipe.GetFeature(r) && r.Take(9).SequenceEqual(q.Take(9))) return r.Skip(9).Take(n).ToArray();
            }
            throw new Exception("마우스 응답 없음");
        }
        protected override MouseProfile Values()
        {
            var chip = Ask(0x81, 3); cell = chip[1] & 0x7F; if (chip[2] != 8) throw new Refused(); // another sensor has other DPI codes
            byte z = Ask(0x83, 1)[0]; stages = Ask(0x86, 20); int count = 0; while (count < 9 && stages[0] >> count > 0) count++; int stage = stages[1] - 1; if (!new byte[] { 1, 2, 4, 8 }.Contains(z) || stages[0] != (1 << count) - 1 || stage < 0 || stage >= count) throw new Refused();
            int step = stage == 5 ? 200 : 100, i = Array.IndexOf(Codes, stages[2 + 2 * stage]); if (i < 0 || stages[3 + 2 * stage] != 0) throw new Refused(); X = Y = (i + 1) * step; int max = stage == 5 ? 20000 : 12000; if (X > max) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = 1000 / z }; Describe("aula-sc590", false, Steps(step, max, step), new[] { 125, 250, 500, 1000 }, p.Polling); return p;
        }
        /// <summary>What the top bit of the level stands for is not known, so nothing is said about charging.</summary>
        public override Power Battery() { return Power.Of(cell); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var v = (byte[])stages.Clone(); v[2 * v[1]] = Codes[w.DPI / (v[1] == 6 ? 200 : 100) - 1]; Ask(6, 20, v); Settle.For(240); } if (w.Polling != now.Polling) { Ask(3, 1, new[] { (byte)(1000 / w.Polling) }); Settle.For(240); }
        }
    }

    /// <summary>A simulated SC590 Pro.</summary>
    public class SimAula : IFake
    {
        public bool On = true, Deaf; public byte Chip = 8, Rate = 1, Cell = 80; public byte[] Stages = { 63, 2, 3, 0, 9, 0, 18, 0, 37, 0, 75, 0, 119, 0, 7, 7, 7, 7, 7, 7 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-aula", Name = "AULA", Vendor = 0xB6A4, Product = 0x4001, Page = 0xFF01, Usage = 1, Feature = 41 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimAula s; byte[] last; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (last == null || b.Length != last.Length) return false; Array.Copy(last, b, b.Length); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 41)); last = null; if (m.Length != s.Device.Feature) return false; var r = (byte[])m.Clone();
                if (!s.On) return true; byte[] v = m[3] == 0x81 ? new byte[] { 0, s.Cell, s.Chip } : m[3] == 0x83 ? new[] { s.Rate } : m[3] == 0x86 ? s.Stages : new byte[0]; v.CopyTo(r, 9); if (!s.Deaf) { if (m[3] == 3) s.Rate = m[9]; if (m[3] == 6) s.Stages = m.Skip(9).Take(20).ToArray(); } last = r; return true;
            }
        }
    }
}
