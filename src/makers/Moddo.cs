using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Orbital Ghost and Pathfinder V2, and Pathfinder V1 to look at only. The Moddo mice asked for with this file are left out: they use the free vendor number 2FE3 and no product numbers are known.
    /// </summary>
    public static class ModdoMakers
    {
        static readonly int[] Known = { 0x080C, 0x080B, 0x0747, 0x0746 };
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x1915 && Known.Contains(d.Product) && d.Page == 0xFF0A && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => d.Product == 0x080B || d.Product == 0x0746, Open = (b, d) => new OrbitalMouse(b, d) } };
    }

    public class OrbitalMouse : MakerMouse
    {
        readonly bool two, air; public OrbitalMouse(IBus bus, Device d) : base(bus, d, true) { two = d.Product >= 0x080B; air = d.Product == 0x080B || d.Product == 0x0746; }
        protected override string Name { get { return two ? "Orbital Ghost / Pathfinder V2" : "Orbital Pathfinder V1"; } } protected override string Url { get { return null; } }
        /// <summary>q[1] group (plus 40 to pass the receiver on to the mouse), q[3] command, q[4] part, data from q[5], q[64] brings the sum of all to A1. The reply repeats group and part; status notices in between are skipped.</summary>
        byte[] Ask(byte group, byte command, byte part, byte[] v = null, bool through = false)
        {
            bool read = command == 0x81 && part == 1 && (group == 1 || group == 4) || group == 4 && command == 0x83 && part == 3, set = two && (group == 4 && (command == 0xBC && part == 2 || command == 0x90 && part == 4) || group == 0x0A && command == 0x81 && part == 1); if (!read && !set) throw new Exception("Command not allowed"); // group 9 resets everything
            var q = new byte[65]; q[1] = (byte)(air && (group != 1 || through) ? group | 0x40 : group); q[3] = command; q[4] = part; if (v != null) v.CopyTo(q, 5); q[64] = (byte)(0xA1 - q.Sum(x => x)); pipe.Write(q);
            return Wait(through ? 500 : 1800, r => (group == 1 ? r[1] == (through ? 0x41 : 1) && r[3] != 0x8E && r[3] != 0x98 && r[3] != 0x99 : (r[1] & 0xBF) == group) && (group == 0x0A || r[4] == part)).Skip(5).ToArray();
        }
        /// <summary>The first question once more, this time to the mouse itself. 1 is charging, 2 full; 3 is charging on the V1 and nothing on the V2. The source shows no level on the cable.</summary>
        public override Power Battery() { if (!air) return null; var r = Ask(1, 0x81, 1, null, true); int at = two ? 6 : 1, n = r[at]; return Power.Of(r[at + 1], n > 3 ? (bool?)null : n == 1 || n == 3 && !two); }
        static int Two(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        static readonly int[] Rates = { 125, 500, 1000, 2000, 4000, 8000 }; byte[] sensor, system;
        static int Rate(int code) { if (code == 1 || code > 6) throw new Refused(); return Rates[code == 0 ? 0 : code - 1]; } // code 1 is not used
        void Dpi(byte[] b, int act, int on, int at) { if (act > 4 || (on >> act & 1) == 0) throw new Refused(); X = Two(b, at + 4 * act); Y = Two(b, at + 2 + 4 * act); if (X < 50 || X > 30000 || Y < 50 || Y > 30000) throw new Refused(); }
        static readonly string[] Heights = { "Low", "Medium", "High" }, Speeds = { "Standard", "High Performance" }; static readonly int[] Rests = Extra.Minutes(Extra.Range(1, 30));
        protected override MouseProfile Values()
        {
            var id = Ask(1, 0x81, 1); if (dev.Product == 0x080B && Two(id, 2) == 0) throw new Exception("마우스 응답 없음"); if (dev.Product == 0x080B && (Two(id, 2) != 0x1915 || Two(id, 4) != 0x080C)) throw new Refused(); // the receiver says which mouse it is paired with
            var p = new MouseProfile(); sensor = Ask(4, 0x81, 1);
            if (two)
            {
                system = Ask(4, 0x83, 3); Dpi(sensor, sensor[9], sensor[10], 11); if (sensor[0] > 1 || sensor[1] > 1 || sensor[2] > 1 || sensor[7] > 2) throw new Refused(); p.DPI = X; p.Polling = Rate(system[4]); p.Snap = sensor[0] == 1; p.Hyper = sensor[1] == 1; p.Motion = sensor[2] == 1; p.LOD = sensor[7];
                Describe("orbital-v2", false, Steps(50, 30000, 50), Rates, p.Polling, Heights, Three);
                Offer("mode", sensor[4], Extra.OffOn, v => { sensor[4] = (byte)v; Put(true); }, Speeds); Offer("angle", (sbyte)sensor[8], Extra.Range(-30, 30), v => { sensor[8] = (byte)v; Put(true); }); Offer("debounce", system[5], Extra.Range(0, 30), v => { system[5] = (byte)v; Put(false); });
                Offer("sleep", Two(system, 0), Rests, v => { system[0] = system[2] = (byte)v; system[1] = system[3] = (byte)(v >> 8); Put(false); }); return p; // the second time is for Bluetooth and always the same
            }
            int f = sensor[0]; Dpi(sensor, sensor[3], sensor[2], 4); if (sensor[39] > 2) throw new Refused(); p.DPI = X; p.Polling = Rate(sensor[1]); p.Snap = (f & 1) != 0; p.Hyper = (f & 16) != 0; p.Motion = (f & 32) != 0; p.LOD = sensor[39];
            Describe("orbital-v1", false, Steps(50, 30000, 50), Rates.Take(3).ToArray(), p.Polling, Heights, Three, true);
            Offer("mode", f >> 1 & 1, Extra.OffOn, null, Speeds); Offer("angle", (sbyte)sensor[40], Extra.Range(-30, 30), null); Offer("debounce", sensor[50], Extra.Range(0, 30), null); Offer("sleep", Two(sensor, 48), Rests, null); return p; // its message for changing DPI also carries fields that are not understood
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var s = sensor; if (w.DPI != now.DPI) { int at = 11 + 4 * s[9]; s[at] = s[at + 2] = (byte)w.DPI; s[at + 1] = s[at + 3] = (byte)(w.DPI >> 8); } // steps and their colours go back as read
            if (w.Snap != now.Snap) s[0] ^= 1; if (w.Hyper != now.Hyper) s[1] ^= 1; if (w.Motion != now.Motion) s[2] ^= 1; s[7] = (byte)w.LOD; if (w.DPI != now.DPI || w.Snap != now.Snap || w.Hyper != now.Hyper || w.Motion != now.Motion || w.LOD != now.LOD) Put(true);
            if (w.Polling != now.Polling) { int i = Array.IndexOf(Rates, w.Polling); system[4] = (byte)(i > 0 ? i + 1 : 0); Put(false); }
        }
        /// <summary>Sends one of the two blocks as it is now, what is not shown going back as read, and has it saved.</summary>
        void Put(bool first) { var b = new byte[59]; if (first) { Array.Copy(sensor, b, 31); Array.Copy(sensor, 39, b, 39, 15); Ask(4, 0xBC, 2, b); } else { Array.Copy(system, b, 16); Ask(4, 0x90, 4, b); } Ask(0x0A, 0x81, 1); }
    }

    /// <summary>Simulated Orbital. Sensor and System are the two settings blocks as the V2 answers them, Old the one block of the V1.</summary>
    public class SimModdo : IFake
    {
        public int Pid = 0x080B, Pair = 0x080C, Saved, Cell = 52, Plug = 1; public bool On = true, Deaf; public List<string> Log = new List<string>(); public byte[] Sensor = new byte[59], System = new byte[59], Old = new byte[59];
        public SimModdo()
        {
            new byte[] { 0, 0, 1, 1, 0, 1, 1, 1, 0xF6, 1, 31 }.CopyTo(Sensor, 0); new byte[] { 0x20, 2, 31, 1 }.CopyTo(Old, 0); for (int i = 0; i < 5; i++) foreach (int o in new[] { 0, 2 }) { int v = 400 << i; Sensor[11 + 4 * i + o] = Old[4 + 4 * i + o] = (byte)v; Sensor[12 + 4 * i + o] = Old[5 + 4 * i + o] = (byte)(v >> 8); }
            for (int i = 39; i < 54; i++) Sensor[i] = (byte)(i * 4); new byte[] { 60, 0, 120, 0, 3, 8, 1, 0, 1, 1, 0, 2, 3, 4, 5, 6 }.CopyTo(System, 0); Old[39] = 1;
        }
        public Device Device { get { return new Device { Path = "sim-orbital", Name = "Orbital", Vendor = 0x1915, Product = Pid, Page = 0xFF0A, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimModdo s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 12)); if (m.Length != 65 || (byte)m.Sum(x => x) != 0xA1) return; bool radio = s.Pid == 0x080B || s.Pid == 0x0746, passed = (m[1] & 0x40) != 0, two = s.Pid >= 0x080B; int g = m[1] & 0xBF, c = m[3], k = m[4]; if (passed && !radio || !passed && radio && g != 1 || !s.On && passed || !s.On && (!radio || g != 1)) return;
                var r = new byte[65]; r[1] = m[1]; r[4] = m[4]; var note = new byte[65]; note[1] = (byte)(radio ? 0x41 : 1); note[3] = 0x98; note[4] = 1; q.Enqueue(note);
                if (g == 1 && passed) { r[two ? 11 : 6] = (byte)s.Plug; r[two ? 12 : 7] = (byte)s.Cell; } else if (g == 1) { if (radio && two) { r[7] = 0x15; r[8] = 0x19; r[9] = (byte)s.Pair; r[10] = (byte)(s.Pair >> 8); } } else if (g == 4 && c == 0x81) (two ? s.Sensor : s.Old).CopyTo(r, 5); else if (g == 4 && c == 0x83 && two) s.System.CopyTo(r, 5);
                else if (g == 4 && c == 0xBC && two) { if (!s.Deaf) Array.Copy(m, 5, s.Sensor, 0, 59); } else if (g == 4 && c == 0x90 && two) { if (!s.Deaf) Array.Copy(m, 5, s.System, 0, 59); } else if (g == 0x0A) s.Saved++; else return; if (g == 4 && c >= 0x90) { s.Sensor[58] = s.System[58] = 0; } q.Enqueue(r);
            }
        }
    }
}
