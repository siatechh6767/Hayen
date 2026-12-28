using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// The two IntelliMouse models of 2017 and 2019. Feature report 24 carries property, length and data; report 27 brings the answer, which starts with the property.
    /// The Pro has a vendor page. The Classic uses its media key interface and answers with input reports; Windows lets others open that one.
    /// </summary>
    public static class MicrosoftMakers
    {
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x045E && (d.Product == 0x082A && d.Page == 0xFF07 && d.Usage == 0x212 && d.Feature >= 73 || d.Product == 0x0823 && d.Page == 0x0C && d.Usage == 1 && d.Feature >= 32 && d.Input >= 7), Air = d => false, Open = (b, d) => new MicrosoftMouse(b, d) },
        };
    }

    public class MicrosoftMouse : MakerMouse
    {
        public MicrosoftMouse(IBus bus, Device d) : base(bus, d, true) { }
        bool Pro { get { return dev.Product == 0x082A; } }
        protected override string Name { get { return Pro ? "Microsoft Pro IntelliMouse" : "Microsoft Classic IntelliMouse"; } } protected override string Url { get { return "https://www.microsoft.com/accessories"; } }
        const byte Dpi = 0x97, Rate = 0x84, Height = 0xB6, SetDpi = 0x96, SetRate = 0x83, SetHeight = 0xB8;
        void Send(byte property, params byte[] v)
        {
            if (!(Pro ? new[] { Dpi, Rate, Height, SetDpi, SetRate, SetHeight } : new[] { Dpi, SetDpi }).Contains(property)) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; q[0] = 0x24; q[1] = property; q[2] = (byte)v.Length; v.CopyTo(q, 3); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        /// <summary>Returns the data behind the answer's head, which is one byte longer on the Classic.</summary>
        byte[] Ask(byte property)
        {
            Send(property, 0); if (!Pro) return Wait(1000, x => x[0] == 0x27 && x[1] == property).Skip(5).ToArray();
            for (int i = 0; i < 20; i++) { Settle.For(i == 0 ? 50 : 25); var r = new byte[dev.Feature]; r[0] = 0x27; if (pipe.GetFeature(r) && r[0] == 0x27 && r[1] == property) return r.Skip(4).ToArray(); }
            throw new Exception("마우스 응답 없음");
        }
        static readonly int[] Rates = { 1000, 500, 125 };
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); var d = Ask(Dpi); X = Y = d[0] | d[1] << 8; string id = "microsoft-" + dev.Product.ToString("x4"); if (X < (Pro ? 200 : 400) || X > (Pro ? 16000 : 3200)) throw new Refused(); p.DPI = X;
            if (!Pro) { Describe(id, false, Steps(400, 3200, 200), new int[0], 0); return p; }
            int r = Ask(Rate)[0], h = Ask(Height)[0]; if (r > 2) throw new Refused(); p.Polling = Rates[r]; if (h < 2) p.LOD = h; // from 2 on it is a height measured on the owner's mat, which must not be lost
            Describe(id, false, Steps(200, 16000, 50), Rates, p.Polling, h < 2 ? new[] { "Low", "High" } : null); return p;
        }
        void Set(byte property, params byte[] v) { Send(property, v); Settle.For(Pro ? 250 : 50); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            byte l = (byte)w.DPI, h = (byte)(w.DPI >> 8); if (w.DPI != now.DPI) { if (Pro) Set(SetDpi, l, h); else Set(SetDpi, 0, l, h); }
            if (Info.Rates.Length > 0 && w.Polling != now.Polling) Set(SetRate, (byte)Array.IndexOf(Rates, w.Polling)); if (Info.Lods != null && w.LOD != now.LOD) Set(SetHeight, (byte)w.LOD);
        }
    }

    public class SimMicrosoft : IFake
    {
        public int Pid = 0x082A, Dpi = 1600, Rate = 0, Height = 0; public bool On = true, Deaf; public List<string> Log = new List<string>(); bool Pro { get { return Pid == 0x082A; } }
        public Device Device { get { return Pro ? new Device { Path = "sim-ms", Name = "Pro IntelliMouse", Vendor = 0x045E, Product = Pid, Page = 0xFF07, Usage = 0x212, Input = 41, Feature = 73 } : new Device { Path = "sim-ms", Name = "Classic IntelliMouse", Vendor = 0x045E, Product = Pid, Page = 0x0C, Usage = 1, Input = 32, Feature = 32 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimMicrosoft s; byte[] last; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public void Write(byte[] m) { throw new Exception("no output report"); }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public bool GetFeature(byte[] b) { if (!s.Pro || last == null || b[0] != 0x27) return false; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 8)); if (!s.On || m[0] != 0x24 || m.Length != s.Device.Feature) return false; int c = m[1], o = s.Pro ? 3 : 4; var r = new byte[s.Pro ? 73 : 32]; r[0] = 0x27; r[1] = m[1]; r[3] = 2; int v;
                if (c == 0x97) v = s.Dpi; else if (c == 0x84) { v = s.Rate; r[3] = 1; } else if (c == 0xB6) { v = s.Height; r[3] = 1; } else { if (s.Deaf) return true; if (c == 0x96) s.Dpi = m[o] | m[o + 1] << 8; else if (c == 0x83) s.Rate = m[3]; else if (c == 0xB8) s.Height = m[3]; return true; }
                r[o + 1] = (byte)v; r[o + 2] = (byte)(v >> 8); last = r; if (!s.Pro) { q.Enqueue(new byte[32]); q.Enqueue(r); } return true;
            }
        }
    }
}
