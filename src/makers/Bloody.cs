using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// A4Tech Bloody R36 Ultra behind its receiver: 64-byte feature reports, and a status report the mouse sends as input once asked.
    /// Not here: W70 Max, whose settings share a flash sector with its buttons, and which rewrites that sector for every change.
    /// </summary>
    public static class BloodyMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x09DA && d.Product == 0xFA38 && d.Page == 0xFF32 && d.Feature == 64 && d.Input >= 16, Air = d => true, Open = (b, d) => new BloodyMouse(b, d) } };
    }

    public class BloodyMouse : MakerMouse
    {
        byte[] state;
        public BloodyMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "A4Tech Bloody R36 Ultra"; } } protected override string Url { get { return "https://www.bloody.com/"; } }
        /// <summary>1F asks for the model, 06 for the state, 09 turns state reports on or off, 0D sets speed and polling for one stage.</summary>
        void Send(byte command, params byte[] v)
        {
            if (command != 0x1F && command != 6 && command != 9 && command != 0x0D) throw new Exception("Command not allowed"); var q = new byte[64]; q[0] = 7; q[1] = command; v.CopyTo(q, 8); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        static int Code(int dpi) { return (dpi + 22) / 44 - 1; }
        protected override MouseProfile Values()
        {
            Send(0x1F); var id = new byte[64]; id[0] = 7; if (!pipe.GetFeature(id) || id[1] != 0x1F) throw new Exception("마우스 응답 없음"); if ((id[10] | id[11] << 8) != 0x0438) throw new Refused();
            state = null; Send(9, 1); // the mouse says nothing about itself until this is on
            try { for (int i = 0; i < 4 && state == null; i++) { Send(6); try { state = Wait(150, b => b[0] == 7 && b[1] == 1); } catch { } } } finally { Send(9); }
            if (state == null) throw new Exception("마우스 응답 없음"); if (state[8] < 1 || state[8] > 5 || state[9] < 1 || state[9] > 5 || state[10] != 0x40 || state[11] != 0x40 || state[13] != 1 && state[13] != 0x11) throw new Refused();
            X = Y = Steps(100, 6000, 100).FirstOrDefault(v => Code(v) == state[12]); if (X == 0) X = Y = (state[12] + 1) * 44 - 22; // steps of 44 inside the mouse
            var p = new MouseProfile { DPI = X, Polling = state[13] == 1 ? 1000 : 2000 }; Describe("bloody-r36", true, Steps(100, 6000, 100), new[] { 1000, 2000 }, p.Polling); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (state[9] > state[8]) throw new Refused(); // a stage outside the list cannot be named in a change
            Send(0x0D, state[8], (byte)(state[9] - 1), 0x40, 0x40, w.DPI == now.DPI ? state[12] : (byte)Code(w.DPI), (byte)(w.Polling == 1000 ? 1 : 0x11)); Settle.For(100);
        }
    }

    /// <summary>A simulated R36 Ultra.</summary>
    public class SimBloody : IFake
    {
        public bool On = true, Deaf, Talking; public byte Count = 4, Level = 2, Family = 0x38, Rate = 1; public byte[] Codes = { 8, 17, 35, 71, 90 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-bloody", Name = "Bloody", Vendor = 0x09DA, Product = 0xFA38, Page = 0xFF32, Usage = 0x0438, Input = 64, Feature = 64 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimBloody s; byte[] last; readonly Queue<byte[]> answers = new Queue<byte[]>(); public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (answers.Count == 0) throw new Exception("HID timeout"); return answers.Dequeue(); }
            public bool GetFeature(byte[] b) { if (last == null || b.Length != 64) return false; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 15)); if (m.Length != 64 || m[0] != 7) return false; last = (byte[])m.Clone(); if (m[1] == 0x1F) { last[10] = s.Family; last[11] = 4; } if (m[1] == 9) s.Talking = m[8] == 1; if (!s.On) return true;
                if (m[1] == 6 && s.Talking) { var r = new byte[64]; new byte[] { 7, 1, 0, 0, 0, 0, 0, 0, s.Count, s.Level, 0x40, 0x40, s.Codes[s.Level - 1], s.Rate }.CopyTo(r, 0); answers.Enqueue(new byte[64]); answers.Enqueue(r); }
                if (m[1] == 0x0D && !s.Deaf) { s.Count = m[8]; s.Level = (byte)(m[9] + 1); s.Codes[m[9]] = m[12]; s.Rate = m[13]; } return true;
            }
        }
    }
}
