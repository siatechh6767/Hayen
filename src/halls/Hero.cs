using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>AULA's magnetic keyboards: the HERO line (cable, and the receiver of the HERO 68 XS) and the MINI60 HE MAX, which speaks another language.</summary>
    public static class HeroHalls
    {
        const string Url = "https://hero.aulastar.com/";
        public static readonly Hall[] List =
        {
            new Hall { Url = Url, Owns = d => d.Vendor == 0x372E && d.Page == 0xFF60 && d.Usage == 0x61 && ((d.Product == 0x103E || d.Product == 0x10B0) && d.Input == 64 && d.Output == 64 || d.Product == HeroKeys.Receiver && d.Input == 20 && d.Output == 20), Layout = HeroKeys.Layout, Board = HeroKeys.Board },
            new Hall { Url = "https://www.aulastar.com/", Owns = d => d.Vendor == 0x0C45 && (d.Product == 0x80A1 && d.Page == 0xFF68 && d.Usage == 0x61 && d.Input == 65 && d.Output == 65 || d.Product == AulaMiniKeys.Receiver && d.Page == 0xFF80 && d.Usage == 1 && d.Input == 33 && d.Output == 33), Layout = AulaMiniKeys.Layout, Board = AulaMiniKeys.Board },
        };
    }

    /// <summary>
    /// Messages of 63 bytes behind report id 9: command (reading adds 80), part, kind, pages, page, length, 56 bytes of data, checksum. Keys have fixed numbers that all models share, and every key record starts with its number.
    /// The receiver carries the same messages in small numbered pieces, each confirmed by the other side. Reset, calibration, profile, macro and firmware commands are not implemented on purpose.
    /// </summary>
    public class HeroKeys : Magnet
    {
        public const int Receiver = 0x106C;
        class Kind { public string Name; public int Size; public bool Air; }
        /// <summary>The number the keyboard gives for its model. Size 0: known, but its key numbers are not documented clearly enough.</summary>
        static Kind Of(long id)
        {
            switch (id)
            {
                case 0x120000000010: return new Kind { Name = "HERO 68 XS", Size = 68, Air = true };
                case 0x110000000003: return new Kind { Name = "HERO 68 HE", Size = 68 }; case 0x110000000014: return new Kind { Name = "HERO 68 AIR", Size = 68 }; case 0x110000000015: return new Kind { Name = "WIN68HE Ultra", Size = 68 };
                case 0x11000000000F: return new Kind { Name = "HERO 68 MINI", Size = 68 }; case 0x11000000001A: return new Kind { Name = "HERO 68 HE NEO", Size = 68 }; case 0x120000000001: case 0x140000000003: return new Kind { Name = "HERO 68 HE Wireless", Size = 68 };
                case 0x110000000005: return new Kind { Name = "HERO 84 HE", Size = 84 }; case 0x110000000016: return new Kind { Name = "HERO 87 HE", Size = 87 }; case 0x110000000012: return new Kind { Name = "HERO 99", Size = 99 }; case 0x11000000003F: return new Kind { Name = "HERO 99 HE", Size = 99 };
                case 0x110000000018: case 0x140000000001: return new Kind { Name = "HERO 100", Size = 100 }; case 0x110000000028: return new Kind { Name = "HERO 68 HE JIS" }; case 0x110000000035: return new Kind { Name = "HERO 84 HE JIS" };
            }
            return null;
        }
        // what the keys numbered 1 to 104 type
        internal static readonly int[] Types = "41 58 59 60 61 62 63 64 65 66 67 68 69 53 30 31 32 33 34 35 36 37 38 39 45 46 42 43 20 26 8 21 23 28 24 12 18 19 47 48 49 57 4 22 7 9 10 11 13 14 15 51 52 40 225 29 27 6 25 5 17 16 54 55 56 229 224 227 226 44 230 0 228 82 81 80 79 83 84 85 86 87 88 99 98 89 90 91 92 93 94 95 96 97 70 71 72 73 76 74 77 75 78 101".Split(' ').Select(int.Parse).ToArray();
        static IEnumerable<int> Numbers(int size)
        {
            Func<int, int, IEnumerable<int>> r = (a, b) => Enumerable.Range(a, b - a + 1); if (size == 87) return r(1, 77).Concat(r(95, 104));
            var l = new[] { 1 }.Concat(r(15, 77)).Concat(new[] { 98, 99, 102, 103 }); if (size > 68) l = l.Concat(r(2, 14)).Concat(new[] { 95, 100, 101 }); if (size > 84) l = l.Concat(r(78, 94)).Concat(new[] { 96 }); if (size > 99) l = l.Concat(new[] { 97, 104 }); return l;
        }

        // ---- transport ----
        /// <summary>One conversation, over the cable or through the receiver.</summary>
        class Line : IDisposable
        {
            readonly IPipe p; readonly Device d; readonly bool air; int seq = 1, next, total; List<byte> part = new List<byte>(); readonly Queue<byte[]> got = new Queue<byte[]>();
            public Line(IBus bus, Device d) { this.d = d; air = d.Product == Receiver; p = bus.Open(d, true); }
            public void Dispose() { p.Dispose(); }
            static bool Allowed(byte[] b)
            {
                switch (b[0]) { case 0x82: return b[1] == 1 || b[1] == 4 || b[1] == 6 || b[1] == 8; case 0x84: case 0x04: return b[1] == 1 || b[1] == 6 || b[1] == 0x17; case 0x12: return b[2] == 0 || b[2] == 4; case 0x83: case 0x03: return b[1] == 0; }
                return Array.IndexOf(new byte[] { 0x92, 0x93, 0x95, 0x96, 0x99, 0x13, 0x16, 0x19 }, b[0]) >= 0;
            }
            static byte Check(byte[] b) { int s = 9; for (int i = 0; i < 62; i++) s += b[i]; return (byte)(255 - (s & 255)); }
            /// <summary>Asks and returns the whole answer, data from place 6. Unanswered messages are sent again, twice at most; all of them may safely arrive more than once.</summary>
            public byte[] Ask(byte cmd, byte what, byte kind, byte[] data, Func<byte[], bool> mine = null)
            {
                var b = new byte[63]; b[0] = cmd; b[1] = what; b[2] = kind; b[3] = 1; b[5] = (byte)data.Length; data.CopyTo(b, 6); b[62] = Check(b); if (!Allowed(b)) throw new Exception("Command not allowed");
                Func<byte[], bool> fits = r => r.Length == 63 && r[0] == cmd && r[1] == what && r[3] == 1 && r[4] == 0 && r[62] == Check(r) && (mine == null || mine(r));
                for (int go = 0; ; go++)
                    try
                    {
                        if (!air) { p.Write(new byte[] { 9 }.Concat(b).ToArray()); return Hall.Wait(p, d.Input, 1000, r => r[0] == 9 && fits(r.Skip(1).ToArray())).Skip(1).ToArray(); }
                        got.Clear(); Send(new byte[] { 9 }.Concat(b).ToArray()); byte[] hit = null; Func<bool> any = () => { while (hit == null && got.Count > 0) { var r = got.Dequeue(); if (fits(r)) hit = r; } return hit != null; };
                        if (!any()) Hall.Wait(p, d.Input, 1000, r => { Feed(r, 0, 0); return any(); }); return hit;
                    }
                    catch { if (go == 2) throw; Settle.For(100); }
            }
            // receiver: 66, then three bytes whose top bits are the piece's running number (0-7) and whose rest is count, index and length, up to 14 bytes, sum
            static byte[] Piece(int seq, int total, int index, byte[] data)
            {
                var r = new byte[20]; r[0] = 9; r[1] = 0x66; r[2] = (byte)((seq >> 2 & 1) << 7 | total); r[3] = (byte)((seq >> 1 & 1) << 7 | index); r[4] = (byte)((seq & 1) << 7 | data.Length); data.CopyTo(r, 5); int s = 0; for (int i = 1; i < 5 + data.Length; i++) s += r[i]; r[5 + data.Length] = (byte)s; return r;
            }
            void Send(byte[] m)
            {
                int count = (m.Length + 13) / 14;
                for (int i = 1; i <= count; i++)
                {
                    int n = seq, k = i; seq = seq + 1 & 7; var r = Piece(n, count, i, m.Skip((i - 1) * 14).Take(14).ToArray());
                    for (int go = 0; ; go++) { p.Write(r); try { Hall.Wait(p, d.Input, 100, x => Feed(x, n << 8 | count, k)); break; } catch { if (go == 9) throw; } }
                }
            }
            /// <summary>Takes in one report: collects and confirms pieces of answers. True when it confirms the piece asked about.</summary>
            bool Feed(byte[] r, int sent, int index)
            {
                if (r[0] != 9 || r[1] != 0x66) return false; int n = (r[2] >> 7) << 2 | (r[3] >> 7) << 1 | r[4] >> 7, count = r[2] & 127, i = r[3] & 127, len = r[4] & 127; if (len > 14 || count < 1 || i < 1 || i > count) return false;
                int s = 0; for (int x = 1; x < 5 + len; x++) s += r[x]; if (r[5 + len] != (byte)s) return false; if (len == 0) return sent == (n << 8 | count) && index == i;
                p.Write(Piece(n, count, i, new byte[0])); if (i == next - 1 && count == total) return false; // sent twice because our confirmation was lost
                if (i == 1) { part.Clear(); total = count; } else if (i != next || count != total) { next = 0; return false; }
                part.AddRange(r.Skip(5).Take(len)); next = i + 1; if (i == count) { got.Enqueue(part.ToArray()); next = 0; } return false;
            }
        }
        static byte[] Key(int k) { return new[] { (byte)(k >> 8), (byte)k }; }
        static int U16(byte[] b, int i) { return b[i] << 8 | b[i + 1]; }
        static void U16(byte[] b, int i, int v) { b[i] = (byte)(v >> 8); b[i + 1] = (byte)v; }
        /// <summary>The records of these keys: width bytes each, starting with the key's number.</summary>
        static Dictionary<int, byte[]> Rows(Line p, byte cmd, int width, IEnumerable<int> keys)
        {
            var o = new Dictionary<int, byte[]>(); var all = keys.ToArray(); int per = width == 8 ? 6 : width == 6 ? 9 : width == 5 ? 11 : 18;
            for (int at = 0; at < all.Length; at += per)
            {
                var l = all.Skip(at).Take(per).ToArray(); var r = p.Ask(cmd, 0, 0, l.SelectMany(Key).ToArray(), x => Enumerable.Range(0, l.Length).All(i => U16(x, 6 + i * width) == l[i])); for (int i = 0; i < l.Length; i++) o[l[i]] = r.Skip(6 + i * width).Take(width).ToArray();
            }
            return o;
        }

        // ---- who it is ----
        static long Id(Line p) { var r = p.Ask(0x82, 1, 0, new byte[6]); long v = 0; for (int i = 6; i < 12; i++) v = v << 8 | r[i]; return v; }
        static Kind Who(Line p, Device d, out long id)
        {
            id = Id(p); var k = Of(id); if (k == null) throw new Hall.Elsewhere("AULA HERO"); if (k.Size == 0 || d.Product == Receiver && !k.Air) throw new Hall.Elsewhere("AULA " + k.Name); return k; // the receiver is shared with other products and only proven with one
        }
        void Same(Line p) { if (Id(p) != id) throw Hall.Odd(); }
        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = new Line(bus, d))
            {
                long id; var k = Who(p, d, out id); var t = Rows(p, 0x93, 5, Numbers(k.Size)); var use = t.Where(x => U16(x.Value, 2) != 0).ToDictionary(x => x.Key, x => x.Key == 72 ? Codes.Fn : Types[x.Key - 1]); // a key that is not there has no press point
                if (use.Count < Math.Min(k.Size, 97)) throw Hall.Odd(); var f = Definition.Standard("AULA " + k.Name, d, 128, use); f.Model = id.ToString("x"); return f; // never Safe: see Board
            }
        }

        // ---- board ----
        static readonly int[] Hz = { 1000, 500, 250, 125, 8000, 4000, 2000 }; // in the order of the keyboard's numbers
        long id; int[] ids; int unit;
        /// <summary>Distances are counted in a unit the keyboard names, as the maker's page does it. A second source reads them as plain micrometres, so changes always need the owner's word first.</summary>
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = new Line(bus, d))
            {
                long id; Who(p, d, out id); int fine = p.Ask(0x82, 6, 0, new byte[0])[6], unit = p.Ask(0x82, 8, 0, new byte[0])[6]; if (unit == 0) unit = fine == 0 ? 10 : fine; if (unit != 1 && unit != 2 && unit != 5 && unit != 10) throw Hall.Odd();
                var m = new HeroKeys { id = id, unit = unit, ids = f.Keys.Select(Magnet.Id).ToArray(), Step = 10, RtStep = 10, MinAct = 100, MinRt = fine > 10 && fine <= 100 ? fine : 10, MaxDead = 500, HasTop = true, HasBottom = true, MaxPairs = 0 };
                m.MaxAct = m.MaxRt = Rows(p, 0x95, 3, m.ids).Values.Min(x => Travel(x[2])); try { if ((p.Ask(0x82, 4, 0, new byte[0])[7] & 8) != 0) { m.Advanced(p); m.MaxPairs = 20; m.Modes = new[] { Last, Neutral, First, Second }; m.Raw = new[] { 1, 0, 3, 4 }; } } catch { }
                var b = new Board { Mag = m, State = m.Read(p) }; if (b.State.Tunes.Any(t => t.Act < 50 || t.Act > 4500)) throw Hall.Odd(); // the unit cannot be right
                try { int r = p.Ask(0x84, 0x17, 0, new byte[1])[6]; if (r < 7) { b.Rate = Hz[r]; b.Rates = new[] { b.Rate, 1000, 2000, 4000, 8000 }.Distinct().OrderBy(x => x).ToArray(); b.SetRate = SetHz; } } catch { }
                foreach (var z in new[] { new Glow(false), new Glow(true) }) try { var l = z.Read(p); b.Zones.Add(z); b.Lights.Add(l); } catch { }
                b.Keys = new HeroMap { Who = m }; return b;
            }
        }
        /// <summary>How far a switch of this type goes down.</summary>
        static int Travel(int type) { return type == 25 ? 2800 : type == 28 || type == 32 || type == 40 ? 3000 : type == 27 || type == 60 || type == 63 ? 3300 : 3400; }
        static void SetHz(IBus bus, Device d, int hz)
        {
            int n = Array.IndexOf(Hz, hz); if (n < 0) throw new Exception("폴링레이트 미확인"); using (var p = new Line(bus, d)) { long id; Who(p, d, out id); Set(p, 0x17, new[] { p.Ask(0x84, 0x17, 0, new byte[1])[6] }, new[] { (byte)n }, r => r[0] == n); }
        }
        /// <summary>Writes one setting and reads it back. If it was not taken, the old value goes in again.</summary>
        static void Set(Line p, byte what, byte[] was, byte[] want, Func<byte[], bool> taken)
        {
            if (was.SequenceEqual(want)) return; try { p.Ask(0x04, what, 0, want); Settle.For(50); if (!taken(p.Ask(0x84, what, 0, new byte[0]).Skip(6).ToArray())) throw new Exception("설정 적용 확인 실패"); } catch { try { p.Ask(0x04, what, 0, was); } catch { } throw; }
        }

        // ---- switches: three records a key ----
        // 93: number, press point, mark. 99: number, rapid trigger on, press again, release, mark. 96: number, top, bottom, mark, dead zones on. The mark says whether the maker's page counts the key to its common group; it stays as it is.
        public override MagState Read(IBus bus, Device d) { using (var p = new Line(bus, d)) { Same(p); return Read(p); } }
        MagState Read(Line p)
        {
            var a = Rows(p, 0x93, 5, ids); var r = Rows(p, 0x99, 8, ids); var z = Rows(p, 0x96, 8, ids); var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++)
            {
                int k = ids[n], act = U16(a[k], 2) * unit; bool on = r[k][2] != 0, dead = z[k][7] != 0; Func<int, int> um = v => v == 0 && !on ? 100 : v * unit; // unused distances are 0: offer the usual 0.1 mm
                s.Tunes[n] = new Tune { Act = act, Rel = act, Rapid = on, Down = um(U16(r[k], 3)), Up = um(U16(r[k], 5)), Top = dead ? U16(z[k], 2) * unit : 0, Bottom = dead ? U16(z[k], 4) * unit : 0 };
            }
            if (MaxPairs > 0) s.Pairs = Pairs(p, Advanced(p)); return s;
        }
        /// <summary>Sends records and reads them back. The mark at the given place is not compared.</summary>
        static void Put(Line p, byte cmd, int mark, Dictionary<int, byte[]> rows)
        {
            if (rows.Count == 0) return; int width = rows.First().Value.Length, per = width == 5 ? 11 : 6; var l = rows.Values.ToArray();
            for (int at = 0; at < l.Length; at += per) p.Ask(cmd, 0, 0, l.Skip(at).Take(per).SelectMany(x => x).ToArray()); Settle.For(50);
            foreach (var x in Rows(p, (byte)(cmd | 0x80), width, rows.Keys)) for (int i = 0; i < width; i++) if (i != mark && x.Value[i] != rows[x.Key][i]) throw new Exception("설정 적용 확인 실패");
        }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = new Line(bus, d))
            {
                Same(p); var undo = new List<Action>(); var all = Enumerable.Range(0, ids.Length).ToArray();
                Action<byte, int, int, Func<Tune, Tune, bool>, Action<byte[], Tune, Tune>> table = (cmd, width, mark, differs, change) =>
                {
                    var keys = all.Where(n => differs(want.Tunes[n], now.Tunes[n])).ToArray(); if (keys.Length == 0) return; var was = Rows(p, (byte)(cmd | 0x80), width, keys.Select(n => ids[n])); var next = was.ToDictionary(x => x.Key, x => (byte[])x.Value.Clone());
                    foreach (int n in keys) change(next[ids[n]], want.Tunes[n], now.Tunes[n]); undo.Add(() => Put(p, cmd, mark, was)); Put(p, cmd, mark, next);
                };
                try
                {
                    table(0x13, 5, 4, (v, o) => v.Act != o.Act, (b, v, o) => U16(b, 2, v.Act / unit));
                    table(0x19, 8, 7, (v, o) => v.Rapid != o.Rapid || v.Down != o.Down || v.Up != o.Up, (b, v, o) => { if (v.Rapid != o.Rapid) b[2] = (byte)(v.Rapid ? 1 : 0); if (v.Down != o.Down || U16(b, 3) == 0) U16(b, 3, v.Down / unit); if (v.Up != o.Up || U16(b, 5) == 0) U16(b, 5, v.Up / unit); });
                    table(0x16, 8, 6, (v, o) => v.Top != o.Top || v.Bottom != o.Bottom, (b, v, o) => { bool on = v.Top + v.Bottom > 0; if (on && (b[7] == 0 || v.Top != o.Top)) U16(b, 2, v.Top / unit); if (on && (b[7] == 0 || v.Bottom != o.Bottom)) U16(b, 4, v.Bottom / unit); b[7] = (byte)(on ? 1 : 0); }); // switched off, the distances stay stored
                    if (want.SamePairs(now)) return; if (MaxPairs == 0) throw new Exception("Command not allowed"); var special = Advanced(p); var there = Pairs(p, special);
                    foreach (var g in there.Where(g => !want.Pairs.Any(g.Same))) { var x = g; undo.Add(() => Join(p, x)); Part(p, x); special.Remove(x.A); special.Remove(x.B); }
                    foreach (var g in want.Pairs.Where(g => !there.Any(g.Same))) { var x = g; if (special.Contains(x.A) || special.Contains(x.B)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); undo.Add(() => Part(p, x)); Join(p, x); }
                }
                catch { Settle.For(200); undo.Reverse(); foreach (var u in undo) try { u(); } catch { } throw; }
            }
        }

        // ---- SOCD: one of the special jobs a key can have (kind 4) ----
        /// <summary>The keys that have a special job.</summary>
        List<int> Advanced(Line p)
        {
            var r = p.Ask(0x92, 0, 0, new byte[0]); var l = Enumerable.Range(0, 28).Select(i => U16(r, 6 + i * 2)).TakeWhile(k => k != 0).ToList(); return l.Count < 28 ? l : ids.Where(k => Job(p, k)[2] != 0).ToList(); // a full list may be cut off
        }
        static byte[] Job(Line p, int k) { return p.Ask(0x92, 0, 0, Key(k), r => r[2] == 4 ? r[6] < 28 && Enumerable.Range(0, r[6]).Any(i => U16(r, 7 + i * 2) == k) : U16(r, 6) == k); }
        List<Pair> Pairs(Line p, List<int> special)
        {
            var l = new List<Pair>(); foreach (int k in special) { if (l.Any(x => x.Uses(k))) continue; var r = Job(p, k); if (r[2] != 4 || r[6] != 2 || ModeOf(r[11]) < 0) continue; int a = U16(r, 7), b = U16(r, 9); if (a != b && ids.Contains(a) && ids.Contains(b)) l.Add(new Pair { A = a, B = b, Mode = ModeOf(r[11]) }); } return l;
        }
        void Join(Line p, Pair g)
        {
            var b = new byte[] { 2 }.Concat(Key(g.A)).Concat(Key(g.B)).Concat(new[] { (byte)Raw[g.Mode] }).ToArray(); p.Ask(0x12, 0, 4, b); Settle.For(50); foreach (int k in new[] { g.A, g.B }) { var r = Job(p, k); if (r[2] != 4 || !r.Skip(6).Take(6).SequenceEqual(b)) throw new Exception("설정 적용 확인 실패"); }
        }
        static void Part(Line p, Pair g) { foreach (int k in new[] { g.A, g.B }) p.Ask(0x12, 0, 0, Key(k)); Settle.For(50); foreach (int k in new[] { g.A, g.B }) if (Job(p, k)[2] != 0) throw new Exception("설정 적용 확인 실패"); }

        // ---- what the keys type: number, kind (0 keyboard, 13 Fn, others media, mouse, macro), modifier bits, second key, key ----
        /// <summary>The normal layer for Windows. The Fn layers are left out: the sources disagree about which of the two the Fn key opens.</summary>
        class HeroMap : KeyMap
        {
            public HeroKeys Who;
            static int Code(byte[] b)
            {
                if (b[2] == 13) return Codes.Fn; if (b[2] != 0 || b[4] != 0) return Codes.Other; if (b[3] == 0) return b[5] == 0 ? 0 : Typed(b[5]) ? b[5] : Codes.Other; int bit = Array.IndexOf(Bits, b[3]); return b[5] == 0 && bit >= 0 ? 224 + bit : Codes.Other;
            }
            public override int[] Read(IBus bus, Device d, int layer, int cols) { var o = new int[cols]; using (var p = new Line(bus, d)) { Who.Same(p); foreach (var x in Rows(p, 0x83, 6, Who.ids.Where(k => k < cols))) o[x.Key] = Code(x.Value); } return o; }
            public override int Get(IBus bus, Device d, int layer, int slot) { if (!Who.ids.Contains(slot)) throw new Exception("Invalid key"); using (var p = new Line(bus, d)) { Who.Same(p); return Code(Rows(p, 0x83, 6, new[] { slot })[slot]); } }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (!Typed(code)) throw new Exception("이 키보드에는 지정할 수 없는 키입니다.");
                using (var p = new Line(bus, d))
                {
                    Who.Same(p); if ((p.Ask(0x82, 4, 0, new byte[0])[7] & 0x7F) != 0 && Job(p, slot)[2] != 0) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); // special jobs are kept apart from the keymap
                    var was = Rows(p, 0x83, 6, new[] { slot }); var want = new Dictionary<int, byte[]> { { slot, Key(slot).Concat(code < 224 ? new byte[] { 0, 0, 0, (byte)code } : new byte[] { 0, Bits[code - 224], 0, 0 }).ToArray() } };
                    try { HeroKeys.Put(p, 0x03, -1, want); } catch { Settle.For(200); try { HeroKeys.Put(p, 0x03, -1, was); } catch { } throw; }
                }
            }
        }
        internal static readonly byte[] Bits = { 1, 2, 4, 8, 16, 32, 64, 128 }; // left Ctrl, Shift, Alt, Win, then the right ones
        /// <summary>Ordinary keys only. The keyboards use numbers in between for jobs of their own.</summary>
        internal static bool Typed(int code) { return code >= 4 && code <= 164 || code >= 224 && code <= 231; }

        // ---- lighting: effect, 7 for its own colours, red, green, blue, brightness, speed ----
        class Glow : Zone
        {
            readonly byte part;
            public Glow(bool side)
            {
                part = (byte)(side ? 6 : 1); HasMany = true; MaxBright = side ? 4 : 20; MaxSpeed = 4; if (side) Name = "Side Light";
                Effects = (side ? "꺼짐|흐름|네온|단색|숨쉬기|Marquee" : "꺼짐|단색|숨쉬기|네온|Reactive|비|Rainbow Wheel|Ripple|Stars|Snow|흐름|파도|Shadow|Sine Wave|스캔|Pinwheel|Waterfall|꽃|소용돌이|사용자 지정").Split('|'); Values = Enumerable.Range(0, Effects.Length).ToArray();
            }
            byte[] Get(Line p) { var r = p.Ask(0x84, part, 0, new byte[0]); if (r[5] < 7 || r[6] >= Effects.Length || r[11] > MaxBright || r[12] > MaxSpeed) throw Hall.Odd(); return r.Skip(6).Take(r[5] > 7 ? 8 : 7).ToArray(); } // some answer with an eighth byte, the direction
            public Light Read(Line p) { var g = Get(p); int h, s; Tint.Split(g[2], g[3], g[4], out h, out s); return new Light { Effect = g[0], Many = g[1] == 7, Hue = h, Sat = s, Bright = g[5], Speed = g[6] }; }
            public override Light Read(IBus bus, Device d) { using (var p = new Line(bus, d)) { long id; Who(p, d, out id); return Read(p); } }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                using (var p = new Line(bus, d))
                {
                    long id; Who(p, d, out id); var was = Get(p); var g = (byte[])was.Clone(); g[0] = (byte)w.Effect; if (w.Many != now.Many) g[1] = (byte)(w.Many ? 7 : 0); if (w.Hue != now.Hue || w.Sat != now.Sat) Tint.Mix(w.Hue, w.Sat).CopyTo(g, 2); g[5] = (byte)w.Bright; g[6] = (byte)w.Speed;
                    Set(p, part, was, g, r => r[0] == g[0] && r[5] == g[5]); // the keyboard adjusts the speed to the effect
                }
            }
        }
    }

    /// <summary>
    /// AULA MINI60 HE MAX by cable or receiver. A report is AA (answers 55), command, length, place low, place high, 0, last piece, 0, data. Tables are read (1x) and written (2x) whole.
    /// Calibration, reset, firmware, macro and live lighting commands are not implemented on purpose.
    /// </summary>
    public class AulaMiniKeys : Magnet
    {
        public const int Receiver = 0xFEFC;
        // slot : what the key types
        const string Places = "0:41 17:30 18:31 19:32 20:33 21:34 22:35 23:36 24:37 25:38 26:39 27:45 28:46 92:42 32:43 33:20 34:26 35:8 36:21 37:23 38:28 39:24 40:12 41:18 42:19 43:47 44:48 76:49 48:57 49:4 50:22 51:7 52:9 53:10 54:11 55:13 56:14 57:15 58:51 59:52 60:40 "
            + "64:225 65:29 66:27 67:6 68:25 69:5 70:17 71:16 72:54 73:55 74:56 75:229 80:224 81:227 82:226 83:44 84:230 85:Fn 86:101 87:228";
        static readonly Dictionary<int, int> Use = Places.Split(' ').Select(s => s.Split(':')).ToDictionary(s => int.Parse(s[0]), s => s[1] == "Fn" ? Codes.Fn : int.Parse(s[1]));

        // ---- transport ----
        static byte[] Block(IPipe p, Device d, byte cmd, int size, byte[] data)
        {
            if (Array.IndexOf(data == null ? new byte[] { 0x10, 0x11, 0x12, 0x13, 0x17 } : new byte[] { 0x21, 0x22, 0x23, 0x27 }, cmd) < 0) throw new Exception("Command not allowed"); bool air = d.Product == Receiver; int most = d.Output - 9; var o = new byte[size];
            for (int at = 0; at < size; at += most)
            {
                int n = Math.Min(most, size - at); var s = new byte[d.Output]; s[1] = 0xAA; s[2] = cmd; s[3] = (byte)n; s[4] = (byte)at; s[5] = (byte)(at >> 8); s[7] = (byte)(at + n == size ? 1 : 0); if (data != null) Array.Copy(data, at, s, 9, n); if (at > 0 && air) Settle.For(25);
                for (int go = 0; ; go++) { p.Write(s); try { var r = Hall.Wait(p, d.Input, 1200, x => x[0] == 0 && x[1] == 0x55 && x[2] == cmd && x[4] == s[4] && x[5] == s[5] && (data != null || x[3] >= n)); Array.Copy(r, 9, o, at, n); break; } catch { if (go == 2) throw; Settle.For(40); } }
            }
            Settle.For(air ? 180 : 20); return o;
        }
        static readonly Dictionary<byte, int> Sizes = new Dictionary<byte, int> { { 0x11, 56 }, { 0x12, 512 }, { 0x13, 16 }, { 0x17, 1024 } };
        static byte[] Get(IPipe p, Device d, byte cmd) { return Block(p, d, cmd, Sizes[cmd], null); }
        /// <summary>Writes a table and checks the changed bytes, or all of them. If one was not taken, the old table goes in again.</summary>
        static void Put(IPipe p, Device d, byte cmd, byte[] was, byte[] want, bool whole = false)
        {
            if (was.SequenceEqual(want)) return;
            try { Block(p, d, (byte)(cmd + 16), want.Length, want); var back = Get(p, d, cmd); for (int i = 0; i < want.Length; i++) if ((whole || want[i] != was[i]) && back[i] != want[i]) throw new Exception("설정 적용 확인 실패"); }
            catch { Settle.For(200); try { Block(p, d, (byte)(cmd + 16), was.Length, was); } catch { } throw; }
        }

        // ---- who it is ----
        /// <summary>True for the firmware on which changes were checked.</summary>
        static bool Check(IPipe p, Device d)
        {
            var r = Block(p, d, 0x10, 56, null); int product = r[6] | r[7] << 8; if ((r[4] | r[5] << 8) != d.Vendor || product != d.Product && !(d.Product == Receiver && product == 0x80A1)) throw Hall.Odd(); return r[9] == 1 && r[8] == 0x53 && d.Name.IndexOf("MINI60", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                bool safe = Check(p, d); var t = Get(p, d, 0x17); if (Use.Keys.Any(s => t[s * 8] == 0)) throw Hall.Odd(); // every key must have a switch, or this is another board on the same number
                var f = Definition.Standard("AULA MINI60 HE MAX", d, 128, Use); f.Safe = safe; return f;
            }
        }

        // ---- board ----
        static readonly int[] Hz = { 125, 250, 500, 1000, 2000, 4000, 8000 };
        int[] ids; readonly Dictionary<int, int[]> kept = new Dictionary<int, int[]>(); // the distances of keys whose rapid trigger was switched off here: the keyboard forgets them
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); var m = new AulaMiniKeys { Step = 10, RtStep = 10, MinAct = 100, MaxAct = 3800, MinRt = 20, MaxRt = 2000, MaxPairs = 20, Modes = new[] { Last, Neutral, First, Second }, Raw = new[] { 3, 4, 1, 2 }, ids = f.Keys.Select(Magnet.Id).ToArray() };
                var b = new Board { Mag = m, State = m.Read(p, d) }; int r = Get(p, d, 0x11)[5]; if (r < 7) { b.Rate = Hz[r]; b.Rates = new[] { b.Rate, 1000, 2000, 4000, 8000 }.Distinct().OrderBy(x => x).ToArray(); b.SetRate = SetHz; }
                var g = Get(p, d, 0x13); if (g[0] <= 20) { b.Zones.Add(new Glow()); b.Lights.Add(Glow.From(g)); } b.Keys = new AulaMiniMap(); return b;
            }
        }
        static void Edit(IBus bus, Device d, byte cmd, Action<byte[]> change) { using (var p = bus.Open(d, true)) { Check(p, d); var was = Get(p, d, cmd); var want = (byte[])was.Clone(); change(want); Put(p, d, cmd, was, want); } }
        static void SetHz(IBus bus, Device d, int hz) { int n = Array.IndexOf(Hz, hz); if (n < 0) throw new Exception("폴링레이트 미확인"); Edit(bus, d, 0x11, g => g[5] = (byte)n); }

        // ---- switches: type, flags, press point, press again, release (0.01 mm, low byte first); both distances 0 means no rapid trigger ----
        static int U16(byte[] b, int i) { return b[i] | b[i + 1] << 8; }
        static void U16(byte[] b, int i, int v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Check(p, d); return Read(p, d); } }
        MagState Read(IPipe p, Device d)
        {
            var t = Get(p, d, 0x17); var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++) { int o = (ids[n] & 255) * 8, act = U16(t, o + 2) * 10, down = U16(t, o + 4) * 10, up = U16(t, o + 6) * 10; bool on = down > 0 && up > 0; if (!on) { int[] had; if (!kept.TryGetValue(ids[n], out had)) had = new[] { 100, 100 }; down = had[0]; up = had[1]; } s.Tunes[n] = new Tune { Act = act, Rel = act, Rapid = on, Down = down, Up = up }; }
            s.Pairs = Find(Get(p, d, 0x12)); return s;
        }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); var t = Get(p, d, 0x17); var w = (byte[])t.Clone();
                for (int n = 0; n < ids.Length; n++)
                {
                    var v = want.Tunes[n]; var was = now.Tunes[n]; int o = (ids[n] & 255) * 8; if (v.Act != was.Act) U16(w, o + 2, v.Act / 10); if (!v.Rapid) { if (was.Rapid) { U16(w, o + 4, 0); U16(w, o + 6, 0); w[o + 1] &= 0xFE; } continue; } // bit 0 keeps rapid trigger going over the whole way and needs it on
                    if (!was.Rapid || v.Down != was.Down) U16(w, o + 4, v.Down / 10); if (!was.Rapid || v.Up != was.Up) U16(w, o + 6, v.Up / 10);
                }
                byte[] k = null, keys = null; if (!want.SamePairs(now)) { keys = Get(p, d, 0x12); k = Joined(keys, want.Pairs); }
                Put(p, d, 0x17, t, w); if (k != null) try { Put(p, d, 0x12, keys, k); } catch { try { Put(p, d, 0x17, w, t); } catch { } throw; }
                for (int n = 0; n < ids.Length; n++) kept[ids[n]] = new[] { want.Tunes[n].Down, want.Tunes[n].Up };
            }
        }

        // ---- SOCD: both keys hold the same entry 0B, rule, first key's type, second key's type ----
        static bool Plain(byte[] k, int s) { int o = s * 4, c = Use[s]; return c < 224 && (k[o] == 0 && k[o + 1] == 0 && k[o + 2] == 0 || k[o] == 2 && k[o + 1] == 0 && k[o + 2] == c) && k[o + 3] == 0; } // untouched, or set to its own letter
        List<Pair> Find(byte[] k)
        {
            var l = new List<Pair>();
            foreach (int s in Use.Keys) { int o = s * 4; if (k[o] != 0x0B || k[o + 2] != Use[s] || ModeOf(k[o + 1]) < 0) continue; int q = Use.Where(x => x.Value == k[o + 3]).Select(x => x.Key).DefaultIfEmpty(-1).First(); if (q >= 0 && q != s && k.Skip(q * 4).Take(4).SequenceEqual(k.Skip(o).Take(4))) l.Add(new Pair { A = s, B = q, Mode = ModeOf(k[o + 1]) }); }
            return l;
        }
        byte[] Joined(byte[] keys, List<Pair> want)
        {
            var k = (byte[])keys.Clone(); var there = Find(keys); foreach (var g in there.Where(g => !want.Any(g.Same))) foreach (int s in new[] { g.A, g.B }) Array.Clear(k, s * 4, 4); // 0: what it does from the factory
            foreach (var g in want.Where(g => !there.Any(g.Same))) { if (!Plain(k, g.A) || !Plain(k, g.B)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); foreach (int s in new[] { g.A, g.B }) new byte[] { 0x0B, (byte)Raw[g.Mode], (byte)Use[g.A], (byte)Use[g.B] }.CopyTo(k, s * 4); } return k;
        }

        // ---- what the keys type: 2, modifier bits, key, 0. All 0: what it does from the factory ----
        /// <summary>The main layer. In the Fn layer 0 also means the factory job, which nobody lists, so that layer is left out.</summary>
        class AulaMiniMap : KeyMap
        {
            static int Code(byte[] k, int s)
            {
                int o = s * 4, m = k[o + 1], c = k[o + 2]; if (!Use.ContainsKey(s)) return 0; if (k[o] == 0 && m == 0 && c == 0 && k[o + 3] == 0) return Use[s]; if (k[o] != 2 || k[o + 3] != 0) return Codes.Other;
                if (m == 0) return c == 0 ? 0 : HeroKeys.Typed(c) ? c : Codes.Other; int bit = Array.IndexOf(HeroKeys.Bits, (byte)m); return c == 0 && bit >= 0 ? 224 + bit : Codes.Other;
            }
            public override int[] Read(IBus bus, Device d, int layer, int cols) { using (var p = bus.Open(d, true)) { Check(p, d); var k = AulaMiniKeys.Get(p, d, 0x12); return Enumerable.Range(0, cols).Select(s => s < 128 ? Code(k, s) : 0).ToArray(); } }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (!Use.ContainsKey(slot)) throw new Exception("Invalid key"); if (!HeroKeys.Typed(code)) throw new Exception("이 키보드에는 지정할 수 없는 키입니다.");
                using (var p = bus.Open(d, true))
                {
                    Check(p, d); var was = AulaMiniKeys.Get(p, d, 0x12); var want = (byte[])was.Clone(); (code == Use[slot] ? new byte[4] : code < 224 ? new byte[] { 2, 0, (byte)code, 0 } : new byte[] { 2, HeroKeys.Bits[code - 224], 0, 0 }).CopyTo(want, slot * 4);
                    AulaMiniKeys.Put(p, d, 0x12, was, want, true);
                }
            }
        }

        // ---- lighting: effect, red, green, blue, FF, second colour, own colours, brightness, speed, direction, 0, 0, AA, 55 ----
        class Glow : Zone
        {
            public Glow() { Effects = "꺼짐|단색|숨쉬기|파도|Spectrum|Ripple|Reactive|Trail|Starlight|비|네온|흐름|스캔|소용돌이|레이저|Pulse|Spiral|Snake|Reverse|Aurora|사용자 지정".Split('|'); Values = Enumerable.Range(0, 21).ToArray(); HasMany = true; MaxBright = MaxSpeed = 5; }
            public static Light From(byte[] g) { int h, s; Tint.Split(g[1], g[2], g[3], out h, out s); return new Light { Effect = g[0], Hue = h, Sat = s, Many = g[8] != 0, Bright = Math.Min(5, (int)g[9]), Speed = Math.Min(5, (int)g[10]) }; }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Check(p, d); return From(Get(p, d, 0x13)); } }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                Edit(bus, d, 0x13, g => { g[0] = (byte)w.Effect; if (w.Hue != now.Hue || w.Sat != now.Sat) Tint.Mix(w.Hue, w.Sat).CopyTo(g, 1); if (w.Many != now.Many) g[8] = (byte)(w.Many ? 1 : 0); if (w.Bright != now.Bright) g[9] = (byte)w.Bright; if (w.Speed != now.Speed) g[10] = (byte)w.Speed; g[4] = 0xFF; g[14] = 0xAA; g[15] = 0x55; });
            }
        }
    }

    /// <summary>Simulated HERO keyboard: Keys holds the three records of each key without their number, Jobs the special keys, Map what the keys type (normal, Fn). Through the receiver it speaks in confirmed pieces.</summary>
    public class SimHeroKeys : IFake
    {
        public long Id = 0x120000000010; public int Unit = 5, Writes, Deaf = -1, Mute = -1, Drop, Garble; public byte Caps = 0x7F; public Dictionary<int, byte[]>[] Keys = new Dictionary<int, byte[]>[3]; public Dictionary<int, byte[]>[] Map = { new Dictionary<int, byte[]>(), new Dictionary<int, byte[]>() }; public Dictionary<int, byte[]> Jobs = new Dictionary<int, byte[]>(); public byte[] Main = { 9, 7, 255, 0, 0, 12, 1 }, Side = { 1, 7, 0, 0, 0, 2, 1 }; public byte Rate = 6;
        public List<string> Log = new List<string>(), Bad = new List<string>(); readonly int product;
        public SimHeroKeys() : this(0x103E) { }
        public SimHeroKeys(int product) { this.product = product; for (int i = 0; i < 3; i++) Keys[i] = new Dictionary<int, byte[]>(); for (int k = 1; k <= 104; k++) { Keys[0][k] = new byte[] { 0, 200, 0 }; Keys[1][k] = new byte[6]; Keys[2][k] = new byte[] { 0, 26, 0, 25, 0, 0 }; int c = HeroKeys.Types[k - 1]; Map[0][k] = k == 72 ? new byte[] { 13, 0, 0, 0 } : c >= 224 ? new byte[] { 0, (byte)(1 << c - 224), 0, 0 } : new byte[] { 0, 0, 0, (byte)c }; Map[1][k] = new byte[] { 0, 0, 0, (byte)(k > 14 && k < 27 ? k + 43 : 0) }; } }
        bool Air { get { return product == 0x106C; } }
        public Device Device { get { return new Device { Path = "sim-hero-" + product, Name = "AULA Keyboard", Vendor = 0x372E, Product = product, Page = 0xFF60, Usage = 0x61, Input = Air ? 20 : 64, Output = Air ? 20 : 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        static byte Total(byte[] b, int from, int n) { int t = 0; for (int i = from; i < from + n; i++) t += b[i]; return (byte)t; }
        /// <summary>Answers one message (report id and 63 bytes), or null.</summary>
        byte[] Reply(byte[] m)
        {
            string line = BitConverter.ToString(m); Log.Add(line); int cmd = m[1], what = m[2], n = m[6]; if (m.Length != 64 || m[0] != 9 || Total(m, 0, 64) != 255 || n > 56 || m[4] != 1 || m[5] != 0) { Bad.Add(line); return null; }
            var data = m.Skip(7).Take(n).ToArray(); var o = new List<byte>(); byte kind = 0; bool put = cmd < 0x80, take; if (put) { Writes++; if (Mute >= 0 && Writes > Mute) return null; } take = put && Deaf != cmd; int len = -1;
            Func<int, int> key = i => data[i] << 8 | data[i + 1]; int t = cmd % 128 == 0x13 ? 0 : cmd % 128 == 0x19 ? 1 : 2, w = t == 0 ? 3 : 6;
            if (cmd == 0x82) { if (what == 1) for (int i = 5; i >= 0; i--) o.Add((byte)(Id >> i * 8)); else { len = 0; if (what == 4) o.AddRange(new byte[] { 1, Caps }); else if (what == 6 || what == 8) o.Add((byte)Unit); else Bad.Add(line); } }
            else if ((cmd & 127) == 4 && (what == 1 || what == 6 || what == 0x17)) { var a = what == 1 ? Main : what == 6 ? Side : new[] { Rate }; if (put && n != a.Length) Bad.Add(line); if (take) { if (what == 1) { Main = data; if (data[0] == 19) Main[6] = 0; } else if (what == 6) Side = data; else Rate = data[0]; } o.AddRange(put ? data : what == 1 ? Main : what == 6 ? Side : new[] { Rate }); }
            else if (cmd == 0x93 || cmd == 0x99 || cmd == 0x96) { for (int i = 0; i < n; i += 2) { o.Add(data[i]); o.Add(data[i + 1]); byte[] v; o.AddRange(Keys[t].TryGetValue(key(i), out v) ? v : new byte[w]); } }
            else if (cmd == 0x83 && what < 2 && n % 2 == 0) for (int i = 0; i < n; i += 2) { o.Add(data[i]); o.Add(data[i + 1]); o.AddRange(Map[what][key(i)]); }
            else if (cmd == 0x03 && what < 2 && n > 0 && n % 6 == 0) { if (take) for (int i = 0; i < n; i += 6) { Map[what][key(i)] = data.Skip(i + 2).Take(4).ToArray(); if (Garble > 0) { Garble--; Map[what][key(i)][1] ^= 2; } } o.AddRange(data); }
            else if (cmd == 0x95) for (int i = 0; i < n; i += 2) { o.Add(data[i]); o.Add(data[i + 1]); o.Add(1); }
            else if (cmd == 0x13 || cmd == 0x19 || cmd == 0x16) { if (n % (w + 2) != 0) Bad.Add(line); if (take) for (int i = 0; i < n; i += w + 2) Keys[t][key(i)] = data.Skip(i + 2).Take(w).ToArray(); o.AddRange(data); }
            else if (cmd == 0x92) { if (n == 0) foreach (int k in Jobs.Keys.Take(28)) { o.Add(0); o.Add((byte)k); } else { byte[] j; if (Jobs.TryGetValue(key(0), out j)) { kind = j[0]; o.AddRange(j.Skip(1)); } else o.AddRange(data); } }
            else if (cmd == 0x12 && m[3] == 0 && n == 2) { if (take) Jobs.Remove(key(0)); o.AddRange(data); }
            else if (cmd == 0x12 && m[3] == 4 && n == 6 && data[0] == 2) { if (take) foreach (int i in new[] { 1, 3 }) Jobs[key(i)] = new byte[] { 4 }.Concat(data).ToArray(); o.AddRange(data); kind = 4; }
            else { Bad.Add(line); return null; }
            if (o.Count > 56) { Bad.Add(line); return null; } var r = new byte[64]; r[0] = 9; r[1] = m[1]; r[2] = m[2]; r[3] = kind; r[4] = 1; r[6] = (byte)(len < 0 ? o.Count : len); o.CopyTo(r, 7); r[63] = (byte)(255 - Total(r, 0, 63)); return r;
        }
        class P : IPipe
        {
            public SimHeroKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); readonly List<byte> part = new List<byte>(); int seq = 3; readonly HashSet<int> open = new HashSet<int>();
            public void Dispose() { if (open.Count > 0) s.Bad.Add("unconfirmed piece"); } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); var r = q.Dequeue(); if (r.Length != n) throw new Exception("Wrong size"); return r; }
            static byte[] Frame(int seq, int count, int i, byte[] data) { var r = new byte[20]; r[0] = 9; r[1] = 0x66; r[2] = (byte)(count + (seq >= 4 ? 128 : 0)); r[3] = (byte)(i + (seq % 4 >= 2 ? 128 : 0)); r[4] = (byte)(data.Length + (seq % 2) * 128); data.CopyTo(r, 5); r[5 + data.Length] = Total(r, 1, 4 + data.Length); return r; }
            public void Write(byte[] m)
            {
                if (!s.Air) { var note = new byte[64]; note[0] = 9; note[1] = 0xFE; note[2] = 5; note[3] = 43; note[63] = (byte)(255 - Total(note, 0, 63)); q.Enqueue(note); var a = s.Reply(m); if (a != null) q.Enqueue(a); return; } // a battery notice comes in between
                string line = BitConverter.ToString(m); if (m.Length != 20 || m[0] != 9 || m[1] != 0x66) { s.Bad.Add(line); return; } int n = (m[2] >> 7) * 4 + (m[3] >> 7) * 2 + (m[4] >> 7), count = m[2] & 127, i = m[3] & 127, len = m[4] & 127; if (len > 14 || m[5 + len] != Total(m, 1, 4 + len)) { s.Bad.Add(line); return; }
                if (len == 0) { open.Remove(i); return; } if (s.Drop > 0) { s.Drop--; return; } if (i == 1) part.Clear(); part.AddRange(m.Skip(5).Take(len)); q.Enqueue(Frame(n, count, i, new byte[0])); if (i < count) return; if (part.Count != 64) { s.Bad.Add(line); return; }
                q.Enqueue(new byte[] { 9, 0x0A, 1, 0, 4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x1B }); var r = s.Reply(part.ToArray()); if (r == null) return; for (int k = 1; k <= 5; k++) { q.Enqueue(Frame(seq, 5, k, r.Skip(1 + (k - 1) * 14).Take(14).ToArray())); open.Add(k); seq = (seq + 1) % 8; }
            }
        }
    }

    /// <summary>Simulated MINI60 HE MAX: Mem holds its tables by reading command.</summary>
    public class SimAulaMiniKeys : IFake
    {
        public Dictionary<int, byte[]> Mem = new Dictionary<int, byte[]>(); public List<string> Log = new List<string>(), Bad = new List<string>(); public int Writes, Deaf = -1, Garble; public string Name = "MINI60HE MAX"; readonly int product;
        public SimAulaMiniKeys() : this(0x80A1) { }
        public SimAulaMiniKeys(int product)
        {
            this.product = product; Mem[0x10] = new byte[56]; new byte[] { 0x45, 0x0C, (byte)product, (byte)(product >> 8), 0x53, 1 }.CopyTo(Mem[0x10], 4); Mem[0x11] = new byte[56]; Mem[0x11][1] = 0x81; Mem[0x11][5] = 6; Mem[0x11][15] = 1; Mem[0x11][22] = 0x7A; Mem[0x12] = new byte[512]; Mem[0x12][0] = 0x0D; Mem[0x12][3] = 1; Mem[0x12][48 * 4] = 2; Mem[0x12][48 * 4 + 2] = 0xAF;
            Mem[0x13] = new byte[] { 3, 254, 0, 0, 255, 1, 2, 3, 1, 4, 2, 1, 0, 0, 0xAA, 0x55 }; Mem[0x17] = new byte[1024]; foreach (int s in new[] { 0 }.Concat(Enumerable.Range(17, 12)).Concat(Enumerable.Range(32, 13)).Concat(Enumerable.Range(48, 13)).Concat(Enumerable.Range(64, 13)).Concat(Enumerable.Range(80, 8)).Concat(new[] { 92 })) new byte[] { 5, 0x81, 100, 0, 10, 0, 10, 0 }.CopyTo(Mem[0x17], s * 8);
        }
        bool Air { get { return product == 0xFEFC; } }
        public Device Device { get { return new Device { Path = "sim-aula-mini-" + product, Name = Name, Vendor = 0x0C45, Product = product, Page = Air ? 0xFF80 : 0xFF68, Usage = Air ? 1 : 0x61, Input = Air ? 33 : 65, Output = Air ? 33 : 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimAulaMiniKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); byte[] draft; public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); var r = q.Dequeue(); if (r.Length != n) throw new Exception("Wrong size"); return r; }
            public void Write(byte[] m)
            {
                string line = BitConverter.ToString(m, 1); s.Log.Add(line); int size = s.Air ? 33 : 65, cmd = m[2], n = m[3], at = m[4] | m[5] << 8; bool put = cmd == 0x21 || cmd == 0x22 || cmd == 0x23 || cmd == 0x27; int key = put ? cmd - 16 : cmd;
                if (m.Length != size || m[0] != 0 || m[1] != 0xAA || m[6] != 0 || m[8] != 0 || !s.Mem.ContainsKey(key) || n < 1 || n > size - 9 || at + n > s.Mem[key].Length || at % (size - 9) != 0 || (m[7] == 1) != (at + n == s.Mem[key].Length)) { s.Bad.Add(line); return; }
                var note = new byte[size]; note[1] = 0xFA; q.Enqueue(note); var a = s.Mem[key]; if (put) { s.Writes++; if (at == 0) draft = new byte[a.Length]; Array.Copy(m, 9, draft, at, n); if (m[7] == 1 && s.Deaf != cmd) { draft.CopyTo(a, 0); if (s.Garble > 0) { s.Garble--; a[a.Length - 1] ^= 1; } } }
                var r = new byte[size]; r[1] = 0x55; Array.Copy(m, 2, r, 2, 6); if (put) r[3] = 0; else Array.Copy(a, at, r, 9, n); q.Enqueue(r);
            }
        }
    }
}
