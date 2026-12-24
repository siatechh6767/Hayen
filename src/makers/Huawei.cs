using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// HUAWEI Wireless Mouse GT, on its cable or over Bluetooth. Message: report number, C0 to read or 40 to change, command, length (two bytes), data.
    /// A change is answered with EC AC and kept only after a store command, which names the groups to keep. Its neighbours 62 and 63 reset the mouse and are never sent.
    /// </summary>
    public static class HuaweiMakers
    {
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x12D1 && ((d.Product == 0x10A8 || d.Product == 0x10B0) && d.Page == 0xFF00 && d.Usage == 1 && d.Input == 65 && d.Output == 65 || d.Product == 0x10B1 && d.Page == 0xFF05 && d.Usage == 1 && d.Input >= 21 && d.Output >= 21), Air = d => d.Product == 0x10B1, Open = (b, d) => new HuaweiMouse(b, d) },
        };
    }

    public class HuaweiMouse : MakerMouse
    {
        public HuaweiMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "HUAWEI Wireless Mouse GT"; } } protected override string Url { get { return "https://consumer.huawei.com/"; } }
        bool Blue { get { return dev.Product == 0x10B1; } } const byte Look = 0xC0, Change = 0x40;
        byte[] Ask(byte kind, byte command, params byte[] v)
        {
            if (!(kind == Look && (command == 0 || command == 10) || kind == Change && (command == 4 || command == 6 || command == 0x60 && v[2] == 1 && v.Skip(3).All(x => x == 0)))) throw new Exception("Command not allowed");
            var q = new byte[dev.Output]; q[0] = (byte)(Blue ? 4 : 0); q[1] = kind; q[2] = command; q[3] = (byte)v.Length; v.CopyTo(q, 5); pipe.Write(q); var r = Wait(command == 10 ? 500 : 1500, x => x[0] == q[0] && x[1] == kind && x[2] == command);
            if (kind == Change ? r[5] != 0xEC || r[6] != 0xAC : r[3] == 3 && r[4] == 0 && r[5] == 0xEC && r[6] == 0xFA) throw new Refused(); return r;
        }
        /// <summary>The level stands past the stated length of the reply; the maker's program reads it there too. Charging is not told.</summary>
        public override Power Battery() { return Power.Of(Ask(Look, 10)[11]); }
        static readonly int[] Rates = { 1000, 500, 250, 125 }; byte[] stages; byte active;
        protected override MouseProfile Values()
        {
            var r = Ask(Look, 0, 0x27, 0x34, 0x42, 0x51); stages = r.Skip(15).Take(5).ToArray(); active = r[14]; if (active > 4 || stages.Any(x => x < 1 || x > 160) || r[12] > 3) throw new Refused(); X = Y = stages[active] * 100;
            var p = new MouseProfile { DPI = X, Polling = Blue ? 0 : Rates[r[12]] }; Describe("huawei-" + dev.Product.ToString("x4"), false, Steps(100, 16000, 100), Blue ? new int[0] : Rates, p.Polling); return p; // over Bluetooth the link sets the rate
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var s = (byte[])stages.Clone(); s[active] = (byte)(w.DPI / 100); Ask(Change, 6, new byte[] { active, 1 }.Concat(s).ToArray()); }
            if (Info.Rates.Length > 0 && w.Polling != now.Polling) Ask(Change, 4, (byte)Array.IndexOf(Rates, w.Polling));
            Ask(Change, 0x60, (byte)dev.Product, (byte)(dev.Product >> 8), 1, 0, 0, 0, 0); Settle.For(100); // keep DPI and rate; not lighting, not buttons
        }
    }

    public class SimHuawei : IFake
    {
        public int Pid = 0x10A8, Active = 2, Rate = 0, Cell = 82; public byte[] Stages = { 4, 8, 16, 32, 76 }; public bool On = true, Deaf, Refuse, Stored; public List<string> Log = new List<string>(); bool Blue { get { return Pid == 0x10B1; } }
        public Device Device { get { int n = Blue ? 21 : 65; return new Device { Path = "sim-hw", Name = "HUAWEI Wireless Mouse GT", Vendor = 0x12D1, Product = Pid, Page = Blue ? 0xFF05 : 0xFF00, Usage = 1, Input = n, Output = n }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimHuawei s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 13)); if (!s.On || m.Length != s.Device.Output || m[0] != (s.Blue ? 4 : 0)) return; var r = new byte[m.Length]; r[0] = m[0]; r[1] = m[1]; r[2] = m[2]; r[3] = 3; bool no = s.Refuse;
                if (m[1] == 0xC0 && m[2] == 10 && m[3] == 0 && !no) r[11] = (byte)s.Cell; else if (m[1] == 0xC0) { if (no || m[2] != 0 || m[3] != 4 || BitConverter.ToString(m, 5, 4) != "27-34-42-51") { r[5] = 0xEC; r[6] = 0xFA; } else { r[3] = 16; r[5] = 1; r[9] = 0xA8; r[10] = 0x10; r[12] = (byte)s.Rate; r[14] = (byte)s.Active; s.Stages.CopyTo(r, 15); } }
                else { r[5] = 0xEC; r[6] = 0xAC; if (!s.Deaf) { if (m[2] == 6) { s.Active = m[5]; if (m[6] == 1) s.Stages = m.Skip(7).Take(5).ToArray(); } else if (m[2] == 4) s.Rate = m[5]; else if (m[2] == 0x60) s.Stored = m[7] == 1; } }
                q.Enqueue(new byte[m.Length]); q.Enqueue(r);
            }
        }
    }
}
