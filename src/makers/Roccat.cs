using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// ROCCAT Kone Pro Air (64-byte messages) and Kone XP (feature reports). Both keep five profiles; only the one in use is read and changed.
    /// The Kone XP has a report (09) whose sending resets the mouse, so nothing but reports 04 and 06 can leave this file.
    /// </summary>
    public static class RoccatMakers
    {
        public const string Url = "https://www.turtlebeach.com/";
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x1E7D && (d.Product == 0x2C8E && d.Page == 0xFF00 || d.Product == 0x2C92 && d.Page == 0xFF13) && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => d.Product == 0x2C8E, Open = (b, d) => new RoccatAir(b, d) },
            new Maker { Owns = d => d.Vendor == 0x1E7D && d.Product == 0x2C8B && d.Page == 0xFF01 && d.Usage == 1 && d.Feature >= 174, Air = d => false, Open = (b, d) => new RoccatXp(b, d) },
        };
    }

    public class RoccatAir : MakerMouse
    {
        public RoccatAir(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "ROCCAT Kone Pro Air"; } } protected override string Url { get { return RoccatMakers.Url; } }
        /// <summary>90 reads, 10 changes; then command, length, 0 and the data. Instead of data the answer can be EC AC (done) or EC FA with a reason, where 0D is a sleeping mouse. Requests may get lost, and all of them can be repeated.</summary>
        byte[] Ask(byte op, byte command, params byte[] v)
        {
            if (!(op == 0x90 && (command == 0 || command == 0x11 || command == 0x0A && v.Length == 0) || op == 0x10 && (command == 0x11 && v.Length == 6 || command == 0x50 && v.Length == 20))) throw new Exception("Command not allowed");
            var q = new byte[65]; q[1] = op; q[2] = command; q[3] = (byte)v.Length; v.CopyTo(q, 5); bool greet = op == 0x90 && command == 0 && v.Length == 0, info = command == 0 && !greet;
            for (int i = 0; i < tries; i++)
            {
                if (i > 0) Drain(); pipe.Write(q); byte[] r; try { r = Wait(500, x => x[1] == op && x[2] == command && !(info && Status(x) == 3)); } catch { continue; } if (op == 0x10) Settle.For(40);
                int s = Status(r); if (greet) return r; if (s == 0x0D || info && r[3] == 0x39) throw new Exception("마우스 응답 없음"); if (s > 0 || op == 0x10 && s != 0) throw new Refused(); return r;
            }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>0 done, above 0 the reason of a refusal, -1 when it is no such answer.</summary>
        static int Status(byte[] r) { return r[3] != 3 || r[4] != 0 || r[5] != 0xEC ? -1 : r[6] == 0xAC ? 0 : r[6] == 0xFA ? Math.Max(1, (int)r[7]) : -1; }
        void Drain() { try { for (int i = 0; i < 100; i++) pipe.Read(dev.Input, 20); } catch { } }
        static readonly int[] Rates = { 1000, 500, 250, 125 }; byte[] block; bool met; int tries = 3;
        /// <summary>The settings of the profile in use: 19 bytes in a row and the last one, debounce, further on.</summary>
        byte[] Block() { var r = Ask(0x90, 0, 0x18, 0x25, 0x51, 0x32); if (r[3] != 0x26 || r[4] != 0) throw new Refused(); return r.Skip(11).Take(19).Concat(new[] { r[42] }).ToArray(); }
        protected override MouseProfile Values()
        {
            if (!met) { try { Ask(0x90, 0); } catch { } met = true; } // the mouse refuses a bare request, which marks the start of the conversation
            block = Block(); int s = block[3]; if (block[0] < 1 || block[0] > 5 || block[1] > 3 || s > 4) throw new Refused(); X = Y = (block[4 + s * 2] | block[5 + s * 2] << 8) * 50; if (X < 50 || X > 19000) throw new Refused();
            bool high = block[14] == 6 || block[14] == 7; // 8 is the owner's own calibration: not offered, so that it stays
            var p = new MouseProfile { DPI = X, Polling = Rates[block[1]], LOD = high ? block[14] - 6 : 0 }; Describe("roccat-" + dev.Product.ToString("x4"), false, Steps(50, 19000, 50), Rates, p.Polling, high ? new[] { "Low", "High" } : null);
            Offer("snap", block[2], Extra.OffOn, v => { var b = (byte[])block.Clone(); b[2] = (byte)v; Store(b); }); Offer("debounce", block[19], Extra.Range(0, 10), v => { var b = (byte[])block.Clone(); b[19] = (byte)v; Store(b); }); return p; // of the profile in use, like everything else here
        }
        public override Power Battery()
        {
            tries = 1; try { var r = Ask(0x90, 0x0A); if (r[3] != 4 || r[4] != 0) return null; return Power.Of(r[11], r[7] < 2 ? r[7] == 1 : (bool?)null); } finally { tries = 3; }
        }
        /// <summary>The mouse expects the profile's entry in the profile table first, sent back as it is, then the block. It is stored at once.</summary>
        void Put(byte[] entry, byte[] b) { b = (byte[])b.Clone(); b[16] &= 0x7F; Ask(0x10, 0x11, new[] { b[0] }.Concat(entry).ToArray()); Ask(0x10, 0x50, b); }
        static bool Alike(byte[] a, byte[] b) { return a.Where((v, i) => (i == 16 ? (v ^ b[i]) & 0x7F : v ^ b[i]) != 0).Count() == 0; }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])block.Clone(); int at = 4 + b[3] * 2, v = w.DPI / 50; if (w.DPI != now.DPI) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); } if (w.Polling != now.Polling) b[1] = (byte)Array.IndexOf(Rates, w.Polling); if (Info.Lods != null && w.LOD != now.LOD) b[14] = (byte)(w.LOD + 6); if (!b.SequenceEqual(block)) Store(b);
        }
        void Store(byte[] b)
        {
            var old = block; var t = Ask(0x90, 0x11); if (t[3] != 25 || t[4] != 0) throw new Refused(); var entry = t.Skip(5 + (b[0] - 1) * 5).Take(5).ToArray(); if (entry[0] == 0) throw new Refused();
            Put(entry, b); if (!Alike(Block(), b)) { Put(entry, old); throw new Exception("설정 적용 확인 실패"); } block = b;
        }
    }

    public class RoccatXp : MakerMouse
    {
        public RoccatXp(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return "ROCCAT Kone XP"; } } protected override string Url { get { return RoccatMakers.Url; } }
        /// <summary>Sends report 4 (which record to read next) or 6 (the settings) and waits until report 4 says done.</summary>
        void Send(params byte[] c)
        {
            if (!(c[0] == 4 && c.Length == 4 && c[1] < 5 && c[2] == 0x80 || c[0] == 6 && c.Length == 174 && c[1] == 174 && Sum(c) == (c[172] | c[173] << 8))) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; c.CopyTo(q, 0); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
            for (int i = 0; i < 20; i++) { Settle.For(150); int s = Get(4, 4)[1]; if (s == 1) return; if (s == 2) throw new Refused(); } throw new Exception("마우스 응답 없음");
        }
        /// <summary>Windows reads every report into a buffer as long as the largest. The mouse then puts the low byte of that length where its own belongs.</summary>
        byte[] Get(byte id, int size) { var b = new byte[dev.Feature]; b[0] = id; if (!pipe.GetFeature(b)) throw new Exception("마우스 응답 없음"); if (b[0] != id) throw new Refused(); if (id != 4) { if (b[1] != size && b[1] != (byte)dev.Feature) throw new Refused(); b[1] = (byte)size; } return b.Take(size).ToArray(); }
        static int Sum(byte[] b) { return b.Take(172).Sum(x => x) & 0xFFFF; }
        int Profile() { int n = Get(5, 4)[2]; if (n > 4) throw new Refused(); return n; }
        byte[] Block(int profile) { Send(4, (byte)profile, 0x80, 0); var b = Get(6, 174); if (b[2] != profile || Sum(b) != (b[172] | b[173] << 8)) throw new Refused(); return b; }
        static readonly int[] Rates = { 125, 250, 500, 1000 }; byte[] block;
        protected override MouseProfile Values()
        {
            block = Block(Profile()); int s = block[6]; if (s > 4 || block[0x1D] > 3) throw new Refused(); X = Y = (block[7 + s * 2] | block[8 + s * 2] << 8) * 50; if (X < 50 || X > 19000) throw new Refused(); // the maker's program leaves an old Y behind, so Y says nothing
            var p = new MouseProfile { DPI = X, Polling = Rates[block[0x1D]] }; Describe("roccat-2c8b", false, Steps(50, 19000, 50), Rates, p.Polling); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])block.Clone(); var old = block; int s = b[6] * 2, v = w.DPI / 50; if (w.DPI != now.DPI) { b[7 + s] = b[0x11 + s] = (byte)v; b[8 + s] = b[0x12 + s] = (byte)(v >> 8); } if (w.Polling != now.Polling) b[0x1D] = (byte)Array.IndexOf(Rates, w.Polling);
            int sum = Sum(b); b[172] = (byte)sum; b[173] = (byte)(sum >> 8); if (Profile() != b[2]) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
            Send(b); if (!Block(b[2]).SequenceEqual(b)) { Send(old); throw new Exception("설정 적용 확인 실패"); }
        }
    }

    /// <summary>Simulated Kone Pro Air and Kone XP. Block holds the settings of the profile in use as the mouse stores them; Log what was sent, for the Air without the report number.</summary>
    public class SimRoccat : IFake
    {
        public int Pid = 0x2C8E, Profile = 2, Lost, Cell = 73, Plug; public bool On = true, Deaf, Junk, Half; public byte[] Block, Table = Enumerable.Range(1, 25).Select(i => (byte)i).ToArray(); public List<string> Log = new List<string>(); public const int Largest = 1043;
        bool Xp { get { return Pid == 0x2C8B; } }
        public SimRoccat(int pid)
        {
            Pid = pid; int[] d = { 8, 16, 32, 64, 128 }; // 400 to 6400 in steps of 50
            if (Xp) { Block = Enumerable.Range(0, 174).Select(i => (byte)(i * 7)).ToArray(); Block[0] = 6; Block[1] = 174; Block[2] = 2; Block[5] = 31; Block[6] = 1; Block[0x1D] = 3; for (int i = 0; i < 5; i++) { Block[7 + i * 2] = Block[0x11 + i * 2] = (byte)d[i]; Block[8 + i * 2] = Block[0x12 + i * 2] = 0; } Seal(); }
            else { Block = new byte[] { 2, 0, 1, 1, 8, 0, 16, 0, 32, 0, 64, 0, 128, 0, 6, 21, 0x85, 99, 98, 4 }; }
        }
        public void Seal() { int n = Block.Take(172).Sum(x => x); Block[172] = (byte)n; Block[173] = (byte)(n >> 8); }
        public Device Device { get { return Xp ? new Device { Path = "sim-roccat", Name = "Kone XP", Vendor = 0x1E7D, Product = Pid, Page = 0xFF01, Usage = 1, Feature = Largest } : new Device { Path = "sim-roccat", Name = "Kone Pro Air", Vendor = 0x1E7D, Product = Pid, Page = Pid == 0x2C8E ? 0xFF00 : 0xFF13, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimRoccat s; int ack, chosen = -1; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 32)); if (!s.On || m.Length != Largest) return false; ack = 1; if (m[0] == 4) { chosen = m[1]; ack = 3; return true; }
                if (m[0] != 6 || m[1] != 174 || (m.Take(172).Sum(x => x) & 0xFFFF) != (m[172] | m[173] << 8)) { ack = 2; return true; } if (!s.Deaf) s.Block = m.Take(174).ToArray(); return true;
            }
            public bool GetFeature(byte[] b)
            {
                if (!s.On || b.Length != Largest) return false; for (int i = 1; i < b.Length; i++) b[i] = 0xEE; if (b[0] == 4) { b[1] = (byte)ack; b[2] = b[3] = 0; if (ack == 3) ack = 1; return true; }
                if (b[0] == 5) { b[2] = (byte)s.Profile; b[3] = 0; } else if (b[0] == 6 && chosen == s.Block[2]) { s.Block.CopyTo(b, 0); if (s.Junk) b[60]++; } else return false; b[1] = Largest & 255; return true;
            }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 24)); if (m.Length != 65 || s.Lost > 0 && s.Lost-- > 0) return; var r = new byte[65]; q.Enqueue(new byte[65]); r[1] = m[1]; r[2] = m[2]; r[3] = 3; r[5] = 0xEC; r[6] = 0xAC;
                if (m[1] == 0x90 && m[2] == 0 && m[3] == 0) { r[6] = 0xFA; r[7] = 3; }
                else if (!s.On) { if (s.Pid != 0x2C8E) return; if (m[1] == 0x90 && m[2] == 0) { r = new byte[65]; r[1] = 0x90; r[3] = 0x39; } else { r[6] = 0xFA; r[7] = 0x0D; } }
                else if (m[1] == 0x90 && m[2] == 0 && m[5] == 0x18 && m[6] == 0x25 && m[7] == 0x51 && m[8] == 0x32) { r[3] = 0x26; r[5] = r[6] = 0; s.Block.Take(19).ToArray().CopyTo(r, 11); r[42] = s.Block[19]; if (s.Junk) r[14] = 9; }
                else if (m[1] == 0x90 && m[2] == 0x0A) { r[3] = 4; r[5] = (byte)(s.Pid == 0x2C92 ? 1 : 0); r[6] = 0; r[7] = (byte)s.Plug; r[11] = (byte)s.Cell; } else if (m[1] == 0x90 && m[2] == 0x11) { r[3] = 25; s.Table.CopyTo(r, 5); } else if (m[1] == 0x10 && m[2] == 0x11 && m[3] == 6) { if (!s.Deaf) Array.Copy(m, 6, s.Table, (m[5] - 1) * 5, 5); }
                else if (m[1] == 0x10 && m[2] == 0x50 && m[3] == 20 && m[4] == 0) { if (!s.Deaf) { s.Block = m.Skip(5).Take(20).ToArray(); if (s.Half) { s.Block[19]++; s.Half = false; } } } else { r[6] = 0xFA; r[7] = 1; } q.Enqueue(r);
            }
        }
    }
}
