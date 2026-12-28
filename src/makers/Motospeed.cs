using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Motospeed X6 on its cable or behind its 8K receiver. Report B3 asks for all settings, B4 answers, B5 changes one group of them.
    /// The source names only the usage page, so the report sizes help to find the right collection.
    /// </summary>
    public static class MotospeedMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x0BDA && (d.Product == 0xFFE0 || d.Product == 0xFFF1) && d.Page == 0xFFC1 && d.Input >= 21 && d.Output >= 21, Air = d => d.Product == 0xFFE0, Open = (b, d) => new MotospeedMouse(b, d) } };
    }

    public class MotospeedMouse : MakerMouse
    {
        static readonly int[] Rates = { 125, 500, 1000, 2000, 4000, 8000 }; byte[] state;
        public MotospeedMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Motospeed X6"; } } protected override string Url { get { return "https://www.motospeed.cc/"; } }
        void Send(params byte[] v)
        {
            if (!(v[0] == 0xB3 && v[1] == 6 && v.Length == 2) && !(v[0] == 0xB5 && (v[1] >= 0x40 && v[1] <= 0x43 || v[1] == 0x0A))) throw new Exception("Command not allowed"); var q = new byte[dev.Output]; v.CopyTo(q, 0); pipe.Write(q);
        }
        int Word(int at) { return state[at] | state[at + 1] << 8; }
        protected override MouseProfile Values()
        {
            for (int i = 0; ; i++) { Send(0xB3, 6); try { state = Wait(500, b => b[0] == 0xB4 && b[1] == 6); break; } catch { if (i == 2) throw; } }
            int rate = state[3] >> 4, stage = state[5], count = state[17]; if (rate > 5 || count < 1 || count > 5 || stage >= count) throw new Refused(); X = Y = Word(6 + 2 * stage); if (X < 100 || X > 26000) throw new Refused();
            int o = state[16]; bool lod = (o & 3) == 1 || (o & 3) == 2; var p = new MouseProfile { DPI = X, Polling = Rates[rate], LOD = lod ? (o & 3) - 1 : 0, Motion = (o & 4) != 0, Snap = (o & 8) != 0, Hyper = (o & 0x10) != 0 }; bool whole = lod && (o & 0x20) == 0; // bit 20 is unknown and could not be sent back
            Describe("motospeed-x6", false, Steps(100, 26000, 100), Rates, p.Polling, whole ? new[] { "Low", "High" } : null, whole ? Three : null);
            if (whole) Offer("comp", o >> 7, Extra.OffOn, v => { state[16] = (byte)(state[16] & 0x7F | v << 7); Options(); }); Offer("debounce", state[18], Extra.Range(0, 20), v => { Send(0xB5, 0x43, (byte)v); Settle.For(150); }); Offer("sleep", state[19] * 60, Extra.Minutes(Extra.Range(1, 60)), v => { Send(0xB5, 0x0A, 1, (byte)(v / 60)); Settle.For(150); }); return p;
        }
        /// <summary>It comes with the settings; the top bit is for charging. On the cable the mouse gives random levels.</summary>
        public override Power Battery() { return dev.Product == 0xFFE0 ? Power.Of(state[20] & 0x7F, (state[20] & 0x80) != 0) : null; }
        /// <summary>Height, switches, scroll direction and esports mode share one message.</summary>
        void Options() { int o = state[16]; Func<int, byte> yes = bit => (byte)((o & bit) != 0 ? 1 : 2), no = bit => (byte)((o & bit) == 0 ? 1 : 2); Send(0xB5, 0x42, (byte)(o & 3), yes(4), yes(8), yes(0x10), 0, no(0x40), no(0x80)); Settle.For(150); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI)
            {
                var v = new byte[16]; new byte[] { 0xB5, 0x40, 0xFF, state[5], 0xFF }.CopyTo(v, 0); Array.Copy(state, 6, v, 5, 10); int at = 5 + 2 * state[5]; v[at] = (byte)w.DPI; v[at + 1] = (byte)(w.DPI >> 8); v[15] = state[17];
                for (int i = 0; i < 5; i++) { int d = v[5 + 2 * i] | v[6 + 2 * i] << 8; if (d < 100 || d > 26000 || d % 100 != 0) throw new Refused(); } Send(v); Settle.For(150);
            }
            if (Info.Lods != null && (w.LOD != now.LOD || w.Motion != now.Motion || w.Hyper != now.Hyper || w.Snap != now.Snap)) { state[16] = (byte)(state[16] & 0xC0 | w.LOD + 1 | (w.Motion ? 4 : 0) | (w.Snap ? 8 : 0) | (w.Hyper ? 0x10 : 0)); Options(); }
            if (w.Polling != now.Polling) { var v = new byte[17]; new byte[] { 0xB5, 0x41, 0xFF, (byte)Array.IndexOf(Rates, w.Polling), 0xFF }.CopyTo(v, 0); for (int i = 0; i < 6; i++) { v[5 + 2 * i] = (byte)Rates[i]; v[6 + 2 * i] = (byte)(Rates[i] >> 8); } Send(v); Settle.For(150); }
        }
    }

    /// <summary>A simulated Motospeed X6.</summary>
    public class SimMotospeed : IFake
    {
        public int Pid = 0xFFE0; public bool On = true, Deaf; public byte[] State = { 0xB4, 6, 0, 0x22, 0, 1, 0x90, 1, 0x20, 3, 0x40, 6, 0x80, 0x0C, 0x90, 0x65, 0xC5, 4, 8, 10, 80 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-motospeed", Name = "X6", Vendor = 0x0BDA, Product = Pid, Page = 0xFFC1, Usage = 1, Input = 64, Output = 64 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimMotospeed s; readonly Queue<byte[]> answers = new Queue<byte[]>(); public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (answers.Count == 0) throw new Exception("HID timeout"); return answers.Dequeue(); }
            public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 17)); if (m.Length != 64 || !s.On) return; if (m[0] == 0xB3 && m[1] == 6) { answers.Enqueue(new byte[64]); var r = new byte[64]; s.State.CopyTo(r, 0); answers.Enqueue(r); return; } if (m[0] != 0xB5 || s.Deaf) return; Func<int, bool> on = i => m[i] == 1;
                if (m[1] == 0x40) { s.State[5] = m[3]; Array.Copy(m, 5, s.State, 6, 10); s.State[17] = m[15]; } if (m[1] == 0x41) s.State[3] = (byte)(m[3] * 17); if (m[1] == 0x42) s.State[16] = (byte)(m[2] | (on(3) ? 4 : 0) | (on(4) ? 8 : 0) | (on(5) ? 0x10 : 0) | (on(7) ? 0 : 0x40) | (on(8) ? 0 : 0x80)); if (m[1] == 0x43) s.State[18] = m[2]; if (m[1] == 0x0A && m[2] == 1) s.State[19] = m[3];
            }
        }
    }
}
