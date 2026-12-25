using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// LEOBOG GM3, Royal Kludge M30 and AULA SC380 Pro. All three carry the same SinoWealth numbers (258A:0136 on the cable, 258A:0138 for the receiver) and the same 520-byte messages;
    /// only the model signature tells them apart, so one driver has to serve them all.
    /// </summary>
    public static class LeobogMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x258A && (d.Product == 0x0136 || d.Product == 0x0138) && d.Page == 0xFF02 && d.Usage == 2 && d.Feature >= 520, Air = d => d.Product == 0x0138, Open = (b, d) => new LeobogMouse(b, d) } };
    }

    public class LeobogMouse : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public LeobogMouse(IBus bus, Device d) : base(bus, d, false) { }
        int model; protected override string Name { get { return model == 0x22 ? "LEOBOG GM3" : model == 0x26 ? "Royal Kludge M30" : model == 0x2E ? "AULA SC380 Pro" : "SinoWealth"; } } protected override string Url { get { return model == 0x26 ? "https://www.rkgamingstore.com/" : model == 0x2E ? "https://www.aulastar.com/" : "https://www.leobog.com/"; } }
        /// <summary>q[1] sum of all bytes after it, q[2..3] command, q[4] always 1, q[6..7] length, data from q[8].</summary>
        void Send(byte command, byte sub, byte[] v)
        {
            if (!(command == 5 && sub == 1 || command == 7 && sub == 0 || command == 0x44 && sub == 0 || command == 9 && sub == 1 || command == 4 && sub == 0 && v.Length == 400 && v[0] == 0x64)) throw new Exception("Command not allowed"); // 1 and 3 replace buttons and macros
            var q = new byte[520]; q[0] = 9; q[2] = command; q[3] = sub; q[4] = 1; q[6] = (byte)v.Length; q[7] = (byte)(v.Length >> 8); v.CopyTo(q, 8); q[1] = (byte)q.Skip(2).Sum(x => x); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        /// <summary>On the cable the answer can take two seconds, and until then the one before it may still be there.</summary>
        byte[] Ask(byte command, byte sub, int n, int rounds = 2, int looks = 12)
        {
            for (int k = 0; k < rounds; k++)
            {
                Send(command, sub, new byte[n]);
                for (int i = 0; i < looks; i++) { Thread.Sleep((i < 2 ? 50 : 200) * Pace); var r = new byte[520]; r[0] = 9; if (!pipe.GetFeature(r) || r[2] != command || r[3] != sub || r[4] != 1 || (r[6] | r[7] << 8) != n) continue; if (command == 0x44 && dev.Product == 0x0138 && r[1] != (byte)r.Skip(2).Take(6 + n).Sum(x => x)) throw new Refused(); return r.Skip(8).Take(n).ToArray(); }
            }
            throw new Exception("마우스 응답 없음");
        }
        byte[] block; int Active { get { return (block[3] >> 4) - 1; } }
        protected override MouseProfile Values()
        {
            var s = Ask(5, 1, 6); model = s[5]; if (s[0] != 4 || s[1] + s[2] + s[3] + s[4] != 0 || model != 0x22 && model != 0x26 && !(model == 0x2E && dev.Product == 0x0138)) throw new Refused(); // the AULA is known through its receiver only
            if (dev.Product == 0x0138 && Ask(7, 0, 1)[0] != 1) throw new Exception("마우스 응답 없음"); // the receiver answers for a sleeping mouse
            block = Ask(0x44, 0, 400); int n = block[3] & 15, r = block[2] & 15, most = model == 0x2E ? 12000 : 24000; if (block[0] != 0x64 || (block[1] & 0x1F) != 0x18 || n < 1 || n > 6 || Active < 0 || Active >= n || r < 1 || r > 4) throw new Refused();
            X = Dpi(7); Y = Dpi(27); if (X > most || Y > most) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = 125 << (r - 1) };
            Describe("sino520-" + model.ToString("x2"), model == 0x22, Steps(100, most, 100), new[] { 125, 250, 500, 1000 }, p.Polling);
            if (model == 0x22) { Offer("debounce", block[5] * 2, Extra.Range(2, 12, 2), v => Store(5, v / 2)); Offer("sleep", block[74] * 60, Extra.Minutes(Extra.Range(0, 20)), v => Store(74, v / 60)); } return p; // where the other two keep these is not known
        }
        /// <summary>
        /// Only the receiver knows the level, and only once the settings were read; before that it may say 100. Without an answer the copy in the settings of the GM3 has to do. Nothing is known about the M30.
        /// Whether it charges is not told.
        /// </summary>
        public override Power Battery()
        {
            if (dev.Product != 0x0138 || model != 0x22 && model != 0x2E) return null; try { return Power.Of(Ask(9, 1, 1, 1, 4)[0]); } catch (Exception) { return model == 0x22 ? Power.Of(block[76]) : null; }
        }
        int Dpi(int table) { int at = table + 2 * Active; return ((block[at] | block[at + 1] << 8) + 1) * 100; }
        /// <summary>All settings travel together, so the block goes back as it was read except for what changed.</summary>
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])block.Clone(); if (w.DPI != now.DPI) foreach (int table in new[] { 7, 27 }) { int at = table + 2 * Active, v = w.DPI / 100 - 1; b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); }
            if (w.Polling != now.Polling) b[2] = (byte)(b[2] & 0xF0 | Array.IndexOf(new[] { 125, 250, 500, 1000 }, w.Polling) + 1); Save(b);
        }
        void Store(int at, int v) { var b = (byte[])block.Clone(); b[at] = (byte)v; Save(b); }
        void Save(byte[] b) { if (b.SequenceEqual(block)) return; Thread.Sleep(80 * Pace); Send(4, 0, b); Thread.Sleep(250 * Pace); block = b; }
    }

    /// <summary>Simulated mouse of the family. The first read after a question still gives the answer before it.</summary>
    public class SimLeobog : IFake
    {
        public int Pid = 0x0138, Model = 0x22, Cell = 88; public bool On = true, Awake = true, Deaf, BadSum; public List<string> Log = new List<string>(); public byte[] Block = new byte[400];
        public SimLeobog() { new byte[] { 0x64, 0xF8, 0xA4, 0x34 }.CopyTo(Block, 0); var v = new[] { 4, 8, 16, 32 }; for (int i = 0; i < 4; i++) Block[7 + 2 * i] = Block[27 + 2 * i] = (byte)(v[i] - 1); for (int i = 47; i < 400; i++) Block[i] = (byte)(i * 7); Block[5] = 4; Block[74] = 10; }
        public Device Device { get { return new Device { Path = "sim-leobog", Name = "2.4G Wireless Device", Vendor = 0x258A, Product = Pid, Page = 0xFF02, Usage = 2, Feature = 520 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimLeobog s; byte[] last = new byte[520], next; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (!s.On || b.Length != 520 || b[0] != 9) return false; last.CopyTo(b, 0); if (next != null) { last = next; next = null; } return true; }
            public bool SetFeature(byte[] m)
            {
                if (!s.On || m.Length != 520 || m[0] != 9) return false; s.Log.Add(BitConverter.ToString(m, 1, 12)); if (m[1] != (byte)m.Skip(2).Sum(x => x) || m[4] != 1) return true; int c = m[2], k = m[3], n = m[6] | m[7] << 8; var r = new byte[520]; Array.Copy(m, r, 8);
                if (c == 5 && k == 1 && n == 6) { r[8] = 4; r[13] = (byte)s.Model; } else if (c == 9 && k == 1 && n == 1) { if (s.Cell < 0) return true; r[8] = (byte)s.Cell; } else if (c == 7 && n == 1) r[8] = (byte)(s.Awake ? 1 : 0); else if (c == 0x44 && n == 400) { if (!s.Awake) return true; s.Block.CopyTo(r, 8); }
                else { if (c == 4 && n == 400 && !s.Deaf) Array.Copy(m, 8, s.Block, 0, 400); return true; } r[1] = (byte)(r.Skip(2).Sum(x => x) + (s.BadSum || s.Pid == 0x0136 ? 1 : 0)); next = r; return true;
            }
        }
    }
}
