using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Glorious mice with a cable and settings that can be read. Model I: the whole profile is read and the performance part written back.
    /// The first Model O and Model D: values are shown only, because Windows does not say how long their settings block is and a write has to state it.
    /// Left out: the wireless and later models. They never report their DPI stages, so a change would overwrite the stages the owner set.
    /// </summary>
    public static class GloriousMakers
    {
        public const string Url = "https://www.gloriousgaming.com/pages/software";
        static bool Has(Device d, params int[] ids) { return ids.All(i => d.FeatureIds.Contains(i)); }
        public static string Named(Device d) { return d.Vendor == 0x258A && d.Product == 0x36 ? "Glorious Model O / O-" : d.Vendor == 0x258A && d.Product == 0x33 ? "Glorious Model D / D-" : d.Vendor == 0x3794 && d.Product == 0xA000 ? "Glorious Model O Eternal" : null; }
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x22D4 && d.Product == 0x1503 && d.Page == 0xFF01 && d.Usage == 2 && d.Feature >= 1041 && Has(d, 0xA0, 0xA1), Air = d => false, Open = (b, d) => new GloriousModelI(b, d) },
            new Maker { Owns = d => Named(d) != null && d.Page == 0xFF00 && d.Feature >= 123 && Has(d, 5) && (Has(d, 4) || Has(d, 6)), Air = d => false, Open = (b, d) => new GloriousFirst(b, d) },
        };
    }

    public class GloriousModelI : MakerMouse
    {
        const int Size = 1041, Dpi = 23, Colour = 48, Echo = 69; // places in the stored profile. The mouse may copy the debounce time to Echo by itself
        public GloriousModelI(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "Glorious Model I"; } } protected override string Url { get { return GloriousMakers.Url; } }
        static void Nap(int ms) { Thread.Sleep(ms * MouseSession.Pace); }
        static readonly int[] Rates = { 125, 250, 500, 1000 };
        byte[] profile;

        void Send(byte[] q)
        {
            bool read = q[0] == 0xA1 && q[1] == 0x0B && (q[2] == 3 || q[2] == 7), write = q[0] == 0xA0 && q[1] == 0x0D && q[2] == 0x1F; if (!read && !write) throw new Exception("Command not allowed");
            var full = new byte[dev.Feature]; q.CopyTo(full, 0); if (!pipe.SetFeature(full)) throw new Exception("마우스 응답 없음"); Nap(80);
        }
        /// <summary>The answer to the last request. States 3 and 4 mean the mouse is still working.</summary>
        byte[] Answer(byte id)
        {
            for (int i = 0; ; i++) { var r = new byte[dev.Feature]; r[0] = id; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); if (r[1] != 3 && r[1] != 4) return r; if (i == 5) throw new Exception("마우스 응답 없음"); Nap(50); }
        }
        /// <summary>Asks again when an answer does not fit, which happens now and then. After a write the profile may come back blank, and blank says whether that is acceptable.</summary>
        byte[] Ask(byte id, byte op, byte number, Func<byte[], bool> fits)
        {
            for (int i = 0; ; i++) { Send(new byte[] { 0xA1, 0x0B, op, 0, 0, number }); var r = Answer(id); if ((r[0] == 0xA0 || r[0] == 0xA1) && r[1] == 1 && fits(r)) return r; if (i == 3) throw new Refused(); Nap(100 << i); }
        }
        static bool Blank(byte[] r) { return r[21] == 0; }
        static int Word(byte[] r, int at) { return r[at] | r[at + 1] << 8; }
        static bool Sane(int dpi) { return dpi >= 50 && dpi <= 19000; }

        protected override MouseProfile Values()
        {
            byte n = Ask(0xA1, 3, 0, r => r[16] >= 1 && r[16] <= 3)[16]; var b = Ask(0xA0, 7, n, r => r[16] == n && !Blank(r)); profile = b;
            int hz = new[] { 1, 2, 4, 8 }.Contains(b[17]) ? 1000 / b[17] : 0, count = b[21], stage = b[22]; if (hz == 0 || b[18] > 16 || b[18] % 2 == 1 || b[19] > 1 || b[20] > 1 || count > 6 || stage < 1 || stage > count) throw new Refused();
            for (int i = 0; i < count * 2; i++) if (!Sane(Word(b, Dpi + i * 2))) throw new Refused();
            X = Word(b, Dpi + stage * 4 - 4); Y = Word(b, Dpi + stage * 4 - 2);
            Describe("glorious-1503", false, Steps(100, 19000, 50), Rates, hz, new[] { "1 mm", "2 mm" });
            Offer("debounce", b[18], Extra.Range(0, 16, 2), v => { var want = (byte[])profile.Clone(); want[18] = (byte)v; Store(want); }); return new MouseProfile { DPI = X, Polling = hz, LOD = b[20] };
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var old = profile; var want = (byte[])old.Clone(); want[17] = (byte)(1000 / w.Polling); want[20] = (byte)w.LOD; if (w.DPI != now.DPI) { int at = Dpi + old[22] * 4 - 4; want[at] = want[at + 2] = (byte)w.DPI; want[at + 1] = want[at + 3] = (byte)(w.DPI >> 8); }
            if (!want.SequenceEqual(old)) Store(want);
        }
        void Store(byte[] want)
        {
            var old = profile; // the one command that changes these carries the stages and their colours as well, so everything goes back as it was read
            var q = new byte[Size]; q[0] = 0xA0; q[1] = 0x0D; q[2] = 0x1F; q[5] = old[16]; Array.Copy(want, 17, q, 16, 30); for (int i = 0; i < 6; i++) { Array.Copy(want, Colour + i * 3, q, 50 + i * 5, 3); q[53 + i * 5] = 1; q[54 + i * 5] = (byte)(i + 1); }
            for (int turn = 0; turn < 3; turn++)
            {
                // about one write in thirty is accepted and then read back as zeros until the same write is sent again
                if (turn > 0) Nap(500); Send(q); int state = Answer(0xA0)[1]; byte[] got = null;
                foreach (int pause in new[] { 0, 300, 1000 }) { Nap(pause); got = Ask(0xA0, 7, old[16], r => r[16] == old[16] || Blank(r)); if (Equal(got, want)) { profile = got; return; } }
                if (!Blank(got) && !(state != 1 && Equal(got, old))) break;
            }
            throw new Exception("설정 적용 확인 실패");
        }
        static bool Equal(byte[] a, byte[] b) { for (int i = 16; i < Size; i++) if (a[i] != b[i] && !(i == Echo && a[i] == b[18])) return false; return true; }
    }

    /// <summary>Model O, O-, D, D- and Model O Eternal, first generation. Shows profile 1.</summary>
    public class GloriousFirst : MakerMouse
    {
        public GloriousFirst(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return GloriousMakers.Named(dev); } } protected override string Url { get { return GloriousMakers.Url; } }
        byte[] Block()
        {
            byte id = (byte)(dev.FeatureIds.Contains(4) ? 4 : 6); bool heard = false;
            for (int i = 0; i < 3; i++)
            {
                var q = new byte[dev.Feature]; q[0] = 5; q[1] = 0x11; if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep(60 * MouseSession.Pace);
                var r = new byte[dev.Feature]; r[0] = id; if (pipe.GetFeature(r)) { if (r[0] == id && r[1] == 0x11) return r; heard = true; } Thread.Sleep(150 * MouseSession.Pace);
            }
            if (heard) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        protected override MouseProfile Values()
        {
            var b = Block(); int sensor = b[9], max = sensor == 6 ? 12000 : sensor == 8 ? 7200 : sensor == 0x0E ? 10200 : sensor == 0x0F ? 16000 : 0, code = b[10] & 15; if (max == 0 || code < 1 || code > 4) throw new Refused();
            // the active stage counts only the stages in use; each takes two bytes when X and Y differ
            var used = Enumerable.Range(0, 8).Where(i => (b[12] & 1 << i) == 0).ToArray(); int stage = b[11] >> 4; if (stage < 1 || stage > used.Length) throw new Refused();
            bool split = (b[10] & 0x80) != 0; int at = 13 + used[stage - 1] * (split ? 2 : 1), more = sensor == 6 || sensor == 0x0E ? 1 : 0; X = (b[at] + more) * 100; Y = split ? (b[at + 1] + more) * 100 : X; if (X < 100 || X > max || Y < 100 || Y > max) throw new Refused();
            int hz = 125 << code - 1; Describe("glorious-" + dev.Product.ToString("x4"), false, Steps(400, max, 100), new[] { 125, 250, 500, 1000 }, hz, null, null, true); return new MouseProfile { DPI = X, Polling = hz };
        }
        protected override void Write(MouseProfile w, MouseProfile now) { throw new Exception("Command not allowed"); }
    }

    /// <summary>Simulated Model I (0x1503) and first Model O or D. Log holds the first bytes of each request.</summary>
    public class SimGlorious : IFake
    {
        public int Pid = 0x1503, Stall; public bool On = true, Deaf; public byte[] Block; public byte[] Sent; public List<string> Log = new List<string>();
        public SimGlorious()
        {
            Block = new byte[1041]; for (int i = 82; i < 1041; i++) Block[i] = (byte)(i * 7); Block[0] = 0xA0; Block[1] = 1; new byte[] { 2, 1, 10, 0, 0, 4, 2 }.CopyTo(Block, 16); int[] v = { 400, 800, 1600, 3200, 0, 0 }; // profile 2, 1000 Hz, 10 ms, 1 mm, four stages, the second in use
            for (int i = 0; i < 6; i++) { Block[23 + i * 4] = Block[25 + i * 4] = (byte)v[i]; Block[24 + i * 4] = Block[26 + i * 4] = (byte)(v[i] >> 8); for (int c = 0; c < 3; c++) Block[48 + i * 3 + c] = (byte)(0x10 * i + c + 1); }
        }
        /// <summary>A Model O: 3360 sensor, 1000 Hz, stages 1, 3 and 4 in use, the second of them active.</summary>
        public static SimGlorious First(int pid) { var b = new byte[520]; b[0] = 4; b[1] = 0x11; b[9] = 6; b[10] = 4; b[11] = 0x23; b[12] = 0xF2; new byte[] { 3, 7, 15, 31 }.CopyTo(b, 13); return new SimGlorious { Pid = pid, Block = b }; }
        public Device Device { get { bool one = Pid == 0x1503; return new Device { Path = "sim-glorious", Name = "Glorious", Vendor = one ? 0x22D4 : Pid == 0xA000 ? 0x3794 : 0x258A, Product = Pid, Page = one ? 0xFF01 : 0xFF00, Usage = one ? 2 : 1, Feature = Block.Length, FeatureIds = one ? new[] { 0xA0, 0xA1 } : new[] { 4, 5 } }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimGlorious s; byte[] last; int busy; bool blank; public void Dispose() { } public void Write(byte[] m) { throw new Exception(); } public byte[] Read(int n) { throw new Exception(); } public byte[] Read(int n, int ms) { throw new Exception(); }
            public bool GetFeature(byte[] b) { if (!s.On || last == null) return false; if (busy > 0) { busy--; b[0] = 0xA0; b[1] = 3; return true; } last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 8)); if (!s.On || m.Length != s.Block.Length) return false; last = new byte[m.Length];
                if (s.Pid != 0x1503) { if (m[0] == 5 && m[1] == 0x11) last = (byte[])s.Block.Clone(); return true; }
                last[0] = 0xA0; last[1] = 1; busy = 1;
                if (m[0] == 0xA1 && m[1] == 0x0B && m[2] == 3) last[16] = s.Block[16];
                else if (m[0] == 0xA1 && m[1] == 0x0B && m[2] == 7 && m[5] == s.Block[16]) { last = (byte[])s.Block.Clone(); if (blank) Array.Clear(last, 17, 64); }
                else if (m[0] == 0xA0 && m[1] == 0x0D && m[2] == 0x1F && m[5] == s.Block[16]) { s.Sent = m; blank = s.Stall > 0; if (blank) s.Stall--; if (!s.Deaf) { Array.Copy(m, 16, s.Block, 17, 30); for (int i = 0; i < 6; i++) Array.Copy(m, 50 + i * 5, s.Block, 48 + i * 3, 3); s.Block[69] = s.Block[18]; } }
                else last[1] = 7; return true;
            }
        }
    }
}
