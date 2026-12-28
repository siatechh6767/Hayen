using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Cooler Master MM711 and MM712 share nothing but the maker. Both keep DPI, lift-off and switches in one block that is read whole, changed in a few bytes and written back.
    /// The cable-only MM712 (01DF) is a third kind and is left out.
    /// </summary>
    public static class CoolerMasterMakers
    {
        public const string Url = "https://www.coolermaster.com/";
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x2516 && d.Product == 0x0101 && d.Page == 0xFF00 && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => false, Open = (b, d) => new CoolerMm711(b, d) },
            new Maker { Owns = d => d.Vendor == 0x2516 && d.Page == 0xFF0A && d.Usage == 1 && (d.Product == 0x0169 && d.Input == 65 && d.Output == 65 || d.Product == 0x01B7 && d.Input == 33 && d.Output == 33), Air = d => d.Product == 0x01B7, Open = (b, d) => new CoolerMm712(b, d) }, // the receiver has two interfaces of this shape; only one answers, and the app tries both
        };
    }

    public class CoolerMm711 : MakerMouse
    {
        public CoolerMm711(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Cooler Master MM711"; } } protected override string Url { get { return CoolerMasterMakers.Url; } }
        /// <summary>52 reads and 51 changes; the second byte names the block and is repeated in the answer. 41 80 is a greeting.</summary>
        byte[] Ask(byte[] q)
        {
            if (!(q[1] == 0x52 || q[1] == 0x41 && q[2] == 0x80 || q[1] == 0x51 && (q[2] == 0x40 || q[2] == 0xF0 || q[2] == 0x10))) throw new Exception("Command not allowed"); pipe.Write(q);
            return Wait(q[1] == 0x52 && q[2] == 0x10 ? 200 : 1000, x => x[2] == q[2] && (q[1] == 0x41 ? x[1] == 0x41 : x[1] == 0x51 || x[1] == 0x52));
        }
        byte[] Ask(byte a, byte b, byte v = 0) { var q = new byte[65]; q[1] = a; q[2] = b; q[5] = v; return Ask(q); }
        static readonly int[] Rates = { 1000, 500, 250, 125 }; byte[] block; bool met;
        protected override MouseProfile Values()
        {
            // the maker's program greets first; that is only done when the mouse stays silent without it
            if (!met) { try { block = Ask(0x52, 0x40); } catch (Refused) { throw; } catch { Ask(0x41, 0x80); block = Ask(0x52, 0x40); } met = true; } else block = Ask(0x52, 0x40);
            int s = block[5]; if (s > 6 || block[6] < 1 || block[6] > 7 || block[7 + s] > 159 || block[14 + s] > 159) throw new Refused(); X = (block[7 + s] + 1) * 100; Y = (block[14 + s] + 1) * 100;
            int ms = Ask(0x52, 0xF0)[5]; if (ms != 1 && ms != 2 && ms != 4 && ms != 8) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = 1000 / ms, LOD = (block[29] & 6) == 6 ? 1 : 0 };
            Describe("cooler-0101", false, Steps(100, 16000, 100), Rates, p.Polling, new[] { "Low", "High" });
            Offer("snap", block[29] & 1, Extra.OffOn, v => Keep(q => q[29] = (byte)(q[29] & ~1 | v))); Offer("angle", (sbyte)block[28], Extra.Range(-30, 30), v => Keep(q => q[28] = (byte)v));
            int f = -1; try { f = Ask(0x52, 0x10)[13]; } catch { } Offer("debounce", f, Extra.Range(1, 32), v => { var q = Ask(0x52, 0x10); q[0] = 0; q[1] = 0x51; q[13] = q[17] = (byte)v; Ask(q); }); return p; // the time is kept twice in its block
        }
        void Keep(Action<byte[]> change) { var q = (byte[])block.Clone(); q[0] = 0; q[1] = 0x51; change(q); Ask(q); block = q; }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI || w.LOD != now.LOD) Keep(q =>
            {
                if (w.DPI != now.DPI) q[7 + q[5]] = q[14 + q[5]] = (byte)(w.DPI / 100 - 1); if (w.LOD != now.LOD) q[29] = (byte)(q[29] & ~6 | (w.LOD == 1 ? 6 : 2));
            });
            if (w.Polling != now.Polling) Ask(0x51, 0xF0, (byte)(1000 / w.Polling));
        }
    }

    public class CoolerMm712 : MakerMouse
    {
        const int Size = 76; readonly int page; byte[] block; int profile;
        public CoolerMm712(IBus bus, Device d) : base(bus, d, true) { page = d.Product == 0x01B7 ? 19 : 61; }
        protected override string Name { get { return "Cooler Master MM712"; } } protected override string Url { get { return CoolerMasterMakers.Url; } }
        /// <summary>Command, 81 (or the page), 1 to read or 2 to change. The answer has the command plus one. The mouse also reports its state (47) unasked.</summary>
        byte[] Ask(byte command, byte head, byte sub, params byte[] v)
        {
            if (!(command == 0x44 && sub == 2 || command == 0x4A && (sub == 1 || sub == 2) || command == 0x54 && sub == 1 || command == 0x5C && (sub == 1 || sub == 2))) throw new Exception("Command not allowed");
            var q = new byte[dev.Output]; q[1] = command; q[2] = head; q[3] = sub; v.CopyTo(q, 4); bool paged = command == 0x4A && sub == 1, quick = command == 0x5C && sub == 1, change = !paged && command != 0x44;
            for (int i = 0; ; i++) { pipe.Write(q); try { return Wait(quick ? 250 : 1000, x => x[1] == command + 1 && x[3] == sub && (paged ? v[0] == 0 ? x[2] >= 0x80 : x[2] == v[0] : x[2] == head)); } catch { if (change || i == 1) throw; } } // a lost radio packet: only reading is repeated
        }
        /// <summary>46 asks for the state: level, charging, on the radio, profile. The unasked 47 says the same.</summary>
        public override Power Battery()
        {
            var q = new byte[dev.Output]; q[1] = 0x46; q[2] = 0x81; pipe.Write(q); var r = Wait(450, x => x[1] == 0x47 && x[2] == 0x81); if (r[14] > 4) return null;
            return Power.Of(r[11], r[12] == 1 ? true : r[12] == 0 && r[13] == 1 ? false : (bool?)null);
        }
        int Profile() { int n = Ask(0x44, 0x81, 2)[4]; if (n > 4) throw new Refused(); return n; }
        byte[] Block()
        {
            var b = new List<byte>(); int pages = (Size + page - 1) / page; for (int i = 0; i < pages; i++) { var r = Ask(0x4A, 0x81, 1, (byte)i); if (i == 0 && (r[2] & 0x7F) != pages) throw new Refused(); b.AddRange(r.Skip(4).Take(page)); }
            return b.Take(Size).ToArray();
        }
        void Put(byte[] b) { int pages = (Size + page - 1) / page; for (int i = 0; i < pages; i++) Ask(0x4A, (byte)(i == 0 ? 0x80 | pages : i), 2, b.Skip(i * page).Take(page).ToArray()); }
        static readonly int[] Rates = { 125, 250, 500, 1000 };
        protected override MouseProfile Values()
        {
            profile = Profile(); block = Block(); if (Profile() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요."); int s = block[1], z = block[7]; if (s > 6 || z < 1 || z > 4) throw new Refused();
            X = block[16 + s * 4] | block[17 + s * 4] << 8; Y = block[18 + s * 4] | block[19 + s * 4] << 8; if (X < 100 || X > 38000 || Y > 38000) throw new Refused(); // the maker's program sometimes stores 0 for Y
            var p = new MouseProfile { DPI = X, Polling = Rates[z - 1], LOD = block[0] >> 1 & 1 }; Describe("cooler-" + dev.Product.ToString("x4"), false, Steps(100, 38000, 50), Rates, p.Polling, new[] { "Low", "High" });
            Offer("snap", block[0] & 1, Extra.OffOn, v => { var b = (byte[])block.Clone(); b[0] = (byte)(b[0] & ~1 | v); Store(b); }); int f = Filter(); Offer("debounce", f, Extra.Range(1, 6), v => Filter(v, f));
            int z2 = block[12] | block[13] << 8; Offer("sleep", z2 == Never ? 0 : z2 == 0 ? -1 : z2, Extra.Minutes(0, 1, 2, 3, 5, 10, 15), v => { var b = (byte[])block.Clone(); int n = v == 0 ? Never : v; b[12] = (byte)n; b[13] = (byte)(n >> 8); Store(b); }); return p;
        }
        const int Never = 0x5C10; // what the maker's program stores for no sleep at all
        /// <summary>The click filter has its own command. Asked once, since the rest works without it.</summary>
        int Filter() { try { return Ask(0x5C, 0x81, 1)[4]; } catch { return -1; } }
        void Filter(int v, int was)
        {
            if (Profile() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
            try { Ask(0x5C, 0x81, 2, (byte)v); if (Filter() != v || Profile() != profile) throw new Exception("설정 적용 확인 실패"); } catch { try { if (Profile() == profile) Ask(0x5C, 0x81, 2, (byte)was); } catch { } throw; }
            Ask(0x54, 0x81, 1); Settle.For(50);
        }
        /// <summary>A change works at once and is kept by 54. Keeping stores everything, so it is sent only after the block has read back as written and the profile button was not pressed.</summary>
        void Store(byte[] b)
        {
            if (Profile() != profile) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
            try { Put(b); if (!Block().SequenceEqual(b)) throw new Exception("설정 적용 확인 실패"); if (Profile() != profile) throw new Exception("설정 적용 확인 실패"); }
            catch { try { if (Profile() == profile) Put(block); } catch { } throw; }
            Ask(0x54, 0x81, 1); block = b; Settle.For(50);
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])block.Clone(); int at = 16 + b[1] * 4; if (w.DPI != now.DPI) { b[at] = b[at + 2] = (byte)w.DPI; b[at + 1] = b[at + 3] = (byte)(w.DPI >> 8); }
            if (w.Polling != now.Polling) b[7] = (byte)(Array.IndexOf(Rates, w.Polling) + 1); if (w.LOD != now.LOD) b[0] = (byte)(w.LOD == 1 ? b[0] | 2 : b[0] & ~2); if (!b.SequenceEqual(block)) Store(b);
        }
    }

    /// <summary>Simulated MM711 and MM712. Log holds what was sent, without the report number. Block holds the settings as the mouse stores them, Kept what survives power off.</summary>
    public class SimCoolerMaster : IFake
    {
        public int Pid = 0x0101, Rate = 1, Profile = 2, Hiccups; public byte Cell = 82, Plug, Filter = 4; public byte[] Clicks = Enumerable.Range(0, 60).Select(i => (byte)(90 + i)).ToArray(); public bool On = true, Deaf, Junk, Shy, Half; public byte[] Block, Kept; public List<string> Log = new List<string>();
        bool Old { get { return Pid == 0x0101; } } int Size { get { return Pid == 0x01B7 ? 33 : 65; } } int Page { get { return Size == 33 ? 19 : 61; } }
        public SimCoolerMaster(int pid)
        {
            Pid = pid; Clicks[8] = Clicks[12] = 8; Block = Enumerable.Range(0, Old ? 64 : 76).Select(i => (byte)(200 - i)).ToArray(); // odd values everywhere, so that a lost byte shows
            if (Old) { Block[4] = 1; Block[5] = 3; for (int i = 0; i < 7; i++) Block[6 + i] = Block[13 + i] = (byte)(4 * (i + 1) - 1); Block[28] = 0xA3; }
            else { Block[0] = 0x81; Block[1] = 1; Block[7] = 4; for (int i = 0; i < 7; i++) { int v = 400 * (i + 1); Block[16 + i * 4] = Block[18 + i * 4] = (byte)v; Block[17 + i * 4] = Block[19 + i * 4] = (byte)(v >> 8); } } Kept = (byte[])Block.Clone();
        }
        public Device Device { get { return new Device { Path = "sim-cooler", Name = "MM71", Vendor = 0x2516, Product = Pid, Page = Old ? 0xFF00 : 0xFF0A, Usage = 1, Input = Size, Output = Size }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimCoolerMaster s; bool greeted; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 8)); if (!s.On || m.Length != s.Size) return; if (s.Hiccups > 0) { s.Hiccups--; return; } var r = new byte[s.Size]; var n = new byte[s.Size]; n[1] = 0x47; n[2] = 0x81; if (!s.Old) { n[11] = s.Cell; n[12] = s.Plug; n[13] = (byte)(s.Pid == 0x01B7 ? 1 : 0); n[14] = (byte)s.Profile; if (m[1] == 0x46) { if (m[2] == 0x81 && m[3] == 0) q.Enqueue(n); return; } } q.Enqueue(n);
                if (s.Old)
                {
                    if (m[1] == 0x41) { greeted = true; q.Enqueue((byte[])m.Clone()); return; } if (s.Shy && !greeted) return; bool set = m[1] == 0x51; r[1] = m[1]; r[2] = m[2];
                    if (m[2] == 0x40) { if (set && !s.Deaf) Array.Copy(m, 5, s.Block, 4, 60); Array.Copy(s.Block, 4, r, 5, 60); if (s.Junk) r[5] = 9; } else if (m[2] == 0xF0) { if (set) s.Rate = m[5]; r[5] = (byte)s.Rate; } else if (m[2] == 0x10) { if (set && !s.Deaf) Array.Copy(m, 5, s.Clicks, 0, 60); s.Clicks.CopyTo(r, 5); } else return; q.Enqueue(r); return;
                }
                r[1] = (byte)(m[1] + 1); r[2] = m[2]; r[3] = m[3]; int pages = (76 + s.Page - 1) / s.Page;
                if (m[1] == 0x44 && m[3] == 2) r[4] = (byte)s.Profile; else if (m[1] == 0x5C && m[3] < 3) { if (m[3] == 2 && !s.Deaf) s.Filter = m[4]; r[4] = s.Filter; } else if (m[1] == 0x54) s.Kept = (byte[])s.Block.Clone();
                else if (m[1] == 0x4A && m[3] == 1) { int i = m[4]; r[2] = (byte)(i == 0 ? 0x80 | pages : i); s.Block.Skip(i * s.Page).Take(s.Page).ToArray().CopyTo(r, 4); if (s.Junk && i == 0) r[5] = 9; }
                else if (m[1] == 0x4A && m[3] == 2) { int i = m[2] >= 0x80 ? 0 : m[2]; if (!s.Deaf && !(s.Half && i == 1)) Array.Copy(m, 4, s.Block, i * s.Page, Math.Min(s.Page, 76 - i * s.Page)); } else return; q.Enqueue(r);
            }
        }
    }
}
