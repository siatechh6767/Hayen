using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>Wooting keyboards. Product numbers end in 0-2 depending on the gamepad mode; 15 is the update mode and is never touched.</summary>
    public static class WootingHalls
    {
        internal static readonly Dictionary<int, string> Names = new Dictionary<int, string> { { 0x1100, "One" }, { 0x1200, "Two" }, { 0x1210, "Two Lekker Edition" }, { 0x1220, "Two HE" }, { 0x1230, "Two HE (ARM)" }, { 0x1300, "60HE" }, { 0x1310, "60HE" }, { 0x1320, "60HE+" }, { 0x1340, "60HE v2" }, { 0x1400, "80HE" }, { 0x1410, "80HE+" }, { 0x1500, "UwU" }, { 0x1510, "UwU RGB" } };
        static readonly int[] Sizes = { 33, 63, 255, 511, 1023, 2047 }; // report 1 to 6 with its number; Windows announces the largest one
        static bool Owns(Device d)
        {
            if (d.Vendor != 0x31E3 || d.Usage != 1 || (d.Product & 15) > 2 || !Names.ContainsKey(d.Product & 0xFFF0)) return false;
            return d.Page == 0x1337 || d.Page == 0xFF55 && d.Feature == 8 && Sizes.Contains(d.Input) && Sizes.Contains(d.Output); // 1337: older generation, recognised only, nothing is sent
        }
        public static readonly Hall[] List = { new Hall { Url = "https://wootility.io/", Owns = Owns, Layout = WootingKeys.Layout, Board = WootingKeys.Board } };
    }

    /// <summary>
    /// The FF55 interface: questions are 8-byte feature reports, answers come back as input reports, and settings are protobuf messages in output reports of six sizes.
    /// Settings are written twice, once to the running profile and once to its flash slot; reads return the flash slot. Keys are row * 32 + column.
    /// </summary>
    public class WootingKeys : Magnet
    {
        const int Base = 0x11, Press = 0x15, Quick = 0x1D, Special = 0x18, Core = 0x16, Top = 0x0E, Low = 0x0F; // written areas; the numbers of the questions are a separate series
        const int GroupKeys = 10, GroupMax = 30, ListMax = 50, SpecialMax = 10; // more special keys than this need several messages, which nobody has checked
        int[] ids;

        // ---- transport ----
        static byte[] Ask(IPipe p, Device d, int cmd, int a = 0, int b = 0, int c = 0)
        {
            if (Array.IndexOf(new[] { 1, 8, 11, 19, 35, 36, 39, 48, 49, 50, 52, 53, 61 }, cmd) < 0) throw new Exception("Command not allowed"); // 8 and 53 store lighting and special keys, the rest only read
            var q = new byte[8]; q[0] = 1; q[1] = 0xD1; q[2] = 0xDA; q[3] = (byte)cmd; q[4] = (byte)a; q[5] = (byte)b; q[6] = (byte)c; if (!p.SetFeature(q)) throw new Exception("키보드 응답 없음");
            var r = Hall.Wait(p, d.Input, 1500, x => x[1] == 0xD1 && x[2] == 0xDA && x[3] == cmd); if (r[4] != 0x88) throw new Exception("키보드가 요청을 거부함"); // events and Wootility's own answers share the interface
            int n = r[5] | r[6] << 8; if (7 + n > r.Length) throw Hall.Odd(); return r.Skip(7).Take(n).ToArray();
        }
        /// <summary>There is no answer to these, so every caller reads back.</summary>
        static void Send(IPipe p, Device d, int area, int flags, byte[] m)
        {
            if (Array.IndexOf(new[] { Base, Press, Quick, Special, Core, Top, Low }, area) < 0) throw new Exception("Command not allowed");
            int[] room = { 32, 62, 254, 510, 1022, 2046 }; int k = 0; while (k < 6 && room[k] < m.Length + 6) k++; if (k == 6 || room[k] >= d.Output) throw new Exception("고급 키 공간이 가득 찼습니다.");
            var q = new byte[d.Output]; q[0] = (byte)(k + 1); q[1] = 0xD1; q[2] = 0xDA; q[3] = (byte)area; q[4] = (byte)flags; q[5] = (byte)m.Length; q[6] = (byte)(m.Length >> 8); m.CopyTo(q, 7); p.Write(q); Hayen.Settle.For(5);
        }
        /// <summary>Slot in use and its family: 0 on the keyboard, 1 linked to a program.</summary>
        static int[] Slot(IPipe p, Device d) { var r = Ask(p, d, 11); if (r.Length < 1) throw Hall.Odd(); int s = r[0], f = r.Length > 1 ? r[1] : 0; if (f > 1 || s > (f == 0 ? 3 : 9)) throw Hall.Odd(); return new[] { s, f }; }
        /// <summary>Major, minor, patch, and 1 for a test version.</summary>
        static int[] Version(IPipe p, Device d) { var v = Ask(p, d, 1); if (v.Length < 3) throw Hall.Odd(); return new[] { v[0], v[1], v[2], v.Length > 3 && v[3] != 0 ? 1 : 0 }; }

        // ---- protobuf ----
        class Field { public int N; public long V; public byte[] B; } // B null: a number
        static long Var(byte[] b, ref int i) { long v = 0; for (int s = 0; s < 63; s += 7) { if (i >= b.Length) throw Hall.Odd(); byte x = b[i++]; v |= (long)(x & 127) << s; if (x < 128) return v; } throw Hall.Odd(); }
        static List<Field> Parse(byte[] b)
        {
            var l = new List<Field>(); int i = 0;
            while (i < b.Length) { long k = Var(b, ref i), v = Var(b, ref i); if (k >> 3 < 1 || k >> 3 > 1000) throw Hall.Odd(); var f = new Field { N = (int)(k >> 3), V = v }; if ((k & 7) == 2) { if (v > b.Length - i) throw Hall.Odd(); f.B = b.Skip(i).Take((int)v).ToArray(); i += (int)v; } else if ((k & 7) != 0) throw Hall.Odd(); l.Add(f); }
            return l;
        }
        static void Var(List<byte> o, long v) { while (v > 127) { o.Add((byte)(v & 127 | 128)); v >>= 7; } o.Add((byte)v); }
        static byte[] Pack(IEnumerable<Field> l) { var o = new List<byte>(); foreach (var f in l) { Var(o, f.N << 3 | (f.B == null ? 0 : 2)); Var(o, f.B == null ? f.V : f.B.Length); if (f.B != null) o.AddRange(f.B); } return o.ToArray(); }
        static Field Num(int n, long v) { return new Field { N = n, V = v }; }
        static Field Sub(int n, IEnumerable<Field> l) { return new Field { N = n, B = Pack(l) }; }
        static int Get(List<Field> l, int n) { var f = l.LastOrDefault(x => x.N == n && x.B == null); return f == null ? 0 : (int)f.V; }
        static List<Field> In(List<Field> l, int n) { var f = l.LastOrDefault(x => x.N == n && x.B != null); if (f == null) throw Hall.Odd(); return Parse(f.B); }
        static void Set(List<Field> l, int n, long v) { var f = l.FirstOrDefault(x => x.N == n && x.B == null); if (f != null) { f.V = v; return; } int at = l.FindIndex(x => x.N > n); l.Insert(at < 0 ? l.Count : at, Num(n, v)); }
        /// <summary>A repeated number may come one by one or packed together.</summary>
        static List<long> Many(List<Field> l, int n) { var o = new List<long>(); foreach (var f in l.Where(x => x.N == n)) if (f.B == null) o.Add(f.V); else { int i = 0; while (i < f.B.Length) o.Add(Var(f.B, ref i)); } return o; }

        // ---- distances: 14 bits over 4 mm, marked with 4000; one byte in old settings ----
        static int Um(int w) { double v = w >> 14 == 1 ? w & 0x3FFF : w < 256 ? w * 16383 / 255.0 : 0; return (int)Math.Round(v * 400 / 16383) * 10; }
        static int Code(int um) { return 0x4000 | (int)Math.Round(Math.Max(0, Math.Min(4000, um)) * 16383 / 4000.0, MidpointRounding.AwayFromZero); }

        // ---- what a profile holds ----
        class Rule { public bool On, Always; public int Down, Up; public bool Same(Rule o) { return On == o.On && (!On || Down == o.Down && Up == o.Up && Always == o.Always); } } // Always: also above the actuation point
        class Group { public List<int> Keys; public byte[] Value; }
        class Profile
        {
            public byte[] BaseRaw, QuickRaw, PressRaw; public List<Field> Head; public List<Group> Groups = new List<Group>(); public Dictionary<int, int> Own = new Dictionary<int, int>(); public Rule Usual;
            public Profile(byte[] b, byte[] q, byte[] a)
            {
                BaseRaw = b; QuickRaw = q; PressRaw = a; Head = In(Parse(b), 1); if (Get(Head, 1) == 0) throw Hall.Odd(); Usual = new Rule { On = Get(Head, 3) != 0, Down = Get(Head, 4), Up = Get(Head, 8), Always = Head.Any(f => f.N == 7) && Get(Head, 7) == 0 }; if (Usual.Up == 0) Usual.Up = Usual.Down;
                foreach (var f in Parse(q)) { if (f.N != 1 || f.B == null) throw Hall.Odd(); var g = Parse(f.B); var keys = Many(g, 1); if (keys.Any(k => k < 0 || k > 254)) throw Hall.Odd(); Groups.Add(new Group { Keys = keys.Select(k => (int)k).ToList(), Value = Pack(g.Where(x => x.N != 1)) }); }
                foreach (var f in Parse(a))
                {
                    if (f.B == null || f.N > 4) throw Hall.Odd(); var g = Parse(f.B); int row = 0;
                    if ((f.N & 1) == 0) foreach (long v in Many(g, 1)) { int bits = f.N == 4 ? 16 : 8, k = (int)(v & (1 << bits) - 1); if (k > 254) throw Hall.Odd(); Own[k] = (int)(v >> bits); }
                    else foreach (var r in g.Where(x => x.N == 1 && x.B != null)) { var line = f.N == 3 ? Many(Parse(r.B), 1) : (Parse(r.B).Where(x => x.N == 1 && x.B != null).Select(x => x.B).FirstOrDefault() ?? new byte[0]).Select(x => (long)x).ToList(); if (row > 7 || line.Count > 32) throw Hall.Odd(); for (int c = 0; c < line.Count; c++) if (line[c] != 0) Own[row << 5 | c] = (int)line[c]; row++; }
                }
            }
            public Rule Of(Group g) { var v = Parse(g.Value); if (!v.Any(x => x.N == 2 && x.B != null)) return new Rule { On = Get(v, 3) != 0, Down = Usual.Down, Up = Usual.Up, Always = Usual.Always }; var c = In(v, 2); int s = Get(c, 2); return new Rule { On = true, Down = Get(c, 1), Up = s == 0 ? Get(c, 1) : s, Always = Get(c, 3) != 0 }; }
            public Rule For(int id) { var g = Groups.LastOrDefault(x => x.Keys.Contains(id)); return g == null ? Usual : Of(g); }
            public int Act(int id) { int v; return Own.TryGetValue(id, out v) ? v : Get(Head, 1); }
            /// <summary>The meaning without the way it is packed, to compare what was sent with what is stored.</summary>
            public string Sum { get { return string.Join(";", Head.OrderBy(f => f.N).Where(f => f.B != null || f.V != 0).Select(f => f.N + "=" + (f.B == null ? f.V.ToString() : BitConverter.ToString(f.B)))) + "|" + string.Join(";", Groups.SelectMany(g => g.Keys).Distinct().OrderBy(k => k).Select(k => { var r = For(k); return k + ":" + r.On + r.Down + "," + r.Up + r.Always; })) + "|" + string.Join(";", Own.OrderBy(x => x.Key).Select(x => x.Key + ":" + x.Value)); } }
        }
        static Profile Load(IPipe p, Device d, int[] s) { return new Profile(Ask(p, d, 39, s[0], s[1]), Ask(p, d, 61, s[0], s[1]), Ask(p, d, 49, s[0], s[1])); }
        /// <summary>Special keys, each kept exactly as the keyboard sends it.</summary>
        static List<byte[]> Specials(IPipe p, Device d, int[] s)
        {
            var l = new List<byte[]>(); for (int i = 0; i < 8; i++) { var m = Parse(Ask(p, d, 52, s[0], s[1], l.Count)); var got = m.Where(f => f.N == 1 && f.B != null).Select(f => f.B).ToList(); l.AddRange(got); if (l.Count >= Get(m, 3)) return l; if (got.Count == 0) break; } throw Hall.Odd();
        }
        Pair Duel(byte[] item) // null: a key with some other job
        {
            var f = Parse(item); if (Get(f, 9) != 0 || !f.Any(x => x.N == 5 && x.B != null)) return null; var s = In(f, 5); int mode = ModeOf(Get(s, 2)), a = Get(f, 8), b = Get(s, 1); return mode < 0 || a == b || Array.IndexOf(ids, a) < 0 || Array.IndexOf(ids, b) < 0 ? null : new Pair { A = a, B = b, Mode = mode };
        }
        static bool Uses(byte[] item, int id) { var f = Parse(item); return Get(f, 8) == id || f.Any(x => (x.N == 4 || x.N == 5) && x.B != null && Get(Parse(x.B), 1) == id); }
        MagState State(Profile v, List<byte[]> special)
        {
            return new MagState { Ids = ids, Tunes = ids.Select(id => { var r = v.For(id); int a = Um(v.Act(id)); return new Tune { Act = a, Rel = a, Rapid = r.On, Down = Um(r.Down), Up = Um(r.Up) }; }).ToArray(), Pairs = special.Select(Duel).Where(x => x != null).ToList() };
        }

        // ---- layout ----
        static readonly int[][] Sixty = { // row 1 to 5 of the 60% models
            new[] { 41, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42 }, new[] { 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 49 }, new[] { 57, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 50, 40 }, new[] { 225, 100, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 0, 229 }, new[] { 224, 227, 226, 0, 0, 0, 44, 0, 0, 0, 230, 101, 228, Codes.Fn } };
        static int Hid(int c) { return c >= 1 && c <= 0x4F ? c + 3 : c == 0x51 ? 83 : c == 0x61 ? 100 : c >= 0x63 && c <= 0x6A ? c + 125 : c == 0x77 ? 101 : c == 0xE7 ? Codes.Fn : 0; }
        public static Definition Layout(IBus bus, Device d)
        {
            int model = d.Product & 0xFFF0; string name = "Wooting " + WootingHalls.Names[model]; if (d.Page != 0xFF55 || model >= 0x1500 || model != 0x1230 && model < 0x1310) throw new Hall.Elsewhere(name); // the UwU has three keys, the others speak an older language
            using (var p = bus.Open(d, true))
            {
                var v = Version(p, d); if (v[0] < 2 || v[0] == 2 && v[1] < 13) throw new Hall.Elsewhere(name); // distances were counted in another unit; the maker's page can update it
                var c = Ask(p, d, 19); if (c.Length < 6) throw Hall.Odd(); int shape = c[5]; Definition f; if (model < 0x1400 && model != 0x1230) { if (shape > 4 || shape == 2) throw new Hall.Elsewhere(name); f = Small(name, d, shape % 2 == (shape < 2 ? 1 : 0) && shape > 0, shape > 2); } else f = Large(name, d, Ask(p, d, 48, Slot(p, d)[0], Slot(p, d)[1], 0));
                f.Safe = v[0] == 2 && v[3] == 0 && (model == 0x1310 && v[1] == 14 || model == 0x1320 && v[1] == 13); return f; // the two models and versions on which others wrote, read back and restored settings
            }
        }
        /// <summary>60% models: fixed places. Shape 0 ANSI, 1 ISO, 3 and 4 the same with a space bar in three parts.</summary>
        static Definition Small(string name, Device d, bool iso, bool split)
        {
            var use = new Dictionary<int, int>(); for (int r = 0; r < 5; r++) for (int c = 0; c < 14; c++) { int k = Sixty[r][c]; if (k != 0 && !(iso ? k == 49 : k == 50 || k == 100)) use[r + 1 << 5 | c] = k; } if (split) { use[0xA4] = 0x9000; use[0xA8] = 0x9001; }
            var f = Definition.Standard(name, d, 256, use); Func<int, BoardKey> at = s => f.Keys.First(k => k.Col == s); Action<int, string, double, double, double> put = (s, l, x, y, w) => { var k = at(s); k.Label = l; k.X = x; k.Y = y; k.W = w; };
            if (iso) { var e = at(0x6D); put(0x6C, "#", e.X, e.Y, 1); put(0x6D, e.Label, e.X + 1, e.Y, e.W - 1); var s = at(0x80); put(0x81, "\\", s.X + 1.25, s.Y, 1); s.W = 1.25; }
            var b = at(0xA6); double bx = b.X; if (split) { put(0xA4, b.Label, bx, b.Y, 2.75); put(0xA8, b.Label, bx + 4, b.Y, 2.25); put(0xA6, "Fn", bx + 2.75, b.Y, 1.25); } for (int i = 0; i < 4; i++) at(0xAA + i).X = bx + 6.25 + i * 1.25; f.Arrange(0); return f;
        }
        /// <summary>Larger models: drawn from the keymap in use. The space bar fills several cells, of which only one is a switch.</summary>
        static Definition Large(string name, Device d, byte[] map)
        {
            var use = new Dictionary<int, int>(); var label = new Dictionary<int, string>(); var seen = new HashSet<int>(); int r = 0; var cells = new List<int[]>();
            foreach (var f in Parse(map).Where(x => x.N == 1 && x.B != null)) { var line = Parse(f.B).Where(x => x.N == 1 && x.B != null).Select(x => x.B).FirstOrDefault() ?? new byte[0]; if (r > 5 || line.Length > 21) throw Hall.Odd(); for (int c = 0; c < line.Length; c++) if (line[c] != 0xFF && line[c] != 0) cells.Add(new[] { r << 5 | c, line[c] }); r++; }
            var bar = cells.Where(x => x[1] == 0x29 && x[0] >> 5 == 5).Select(x => x[0]).ToList(); if (bar.Count > 1) { int keep = bar.Contains(0xA6) ? 0xA6 : bar[0]; cells.RemoveAll(x => bar.Contains(x[0]) && x[0] != keep); }
            foreach (var x in cells) { int k = Hid(x[1]); if (k == 0 || !seen.Add(k)) { use[x[0]] = 0x9000 + x[0]; label[x[0]] = k == 0 ? "···" : Codes.Short(k); } else use[x[0]] = k; } // two keys with one meaning would be drawn on top of each other
            var o = Definition.Standard(name, d, 256, use); foreach (var k in o.Keys) if (label.ContainsKey(k.Col)) k.Label = label[k.Col]; return o;
        }

        // ---- board ----
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                var v = Version(p, d); var s = Slot(p, d); var special = Specials(p, d, s);
                var m = new WootingKeys { Step = 50, MinAct = 100, MaxAct = 4000, RtStep = 50, MinRt = 100, MaxRt = 2350, Modes = new[] { Last, Neutral, First, Second }, Raw = new[] { 4, 1, 2, 3 }, ids = f.Keys.Select(Magnet.Id).ToArray() };
                var b = new Board { Mag = m, State = m.State(Load(p, d, s), special), Url = "https://wootility.io/", View = v[0] != 2 || v[3] != 0 || s[1] != 0 || (d.Product & 0xFFF0) == 0x1230 }; // test versions, program profiles and the Two HE, whose number pad cannot be told apart, are only shown
                m.MaxPairs = Math.Max(b.State.Pairs.Count, SpecialMax - (special.Count - b.State.Pairs.Count)); try { var z = new Glow(); b.Lights.Add(Glow.From(Ask(p, d, 50, s[0], s[1]))); b.Zones.Add(z); } catch { } return b;
            }
        }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { var s = Slot(p, d); return State(Load(p, d, s), Specials(p, d, s)); } }

        // ---- writing ----
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                var s = Slot(p, d); var v = Load(p, d, s); var special = Specials(p, d, s); if (s[1] != 0 || !State(v, special).Same(now)) throw new Exception("장치 값이 바뀌어 새로 읽었습니다. 다시 확인하세요.");
                if (!want.SameTunes(now)) Tunes(p, d, s, v, want, now); if (!want.SamePairs(now)) Pairs(p, d, s, special, want.Pairs);
            }
        }
        static void Store(IPipe p, Device d, int slot, byte[] quick, byte[] head, byte[] press)
        {
            foreach (int flags in new[] { 0, slot << 1 | 1 }) { if (head != null) { Send(p, d, Quick, flags, quick); Send(p, d, Base, flags, head); } if (press != null) Send(p, d, Press, flags, press); } // the group list always goes before the profile
        }
        void Tunes(IPipe p, Device d, int[] s, Profile v, MagState want, MagState now)
        {
            var top = Parse(v.BaseRaw); var head = Parse(Pack(v.Head)); foreach (int n in new[] { 1, 2, 3, 5 }) if (!head.Any(f => f.N == n)) Set(head, n, 0); // the keyboard refuses a profile without these
            var own = Distances(v, want, now, head); var quick = Rapids(v, want, now, head);
            byte[] press = own == null ? null : own.Count == 0 ? new byte[0] : Pack(new[] { Sub(4, own.OrderBy(x => x.Key).Select(x => Num(1, (long)x.Value << 16 | (uint)x.Key))) }), full = Pack(top.Select(f => f.N == 1 && f.B != null ? Sub(1, head) : f)); bool body = quick != null || !Pack(head).SequenceEqual(Pack(v.Head));
            var goal = new Profile(full, quick ?? v.QuickRaw, press ?? v.PressRaw); var shown = State(goal, new List<byte[]>()); for (int i = 0; i < ids.Length; i++) if (!want.Tunes[i].Rapid) { want.Tunes[i].Down = shown.Tunes[i].Down; want.Tunes[i].Up = shown.Tunes[i].Up; } // a key without rapid trigger has no sensitivity of its own
            if (goal.Sum == v.Sum) return;
            try { Store(p, d, s[0], quick ?? v.QuickRaw, body ? full : null, press); Hayen.Settle.For(30); if (Load(p, d, s).Sum != goal.Sum) throw new Exception("설정 적용 확인 실패"); }
            catch { try { Store(p, d, s[0], v.QuickRaw, body ? v.BaseRaw : null, press == null ? null : v.PressRaw); } catch { } throw; }
        }
        /// <summary>New list of keys with their own actuation point, or null. The common value moves into the profile when all keys agree or the list would get too long.</summary>
        Dictionary<int, int> Distances(Profile v, MagState want, MagState now, List<Field> head)
        {
            var act = new Dictionary<int, int>(); bool any = false; for (int i = 0; i < ids.Length; i++) { bool c = want.Tunes[i].Act != now.Tunes[i].Act; any |= c; act[ids[i]] = c ? Code(want.Tunes[i].Act) : v.Act(ids[i]); } if (!any) return null;
            int usual = Get(v.Head, 1); var own = new Dictionary<int, int>(v.Own); for (int i = 0; i < ids.Length; i++) if (want.Tunes[i].Act != now.Tunes[i].Act) { if (act[ids[i]] == usual) own.Remove(ids[i]); else own[ids[i]] = act[ids[i]]; }
            if (act.Values.Distinct().Count() == 1 || own.Count >= ListMax)
            {
                usual = act.Values.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key; Set(head, 1, usual); own = v.Own.Where(x => !act.ContainsKey(x.Key)).ToDictionary(x => x.Key, x => x.Value); foreach (var x in act) if (x.Value != usual) own[x.Key] = x.Value;
                if (own.Count >= ListMax) throw new Exception("고급 키 공간이 가득 찼습니다.");
            }
            return own;
        }
        /// <summary>New group list, or null. With any key on, the profile switch is on too and the keys that stay off are listed as off, as Wootility does it.</summary>
        byte[] Rapids(Profile v, MagState want, MagState now, List<Field> head)
        {
            bool some = want.Tunes.Any(t => t.Rapid); var rule = new Dictionary<int, Rule>(); var moved = new HashSet<int>();
            for (int i = 0; i < ids.Length; i++)
            {
                var w = want.Tunes[i]; var n = now.Tunes[i]; var old = v.For(ids[i]); bool depth = w.Down != n.Down || w.Up != n.Up;
                if (w.Rapid == n.Rapid && !(depth && (w.Rapid || !some))) { rule[ids[i]] = old; continue; }
                moved.Add(ids[i]); rule[ids[i]] = new Rule { On = w.Rapid, Always = old.Always, Down = w.Down == n.Down ? old.Down : Code(w.Down), Up = w.Up == n.Up ? old.Up : Code(w.Up) };
            }
            if (moved.Count == 0) return null;
            Func<Rule, string> name = r => r.Down + "," + r.Up + r.Always; var pool = rule.Values.Where(r => r.On || !some).ToList(); bool one = pool.Count == rule.Count && pool.Select(name).Distinct().Count() == 1;
            if (v.Usual.On && some && !one) { var few = Sort(v.Groups, moved, rule, v.Usual); if (few.Count <= GroupMax) return Bytes(few); }
            var usual = pool.GroupBy(name).OrderByDescending(g => g.Count()).First().First(); usual = new Rule { On = some, Down = usual.Down, Up = usual.Up, Always = usual.Always };
            Set(head, 3, some ? 1 : 0); if (usual.Down != v.Usual.Down) Set(head, 4, usual.Down); if (usual.Always != v.Usual.Always) Set(head, 7, usual.Always ? 0 : 1); if (usual.Up == usual.Down) head.RemoveAll(f => f.N == 8 && f.V != 0); else Set(head, 8, usual.Up);
            var all = Sort(v.Groups, new HashSet<int>(ids), rule, usual); if (all.Count > GroupMax) throw new Exception("고급 키 공간이 가득 찼습니다."); return Bytes(all);
        }
        /// <summary>Takes the keys out of their groups and files them again under their new rule; the other keys stay where they are.</summary>
        static List<Group> Sort(List<Group> old, HashSet<int> keys, Dictionary<int, Rule> rule, Rule usual)
        {
            var l = old.Select(g => new Group { Keys = g.Keys.Where(k => !keys.Contains(k)).ToList(), Value = g.Value }).Where(g => g.Keys.Count > 0).ToList();
            foreach (int k in keys.OrderBy(x => x))
            {
                var r = rule[k]; if (r.Same(usual)) continue; var c = new List<Field> { Num(1, r.Down) }; if (r.Up != r.Down) c.Add(Num(2, r.Up)); if (r.Always) c.Add(Num(3, 1)); var value = Pack(new[] { r.On ? Sub(2, c) : Num(3, 0) });
                var g = l.Find(x => x.Keys.Count < GroupKeys && x.Value.SequenceEqual(value)); if (g == null) l.Add(g = new Group { Keys = new List<int>(), Value = value }); g.Keys.Add(k);
            }
            return l;
        }
        static byte[] Bytes(List<Group> l) { return Pack(l.Select(g => new Field { N = 1, B = Pack(g.Keys.Select(k => Num(1, k))).Concat(g.Value).ToArray() })); }

        void Pairs(IPipe p, Device d, int[] s, List<byte[]> old, List<Pair> want)
        {
            var l = old.Where(i => { var x = Duel(i); return x == null || want.Any(x.Same); }).ToList(); var have = l.Select(Duel).Where(x => x != null).ToList();
            foreach (var x in want.Where(x => !have.Any(x.Same))) { if (l.Any(i => Uses(i, x.A) || Uses(i, x.B))) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); l.Add(Pack(new[] { Sub(5, new[] { Num(1, x.B), Num(2, Raw[x.Mode]), Num(3, 0) }), Num(8, x.A), Num(9, 0) })); }
            if (l.Count > SpecialMax || old.Count > SpecialMax) throw new Exception("고급 키 공간이 가득 찼습니다.");
            Action<List<byte[]>> put = m => { Send(p, d, Special, 0, Pack(m.Select(i => new Field { N = 1, B = i }).Concat(new[] { Num(2, 0), Num(3, m.Count) }))); Ask(p, d, 53, s[0]); }; Func<List<byte[]>, string> sum = m => string.Join("|", m.Select(i => BitConverter.ToString(i)));
            try { put(l); Hayen.Settle.For(30); if (sum(Specials(p, d, s)) != sum(l)) throw new Exception("설정 적용 확인 실패"); } catch { try { put(old); } catch { } throw; }
        }

        /// <summary>Overall brightness. Effects and the painted key colours stay as they are.</summary>
        class Glow : Zone
        {
            public Glow() { HasEffect = HasSpeed = HasColour = false; }
            public static Light From(byte[] core) { int b = Get(In(Parse(core), 1), 1); if (b > 255) throw Hall.Odd(); return new Light { Bright = b }; }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { var s = Slot(p, d); return From(Ask(p, d, 50, s[0], s[1])); } }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                if (w.Same(now)) return;
                using (var p = bus.Open(d, true))
                {
                    var s = Slot(p, d); if (s[1] != 0) throw new Exception("장치 값이 바뀌어 새로 읽었습니다. 다시 확인하세요."); Func<byte[][]> load = () => new[] { Ask(p, d, 50, s[0]), Ask(p, d, 35, s[0]), Ask(p, d, 36, s[0]) };
                    var old = load(); if (old[1].Length == 0 || old[2].Length == 0) throw Hall.Odd(); var m = Parse(old[0]); var head = In(m, 1); Set(head, 1, Math.Max(0, Math.Min(255, w.Bright))); var core = Pack(m.Select(f => f.N == 1 && f.B != null ? Sub(1, head) : f));
                    Action<byte[]> put = c => { Send(p, d, Core, 0, c); Send(p, d, Top, 0, old[1]); Send(p, d, Low, 0, old[2]); Ask(p, d, 8, s[0]); }; // storing copies the running colours too, so they are sent along
                    try { put(core); Hayen.Settle.For(30); var got = load(); if (!got[0].SequenceEqual(core) || !got[1].SequenceEqual(old[1]) || !got[2].SequenceEqual(old[2])) throw new Exception("설정 적용 확인 실패"); } catch { try { put(old[0]); } catch { } throw; }
                }
            }
        }
    }

    /// <summary>Simulated Wooting. Flash holds four profiles by question number, Ram the running one; it stores numbers packed, as the real firmware does.</summary>
    public class SimWootingKeys : IFake
    {
        readonly int product; public List<string> Log = new List<string>(); public Dictionary<int, byte[]>[] Flash = new Dictionary<int, byte[]>[4]; public Dictionary<int, byte[]> Ram; public byte[] Firmware = { 2, 14, 2 }; public byte Shape, Slot, Family; public int Deaf = -1, Refuse = -1, Bad; public int Page = 0xFF55;
        public static byte[] Hex(string s) { s = s.Replace(" ", ""); return Enumerable.Range(0, s.Length / 2).Select(i => Convert.ToByte(s.Substring(i * 2, 2), 16)).ToArray(); }
        public SimWootingKeys() : this(0x1312) { }
        public SimWootingKeys(int product)
        {
            this.product = product; string white = string.Concat(Enumerable.Repeat("FFFF03", 21)), row = "0A41" + "0A3F" + white;
            for (int i = 0; i < 4; i++) { var f = new Dictionary<int, byte[]>(); f[39] = Hex("0A14 0880B001 1001 1801 20CD8901 2800 3002 3801 4800"); f[61] = f[49] = f[52] = new byte[0]; f[35] = f[36] = Hex(row + row + row); f[50] = Hex("0A13 08FF01 10FFFF03 18FFFF03 20FFFF03 28FFFF03 22080A064A04087F1000"); f[48] = Map(); Flash[i] = f; }
            Ram = new Dictionary<int, byte[]>(Flash[0]);
        }
        static byte[] Map()
        {
            var o = new List<byte>(); foreach (var r in new[] { "26 FF 37 38 39 3A 3B 3C 3D 3E 3F 40 41 42 43 44 45", "32 1B 1C 1D 1E 1F 20 21 22 23 24 2A 2B 27 46 47 48", "28 11 17 05 12 14 19 15 09 0F 10 2C 2D 2E 49 4A 4B", "36 01 13 04 06 07 08 0A 0B 0C 30 31 FF 25 FF FF FF", "64 FF 1A 18 03 16 02 0E 0D 33 34 35 FF 68 FF 4F FF", "63 66 65 FF 29 29 29 29 29 FF 69 6A E7 67 4D 4E 4C" }) { o.AddRange(new byte[] { 0x0A, 23, 0x0A, 21 }); o.AddRange(Hex(r)); o.AddRange(new byte[] { 255, 255, 255, 255 }); } return o.ToArray();
        }
        public Device Device { get { return new Device { Path = "sim-wooting-" + product, Name = "Wooting", Vendor = 0x31E3, Product = product, Page = Page, Usage = 1, Input = 2047, Output = 2047, Feature = 8, FeatureIds = new[] { 1 } }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimWootingKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); static readonly int[] size = { 32, 62, 254, 510, 1022, 2046 };
            public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); }
            public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); if (n != 2047) throw new Exception("Unexpected HID size"); return q.Dequeue(); }
            void Reply(int cmd, int status, byte[] b) { var r = new byte[2047]; r[0] = (byte)(1 + size.TakeWhile(x => x < b.Length + 6).Count()); r[1] = 0xD1; r[2] = 0xDA; r[3] = (byte)cmd; r[4] = (byte)status; r[5] = (byte)b.Length; r[6] = (byte)(b.Length >> 8); b.CopyTo(r, 7); q.Enqueue(r); }
            public bool SetFeature(byte[] b)
            {
                s.Log.Add("F" + b[3].ToString("X2")); if (b.Length != 8 || b[0] != 1 || b[1] != 0xD1 || b[2] != 0xDA) { s.Bad++; return false; }
                var ev = new byte[2047]; ev[0] = 1; ev[1] = 0xEE; q.Enqueue(ev); Reply(0x49, 0x88, new byte[] { 8, 0 }); int c = b[3]; if (c == s.Refuse) { Reply(c, 0xAA, new byte[0]); return true; } // an event and an answer meant for Wootility come first
                if (c == 1) Reply(c, 0x88, s.Firmware); else if (c == 11) Reply(c, 0x88, new[] { s.Slot, s.Family }); else if (c == 19) Reply(c, 0x88, new byte[] { 0, 0, 0, 0, 0, s.Shape, 4 });
                else if (b[4] > 3 || b[5] != s.Family) { s.Bad++; Reply(c, 0xFF, new byte[0]); }
                else if (c == 8) { foreach (int a in new[] { 35, 36, 50 }) s.Flash[b[4]][a] = s.Ram[a]; Reply(c, 0x88, new byte[0]); } else if (c == 53) { s.Flash[b[4]][52] = s.Ram[52]; Reply(c, 0x88, new byte[0]); }
                else if (s.Flash[b[4]].ContainsKey(c)) Reply(c, 0x88, s.Flash[b[4]][c]); else { s.Bad++; Reply(c, 0xAA, new byte[0]); }
                return true;
            }
            static int Num(byte[] b, ref int i) { int v = 0, k = 0; do v |= (b[i] & 127) << 7 * k++; while (b[i++] > 127); return v; }
            /// <summary>Joins single numbers of field 1 into one packed field in front, inside every message with this tag.</summary>
            static byte[] Join(byte[] m, int tag)
            {
                var o = new List<byte>(); int i = 0; while (i < m.Length) { if (m[i++] != tag) throw new Exception("tag"); int n = Num(m, ref i), end = i + n; var keys = new List<byte>(); var rest = new List<byte>(); while (i < end) { int a = i, t = m[i++]; if (t == 8) { int v = i; Num(m, ref i); keys.AddRange(m.Skip(v).Take(i - v)); } else { int l = Num(m, ref i); if ((t & 7) == 2) i += l; if (t == 10) keys.AddRange(m.Skip(i - l).Take(l)); else rest.AddRange(m.Skip(a).Take(i - a)); } } if (i != end) throw new Exception("length"); var body = new List<byte> { 10 }; Put(body, keys.Count); body.AddRange(keys); body.AddRange(rest); o.Add((byte)tag); Put(o, body.Count); o.AddRange(body); } return o.ToArray();
            }
            static void Put(List<byte> o, int v) { for (; v > 127; v >>= 7) o.Add((byte)(v & 127 | 128)); o.Add((byte)v); }
            public void Write(byte[] b)
            {
                int n = b[5] | b[6] << 8; s.Log.Add("O" + BitConverter.ToString(b, 0, 7 + n)); int want = 1 + size.TakeWhile(x => x < n + 6).Count(); if (b.Length != 2047 || b[0] != want || b[1] != 0xD1 || b[2] != 0xDA || b.Skip(7 + n).Any(x => x != 0)) { s.Bad++; return; }
                int a = b[3] == 0x11 ? 39 : b[3] == 0x1D ? 61 : b[3] == 0x15 ? 49 : b[3] == 0x18 ? 52 : b[3] == 0x16 ? 50 : b[3] == 0x0E ? 35 : b[3] == 0x0F ? 36 : 0; if (a == 0 || b[4] != 0 && ((b[4] & 1) == 0 || b[4] > 7 || a == 50 || a == 35 || a == 36 || a == 52)) { s.Bad++; return; } if (b[3] == s.Deaf) { if (b[4] != 0) s.Deaf = -1; return; }
                var m = b.Skip(7).Take(n).ToArray(); try { if (a == 61) m = Join(m, 10); else if (a == 49) m = Join(m, 0x22); else if (a == 39 && !(m[0] == 10 && m[2] == 8 && m[6] == 16 && m[8] == 24)) throw new Exception("incomplete"); } catch { s.Bad++; return; } if (b[4] == 0) s.Ram[a] = m; else s.Flash[b[4] >> 1][a] = m;
            }
        }
    }
}
