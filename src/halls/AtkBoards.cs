using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    public static class AtkBoardHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://hub.atk.pro/", Owns = d => d.Vendor == 0x373B && d.IsVia && AtkBoardKeys.Known(d.Product), Layout = AtkBoardKeys.Layout, Board = AtkBoardKeys.Board } };
    }

    /// <summary>
    /// ATK, EDGE, RS, VELOTA and MADLIONS keyboards: 32-byte messages on the interface VIA uses, but with their own commands. Every key is read and set on its own.
    /// Distances are micrometres on models that report their travel range. Older firmware reports no range, and then the unit is not certain, so those are left to the maker's page.
    /// </summary>
    public class AtkBoardKeys : Magnet
    {
        class Model { public string Name; public int Rows, Cols; } // no rows: receivers and models whose key matrix is not known
        static readonly Dictionary<int, Model> Models = Table("ATK RS7:6:16:1044|ATK68 V2 Pro:5:15:1048|MADLIONS MAD68 HE:5:15:105C|EDGE 60HE ULTIMATE:5:14:1082 10AF 10B0 1114 115F 1160 1161 12EB|ATK EDGE75:6:15:108E 1090 1206|ATK RS6 Ultra:5:15:109C 109D 109E 1162 1163 1164 11B8 11B9 11D6 11E8 11E9 11EA 11EB|ATK68 V3:5:15:1112 116B 11E6|ATK A87 PRO:8:16:111E 111F 1231|EDGE 63HE ULTIMATE:5:14:113B 113C 113D 1168 1169 116A|ATK A98:8:16:114D 114E 1151 1152|ATK RS7 V2 Ultra:6:15:1174 1197 1198 11A8 11AD 11AE 11AF 11B0 11BA 11DA 11DF 1336|ATK68 RX:5:15:119A 11C0 11C1|ATK60 RX:5:14:11C5 11C6 11C7 11FC|ATK RS6 Air:5:15:11D0 1209 125B 125C 1294|ATK RS7 Turbo:6:15:11E0 11E1|ATK RS6 +:5:15:120F 1210 12FE|ATK RS7 Air:6:15:1220 1221 122B 1257 1258 1295 12C1 1335 1339|ATK RS8 Air:6:17:122C 12A0 12A1 12CA 12CB|ATK RS8 TURBO:6:17:122E 122F|ATK A87 Ultra:6:16:1241|ATK A87 Ultra 2.4G:0:0:1242|ATK A98 Ultra:6:18:1243|ATK A98 Ultra 2.4G:0:0:1244|ATK V75X Ultra:6:15:1247|ATK V75X Ultra 2.4G:0:0:124B|ATK RS8 Neo:0:0:1254|ATK RS8 Neo 2.4G:0:0:1255|ATK RS6 Cube:5:15:1259 12F0|VELOTA FUZZY 60 V2:5:14:125D 1267|RS 63 Air:5:14:126A 126B|VELOTA FUZZY 63:5:15:12A6|ATK Keyboard:0:0:12AD 12AE 12C0 12FC 12FD");
        static Dictionary<int, Model> Table(string s) { var t = new Dictionary<int, Model>(); foreach (var m in s.Split('|')) { var q = m.Split(':'); foreach (var id in q[3].Split(' ')) t.Add(Convert.ToInt32(id, 16), new Model { Name = q[0], Rows = int.Parse(q[1]), Cols = int.Parse(q[2]) }); } return t; }
        public static bool Known(int product) { return Models.ContainsKey(product); }

        const byte Own = 0x96, Travel = 3, Rapid = 7, Limits = 0x24, Hertz = 0x46, Restart = 0x4E, Lamp = 0x41;
        static readonly byte[] Reads02 = { 0, Travel, Rapid, Limits, Hertz }, Writes03 = { Travel, Rapid, Hertz, Restart };
        int[] ids; int cols;

        // ---- transport ----
        /// <summary>Sends one message and returns its answer without the report number. The first "echo" bytes must come back unchanged.</summary>
        static byte[] Ask(IPipe p, Device d, int echo, params byte[] q)
        {
            bool ok = q[0] == 1 || q[0] == 0x12 || (q[0] == 7 || q[0] == 8) && q[1] == Lamp || q[0] == 2 && q[1] == Own && Reads02.Contains(q[2]) || q[0] == 3 && q[1] == Own && Writes03.Contains(q[2]); if (!ok) throw new Exception("Command not allowed");
            var s = new byte[d.Output]; Array.Copy(q, 0, s, 1, q.Length); byte[] r = null;
            for (int i = 0; r == null; i++) try { p.Write(s); r = Hall.Wait(p, d.Input, 1200, x => x[1] == q[0] && Same(x, q, 1, echo) || x[1] == 0xFF && Same(x, q, 1, q.Length)); } catch { if (i == 2) throw; } // no sequence number, so an unanswered message is simply repeated
            if (r[1] == 0xFF) throw new Refused(); return r.Skip(1).ToArray();
        }
        class Refused : Exception { public Refused() : base("키보드가 요청을 거부함") { } }
        static bool Same(byte[] r, byte[] q, int from, int to) { for (int i = from; i < to; i++) if (r[i + 1] != q[i]) return false; return true; }
        static int U16(byte[] b, int i) { return b[i] << 8 | b[i + 1]; }
        static byte Hi(int v) { return (byte)(v >> 8); }

        // ---- who and which keys ----
        static int[] Range(IPipe p, Device d) { var r = Ask(p, d, 3, 2, Own, Limits); return Enumerable.Range(0, 6).Select(i => U16(r, 3 + i * 2)).ToArray(); } // travel max, min, step, then the same for rapid trigger
        static bool Clear(int[] v) { return v[0] >= 2000 && v[0] <= 5000 && v[1] > 0 && v[1] < v[0] && v[2] > 0 && v[2] <= 500 && v[3] <= 5000 && v[4] > 0 && v[4] < v[3] && v[5] > 0 && v[5] <= 500; }
        public static Definition Layout(IBus bus, Device d)
        {
            var m = Models[d.Product]; if (m.Rows == 0) throw new Hall.Elsewhere(m.Name);
            using (var p = bus.Open(d, true))
            {
                int v = U16(Ask(p, d, 1, 1), 1); if (v == 0 || v == 0xFFFF) throw Hall.Odd(); var w = Ask(p, d, 3, 2, Own, 0); if (w[5] == 0 && w[6] == 0) throw Hall.Odd();
                int[] range; try { range = Range(p, d); } catch (Refused) { throw new Hall.Elsewhere(m.Name); } if (!Clear(range)) throw new Hall.Elsewhere(m.Name); // not magnetic, or firmware whose unit is not certain
                int total = m.Rows * m.Cols * 2; var map = new byte[total]; for (int at = 0; at < total; at += 28) { int n = Math.Min(28, total - at); Array.Copy(Ask(p, d, 4, 0x12, Hi(at), (byte)at, (byte)n), 4, map, at, n); }
                var use = new Dictionary<int, int>(); for (int s = 0; s < total / 2; s++) { int c = U16(map, s * 2); if (c < 2) continue; if (c >= 0x5220 && c < 0x5240) c = Codes.Fn; if (c != Codes.Fn && !Codes.Basic(c) || use.ContainsValue(c)) c |= 0x10000; use[s] = c; } // a second key with the same job is drawn apart
                return Definition.Standard(m.Name, d, m.Rows * m.Cols, use);
            }
        }

        // ---- board ----
        static int Grid(int step) { return step * ((9 + step) / step); } // at least 0.01 mm, on the keyboard's own grid
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                var v = Range(p, d); if (!Clear(v)) throw Hall.Odd(); int step = Grid(v[2]), rt = Grid(v[5]);
                var m = new AtkBoardKeys { ids = f.Keys.Select(Magnet.Id).ToArray(), cols = Models[d.Product].Cols, Step = step, MinAct = (v[1] + step - 1) / step * step, MaxAct = v[0] / step * step, RtStep = rt, MinRt = (v[4] + rt - 1) / rt * rt, MaxRt = v[3] / rt * rt, MaxPairs = 0 };
                var b = new Board { Mag = m, State = m.Read(p, d), Fleeting = true };
                try { int hz = Rate(p, d); b.Rate = hz; b.Rates = new[] { 1000, 2000, 4000, 8000 }; b.SetRate = SetRate; } catch { }
                try { var z = new Glow(); b.Lights.Add(Glow.From(Glow.Get(p, d))); b.Zones.Add(z); } catch { } return b;
            }
        }
        static int Rate(IPipe p, Device d) { int n = Ask(p, d, 3, 2, Own, Hertz)[3]; if (n > 3) throw new Exception("폴링레이트 미확인"); return 8000 >> n; }
        static void SendRate(IBus bus, Device d, int hz) { byte n = 0; while (n < 3 && 8000 >> n != hz) n++; if (8000 >> n != hz) throw new Exception("폴링레이트 미확인"); using (var p = bus.Open(d, true)) { Ask(p, d, 3, 3, Own, Restart, 1); Ask(p, d, 3, 3, Own, Hertz, n); } }
        /// <summary>The keyboard may leave the bus for a moment, so a lost answer is not a failure until it has been asked again.</summary>
        static void SetRate(IBus bus, Device d, int hz)
        {
            int old; using (var p = bus.Open(d, true)) old = Rate(p, d); Exception fail = null; try { SendRate(bus, d, hz); } catch (Exception e) { fail = e; }
            int now = 0; for (int i = 0; now == 0; i++) { Settle.For(i == 0 ? 200 : 800); try { using (var p = bus.Open(d, true)) now = Rate(p, d); } catch { if (i == 4) throw; } }
            if (now == hz) return; if (now != old) try { SendRate(bus, d, old); } catch { } throw fail ?? new Exception("설정 적용 확인 실패");
        }

        // ---- switches ----
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) return Read(p, d); }
        byte[] Get(IPipe p, Device d, byte what, int id) { int s = id & 255; return Ask(p, d, 5, 2, Own, what, (byte)(s / cols), (byte)(s % cols)).Skip(5).Take(what == Travel ? 2 : 5).ToArray(); }
        void Set(IPipe p, Device d, byte what, int id, byte[] v) { int s = id & 255; Ask(p, d, 3, new byte[] { 3, Own, what, (byte)(s / cols), (byte)(s % cols) }.Concat(v).ToArray()); }
        MagState Read(IPipe p, Device d)
        {
            var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++) { int a = U16(Get(p, d, Travel, ids[n]), 0); var r = Get(p, d, Rapid, ids[n]); s.Tunes[n] = new Tune { Act = a, Rel = a, Rapid = r[0] != 0, Up = U16(r, 1), Down = U16(r, 3) }; } return s;
        }
        class Old { public byte What; public int Id; public byte[] Bytes; }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            if (want.Pairs.Count > 0) throw new Exception("Command not allowed"); var undo = new List<Old>();
            using (var p = bus.Open(d, true))
            {
                Action<byte, int, Action<byte[]>> change = (what, id, edit) =>
                {
                    var was = Get(p, d, what, id); var v = (byte[])was.Clone(); edit(v); if (v.SequenceEqual(was)) return;
                    undo.Add(new Old { What = what, Id = id, Bytes = was }); Set(p, d, what, id, v); if (!Get(p, d, what, id).SequenceEqual(v)) throw new Exception("설정 적용 확인 실패");
                };
                try
                {
                    for (int n = 0; n < ids.Length; n++)
                    {
                        var w = want.Tunes[n]; var o = now.Tunes[n]; if (w.Act != o.Act) change(Travel, ids[n], v => { v[0] = Hi(w.Act); v[1] = (byte)w.Act; });
                        if (w.Rapid != o.Rapid || w.Up != o.Up || w.Down != o.Down) change(Rapid, ids[n], v => { if (w.Rapid != o.Rapid) v[0] = (byte)(w.Rapid ? 1 : 0); if (w.Up != o.Up) { v[1] = Hi(w.Up); v[2] = (byte)w.Up; } if (w.Down != o.Down) { v[3] = Hi(w.Down); v[4] = (byte)w.Down; } });
                    }
                }
                catch { undo.Reverse(); foreach (var u in undo) try { Set(p, d, u.What, u.Id, u.Bytes); } catch { } throw; }
            }
        }

        /// <summary>Brightness and colour of the backlight. Effect numbers and speed limits are not documented, so both stay as they are.</summary>
        class Glow : Zone
        {
            public Glow() { HasEffect = HasSpeed = false; HasMany = true; }
            public static byte[] Get(IPipe p, Device d) { return Ask(p, d, 2, 8, Lamp).Skip(2).Take(8).ToArray(); } // effect, unknown, speed, red, green, blue, brightness, many colours
            static void Set(IPipe p, Device d, byte[] v) { Ask(p, d, 2, new byte[] { 7, Lamp }.Concat(v).ToArray()); }
            public static Light From(byte[] v) { int h, s; Tint.Split(v[3], v[4], v[5], out h, out s); return new Light { Effect = v[0], Speed = v[2], Bright = v[6], Many = v[7] != 0, Hue = h, Sat = s }; }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) return From(Get(p, d)); }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                using (var p = bus.Open(d, true))
                {
                    var was = Get(p, d); var v = (byte[])was.Clone(); if (w.Bright != now.Bright) v[6] = (byte)w.Bright; if (w.Many != now.Many) v[7] = (byte)(w.Many ? 1 : 0); if (w.Hue != now.Hue || w.Sat != now.Sat) Tint.Mix(w.Hue, w.Sat).CopyTo(v, 3); if (v.SequenceEqual(was)) return;
                    try { Set(p, d, v); if (!Get(p, d).SequenceEqual(v)) throw new Exception("설정 적용 확인 실패"); } catch { try { Set(p, d, was); } catch { } throw; }
                }
            }
        }
    }

    /// <summary>A simulated RS7 (6 x 16) or another wired model, for tests and the demo.</summary>
    public class SimAtkBoardKeys : IFake
    {
        public readonly int Product, Rows, Cols; public List<string> Log = new List<string>(); public byte[] Map, Limits = { 0x0D, 0x48, 0, 0x64, 0, 0x14, 0x0D, 0x48, 0, 1, 0, 1 }, Lamp = { 6, 0x5C, 3, 0, 0, 255, 200, 0 }, Firmware = { 2, 0x10 };
        public Dictionary<int, byte[]> Travel = new Dictionary<int, byte[]>(), Rapid = new Dictionary<int, byte[]>(); public int Hz = 3, Deaf = -1, Refuse = -1, Mute = -1; public bool Bounce; // Deaf: acknowledged but not kept. Refuse, Mute: that channel is turned down or not answered. Bounce: the answer to a new rate is lost
        public SimAtkBoardKeys() : this(0x1044) { }
        public SimAtkBoardKeys(int product)
        {
            Product = product; bool small = product == 0x105C; Rows = small ? 5 : 6; Cols = small ? 15 : 16; Map = new byte[Rows * Cols * 2]; int at = 0;
            var rows = new List<int[]> { new[] { 41, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42, 73 }, new[] { 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 49, 76 }, new[] { 57, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 0, 40, 75 }, new[] { 225, 0, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 229, 82, 78 }, new[] { 224, 227, 226, 0, 0, 0, 44, 0, 0, 230, 0x5221, 228, 80, 81, 79 } };
            if (!small) { rows[0][0] = 53; rows.Insert(0, new[] { 41, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 76 }); rows[2][14] = 74; }
            foreach (var r in rows) { for (int c = 0; c < r.Length; c++) { Map[(at + c) * 2] = (byte)(r[c] >> 8); Map[(at + c) * 2 + 1] = (byte)r[c]; } at += Cols; }
            for (int s = 0; s < Rows * Cols; s++) { Travel[s] = new byte[] { 5, 0xDC }; Rapid[s] = new byte[] { 0, 1, 0x2C, 1, 0x2C }; }
        }
        public Device Device { get { return new Device { Path = "sim-atkboard", Name = "ATK Keyboard", Vendor = 0x373B, Product = Product, Page = 0xFF60, Usage = 0x61, Input = 33, Output = 33 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimAtkBoardKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0 || n != 33) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                if (m.Length != 33 || m[0] != 0) throw new Exception("bad report"); s.Log.Add(BitConverter.ToString(m, 1, 32).Replace("-", "").ToLowerInvariant()); var r = (byte[])m.Clone(); q.Enqueue(new byte[33]); int cmd = m[1], ch = m[3], k = m[4] * s.Cols + m[5]; bool own = (cmd == 2 || cmd == 3) && m[2] == 0x96, bad = false;
                if (own && ch == s.Mute && cmd == 3) return; if (own && ch == s.Refuse && (cmd == 3 || ch == 0x24)) { r[1] = 0xFF; q.Enqueue(r); return; } bool keep = !(own && ch == s.Deaf);
                if (cmd == 1) { r[2] = 0; r[3] = 9; }
                else if (cmd == 0x12) { int at = m[2] << 8 | m[3]; if (m[4] < 1 || m[4] > 28 || at + m[4] > s.Map.Length) bad = true; else Array.Copy(s.Map, at, r, 5, m[4]); }
                else if (cmd == 8 && m[2] == 0x41) s.Lamp.CopyTo(r, 3); else if (cmd == 7 && m[2] == 0x41) Array.Copy(m, 3, s.Lamp, 0, 8);
                else if (own && cmd == 2 && ch == 0) { r[6] = s.Firmware[0]; r[7] = s.Firmware[1]; }
                else if (own && cmd == 2 && ch == 0x24) s.Limits.CopyTo(r, 4); else if (own && cmd == 2 && ch == 0x46) r[4] = (byte)s.Hz;
                else if (own && (ch == 3 || ch == 7) && m[4] < s.Rows && m[5] < s.Cols) { var a = ch == 3 ? s.Travel[k] : s.Rapid[k]; if (cmd == 2) a.CopyTo(r, 6); else if (keep) Array.Copy(m, 6, a, 0, a.Length); }
                else if (own && cmd == 3 && ch == 0x4E) { } else if (own && cmd == 3 && ch == 0x46 && m[4] < 4) { if (keep) s.Hz = m[4]; if (s.Bounce) return; }
                else bad = true; if (bad) r[1] = 0xFF; q.Enqueue(r);
            }
        }
    }
}
