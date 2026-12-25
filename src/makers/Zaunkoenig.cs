using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Zaunkoenig M2K and M3K keep everything in one 16-bit word: DPI step (bits 0-8), lift-off (9-10), polling rate (11-12), USB high speed (13), angle snap (14), swapped main button (15).
    /// Feature report 3 reads and writes it, report 2 is the firmware name. A second word in the message must be 0: FFFF there resets the mouse.
    /// </summary>
    public static class ZaunkoenigMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x0483 && (d.Product == 0xA462 || d.Product == 0xA3CF) && d.Page == 0xFF00 && d.Feature >= 5, Air = d => false, Open = (b, d) => new ZaunkoenigMouse(b, d) } };
    }

    public class ZaunkoenigMouse : MakerMouse
    {
        public ZaunkoenigMouse(IBus bus, Device d) : base(bus, d, false) { }
        bool M3k { get { return dev.Product == 0xA462; } } int Step { get { return M3k ? 50 : 100; } }
        protected override string Name { get { return M3k ? "Zaunkoenig M3K" : "Zaunkoenig M2K"; } } protected override string Url { get { return "https://zaunkoenig.co/zaunkoenfigurator"; } }
        byte[] Get(byte report) { var r = new byte[dev.Feature]; r[0] = report; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); return r; }
        static readonly int[] Rates = { 8000, 4000, 2000, 1000 }; int word;
        protected override MouseProfile Values()
        {
            if (!Encoding.ASCII.GetString(Get(2), 1, dev.Feature - 1).Contains("parawizard new v0.8")) throw new Refused(); // other firmware may order the bits differently
            var r = Get(3); word = r[1] | r[2] << 8; X = Y = ((word & 0x1FF) + 1) * Step; int h = (word >> 9 & 3) - (M3k ? 0 : 2); bool fast = (word & 0x2000) != 0; if (X > (M3k ? 20000 : 12000) || h < 0 || h > (M3k ? 2 : 1)) throw new Refused();
            // At USB full speed the mouse always runs at 1000 Hz. Leaving full speed reconnects it, so faster rates are offered only when it is at high speed already.
            var p = new MouseProfile { DPI = X, LOD = h, Polling = fast ? Rates[word >> 11 & 3] : 1000 };
            Describe("zaunkoenig-" + dev.Product.ToString("x4"), false, Steps(Step, M3k ? 20000 : 12000, Step), fast ? Rates : new[] { 1000 }, p.Polling, M3k ? new[] { "1 mm", "2 mm", "3 mm" } : new[] { "2 mm", "3 mm" }); Offer("snap", word >> 14 & 1, Extra.OffOn, v => Put(word & ~0x4000 | v << 14, 0xA000)); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            int n = word; if (w.DPI != now.DPI) n = n & ~0x1FF | w.DPI / Step - 1; if (w.LOD != now.LOD) n = n & ~0x600 | w.LOD + (M3k ? 0 : 2) << 9; if (w.Polling != now.Polling) n = n & ~0x1800 | Array.IndexOf(Rates, w.Polling) << 11; if (n != word) Put(n, 0xE000);
        }
        /// <summary>keep: bits that this change must leave alone. USB speed and the main button are never changed.</summary>
        void Put(int n, int keep)
        {
            if ((n & keep) != (word & keep)) throw new Exception("Command not allowed"); var q = new byte[dev.Feature]; q[0] = 3; q[1] = (byte)n; q[2] = (byte)(n >> 8); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(50); word = n;
        }
    }

    public class SimZaunkoenig : IFake
    {
        public int Pid = 0xA462, Word; public string Firmware = "parawizard new v0.8"; public bool On = true, Deaf, Reset; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-zk", Name = "M3K", Vendor = 0x0483, Product = Pid, Page = 0xFF00, Usage = 1, Feature = 65, FeatureIds = new[] { 2, 3 } }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimZaunkoenig s; public void Dispose() { } public void Write(byte[] m) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { return Read(n); }
            public bool GetFeature(byte[] b) { if (!s.On || b.Length != 65) return false; if (b[0] == 2) Encoding.ASCII.GetBytes(s.Firmware).CopyTo(b, 1); else if (b[0] == 3) { b[1] = (byte)s.Word; b[2] = (byte)(s.Word >> 8); } else return false; return true; }
            public bool SetFeature(byte[] m) { s.Log.Add(BitConverter.ToString(m, 0, 5)); if (m[0] != 3 || m.Length != 65) return false; if (m[3] != 0 || m[4] != 0) { s.Reset = true; return true; } if (!s.Deaf) s.Word = m[1] | m[2] << 8; return true; }
        }
    }
}
