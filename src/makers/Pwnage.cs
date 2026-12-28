using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Pwnage StormBreaker V2, StormBreaker Max CF and Trinity CF. One feature report without a number carries question and answer.
    /// Which collection holds it is not documented, so product and length decide; should it be the pointer itself, it is opened shared.
    /// </summary>
    public static class PwnageMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x3662 && d.Product >= 0x2001 && d.Product <= 0x2006 && d.Feature == 65, Air = d => d.Product % 2 == 0, Shared = d => d.Page == 1 && (d.Usage == 2 || d.Usage == 6), Open = (b, d) => new PwnageMouse(b, d) } };
    }

    public class PwnageMouse : MakerMouse
    {
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }; static readonly byte[] Codes = { 8, 4, 2, 1, 0x20, 0x40, 0x80 }; byte[] stages; int active;
        public PwnageMouse(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "Pwnage " + new[] { "StormBreaker V2", "StormBreaker Max CF", "Trinity CF" }[(dev.Product - 0x2001) / 2]; } } protected override string Url { get { return "https://pwnage.com/"; } }

        /// <summary>Commands from 80 on read; 00 sets polling, 01 the stages, 04 angle snap, 08 lift-off, 09 motion sync, 0A ripple. Data starts with profile 1.</summary>
        byte[] Ask(byte command, params byte[] v)
        {
            if (!new byte[] { 0x80, 0x81, 0x82, 0x84, 0x88, 0x89, 0x8A, 0, 1, 4, 8, 9, 10 }.Contains(command)) throw new Exception("Command not allowed"); return Talk(1, command, Math.Max(2, v.Length + 1), 3, new byte[] { 1 }.Concat(v).ToArray());
        }
        byte[] Talk(byte page, byte command, int length, int tries, byte[] v, int looks = 25)
        {
            for (int i = 0; i < tries; i++)
            {
                var q = new byte[65]; new byte[] { 0, 0, 0, 2, (byte)length, page, command }.CopyTo(q, 0); v.CopyTo(q, 7); if (!pipe.SetFeature(q)) continue;
                for (int k = 0; k < looks; k++) { Settle.For(20); var r = new byte[65]; if (!pipe.GetFeature(r)) continue; if (r[5] != page || r[6] != command) continue; if (r[1] == 2) throw new Exception("마우스 응답 없음"); if (r[1] == 0xA1) return r; if (r[1] > 0xA1) throw new Refused(); }
            }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>On page 0 and without a profile: 1 while charging, then the percentage.</summary>
        public override Power Battery() { var r = Talk(0, 0x83, 2, 1, new byte[0]); return Power.Of(r[8], r[7] < 2 ? r[7] == 1 : (bool?)null); }
        /// <summary>Page 0 has the times, also with the profile first: 87 and 07 sleep in seconds, high byte first, 88 and 08 debounce. Asked once, -1 without an answer.</summary>
        int Time(byte command) { try { var r = Talk(0, command, command == 0x87 ? 3 : 2, 1, new byte[] { 1 }, 8); return command == 0x87 ? r[8] << 8 | r[9] : r[8]; } catch (Exception) { return -1; } }
        byte Get(byte command, byte max) { byte v = Ask(command)[8]; if (v > max) throw new Refused(); return v; }
        protected override MouseProfile Values()
        {
            byte z = Get(0x80, 255); int rate = Array.IndexOf(Codes, z == 0x10 ? (byte)1 : z); var r = Ask(0x81); int n = r[8]; if (rate < 0 || n < 1 || n > 6) throw new Refused(); stages = r.Skip(9).Take(4 * n).ToArray(); active = Get(0x82, (byte)n) - 1; if (active < 0) throw new Refused();
            int at = 4 * active; X = stages[at] << 8 | stages[at + 1]; Y = stages[at + 2] << 8 | stages[at + 3]; if (X < 50 || X > 30000 || Y < 50 || Y > 30000) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[rate], LOD = Get(0x88, 2), Motion = Get(0x89, 1) == 1, Snap = Get(0x84, 1) == 1, Hyper = Get(0x8A, 1) == 1 };
            Describe("pwnage-" + ((dev.Product - 0x2001) / 2), false, Steps(50, 30000, 50), Rates, p.Polling, new[] { "Low", "Medium", "High" }, Three);
            Offer("debounce", Time(0x88), Extra.Range(0, 30), v => Talk(0, 8, 3, 3, new byte[] { 1, (byte)v })); Offer("sleep", Time(0x87), Extra.Range(30, 600, 30), v => Talk(0, 7, 3, 3, new byte[] { 1, (byte)(v >> 8), (byte)v })); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var v = (byte[])stages.Clone(); int at = 4 * active; v[at] = v[at + 2] = (byte)(w.DPI >> 8); v[at + 1] = v[at + 3] = (byte)w.DPI; Ask(1, new[] { (byte)(v.Length / 4) }.Concat(v).ToArray()); }
            if (w.LOD != now.LOD) Ask(8, (byte)w.LOD); if (w.Motion != now.Motion) Ask(9, (byte)(w.Motion ? 1 : 0)); if (w.Hyper != now.Hyper) Ask(10, (byte)(w.Hyper ? 1 : 0)); if (w.Snap != now.Snap) Ask(4, (byte)(w.Snap ? 1 : 0)); if (w.Polling != now.Polling) Ask(0, Codes[Array.IndexOf(Rates, w.Polling)]);
        }
    }

    /// <summary>A simulated Pwnage mouse. The first look after a request still finds the old answer.</summary>
    public class SimPwnage : IFake
    {
        public int Pid = 0x2002, Cell = 64, Plug, Rest = 300, Bounce = 4; public bool On = true, Deaf, Plain; public List<string> Log = new List<string>(); public byte[] Stages = { 1, 0x90, 1, 0x90, 3, 0x20, 3, 0x20, 0x0C, 0x80, 6, 0x40 }; public Dictionary<int, byte> Values = new Dictionary<int, byte> { { 0, 1 }, { 2, 2 }, { 4, 0 }, { 8, 1 }, { 9, 1 }, { 10, 0 } };
        public Device Device { get { return new Device { Path = "sim-pwnage", Name = "Pwnage", Vendor = 0x3662, Product = Pid, Page = 0xFF00, Usage = 1, Feature = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimPwnage s; byte[] last = new byte[65], next; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (b.Length != 65) return false; last.CopyTo(b, 0); if (next != null) { last = next; next = null; } return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 21)); if (m.Length != 65 || m[0] != 0 || m[3] != 2 || m[7] != 1 && m[5] != 0) return false; var r = (byte[])m.Clone(); r[1] = (byte)(s.On ? 0xA1 : 2); int c = m[6] & 0x7F; bool read = m[6] >= 0x80; if (s.On && m[5] == 0) { if (m[6] == 0x83 && m[4] == 2 && m[7] == 0) { r[7] = (byte)s.Plug; r[8] = (byte)s.Cell; } else if (s.Plain || m[7] != 1) r[1] = 0xA3; else if (m[6] == 0x87 && m[4] == 3) { r[8] = (byte)(s.Rest >> 8); r[9] = (byte)s.Rest; } else if (m[6] == 0x88 && m[4] == 2) r[8] = (byte)s.Bounce; else if (m[6] == 7 && m[4] == 3) { if (!s.Deaf) s.Rest = m[8] << 8 | m[9]; } else if (m[6] == 8 && m[4] == 3) { if (!s.Deaf) s.Bounce = m[8]; } else r[1] = 0xA3; }
                else if (s.On)
                {
                    if (c == 1) { if (read) { r[8] = (byte)(s.Stages.Length / 4); s.Stages.CopyTo(r, 9); } else if (m[4] != 2 + 4 * m[8]) r[1] = 0xA3; else if (!s.Deaf) s.Stages = m.Skip(9).Take(4 * m[8]).ToArray(); } else if (read) r[8] = s.Values[c]; else if (!s.Deaf) s.Values[c] = m[8];
                }
                next = r; return true;
            }
        }
    }
}
