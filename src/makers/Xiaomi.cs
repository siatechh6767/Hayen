using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Xiaomi Mi Gaming Mouse on its cable. Report 4D: command, then data. Reads are answered with the same report and command, writes are not answered.
    /// Through the receiver (500B) the mouse takes the commands without effect, so that one is not supported.
    /// </summary>
    public static class XiaomiMakers
    {
        // the macro channel (report 57) can make the interface's reports longer than the 32 bytes used here
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x2717 && d.Product == 0x5009 && d.Page == 0xFF00 && d.Usage == 2 && d.Input >= 32 && d.Output >= 32, Air = d => false, Open = (b, d) => new XiaomiMouse(b, d) } };
    }

    public class XiaomiMouse : MakerMouse
    {
        public XiaomiMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Xiaomi Mi Gaming Mouse"; } } protected override string Url { get { return "https://www.mi.com/"; } }
        const byte SetDpi = 0xC1, Dpi = 0xC2, SetRate = 0xC3, Rate = 0xC4, Cell = 0x90;
        void Send(params byte[] c) { if ((c[0] < SetDpi || c[0] > Rate) && c[0] != Cell) throw new Exception("Command not allowed"); var q = new byte[dev.Output]; q[0] = 0x4D; c.CopyTo(q, 1); pipe.Write(q); }
        byte[] Ask(byte command, int ms = 1500) { Send(command); return Wait(ms, x => x[0] == 0x4D && x[1] == command); }
        public override Power Battery() { return Power.Of(Ask(Cell, 450)[3]); }
        static readonly int[] Rates = { 1000, 500, 250, 125 }; byte[] stages; int active; // the rate is sent as 1, 2, 4 or 8
        protected override MouseProfile Values()
        {
            var r = Ask(Dpi); stages = r.Skip(3).Take(5).ToArray(); active = r[8]; if (active > 4) throw new Refused(); X = Y = stages[active] * 50; if (X < 50 || X > 7200) throw new Refused();
            int z = Array.IndexOf(new byte[] { 1, 2, 4, 8 }, Ask(Rate)[3]); if (z < 0) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = Rates[z] };
            Describe("xiaomi-5009", false, Steps(50, 7200, 50), Rates, p.Polling); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI)
            {
                if (stages.Any(x => x < 1 || x > 144)) throw new Refused(); // all five go back together; an empty one would become a stage of 0 DPI
                var s = (byte[])stages.Clone(); s[active] = (byte)(w.DPI / 50); Send(SetDpi, s[0], s[1], s[2], s[3], s[4], (byte)active, 0, 5); Settle.For(100);
            }
            if (w.Polling != now.Polling) { Send(SetRate, (byte)(1 << Array.IndexOf(Rates, w.Polling))); Settle.For(100); }
        }
    }

    public class SimXiaomi : IFake
    {
        public byte[] Stages = { 2, 16, 32, 48, 96 }; public int Active = 1, Rate = 1, Cell = 88; public bool On = true, Deaf; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-mi", Name = "Mi Gaming Mouse", Vendor = 0x2717, Product = 0x5009, Page = 0xFF00, Usage = 2, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimXiaomi s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 12)); if (!s.On || m.Length != 64 || m[0] != 0x4D) return; var r = new byte[64]; r[0] = 0x4D; r[1] = m[1];
                if (m[1] == 0xC2) { s.Stages.CopyTo(r, 3); r[8] = (byte)s.Active; } else if (m[1] == 0xC4) r[3] = (byte)s.Rate; else if (m[1] == 0x90) r[3] = (byte)s.Cell; else { if (!s.Deaf) { if (m[1] == 0xC1) { s.Stages = m.Skip(2).Take(5).ToArray(); s.Active = m[7]; } else if (m[1] == 0xC3) s.Rate = m[2]; } return; }
                q.Enqueue(new byte[64]); q.Enqueue(r);
            }
        }
    }
}
