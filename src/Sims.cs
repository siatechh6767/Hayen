using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>Pretend magnetic keyboards for tests and the demo. They follow the published byte layouts and never touch USB.</summary>
    public class SimFgg : IPipe
    {
        public class State
        {
            public Dictionary<byte, byte[]> Area = new Dictionary<byte, byte[]>(); public List<string> Log = new List<string>(); public int FailAt = -1; // FailAt: the write command that is refused once
            public State()
            {
                var info = new byte[64]; new byte[] { 0xAA, 0xBB, 0x56, 0x32, 128, 8, 61, 128, 16, 0, 0x19, 1, 4, 4, 0, 0, 0x81, 0x48, 0x0D, 0x48, 0x0D, 0x64, 0, 0xB8, 0x0B, 1, 0, 0xE8, 3, 0xDC, 5, 0xDC, 5 }.CopyTo(info, 0); info[44] = 12; info[47] = 64; Area[0x12] = info;
                var g = new byte[64]; g[1] = 4; g[2] = 3; g[3] = 2; g[5] = 1; g[6] = 255; g[45] = 3; g[58] = 2; g[63] = 3; Area[0x14] = g;
                int[][] rows = { new[] { 41, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42 }, new[] { 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 49 }, new[] { 57, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 40 }, new[] { 225, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 229 }, new[] { 224, 227, 226, 44, 230, 101, 228, 0x601 } };
                var std = new byte[384]; int at = 0; foreach (var r in rows) foreach (int c in r) { if (c == 0x601) { std[at] = 0x60; std[at + 1] = 1; } else { std[at] = 0x10; if (c >= 224) std[at + 1] = (byte)(1 << c - 224); else std[at + 2] = (byte)c; } at += 3; }
                Area[0x16] = std; Area[0x17] = (byte[])std.Clone(); Area[0x33] = new byte[384]; Area[0x3A] = new byte[1024]; Area[0x35] = Enumerable.Repeat((byte)255, 256).ToArray(); Array.Copy(new byte[] { 54, 0x60, 4, 0 }, Area[0x35], 4);
                Array.Copy(new byte[] { 0x10, 0, 58 }, 0, Area[0x33], 3, 3);
                var t = new byte[1536]; for (int s = 0; s < 128; s++) new byte[] { 0xDC, 5, 0xDC, 5, 0xE8, 3, 0xE8, 3, 0x2C, 0x11, 100, 0 }.CopyTo(t, s * 12); Area[0x38] = t;
            }
        }
        readonly State s; readonly Queue<byte[]> replies = new Queue<byte[]>(); public SimFgg(State s) { this.s = s; } public void Dispose() { }
        public void Write(byte[] q)
        {
            s.Log.Add(BitConverter.ToString(q, 0, 16)); int sum = 0; for (int i = 1; i < 64; i++) if (i != 5 && i != 6) sum += q[i]; var r = (byte[])q.Clone(); r[7] = 0x55; int at = q[2] | q[3] << 8, n = q[4]; byte[] a;
            replies.Enqueue(new byte[] { 2 }.Concat(new byte[63]).ToArray()); // a key report arrives in between
            byte store = q[1] == 0x15 ? (byte)0x14 : q[1] == 0x18 ? (byte)0x17 : q[1] == 0x34 ? (byte)0x33 : q[1] == 0x39 ? (byte)0x38 : q[1] == 0x3B ? (byte)0x3A : (byte)0;
            if (q.Length != 64 || q[0] != 6 || (q[5] | q[6] << 8) != (sum & 0xFFFF)) r[7] = 0x0F; else if (store != 0) { if (s.FailAt == q[1]) { s.FailAt = -1; r[7] = 0x0F; } else Array.Copy(q, 8, s.Area[store], at, n); } else if (s.Area.TryGetValue(q[1], out a) && at + n <= a.Length) Array.Copy(a, at, r, 8, n); else r[7] = 0x0F;
            replies.Enqueue(r);
        }
        public byte[] Read(int n) { return replies.Dequeue(); } public byte[] Read(int n, int ms) { return Read(n); } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
    }

    /// <summary>Keychron HE commands behind the simulated VIA keyboard.</summary>
    public class SimKeychron
    {
        public byte[] Live, Saved; public int Rate = 3, Rows, Cols; const int Okmc = 20, Socd = 20;
        public SimKeychron(int rows, int cols) { Rows = rows; Cols = cols; Live = new byte[2 + 4 * (rows * cols + 1) + 30 + 19 * Okmc + 3 * Socd]; Set(0, 1, 20, 4, 4); Saved = (byte[])Live.Clone(); }
        void Set(int n, int mode, int act, int down, int up) { uint keep = BitConverter.ToUInt32(Live, n * 4) & 0xFFF00000; BitConverter.GetBytes(keep | (uint)(mode | act << 2 | down << 8 | up << 14)).CopyTo(Live, n * 4); }
        /// <summary>q and r are 33 bytes with the report number first.</summary>
        public bool Answer(byte[] q, byte[] r)
        {
            if (q[1] == 0xA2) { r[2] = 0; r[3] = 8; return true; }
            if (q[1] == 0xA7) { if (q[2] == 1) { r[3] = 0; r[4] = 2; r[6] = 0x23; } else if (q[2] == 13) { r[3] = 0; r[4] = (byte)Rate; r[5] = 0x7F; } else if (q[2] == 14) { if (q[3] <= 6) { Rate = q[3]; r[3] = 0; } else r[3] = 1; } else r[1] = 255; return true; }
            if (q[1] != 0xA9) return false;
            if (q[2] == 1) r[3] = 4; else if (q[2] == 0x10) { r[3] = 0; r[4] = 3; r[5] = (byte)Live.Length; r[6] = (byte)(Live.Length >> 8); r[7] = Okmc; r[8] = Socd; }
            else if (q[2] == 0x12) Array.Copy(Live, q[4] | q[5] << 8, r, 7, q[6]);
            else if (q[2] == 0x14) { bool ok = q[4] >= 1 && q[4] <= 2 && q[5] <= 39 && q[8] == 0; if (ok) for (int y = 0; y < Rows; y++) for (int x = 0; x < Cols; x++) if ((q[9 + y * 3 + x / 8] & 1 << x % 8) != 0) Set(1 + y * Cols + x, q[4], q[5], q[6], q[7]); r[3] = (byte)(ok ? 0 : 1); }
            else if (q[2] == 0x16) { int o = 4 * (Rows * Cols + 1) + 19 * Okmc + 3 * q[8]; bool ok = q[8] < Socd && q[9] < 7; if (ok) { Live[o] = (byte)(q[9] == 0 ? 0 : q[4] | q[5] << 3); Live[o + 1] = (byte)(q[9] == 0 ? 0 : q[6] | q[7] << 3); Live[o + 2] = q[9]; } r[3] = (byte)(ok ? 0 : 1); }
            else if (q[2] == 0x1F) { Saved = (byte[])Live.Clone(); r[3] = 0; } else r[3] = 1;
            return true;
        }
    }

    public class SimDeer : IPipe
    {
        public class State { public byte[] Model = { 0x0B, 4, 1 }; public byte Firmware = 0x17, Turbo = 1, Rapid, Dual, Win, Match = 1; public byte[][] Depth = { new byte[126], new byte[126], new byte[126] }; public int[][] Fine = { new int[126], new int[126], new int[126] }; public byte[] Pairs = new byte[0]; public List<string> Log = new List<string>(); public State() { for (int i = 0; i < 126; i++) { Fine[0][i] = 400; Fine[1][i] = Fine[2][i] = 60; } } }
        readonly State s; readonly Queue<byte[]> replies = new Queue<byte[]>(); public SimDeer(State s) { this.s = s; } public void Dispose() { }
        public void Write(byte[] q)
        {
            s.Log.Add(BitConverter.ToString(q, 1, 16)); var r = new byte[64]; r[0] = 4; r[1] = q[1]; if (q.Length != 64 || q[0] != 4) return; int k = q[2] == 1 ? 0 : q[2] - 3;
            if (q[1] == 0xA0 && q[2] == 2) { r[2] = 2; s.Model.CopyTo(r, 5); r[8] = s.Firmware; r[16] = s.Turbo; r[17] = s.Rapid; r[19] = s.Dual; r[20] = s.Win; r[31] = s.Match; }
            else if (q[1] == 0xB5) { s.Turbo = q[8]; s.Rapid = q[9]; s.Win = (byte)(q[11] & 1); s.Dual = (byte)(q[11] >> 1); s.Match = q[12]; }
            else if (q[1] == 0xB6) for (int i = 0; i < 59 && q[4] * 59 + i < 126; i++) s.Depth[k][q[4] * 59 + i] = q[5 + i];
            else if (q[1] == 0xFC) { s.Pairs = q.Skip(5).Take(q[4] * 4).ToArray(); return; } // stays silent, as some firmware does
            else if (q[1] == 0xFD && q[2] == 7) { int w = q[3] == 1 ? 0 : q[3] - 2; for (int n = 4; n >= 0; n--) { var x = new byte[64]; x[0] = 4; x[1] = 0xFD; x[2] = (byte)(w == 0 ? 8 : 9 + w); x[3] = (byte)n; for (int i = 0; i < 30 && n * 30 + i < 126; i++) { x[4 + i * 2] = (byte)s.Fine[w][n * 30 + i]; x[5 + i * 2] = (byte)(s.Fine[w][n * 30 + i] >> 8); } replies.Enqueue(x); } return; }
            else if (q[1] == 0xFD) for (int i = 0; i < 30 && q[3] * 30 + i < 126; i++) s.Fine[k][q[3] * 30 + i] = q[4 + i * 2] | q[5 + i * 2] << 8;
            replies.Enqueue(r);
        }
        public byte[] Read(int n) { if (replies.Count == 0) throw new Exception("HID timeout"); return replies.Dequeue(); } public byte[] Read(int n, int ms) { return Read(n); } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
    }

    public static class Demo
    {
        /// <summary>The made-up devices for --demo. A normal start has no kind and must get through here too.</summary>
        public static SimBus Simulated(string kind, Action<double, Action> after = null)
        {
            var sim = new SimBus(); if (kind == null) return sim;
            if (kind == "--demo=charge") sim.Plug = 1; if (kind == "--demo=sora") { sim.Mouse = false; sim.Atk = new SimAtk.State { Vendor = 0x3554, Pid = 0xF51B, Cid = 0x11, Mid = 1, Type = 1, Gated = false, Mute = true, Name = "Ninjutso Sora 4K" }; } if (kind == "--demo=v4") { sim.Mouse = false; sim.Razer = SimRazer.State.V4(0xE6); } if (kind == "--demo=via") sim.Become("Keychron Q1", 0x3434, 0x0100, 6, 15); if (kind == "--demo=x3") { sim.SharkOn = true; sim.Mouse = false; } if (kind == "--demo=many") { sim.SharkOn = true; sim.SharkSays = new byte[] { 0, 3, 0x10, 0x39, 0, 0 }; sim.Logi = new SimLogi.State { Cell = 47, Plug = 1 }; sim.Extra.Add(new Device { Path = "sim-rz", Name = "Razer Viper V3 Pro", Vendor = 0x1532, Product = 0xC0, Page = 1, Usage = 2 }); } if (kind == "--demo=strike") { sim.Mouse = false; sim.Logi = new SimLogi.State { Name = "PRO X2 SUPERSTRIKE", Hits = true, Status = 0, Memory = 8, Lod = 2 }; } if (kind == "--demo=none") sim.Keyboard = sim.Mouse = false; if (kind == "--demo=plug") { sim.Keyboard = sim.Mouse = false; after(5, () => sim.Mouse = true); after(9, () => sim.Logi = new SimLogi.State { On = false }); after(14, () => sim.Logi.On = true); after(19, () => sim.Mouse = false); after(25, () => sim.Logi.On = false); after(48, () => sim.Logi.On = true); after(53, () => sim.Logi = null); } if (kind == "--demo=atk" || kind == "--demo=vxe" || kind == "--demo=view" || kind == "--demo=old") { sim.Mouse = false; sim.Atk = kind == "--demo=atk" ? new SimAtk.State() : kind == "--demo=vxe" ? new SimAtk.State { Mid = 125 } : kind == "--demo=old" ? new SimAtk.State { Mid = 37 } : new SimAtk.State(true) { Cid = 1, Mid = 22 }; } if (kind.StartsWith("--demo=Sim")) { sim.Mouse = false; var part = kind.Substring(7).Split(':'); if (part[0].EndsWith("Keys")) sim.Keyboard = false; var made = Type.GetType("Hayen." + part[0]); sim.Fake = (IFake)(part.Length > 1 ? Activator.CreateInstance(made, Convert.ToInt32(part[1], 16)) : Activator.CreateInstance(made)); } if (kind == "--demo=razer") { sim.Mouse = false; sim.Razer = new SimRazer.State(); } if (kind == "--demo=strike") { sim.Logi = new SimLogi.State { Hits = true, Name = "PRO X2 SUPERSTRIKE" }; sim.Mouse = false; } if (kind == "--demo=logi") { sim.Logi = new SimLogi.State(); sim.Mouse = false; } if (kind == "--demo=he") sim.Fgg = new SimFgg.State(); if (kind == "--demo=deer") sim.Deer = new SimDeer.State(); if (kind == "--demo=he" || kind == "--demo=deer") sim.Keyboard = false; if (kind == "--demo=kc") { sim.Become("Keychron Q1 HE", 0x3434, 0x0100, 6, 15); sim.Analog = new SimKeychron(6, 15); } if (kind == "--demo=both") sim.SharkOn = true; if (kind == "--demo=web") { sim.Keyboard = sim.Mouse = false; sim.Extra.Add(new Device { Path = "sim-venom", Name = "Venom 60 HE", Vendor = 0x1111, Product = 1, Page = 0xFF00, Usage = 1 }); sim.Extra.Add(new Device { Path = "sim-atk", Name = "ATK F1 Ultimate", Vendor = 0x373B, Product = 0x11E4, Page = 0xFF04, Usage = 2 }); }
            return sim;
        }
    }
}
