using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// ASUS ROG and TUF mice on their own cable or receiver: 64-byte messages without a report number. 12 reads, 51 31 changes one field, 50 03 keeps it.
    /// The shared ROG Omni receiver (1ACE) is not handled: the mouse sits behind a second interface there, next to the pairing commands.
    /// </summary>
    public static class AsusMakers
    {
        public const string Url = "https://rog.asus.com/";
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x0B05 && AsusModels.Known.ContainsKey(d.Product) && d.Page == 0xFF01 && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => AsusModels.Known[d.Product].Air, Open = (b, d) => new AsusMouse(b, d) } };
    }

    /// <summary>The known mice. Kept apart from the list above: loading that list loads every maker, so nothing else should be what touches it first.</summary>
    public static class AsusModels
    {
        /// <summary>Stages: how many DPI stages the settings block holds, which also moves every field after them. Wide: X and Y and a colour are kept for each stage.</summary>
        public class Model { public string Name; public int Stages, Min, Max, Step; public bool Wide, Air, Safe; }
        static Model M(string name, int stages, int min, int max, int step, bool wide = false, bool air = false, bool safe = false) { return new Model { Name = name, Stages = stages, Min = min, Max = max, Step = step, Wide = wide, Air = air, Safe = safe }; }
        public static readonly Dictionary<int, Model> Known = new Dictionary<int, Model>
        {
            { 0x1845, M("ROG Gladius II", 2, 100, 12000, 100) }, { 0x1898, M("TUF Gaming M5", 2, 100, 6200, 100) }, { 0x1910, M("TUF Gaming M3", 4, 100, 7000, 100) }, { 0x1A88, M("ROG Strix Impact III", 4, 100, 12000, 50) },
            { 0x1A92, M("ROG Harpe Ace Aim Lab Edition", 4, 50, 36000, 50, true) }, { 0x1A94, M("ROG Harpe Ace Aim Lab Edition", 4, 50, 36000, 50, true, true) },
            { 0x1A70, M("ROG Gladius III Wireless AimPoint", 4, 50, 36000, 50, true) }, { 0x1A72, M("ROG Gladius III Wireless AimPoint", 4, 50, 36000, 50, true, true) },
            { 0x1B63, M("ROG Harpe Ace Mini", 4, 50, 42000, 50, true, false, true) }, // the only one with every change confirmed on the real mouse
        };
    }

    public class AsusMouse : MakerMouse
    {
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }; readonly AsusModels.Model model; int stage, patience = 1000;
        public AsusMouse(IBus bus, Device d) : base(bus, d, true) { model = AsusModels.Known[d.Product]; }
        protected override string Name { get { return model.Name; } } protected override string Url { get { return AsusMakers.Url; } }
        /// <summary>The answer repeats the first bytes. FF AA means asleep or refused; the first request after a pause often gets it, so it is sent once more. The result has no report number.</summary>
        byte[] Ask(int same, params byte[] c)
        {
            if (!(c[0] == 0x12 || c[0] == 0x50 && c[1] == 3 || c[0] == 0x51 && c[1] == 0x31 && c[2] <= model.Stages)) throw new Exception("Command not allowed");
            var q = new byte[65]; c.CopyTo(q, 1);
            for (int i = 0; i < 2; i++) { pipe.Write(q); var r = Wait(patience, x => x[1] == 0xFF && x[2] == 0xAA || x.Skip(1).Take(same).SequenceEqual(q.Skip(1).Take(same))); if (r[1] != 0xFF) return r.Skip(1).ToArray(); Settle.For(40); }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>Of the known mice, the wide ones are the wireless ones, also when they hang on their cable.</summary>
        public override Power Battery() { if (!model.Wide) return null; patience = 450; try { var r = Ask(2, 0x12, 7); return Power.Of(r[4], r[9] > 1 ? (bool?)null : r[9] == 1); } finally { patience = 1000; } }
        int Dpi(byte[] b, int at) { int v = ((b[at] | b[at + 1] << 8) + 1) * model.Step; if (v < model.Min || v > model.Max) throw new Refused(); return v; }
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); int n = model.Stages; stage = Ask(3, 0x12, 0, 0)[11] - 1; if (stage < 0 || stage >= n) throw new Refused();
            var s = Ask(3, 0x12, 4, 0); int rate = s[4 + n * 2] & 7; if (rate >= Rates.Length) throw new Refused(); p.Polling = Rates[rate]; // the high bits belong to a polling booster
            if (model.Wide) { var w = Ask(3, 0x12, 4, 2); X = Dpi(w, 4 + stage * 4); Y = Dpi(w, 6 + stage * 4); } else X = Y = Dpi(s, 4 + stage * 2);
            p.DPI = X; Describe("asus-" + dev.Product.ToString("x4"), model.Safe, Steps(model.Min, model.Max, model.Step), Rates.Take(4).ToArray(), p.Polling); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI)
            {
                int v = w.DPI / model.Step - 1; var c = new byte[] { 0x51, 0x31, (byte)stage, 0, (byte)v, (byte)(v >> 8) };
                if (model.Wide) c = c.Concat(Ask(3, 0x12, 4, 3).Skip(4 + stage * 3).Take(3)).ToArray(); // the stage colour travels with the value: send the one it has
                Ask(3, c);
            }
            if (w.Polling != now.Polling) Ask(3, 0x51, 0x31, (byte)model.Stages, 0, (byte)Array.IndexOf(Rates, w.Polling)); Ask(2, 0x50, 3);
        }
    }

    /// <summary>Simulated ASUS mouse. Log holds what was sent, without the report number.</summary>
    public class SimAsus : IFake
    {
        public int Pid = 0x1B63, Stage = 1, Rate = 3, Naps; public bool On = true, Deaf, Junk; public int[] X, Y; public byte[][] Colours; public byte Debounce = 3, Snap = 1, Cell = 82, Plug; public int Saved; public List<string> Log = new List<string>();
        AsusModels.Model M { get { return AsusModels.Known[Pid]; } }
        public SimAsus(int pid) { Pid = pid; X = new[] { 400, 800, 1600, 3200 }.Take(M.Stages).ToArray(); Y = (int[])X.Clone(); Colours = X.Select((v, i) => new byte[] { (byte)(10 + i), (byte)(20 + i), (byte)(30 + i) }).ToArray(); }
        public Device Device { get { return new Device { Path = "sim-asus", Name = "ROG", Vendor = 0x0B05, Product = Pid, Page = 0xFF01, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimAsus s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Word(byte[] r, int at, int dpi) { int v = dpi / s.M.Step - 1; r[at] = (byte)v; r[at + 1] = (byte)(v >> 8); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 9)); if (!s.On || m.Length != 65 || m[0] != 0) return; var r = new byte[65]; q.Enqueue(new byte[65]); if (s.Naps > 0) { s.Naps--; r[1] = 0xFF; r[2] = 0xAA; q.Enqueue(r); return; }
                int n = s.X.Length; r[1] = m[1]; r[2] = m[2]; r[3] = m[3];
                if (m[1] == 0x12 && m[2] == 0) { r[11] = 0; r[12] = (byte)(s.Junk ? 9 : s.Stage + 1); }
                else if (m[1] == 0x12 && m[2] == 7) { r[5] = s.Cell; r[10] = s.Plug; }
                else if (m[1] == 0x12 && m[2] == 4 && m[3] == 0) { for (int i = 0; i < n; i++) Word(r, 5 + i * 2, s.X[i]); r[5 + n * 2] = (byte)(s.Rate | 0x20); r[7 + n * 2] = s.Debounce; r[9 + n * 2] = s.Snap; }
                else if (m[1] == 0x12 && m[2] == 4 && m[3] == 2) for (int i = 0; i < n; i++) { Word(r, 5 + i * 4, s.X[i]); Word(r, 7 + i * 4, s.Y[i]); }
                else if (m[1] == 0x12 && m[2] == 4 && m[3] == 3) for (int i = 0; i < n; i++) s.Colours[i].CopyTo(r, 5 + i * 3);
                else if (m[1] == 0x51 && m[2] == 0x31) { r = (byte[])m.Clone(); if (!s.Deaf) { int f = m[3]; if (f < n) { s.X[f] = s.Y[f] = ((m[5] | m[6] << 8) + 1) * s.M.Step; s.Colours[f] = new[] { m[7], m[8], m[9] }; } else if (f == n) s.Rate = m[5]; else if (f == n + 1) s.Debounce = m[5]; else if (f == n + 2) s.Snap = m[5]; } }
                else if (m[1] == 0x50 && m[2] == 3) s.Saved++; else return; q.Enqueue(r);
            }
        }
    }
}
