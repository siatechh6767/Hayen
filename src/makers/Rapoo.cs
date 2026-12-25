using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Rapoo VT2. Output report 6 reads or writes a few bytes of the mouse's memory, feature report 8 brings the result. Eight profiles lie 0x400 apart; only the one in use is touched.
    /// The VT9 Pro uses the same memory map, but hands its answers out only through GET_REPORT(Input), which Hayen's HID layer does not have, so it is not supported.
    /// </summary>
    public static class RapooMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x24AE && (d.Product == 0x4622 || d.Product == 0x1422) && d.Page == 0xFF00 && d.Usage == 2 && d.Output >= 10 && d.Feature >= 22, Air = d => d.Product == 0x1422, Open = (b, d) => new RapooMouse(b, d) } };
    }

    public class RapooMouse : MakerMouse
    {
        public RapooMouse(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Rapoo VT2"; } } protected override string Url { get { return "https://www.rapoo.com/"; } }
        const int Profile = 0x10C, Rate = 0x880, Motion = 0x885, DpiX = 0x888, Times = 0x8C0, Flags = 0x8C3, Turn = 0x8C4, DpiY = 0x8C8; bool Air { get { return dev.Product == 0x1422; } }
        /// <summary>Connection, command, length, address (four bytes, low first), data. Returns the bytes behind the result's head: status 1 and three more.</summary>
        byte[] Send(byte command, int address, int length, params byte[] v)
        {
            var q = new byte[dev.Output]; q[0] = 6; q[1] = (byte)(Air ? 0xA5 : 0xFF); q[2] = command; q[3] = (byte)length; q[4] = (byte)address; q[5] = (byte)(address >> 8); v.CopyTo(q, 8); pipe.Write(q);
            for (int i = 0; i < 6; i++) { Settle.For(i > 0 ? 80 : Air ? 15 : 5); var r = new byte[dev.Feature]; r[0] = 8; if (pipe.GetFeature(r) && r[1] == 1) return r.Skip(5).ToArray(); }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>A result does not say what it answers and could belong to the question before, so a value counts once two in a row agree.</summary>
        byte[] Get(int address, int length) { byte[] a = null; for (int i = 0; i < 8; i++) { var b = Send(0xA4, address, length).Take(length).ToArray(); if (a != null && a.SequenceEqual(b)) return b; a = b; } throw new Exception("마우스 응답 없음"); }
        void Put(int offset, params byte[] v)
        {
            if (!(v.Length == 1 && (offset == Rate || offset == Motion || offset == Flags || offset == Times || offset == Times + 2 || offset == Turn) || v.Length == 2 && offset % 2 == 0 && (offset >= DpiX && offset < DpiX + 14 || offset >= DpiY && offset < DpiY + 14))) throw new Exception("Command not allowed");
            Send(0xA5, start + offset, v.Length, v); if (!Get(start + offset, v.Length).SequenceEqual(v)) throw new Exception("설정 적용 확인 실패");
        }
        static readonly Dictionary<int, int> Codes = new Dictionary<int, int> { { 8, 125 }, { 4, 250 }, { 2, 500 }, { 1, 1000 }, { 0x84, 2000 }, { 0x82, 4000 }, { 0x81, 8000 } }; int start, stage, flags;
        int Start() { int n = Get(Profile, 1)[0]; if (n > 7) throw new Refused(); return n * 0x400; }
        protected override MouseProfile Values()
        {
            start = Start(); var a = Get(start + Rate, 6); var x = Get(start + DpiX, 17); var y = Get(start + DpiY, 14); var t = Get(start + Times, 5); flags = t[3]; if (Start() != start) throw new Exception("마우스 응답 없음"); // the profile was switched meanwhile
            stage = x[16]; if (x[14] > 6 || stage > x[14] || !Codes.ContainsKey(a[0]) || a[5] > 1) throw new Refused(); X = x[stage * 2] | x[stage * 2 + 1] << 8; Y = y[stage * 2] | y[stage * 2 + 1] << 8; if (X < 50 || X > 26000 || Y < 50 || Y > 26000) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Codes[a[0]], Motion = a[5] == 1, Hyper = (flags & 2) == 0, Snap = (flags & 1) == 0 }; // these two bits mean "off"
            Describe("rapoo-" + dev.Product.ToString("x4"), false, Steps(50, 26000, 50), Codes.Values.ToArray(), p.Polling, null, Three);
            Offer("debounce", t[0], Extra.Range(0, 16).Concat(Extra.Range(18, 32, 2)).ToArray(), v => Put(Times, (byte)v)); Offer("sleep", t[2] * 60, Extra.Minutes(Extra.Range(2, 120)), v => Put(Times + 2, (byte)(v / 60))); Offer("angle", (sbyte)t[4], Extra.Range(-30, 30), v => Put(Turn, (byte)v)); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { byte l = (byte)w.DPI, h = (byte)(w.DPI >> 8); Put(DpiX + stage * 2, l, h); Put(DpiY + stage * 2, l, h); } if (w.Motion != now.Motion) Put(Motion, (byte)(w.Motion ? 1 : 0));
            if (w.Hyper != now.Hyper || w.Snap != now.Snap) Put(Flags, (byte)(flags & ~3 | (w.Hyper ? 0 : 2) | (w.Snap ? 0 : 1))); if (w.Polling != now.Polling) Put(Rate, (byte)Codes.First(c => c.Value == w.Polling).Key);
        }
    }

    /// <summary>A simulated VT2: 16 KB of memory. Lag makes every result arrive one question late, as the related VT9 Pro does.</summary>
    public class SimRapoo : IFake
    {
        public int Pid = 0x4622; public byte[] Mem = new byte[0x4000]; public bool On = true, Deaf, Lag; public List<string> Log = new List<string>();
        public SimRapoo() { Mem[0x10C] = 1; Set(0xC80, 1, 0xEE, 1, 0xEE, 0xEE, 1); Set(0xC88, 0x90, 1, 0x20, 3, 0x40, 6, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0xEE, 1); Set(0xCC0, 4, 4, 0x78, 0xF3); Set(0xCC8, 0x90, 1, 0x20, 3, 0x40, 6); }
        public void Set(int at, params int[] v) { for (int i = 0; i < v.Length; i++) Mem[at + i] = (byte)v[i]; }
        public Device Device { get { return new Device { Path = "sim-rapoo", Name = "Rapoo VT2", Vendor = 0x24AE, Product = Pid, Page = 0xFF00, Usage = 2, Input = 32, Output = 32, Feature = 32 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimRapoo s; byte[] last, due; int busy; public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { return Read(n); }
            public bool GetFeature(byte[] b) { if (!s.On || due == null || b[0] != 8) return false; if (busy-- > 0) { b[1] = 2; return true; } (s.Lag && last != null ? last : due).CopyTo(b, 0); return true; }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 11)); if (!s.On || m.Length != 32 || m[0] != 6 || m[1] != (s.Pid == 0x1422 ? 0xA5 : 0xFF) || m[6] != 0 || m[7] != 0) return; int at = m[4] | m[5] << 8, n = m[3]; last = due; due = new byte[32]; due[0] = 8; due[1] = 1; busy = s.Log.Count % 3 == 0 ? 1 : 0;
                if (m[2] == 0xA4) Array.Copy(s.Mem, at, due, 5, n); else if (m[2] == 0xA5 && !s.Deaf) Array.Copy(m, 8, s.Mem, at, n);
            }
        }
    }
}
