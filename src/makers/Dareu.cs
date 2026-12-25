using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Dareu A950 PRO Mg and A950 Wing. Requests and answers are 17 bytes on report 8, and every one, like every stored record, adds up to 55 (hex).</summary>
    public static class DareuMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x260D && DareuMouse.Knows(d.Product) && d.Page == 0xFF02 && d.Usage == 2 && d.Input == 17 && d.Output == 17, Air = d => d.Product == 0x1114 || d.Product == 0x1154, Open = (b, d) => new DareuMouse(b, d) } };
    }

    public class DareuMouse : MakerMouse
    {
        class Model { public string Name; public int Max, Rate; public bool Air; }
        static readonly Dictionary<int, Model> Models = new Dictionary<int, Model>
        {
            { 0x1117, new Model { Name = "A950 PRO Mg", Max = 26000, Rate = 1000 } }, { 0x1114, new Model { Name = "A950 PRO Mg", Max = 26000, Rate = 4000, Air = true } },
            { 0x1196, new Model { Name = "A950 Wing", Max = 30000, Rate = 8000 } }, { 0x1154, new Model { Name = "A950 Wing", Max = 30000, Rate = 8000, Air = true } },
        };
        public static bool Knows(int product) { return Models.ContainsKey(product); }
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }; static readonly byte[] Codes = { 8, 4, 2, 1, 16, 32, 64 };
        readonly Model model; int slotAt;
        public DareuMouse(IBus bus, Device d) : base(bus, d, true) { model = Models[d.Product]; }
        protected override string Name { get { return "Dareu " + model.Name; } } protected override string Url { get { return "https://driver.dareu.com/"; } }

        static byte Rest(IEnumerable<byte> b) { return (byte)(0x55 - b.Sum(x => x)); }
        /// <summary>1 asks for the model, 3 whether the mouse is awake, 4 for its battery, 8 reads memory and 7 writes it. The address has its high byte first.</summary>
        byte[] Ask(byte command, int at, int n, params byte[] v)
        {
            bool ok = command == 1 || command == 3 || command == 4 || command == 8 || command == 7 && (at == 0 && n == 2 || at == slotAt && at >= 12 && n == 4 || (at == 181 || at == 183) && n == 2); if (!ok) throw new Exception("Command not allowed");
            var q = new byte[17]; q[0] = 8; q[1] = command; q[3] = (byte)(at >> 8); q[4] = (byte)at; q[5] = (byte)n; v.CopyTo(q, 6); q[16] = Rest(q.Take(16)); pipe.Write(q);
            var r = Wait(command == 4 ? 450 : command == 8 && at == 181 ? 250 : 600, b => b[0] == 8 && b[1] == command && Rest(b.Take(16)) == b[16] && (command < 7 || b[3] == q[3] && b[4] == q[4])); if (r[2] != 0) throw new Refused(); return r;
        }
        /// <summary>State 0 is on battery, 1 and 2 are charging; others have no known meaning.</summary>
        public override Power Battery() { var r = Ask(4, 0, 0); return Power.Of(r[6], r[7] > 2 ? (bool?)null : r[7] != 0); }
        byte[] Get(int at, int n) { var r = Ask(8, at, n); if (r[5] != n) throw new Refused(); return r.Skip(6).Take(n).ToArray(); }
        void Put(int at, params byte[] v) { v = v.Concat(new[] { Rest(v) }).ToArray(); Ask(7, at, v.Length, v); Settle.For(20); }
        protected override MouseProfile Values()
        {
            if (model.Air && Ask(3, 0, 0)[6] != 1) throw new Exception("마우스 응답 없음"); if (dev.Product == 0x1154) { var m = Ask(1, 0, 8); if (m[10] != 10 || m[11] != 13) throw new Refused(); } // this receiver is sold with other mice too
            var h = Get(0, 6); int rate = Array.IndexOf(Codes, h[0]); for (int i = 0; i < 6; i += 2) if ((byte)(h[i] + h[i + 1]) != 0x55) throw new Refused(); if (rate < 0 || Rates[rate] > model.Rate || h[2] < 1 || h[2] > 5 || h[4] >= h[2]) throw new Refused();
            slotAt = 12 + 4 * h[4]; var s = Get(slotAt, 4); if (Rest(s) != 0 || s[2] != 0 && s[2] != 0x44 && s[2] != 0x88) throw new Refused(); int high = (s[2] & 15) * 64; X = (high + s[0] + 1) * 50; Y = (high + s[1] + 1) * 50; if (X < 100 || X > model.Max) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[rate] }; Describe("dareu-" + dev.Product.ToString("x4"), false, Steps(100, model.Max, 50), Rates.Where(r => r <= model.Rate).ToArray(), p.Polling); Offer("sleep", Sleep(), Sleeps, SetSleep); return p;
        }
        /// <summary>At 181 whether it sleeps at all, at 183 after how many tens of seconds; each with its own check byte. -1 when that makes no sense.</summary>
        int Sleep() { try { var r = Get(181, 4); if ((byte)(r[0] + r[1]) != 0x55 || r[0] > 1) return -1; return r[0] == 0 ? 0 : (byte)(r[2] + r[3]) != 0x55 || r[2] == 0 ? -1 : r[2] * 10; } catch (Exception) { return -1; } }
        static readonly int[] Sleeps = Extra.Minutes(0, 1, 3, 5, 10, 20, 30, 40);
        void SetSleep(int v) { if (v > 0) Put(183, (byte)(v / 10)); Put(181, (byte)(v > 0 ? 1 : 0)); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { int id = w.DPI / 50 - 1; Put(slotAt, (byte)id, (byte)id, (byte)((id >> 8) * 0x44)); } if (w.Polling != now.Polling) Put(0, Codes[Array.IndexOf(Rates, w.Polling)]);
        }
    }

    /// <summary>A simulated Dareu mouse.</summary>
    public class SimDareu : IFake
    {
        public int Pid = 0x1114; public bool On = true, Deaf; public byte Mid = 13, Cell = 82, Plug; public List<string> Log = new List<string>();
        public byte[] Memory = { 1, 0x54, 5, 0x50, 1, 0x54, 9, 9, 9, 9, 9, 9, 7, 7, 0, 0x47, 15, 15, 0, 0x37, 31, 31, 0, 0x17, 63, 63, 0, 0xD7, 127, 127, 0, 0x57, 1, 2, 3, 4 }; public SimDareu() { Array.Resize(ref Memory, 192); for (int i = 36; i < 192; i++) Memory[i] = (byte)(i * 3); new byte[] { 1, 0x54, 30, 0x37 }.CopyTo(Memory, 181); }
        public Device Device { get { return new Device { Path = "sim-dareu", Name = "Dareu", Vendor = 0x260D, Product = Pid, Page = 0xFF02, Usage = 2, Input = 17, Output = 17 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimDareu s; readonly Queue<byte[]> answers = new Queue<byte[]>(); public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (answers.Count == 0) throw new Exception("HID timeout"); return answers.Dequeue(); }
            public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m)); if (m.Length != 17 || m[0] != 8 || (byte)m.Sum(x => x) != 0x55) return; var note = new byte[17]; note[0] = 8; note[1] = 10; answers.Enqueue(note); int at = m[3] << 8 | m[4]; var r = (byte[])m.Clone();
                if (m[1] == 3) r[6] = (byte)(s.On ? 1 : 0); else if (!s.On) return; else if (m[1] == 1) { r[10] = 10; r[11] = s.Mid; } else if (m[1] == 4) { r[6] = s.Cell; r[7] = s.Plug; } else if (m[1] == 8) Array.Copy(s.Memory, at, r, 6, m[5]); else if (m[1] == 7) { if (!s.Deaf) Array.Copy(m, 6, s.Memory, at, m[5]); } else return;
                r[16] = 0; r[16] = (byte)(0x55 - r.Sum(x => x)); answers.Enqueue(r);
            }
        }
    }
}
