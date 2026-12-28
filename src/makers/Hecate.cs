using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Edifier HECATE G3M Pro on its cable or receiver. Every talk is opened and closed; in between the settings profile is read or written in pieces.</summary>
    public static class HecateMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x320F && (d.Product == 0x706E || d.Product == 0x706B) && d.Page == 0xFF1C && d.Usage == 0x92 && d.Input == 64 && d.Output == 64, Air = d => d.Product == 0x706E, Open = (b, d) => new HecateMouse(b, d) } };
    }

    public class HecateMouse : MakerMouse
    {
        public HecateMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "HECATE G3M Pro"; } } protected override string Url { get { return "https://www.edifier.com/global/"; } }
        /// <summary>q[1..2] sum of the rest, q[3] command, q[4] byte count, q[5..6] place, q[7] state in the reply (0 is good), data from q[8]. A read reply repeats the sum of the question.</summary>
        byte[] Ask(byte command, int n = 0, int at = 0, byte[] v = null)
        {
            bool set = command == 6 || command == 0x29; if (!set && !new byte[] { 0xAA, 1, 2, 3, 5, 0x1A }.Contains(command) || set != (v != null)) throw new Exception("Command not allowed");
            var q = new byte[64]; q[0] = 4; q[3] = command; q[4] = (byte)n; q[5] = (byte)at; q[6] = (byte)(at >> 8); if (v != null) v.CopyTo(q, 8); int sum = q.Skip(3).Sum(x => x); q[1] = (byte)sum; q[2] = (byte)(sum >> 8); pipe.Write(q);
            var r = Wait(patience, x => x[0] == 4 && (x[3] == 0xFF || x[3] == command && x[4] == q[4] && x[5] == q[5] && x[6] == q[6] && (x[7] != 0 || (x[1] | x[2] << 8) == sum || set && (x[1] | x[2] << 8) == x.Skip(3).Sum(z => z)))); if (r[3] == 0xFF || r[7] != 0) throw new Refused(); return r.Skip(8).Take(n > 0 ? n : 1).ToArray();
        }
        byte[] Pieces(byte command, int n, int at, int size) { var r = new List<byte>(); while (r.Count < n) r.AddRange(Ask(command, Math.Min(size, n - r.Count), at + r.Count)); return r.ToArray(); }
        void Talk(Action a) { if (dev.Product == 0x706E && Ask(0xAA)[0] != 0xFF) throw new Exception("마우스 응답 없음"); Ask(1); try { a(); } finally { Settle.For(10); try { Ask(2); } catch (Exception) { } } }
        int patience = 1200;
        /// <summary>Percent and a state: 2 charging, 0 on battery, and 1 is only understood on the cable.</summary>
        public override Power Battery()
        {
            byte[] b = null; bool cable = dev.Product == 0x706B; patience = 250; try { Talk(() => b = Ask(0x1A, 6)); } finally { patience = 1200; }
            return Power.Of(b[0], b[1] == 2 || cable && b[1] == 1 ? true : b[1] == 0 && !cable ? false : (bool?)null);
        }
        byte[] head, all; int index; static readonly int[] Rates = { 125, 250, 500, 1000 };
        int Stage { get { return 14 + 9 * all[12]; } } int First { get { return head[14] | head[15] << 8; } }
        protected override MouseProfile Values()
        {
            Talk(() => { head = Pieces(3, 34, 0, 24); if (head[6] < 1 || head[6] > 56) throw new Refused(); index = Ask(5, 1)[0]; if (index > 9) throw new Refused(); all = Pieces(5, 84, index * 86, head[6]); });
            if ((head[9] | head[10] << 8) != 13205 || head[11] == 0 || head[12] < 1 || head[12] > 7 || First == 0 || all[12] >= head[12] || all[Stage] == 0 || all[11] > 4) throw new Refused(); // 13205 is the sensor this was worked out for
            X = Y = First + (all[Stage + 2] | all[Stage + 3] << 8) * head[11]; if (X > 26000) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = 125 << all[11] }; bool h = all[80] < 3; if (h) p.LOD = all[80];
            Describe("hecate-g3m", true, Steps(First, 26000, head[11]), Rates, p.Polling, h ? new[] { "Low", "Medium", "High" } : null);
            Offer("ripple", all[82], Extra.OffOn, v => Change(82, v)); Offer("snap", all[78], Extra.OffOn, v => Change(78, v)); Offer("debounce", all[79] * 2 + 4, Extra.Range(4, 12, 2), v => Change(79, v / 2 - 2)); return p;
        }
        void Change(int at, int v) { var b = (byte[])all.Clone(); b[at] = (byte)v; Store(b); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])all.Clone(); if (w.DPI != now.DPI) { int v = (w.DPI - First) / head[11]; b[Stage + 2] = (byte)v; b[Stage + 3] = (byte)(v >> 8); } if (Info.Lods != null) b[80] = (byte)w.LOD; if (w.Polling != now.Polling) b[11] = (byte)Array.IndexOf(Rates, w.Polling); Store(b);
        }
        void Store(byte[] b)
        {
            if (b.SequenceEqual(all)) return;
            Talk(() => { if (b[11] != all[11]) Ask(0x29, 1, 0, new[] { b[11] }); for (int i = 0; i < 84; i += head[6]) { var part = b.Skip(i).Take(head[6]).ToArray(); Ask(6, part.Length, index * 86 + i, part); } }); all = b; // the running rate first, then the stored profile
        }
    }

    /// <summary>Simulated G3M Pro. Mem holds the stored profiles, one every 86 bytes; the first byte of all is the number of the one in use.</summary>
    public class SimHecate : IFake
    {
        public int Pid = 0x706E, Running = 1000, Cell = 82, Plug = 0; public bool On = true, Deaf, Opened; public int Left; public List<string> Log = new List<string>(); public byte[] Head = new byte[34], Mem = new byte[430];
        public SimHecate() { Head[6] = 24; Head[9] = 13205 & 255; Head[10] = 13205 >> 8; Head[11] = 50; Head[12] = 6; Head[14] = 50; for (int i = 0; i < 430; i++) Mem[i] = (byte)(i * 5 + 1); Mem[0] = 1; int b = 86; Mem[b + 11] = 3; Mem[b + 12] = 2; for (int i = 0; i < 6; i++) { int v = (400 << i) / 50 - 1; Mem[b + 14 + 9 * i] = 1; Mem[b + 16 + 9 * i] = (byte)v; Mem[b + 17 + 9 * i] = (byte)(v >> 8); } Mem[b + 80] = 1; }
        public Device Device { get { return new Device { Path = "sim-hecate", Name = "G3M Pro", Vendor = 0x320F, Product = Pid, Page = 0xFF1C, Usage = 0x92, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimHecate s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 12)); if (m.Length != 64 || m[0] != 4 || (m[1] | m[2] << 8) != m.Skip(3).Sum(x => x) || !s.On && m[3] != 0xAA) return; int c = m[3], n = m[4], at = m[5] | m[6] << 8; var r = new byte[64]; Array.Copy(m, r, 7); q.Enqueue(new byte[64]);
                if (c == 0xAA && s.Pid == 0x706E) r[8] = (byte)(s.On ? 0xFF : 0); else if (c == 1) { s.Opened = true; s.Left++; } else if (c == 2) { s.Opened = false; s.Left--; } else if (!s.Opened) r[3] = 0xFF; else if (c == 0x1A && n == 6) { r[8] = (byte)s.Cell; r[9] = (byte)s.Plug; } else if (c == 3 && at + n <= 34) Array.Copy(s.Head, at, r, 8, n); else if (c == 5 && at + n <= 430) Array.Copy(s.Mem, at, r, 8, n);
                else if (c == 6 && at + n <= 430) { if (!s.Deaf) Array.Copy(m, 8, s.Mem, at, n); } else if (c == 0x29) { if (!s.Deaf) s.Running = 125 << m[8]; } else r[3] = 0xFF; q.Enqueue(r);
            }
        }
    }
}
