using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Darmoshark M and AIR mice of 2024 and later, on a cable or behind the 8K receivers. 64 bytes each way: family, 0, 80 + length, command, data, and a last byte that brings the sum to A1.
    /// Bit 40 of the family passes a request through the receiver to the mouse.
    /// </summary>
    public static class DarmosharkMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x1915 && (Receiver(d) || DarmosharkMouse.Knows(d.Product)) && d.Page == 0xFF0A && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = Receiver, Open = (b, d) => new DarmosharkMouse(b, d) } };
        public static bool Receiver(Device d) { return d.Product == 0x0801 || d.Product == 0x0805; }
    }

    public class DarmosharkMouse : MakerMouse
    {
        static readonly Dictionary<int, string> Models = new Dictionary<int, string>
        {
            { 0x0802, "M5 Air V2" }, { 0x0803, "M9" }, { 0x0806, "M2 SE" }, { 0x0807, "M3 Ultra" }, { 0x0808, "M5 V2" }, { 0x0809, "M3 Micro V2" }, { 0x080A, "M6" }, { 0x0811, "M4" },
            { 0x0812, "M6 Ultra" }, { 0x0814, "AIR28" }, { 0x0815, "M5 V2S" }, { 0x0816, "M9 Pro" }, { 0x0817, "M5 Air V2S" }, { 0x0818, "M3 Micro V2S" }, { 0x0819, "M2 Ultra" }, // from 0812 on: 40000 DPI
        };
        public static bool Knows(int product) { return Models.ContainsKey(product); }
        static readonly int[] Rates = { 125, 500, 1000, 2000, 4000, 8000 }; int mouse; byte[] sensor, system, status;
        public DarmosharkMouse(IBus bus, Device d) : base(bus, d, true) { mouse = d.Product; }
        protected override string Name { get { return "Darmoshark " + (Knows(mouse) ? Models[mouse] : ""); } } protected override string Url { get { return "https://www.darmoshark.com/"; } } bool Air { get { return DarmosharkMakers.Receiver(dev); } }

        static byte Rest(byte[] b) { return (byte)(0xA1 - b.Take(64).Sum(x => x)); }
        /// <summary>v is a whole report whose data, from byte 5 on, goes along with the command.</summary>
        byte[] Ask(byte family, byte length, byte command, byte[] v = null)
        {
            bool state = family == 1 && command == 1, write = family == 4 && (command == 2 || command == 4); if (!state && !write && !(family == 4 && (command == 1 || command == 3)) && !(family == 10 && command == 1)) throw new Exception("Command not allowed");
            var q = new byte[65]; q[1] = (byte)(family | (Air && !state ? 0x40 : 0)); q[3] = (byte)(0x80 | length); q[4] = command; if (v != null) Array.Copy(v, 5, q, 5, command == 2 ? 54 : 16); q[64] = Rest(q); bool asleep = false;
            for (int i = 0; ; i++)
            {
                pipe.Write(q); byte[] r; try { r = Wait(500, b => { if (Rest(b) != b[64]) return false; bool gone = b[1] == 1 && b[3] == 0x87 && b[4] == 3; asleep |= gone; return gone || (b[1] & 0xBF) == family && b[4] == command; }); } catch { if (i == 2) throw; continue; }
                if (asleep) throw new Exception("마우스 응답 없음"); return r;
            }
        }
        protected override MouseProfile Values()
        {
            var h = status = Ask(1, 1, 1); if (Air) { if (h[5] == 0) throw new Exception("마우스 응답 없음"); mouse = h[9] | h[10] << 8; if ((h[7] | h[8] << 8) != 0x1915 || !Knows(mouse)) throw new Refused(); } if (h[6] > 6) throw new Refused();
            sensor = Ask(4, 1, 1); system = Ask(4, 3, 3); int max = mouse >= 0x0812 ? 40000 : 30000, stage = sensor[14], z = system[9], mask = sensor[15]; if (stage > 4 || (mask >> stage & 1) == 0 || mask > 31 || z > 6 || sensor[5] > 1 || sensor[6] > 1 || sensor[7] > 1) throw new Refused();
            int at = 16 + 4 * stage; X = sensor[at] | sensor[at + 1] << 8; Y = sensor[at + 2] | sensor[at + 3] << 8; if (X < 50 || X > max || Y < 50 || Y > max) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[Math.Max(0, z - 1)], Snap = sensor[5] == 1, Hyper = sensor[6] == 1, Motion = sensor[7] == 1 }; bool lod = sensor[12] < 3; if (lod) p.LOD = sensor[12];
            Describe("darmoshark-" + mouse.ToString("x4"), false, Steps(50, max, 50), Rates.Take(h[6] == 0 ? 6 : h[6]).ToArray(), p.Polling, lod ? new[] { "Low", "Medium", "High" } : null, Three);
            // byte 8 is the esports mode, which excludes this one. It is not offered, because above 2000 Hz the mouse switches it on by itself
            Offer("turbo", sensor[8] + sensor[9] > 1 ? -1 : sensor[9], Extra.OffOn, v => { sensor[8] = 0; sensor[9] = (byte)v; Put(true); }); Offer("angle", (sbyte)sensor[13], Extra.Range(-30, 30), v => { sensor[13] = (byte)v; Put(true); });
            Offer("debounce", system[10], Extra.Range(0, 20), v => { system[10] = (byte)v; Put(false); }); Offer("sleep", system[5] | system[6] << 8, Extra.Minutes(1, 3, 5, 10, 15, 20, 25, 30, 35, 40, 60, 120, 240), v => { system[5] = system[7] = (byte)v; system[6] = system[8] = (byte)(v >> 8); Put(false); }); return p; // the second time is for Bluetooth and always the same
        }
        /// <summary>Sends one of the two blocks as it is now. The second request makes the mouse remember.</summary>
        void Put(bool first) { if (first) Ask(4, 0x3C, 2, sensor); else Ask(4, 0x10, 4, system); Ask(10, 1, 1); }
        /// <summary>State 1 is charging, 2 full; 0 and 3 are both on battery.</summary>
        public override Power Battery() { return Power.Of(status[12], status[11] > 3 ? (bool?)null : status[11] == 1); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var v = (byte[])sensor.Clone(); if (w.DPI != now.DPI) { int at = 16 + 4 * v[14]; v[at] = v[at + 2] = (byte)w.DPI; v[at + 1] = v[at + 3] = (byte)(w.DPI >> 8); }
            v[5] = (byte)(w.Snap ? 1 : 0); v[6] = (byte)(w.Hyper ? 1 : 0); v[7] = (byte)(w.Motion ? 1 : 0); if (Info.Lods != null) v[12] = (byte)w.LOD; if (!v.SequenceEqual(sensor)) { sensor = v; Put(true); }
            if (w.Polling != now.Polling) { int i = Array.IndexOf(Rates, w.Polling); system[9] = (byte)(i == 0 ? 0 : i + 1); Put(false); }
        }
    }

    /// <summary>A simulated Darmoshark mouse, on a cable or behind a receiver.</summary>
    public class SimDarmoshark : IFake
    {
        public int Pid = 0x0801, Mouse = 0x0808; public byte Cell = 82, Plug; public bool On = true, Deaf, Saved = true; public List<string> Log = new List<string>();
        public byte[] Sensor = { 0, 1, 1, 1, 0, 0, 1, 1, 0, 1, 3, 0x10, 0x0E, 0x10, 0x0E, 0x20, 3, 0x20, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 0, 0, 255, 0, 255, 0, 255, 255, 255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, System = { 0x3C, 0, 0x3C, 0, 3, 4, 1, 1, 1, 1, 0, 1, 0, 0, 0xF0, 1 };
        public Device Device { get { return new Device { Path = "sim-darmoshark", Name = "8KPL Receiver", Vendor = 0x1915, Product = Pid, Page = 0xFF0A, Usage = 1, Input = 65, Output = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimDarmoshark s; readonly Queue<byte[]> answers = new Queue<byte[]>(); public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (answers.Count == 0) throw new Exception("HID timeout"); return answers.Dequeue(); }
            public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m)); if (m.Length != 65 || m[0] != 0 || (byte)m.Sum(x => x) != 0xA1) return; bool air = s.Pid == 0x0801; var r = new byte[65]; r[1] = m[1]; r[4] = m[4]; int family = m[1] & 0xBF;
                if (family == 1 || air && !s.On) { r[1] = 1; r[3] = (byte)(s.On ? 0x99 : 0x87); r[4] = (byte)(s.On ? 1 : 3); r[5] = (byte)(s.On ? 1 : 0); r[6] = 6; r[7] = 0x15; r[8] = 0x19; r[9] = (byte)s.Mouse; r[10] = (byte)(s.Mouse >> 8); r[11] = s.Plug; r[12] = s.Cell; }
                else if ((m[1] >= 0x40) != air) return; else if (family == 10) s.Saved = true; else if (m[4] == 1) s.Sensor.CopyTo(r, 5); else if (m[4] == 3) s.System.CopyTo(r, 5);
                else if (!s.Deaf) { s.Saved = false; if (m[4] == 2) Array.Copy(m, 5, s.Sensor, 0, 54); else if (m[4] == 4) Array.Copy(m, 5, s.System, 0, 16); if (s.System[4] > 4 && s.Sensor[3] + s.Sensor[4] == 0) s.Sensor[3] = 1; }
                r[64] = (byte)(0xA1 - r.Sum(x => x)); answers.Enqueue(new byte[65]); answers.Enqueue(r);
            }
        }
    }
}
