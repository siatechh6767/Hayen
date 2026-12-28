using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// 8BitDo Retro R8 through its receiver. Mouse messages are 01 06, command, 01 to read or 04 to change, data; the mouse repeats them with 10 added to the fourth byte.
    /// The receiver first says 21 for "passed on", which is no answer. Other commands make the mouse drop out or erase the receiver, so only the ones below are ever sent.
    /// </summary>
    public static class EightBitDoMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x2DC8 && d.Product == 0x5206 && d.Page == 0xFF00 && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => true, Open = (b, d) => new EightBitDoMouse(b, d) } };
    }

    public class EightBitDoMouse : MakerMouse
    {
        public EightBitDoMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "8BitDo Retro R8 Mouse"; } } protected override string Url { get { return "https://support.8bitdo.com/"; } }
        const byte Rate = 0x0D, Active = 0x12, Height = 0x26, Table = 0x28;
        byte[] Ask(byte command, byte act, params byte[] v)
        {
            if (!new[] { Rate, Active, Height, Table }.Contains(command) || act != 1 && act != 4) throw new Exception("Command not allowed"); var q = new byte[65]; q[1] = 1; q[2] = 6; q[3] = command; q[4] = act; v.CopyTo(q, 5);
            for (int i = 0; ; i++) { pipe.Write(q); try { return Wait(1000, x => x[1] == 1 && x[2] == 6 && x[3] == command && (x[4] & act) != 0).Skip(5).ToArray(); } catch { if (act == 4 || i == 2) throw; } Settle.For(100); } // right after a change the mouse can miss a question
        }
        /// <summary>The receiver itself knows whether the mouse is there.</summary>
        void Linked() { var q = new byte[65]; q[1] = 6; q[2] = 3; q[3] = 0x0A; q[4] = 1; pipe.Write(q); if (Wait(1000, x => x[1] == 0x26 && x[2] == 3 && x[3] == 0x0A && (x[4] & 1) != 0)[5] != 1) throw new Exception("마우스 응답 없음"); }
        static int Word(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        byte[] Axis(byte axis) { var t = Ask(Table, 1, axis); if (t[0] != axis) throw new Refused(); return t.Take(14).ToArray(); } // axis, stages in use as bits, six values
        byte[] tx, ty, rates; int stage;
        protected override MouseProfile Values()
        {
            Linked(); var a = Ask(Active, 1); stage = a[1]; tx = Axis(0); ty = Axis(1); if (stage > 5 || (tx[1] >> stage & 1) == 0) throw new Refused(); X = Word(tx, 2 + stage * 2); Y = Word(ty, 2 + stage * 2);
            if (X < 50 || X > 26000 || Y < 50 || Y > 26000 || Word(a, 2) != X) throw new Refused();
            rates = Ask(Rate, 1).Take(16).ToArray(); int n = rates[0]; if (n < 1 || n > 6 || rates[1] >= n) throw new Refused(); var list = Enumerable.Range(0, n).Select(i => Word(rates, 4 + i * 2)).ToArray(); if (list.Any(z => z < 125 || z > 8000)) throw new Refused();
            int h = Ask(Height, 1)[0]; bool known = h == 1 || h == 2; var p = new MouseProfile { DPI = X, Polling = list[rates[1]] }; if (known) p.LOD = h - 1; Describe("8bitdo-5206", false, Steps(50, 26000, 50), list, p.Polling, known ? new[] { "Low", "High" } : null); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.Polling != now.Polling) { int i = 0; while (Word(rates, 4 + i * 2) != w.Polling) i++; Ask(Rate, 4, new byte[] { rates[0], (byte)i, 0, 0, 0, 0 }.Concat(rates.Skip(4)).ToArray()); } // the list goes back unchanged, two bytes later than it is read
            if (Info.Lods != null && w.LOD != now.LOD) Ask(Height, 4, (byte)(w.LOD + 1));
            if (w.DPI != now.DPI) // last, because the mouse can miss what follows a stage change
            {
                byte l = (byte)w.DPI, h = (byte)(w.DPI >> 8); foreach (var t in new[] { tx, ty }) { var c = (byte[])t.Clone(); c[2 + stage * 2] = l; c[3 + stage * 2] = h; Ask(Table, 4, c); }
                Ask(Active, 4, 6, (byte)stage, l, h); // six places in the table; choosing the stage again makes its new value count
            }
            Settle.For(100);
        }
    }

    public class SimEightBitDo : IFake
    {
        public int Stage = 1, Mask = 0x0F, Rate = 2, Lod = 1, Miss, Shown; public int[] X = { 400, 800, 1600, 3200, 0, 0 }, Y = { 400, 800, 1600, 3200, 0, 0 }, Rates = { 125, 500, 1000, 2000, 0, 0 }; public bool On = true, Deaf; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-8b", Name = "8BitDo Retro R8", Vendor = 0x2DC8, Product = 0x5206, Page = 0xFF00, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimEightBitDo s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            static void Put(byte[] r, int at, int[] v) { for (int i = 0; i < v.Length; i++) { r[at + i * 2] = (byte)v[i]; r[at + 1 + i * 2] = (byte)(v[i] >> 8); } }
            static int[] Take(byte[] m, int at) { return Enumerable.Range(0, 6).Select(i => m[at + i * 2] | m[at + 1 + i * 2] << 8).ToArray(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 24)); if (m.Length != 65 || m[0] != 0) return; var r = new byte[65]; Array.Copy(m, 1, r, 1, 3); r[4] = (byte)(m[4] | 0x10); if (m[1] == 6) { r[1] = 0x26; r[5] = (byte)(s.On ? 1 : 0); q.Enqueue(r); return; }
                var f = new byte[65]; f[1] = 0x21; f[2] = 6; f[3] = m[3]; f[4] = m[4]; f[7] = 0x14; q.Enqueue(f); if (!s.On || s.Miss-- > 0) return; int c = m[3]; bool set = m[4] == 4; if (set) { if (!s.Deaf) { if (c == 0x28) { if (m[5] == 0) s.X = Take(m, 7); else s.Y = Take(m, 7); s.Mask = m[6]; } else if (c == 0x12) { s.Stage = m[6]; s.Miss = 1; } else if (c == 0x0D) { s.Rate = m[6]; s.Rates = Take(m, 11); } else if (c == 0x26) s.Lod = m[5]; } }
                else if (c == 0x12) { r[5] = 6; r[6] = (byte)s.Stage; int v = s.Shown > 0 ? s.Shown : s.X[s.Stage % 6]; r[7] = (byte)v; r[8] = (byte)(v >> 8); } else if (c == 0x28) { r[5] = m[5]; r[6] = (byte)s.Mask; Put(r, 7, m[5] == 0 ? s.X : s.Y); } else if (c == 0x0D) { r[5] = (byte)s.Rates.Count(x => x > 0); r[6] = (byte)s.Rate; Put(r, 9, s.Rates); } else if (c == 0x26) r[5] = (byte)s.Lod; q.Enqueue(r);
            }
        }
    }
}
