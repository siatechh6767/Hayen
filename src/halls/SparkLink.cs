using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Hayen
{
    /// <summary>Keyboards on the SparkLink KB2 platform (Wallhack K-001, AULA WIN 60 and 68 HE MAX) and the Epomaker G84 HE, which speaks another language.</summary>
    public static class SparkLinkHalls
    {
        static bool Port(Device d) { return d.Page == 0xFFA0 && d.Usage == 1 && d.Input == 65 && d.Output == 65; }
        public static readonly Hall[] List =
        {
            new Hall { Url = "https://terminal.wallhack.com/", Owns = d => (d.Vendor == 0x3879 || d.Vendor == 0x1CAA && d.Product == 0x0806) && Port(d), Layout = SparkLinkKeys.Layout, Board = SparkLinkKeys.Board },
            new Hall { Url = "https://magnet.aulastar.com/", Owns = d => d.Vendor == 0x1CA2 && (d.Product == 0x1901 || d.Product == 0x1902) && Port(d), Layout = SparkLinkKeys.Layout, Board = SparkLinkKeys.Board },
            new Hall { Url = "https://epomaker.com/", Owns = d => d.Vendor == 0x39AB && d.Product == 0x9016 && d.Page == 0xFFFF && d.Usage == 2 && d.Feature == 65, Layout = (b, d) => { try { return SparkLinkEpoKeys.Layout(b, d); } catch (SparkLinkEpoKeys.Other) { return RongYuanKeys.Layout(b, d); } }, Board = (b, d, f) => f.Model == "" ? SparkLinkEpoKeys.Board(b, d, f) : RongYuanKeys.Board(b, d, f) }
        };
    }

    /// <summary>
    /// 64-byte frames: 5C, length, command, check, data. Everything about a key is a numbered 16-bit field, and the key's address is what it types from the factory, so a key's number here is that code.
    /// The two makers use the fields differently. Wallhack: the newest change is kept by itself, and keys that share a value belong to a numbered group (fields FE and FF) which its own page relies on.
    /// AULA: no groups, but dead zones, and a save order at the end. Calibration, reset, profile and firmware commands are not implemented on purpose.
    /// </summary>
    public class SparkLinkKeys : Magnet
    {
        const int Base = 0, Above = 1, Act = 4, Mode = 8, Down = 0x14, Up = 0x15, Top = 0x16, Bottom = 0x17, RapidSet = 0xFE, ActSet = 0xFF, Socd = 8, Unset = 0xFFFF; // fields of a key; Base and Above are what it types alone and with Fn; Socd is the job number in the mode field
        static readonly int[] Hz = { 8000, 4000, 2000, 1000, 500, 250, 125 };
        bool aula; int[] fields, ids; List<Pair> told = new List<Pair>(); // told: which way round pairs were last written, because the keyboard may report them the other way round

        // ---- transport ----
        /// <summary>One open connection. Only the commands listed in Allowed can leave it.</summary>
        public class Link : IDisposable
        {
            readonly IPipe p; readonly Device d; public readonly bool Aula;
            public Link(IBus bus, Device dev) { d = dev; Aula = dev.Vendor == 0x1CA2; p = bus.Open(dev, true); }
            public void Dispose() { p.Dispose(); }
            static readonly byte[] Hello = { 1, 2, 3, 4, 0xFF, 0xFF };
            bool Allowed(int cmd, byte[] q)
            {
                int n = q.Length; if (cmd == 1) return q.SequenceEqual(Hello); if (cmd == 0x2B) return n == 3 && q[0] == 0; if (cmd == 0x29) return Aula && n == 15 && q.All(b => b == 0);
                if (cmd == 0) return Aula && n > 2 && q[n - 1] == 0xFF && q[n - 2] == 0xFF && (n == 3 && (q[0] == 1 || q[0] == 2 || q[0] == 0x25 || q[0] == 0x26) || n == 4 && q[0] == 0x50 && q[1] <= 7); // the other orders include reset, calibration and profiles
                if (cmd == 0x2C) return q[0] < 2 && n == (Aula ? 11 : 10); if (cmd == 0x18) return Aula && (q[0] == 0 && n == 44 || q[0] == 1 && n == 45); if (cmd != 0x23 || n % 4 != 1 || n < 5 || n > 57 || q[0] > 1) return false;
                for (int i = 1; q[0] == 1 && i < n; i += 4) { int f = q[i + 1]; bool pad = Aula && q[i] == 0 && f == 0 && q[i + 2] == 0 && q[i + 3] == 0; if (!pad && (q[i] == 0 || !(Remaps(q, i) || f == Act || f == Mode || f == Down || f == Up || (Aula ? f == Top || f == Bottom : f == RapidSet || f == ActSet)))) return false; }
                return true;
            }
            /// <summary>Assignments: only plain keys, never on the Fn key, and not at all on the WIN 60, where the app does not ask its owner first and nobody has reported trying it.</summary>
            bool Remaps(byte[] q, int i) { return d.Product != 0x1902 && (q[i + 1] == Base || q[i + 1] == Above) && q[i] != FnKey && q[i + 3] == 0 && Plain(q[i + 2]); }
            static byte Check(byte[] f, int at) { int n = f[at + 1]; return (byte)(0x35 + 0x5C + n + f[at + 2] + (n > 0 ? f[at + 3 + n] : 0)); }
            /// <summary>Sends one frame and returns the data of the answer that belongs to it.</summary>
            public byte[] Ask(int cmd, Func<byte[], bool> mine, byte[] q, int ms = 1000)
            {
                if (!Allowed(cmd, q)) throw new Exception("Command not allowed"); var s = new byte[d.Output]; s[1] = 0x5C; s[2] = (byte)q.Length; s[3] = (byte)cmd; q.CopyTo(s, 5); s[4] = Check(s, 1); p.Write(s); byte[] got = null; bool no = false;
                Hall.Wait(p, d.Input, ms, r => { if (r[1] != 0x5C || r[2] > 60 || r[4] != Check(r, 1)) return false; if (r[3] == 0xFF) return no = true; if (r[3] != (cmd | 0x80)) return false; got = r.Skip(5).Take(r[2]).ToArray(); return got.Length > 0 && mine(got); });
                if (no) throw new Exception("키보드가 요청을 거부함"); return got;
            }
            public byte[] Order(params byte[] q) { return Ask(0, r => r.Length > 2 && r[1] == q[0], q.Concat(new byte[] { 0xFF, 0xFF }).ToArray()); }
            public byte[] Greet() { return Ask(1, r => r.Length > 26, Hello); }

            /// <summary>Reads fields, addressed as key * 256 + field.</summary>
            public Dictionary<int, int> Get(IEnumerable<int> at)
            {
                var all = at.ToArray(); var v = new Dictionary<int, int>(); int per = Aula ? 14 : 1; // each as the maker's page or the checked tool asks
                for (int i = 0; i < all.Length; i += per)
                {
                    var q = Enumerable.Repeat((byte)0xFF, Aula ? 57 : 5).ToArray(); q[0] = 0; int n = Math.Min(per, all.Length - i); for (int j = 0; j < (Aula ? 14 : 1); j++) { q[4 + j * 4] = 0; if (j < n) { q[1 + j * 4] = (byte)(all[i + j] >> 8); q[2 + j * 4] = (byte)all[i + j]; q[3 + j * 4] = 0; } }
                    int from = i; var r = Ask(0x23, x => Echo(x, all, from, n), q); for (int j = 0; j < n; j++) v[all[i + j]] = r[3 + j * 4] | r[4 + j * 4] << 8;
                }
                return v;
            }
            static bool Echo(byte[] r, int[] at, int from, int n) { if (r.Length < 1 + n * 4) return false; for (int j = 0; j < n; j++) if ((r[1 + j * 4] << 8 | r[2 + j * 4]) != at[from + j]) return false; return true; }
            /// <summary>Writes fields. The fields of one key stay in one frame.</summary>
            public void Put(List<KeyValuePair<int, int>> l, int per)
            {
                for (int i = 0; i < l.Count; )
                {
                    int n = 0; while (i + n < l.Count) { int k = l[i + n].Key >> 8, m = 1; while (i + n + m < l.Count && l[i + n + m].Key >> 8 == k) m++; if (n > 0 && n + m > per) break; n += Math.Min(m, per); if (n >= per) break; }
                    var q = new byte[Aula ? 57 : 1 + 4 * n]; q[0] = 1; for (int j = 0; j < n; j++) { var x = l[i + j]; q[1 + j * 4] = (byte)(x.Key >> 8); q[2 + j * 4] = (byte)x.Key; q[3 + j * 4] = (byte)x.Value; q[4 + j * 4] = (byte)(x.Value >> 8); }
                    int from = i; var all = l.Select(x => x.Key).ToArray(); Ask(0x23, x => Echo(x, all, from, n), q); i += n;
                }
            }
            /// <summary>What a key's SOCD entry says. Bytes 1 and 2 are the two keys.</summary>
            public byte[] Row(int key) { var q = new byte[Aula ? 11 : 10]; q[1] = (byte)key; if (!Aula) q[2] = 0xFF; return Ask(0x2C, r => r.Length >= q.Length && (r[1] == key || r[2] == key || r[1] == 0), q); }
            public void PutRow(byte[] row) { var q = row.Take(Aula ? 11 : 10).ToArray(); q[0] = 1; Ask(0x2C, r => true, q); }
            public void Save() { if (!Aula) return; var r = Order(2); if (r.Length < 4 || r[0] != 0 || r[2] != 0xFF || r[3] != 0xFF) throw new Exception("키보드가 요청을 거부함"); }
        }

        // ---- identity ----
        class Who { public string Name, Firmware; public bool Safe, Known; }
        static string Text(byte[] r, int at, int n) { return at + n > r.Length ? "" : Encoding.ASCII.GetString(r, at, n).Split('\0')[0].Trim(); }
        static Who Meet(Link k, Device d)
        {
            var r = k.Greet(); int at = 9 + r[8]; if (r[7] == 0xFF || at >= r.Length) throw Hall.Odd(); var w = new Who { Firmware = Text(r, at + 1, r[at]) }; if (!w.Firmware.StartsWith("App", StringComparison.Ordinal)) throw Hall.Odd(); // anything else is the firmware loader
            if (!k.Aula) { w.Known = true; w.Name = d.Product == 0x0806 ? "Wallhack K-001" : "Wallhack"; /* never Safe: a K-001A cannot be told from the K-001 the changes were checked on */ return w; }
            var name = k.Order(0x26); string want = d.Product == 0x1902 ? "WIN 60 HE MAX" : "WIN 68 HE MAX"; if (Text(name, 2, name.Length - 2) != want) throw Hall.Odd(); w.Name = "AULA " + want;
            var v = k.Order(1); w.Known = v.Length > 3 && v[0] == 0 && v[2] == 9 && v[3] == 1; w.Safe = w.Known && d.Product == 0x1902; return w; // protocol 1.0.9: the only one the byte layout is published for
        }
        static int[] Matrix(Link k)
        {
            var l = new List<int>(); for (int a = 0; a < 6; a += 2) { byte x = (byte)a, y = (byte)(a + 1); var r = k.Ask(0x2B, q => q.Length >= 45 && q[1] == x && q[23] == y, new byte[] { 0, x, y }); l.AddRange(r.Skip(2).Take(21).Concat(r.Skip(24).Take(21)).Select(b => (int)b)); }
            l.RemoveAll(b => b == 0); if (l.Distinct().Count() != l.Count || l.Count > 120) throw Hall.Odd(); return l.ToArray();
        }
        public static Definition Layout(IBus bus, Device d)
        {
            using (var k = new Link(bus, d))
            {
                var w = Meet(k, d); var f = Definition.Standard(w.Name, d, 256, Matrix(k).ToDictionary(u => u, u => u == FnKey ? Codes.Fn : u)); f.Safe = w.Safe;
                if (!k.Aula) foreach (var x in f.Keys) x.Label = x.Col == 0xFA ? "AP" : x.Col == 0xFB ? "RT" : x.Col == 0xFC ? "Light" : x.Col == 0xD6 ? "Play" : x.Label; return f; // its own keys around the knob
            }
        }
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var k = new Link(bus, d))
            {
                var w = Meet(k, d); var m = new SparkLinkKeys { aula = k.Aula, ids = f.Keys.Select(Magnet.Id).ToArray(), Step = 10, RtStep = 10, MinAct = 100, MaxAct = 3500, MinRt = 100, MaxRt = 3500, Modes = new[] { Last, First, Second }, Raw = new[] { 0, 1, 2 }, fields = new[] { Mode, Act, Down, Up, ActSet, RapidSet } };
                var b = new Board { Mag = m, View = !w.Known };
                if (k.Aula)
                {
                    var r = k.Order(0x25); if (r.Length < 7) throw Hall.Odd(); int step = r[2], least = r[3] | r[4] << 8, most = r[5] | r[6] << 8; if (step < 1 || step > 100 || most < 1000 || most > 6000 || least >= most) throw Hall.Odd();
                    m.Step = m.RtStep = step; m.MinAct = Math.Max(100, least); m.MaxAct = m.MaxRt = most / step * step; m.MinRt = Math.Max(1, least); m.HasTop = m.HasBottom = true; m.MaxDead = 1000; m.fields = new[] { Mode, Act, Down, Up, Top, Bottom }; m.Modes = new[] { Last, First, Second, Neutral }; m.Raw = new[] { 0, 1, 2, 3 };
                    if (!w.Known) m.MaxPairs = 0;
                }
                if (w.Known && !w.Safe) b.Keys = new SparkLinkMap { Layers = 2, ids = m.ids }; // see Remaps
                b.State = m.Look(k).State; if (!k.Aula || !w.Known) return b;
                try { var r = k.Order(0x50, 7); if (r[0] == 0 && r[2] < Hz.Length) { b.Rates = Hz.Reverse().ToArray(); b.Rate = Hz[r[2]]; b.SetRate = SetHz; } } catch { }
                try { var z = new Glow(); var l = Glow.From(Glow.Get(k)); b.Zones.Add(z); b.Lights.Add(l); } catch { }
                return b;
            }
        }

        // ---- keys ----
        const int FnKey = 1; // its address on both makers' keyboards
        /// <summary>Keyboard page usages. Higher numbers are the makers' own, like the keys around the knob of the K-001.</summary>
        static bool Plain(int c) { return c >= 4 && c <= 0xA4 || c >= 224 && c <= 231; }
        /// <summary>The assignment is a 16-bit field of its own for each layer, addressed by the factory code, which a change does not touch. A key with an advanced job is left alone on both layers.</summary>
        public class SparkLinkMap : KeyMap
        {
            public int[] ids;
            static int Code(int key, int v, int mode) { return key == FnKey || v == 0xF001 ? Codes.Fn : Job(mode) != 0 ? Codes.Other : v < 2 || Plain(v) ? v : Codes.Other; }
            public override int[] Read(IBus bus, Device d, int layer, int cols)
            {
                var m = new int[Math.Max(cols, 256)]; using (var k = new Link(bus, d)) { var v = k.Get(ids.SelectMany(u => new[] { u << 8 | layer, u << 8 | Mode })); foreach (int u in ids) m[u] = Code(u, v[u << 8 | layer], v[u << 8 | Mode]); } return m;
            }
            public override int Get(IBus bus, Device d, int layer, int slot)
            {
                if (Array.IndexOf(ids, slot) < 0) throw new Exception("Invalid key"); using (var k = new Link(bus, d)) { var v = k.Get(new[] { slot << 8 | layer, slot << 8 | Mode }); return Code(slot, v[slot << 8 | layer], v[slot << 8 | Mode]); }
            }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (slot == FnKey) throw new Exception("키보드가 잠근 키입니다."); if (!Plain(code) || Array.IndexOf(ids, slot) < 0) throw new Exception("이 키보드에는 지정할 수 없는 키입니다.");
                int at = slot << 8 | layer; var all = new[] { Base, Above, Act, Mode, Down, Up }.Select(f => slot << 8 | f).ToArray(); Dictionary<int, int> old;
                using (var k = new Link(bus, d)) { if (!Meet(k, d).Known) throw Hall.Odd(); old = k.Get(all); } if (Job(old[slot << 8 | Mode]) != 0 || !Plain(old[at])) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); if (old[at] == code) return;
                try { using (var k = new Link(bus, d)) { Send(k, at, code); var now = k.Get(all); if (all.Any(x => now[x] != (x == at ? code : old[x]))) throw new Exception("설정 적용 확인 실패"); } }
                catch { try { Settle.For(300); using (var k = new Link(bus, d)) { Meet(k, d); Send(k, at, old[at]); } } catch { } throw; }
            }
            static void Send(Link k, int at, int code) { k.Put(new List<KeyValuePair<int, int>> { new KeyValuePair<int, int>(at, code) }, 1); k.Save(); }
        }

        // ---- polling rate ----
        /// <summary>Any write here restarts the keyboard's USB connection, often before it answers, so the result is read over a new one.</summary>
        static void SetHz(IBus bus, Device d, int hz)
        {
            int to = Array.IndexOf(Hz, hz); if (to < 0) throw new Exception("폴링레이트 미확인");
            using (var k = new Link(bus, d)) { if (!Meet(k, d).Known) throw Hall.Odd(); var r = k.Order(0x50, 7); if (r[0] != 0 || r[2] >= Hz.Length) throw new Exception("폴링레이트 미확인"); if (r[2] == to) return; k.Save(); try { k.Order(0x50, (byte)to); } catch { } }
            for (int i = 0; i < 32; i++)
            {
                Settle.For(250); int now; try { using (var k = new Link(bus, d)) { Meet(k, d); now = k.Order(0x50, 7)[2]; if (now == to) { k.Save(); return; } } } catch { continue; }
                if (i > 7) break; // back again and still at the old rate
            }
            throw new Exception("설정 적용 확인 실패");
        }

        // ---- switches ----
        class Seen { public Dictionary<int, int> Raw; public Dictionary<int, byte[]> Rows = new Dictionary<int, byte[]>(); public MagState State; }
        static int Touch(int mode) { return mode >> 4 & 15; }
        static int Job(int mode) { return mode & 15; }
        Seen Look(Link k)
        {
            var s = new Seen { Raw = k.Get(ids.SelectMany(u => fields.Select(f => u << 8 | f))) }; int[] shared = null; var raw = s.Raw;
            if (aula && ids.Any(u => Touch(raw[u << 8 | Mode]) == 0)) { var g = k.Ask(0x29, r => r.Length >= 9, new byte[15]); shared = new[] { g[3] | g[4] << 8, g[5] | g[6] << 8, g[7] | g[8] << 8 }; } // keys without values of their own follow these
            var t = ids.Select(u =>
            {
                Func<int, int> at = f => raw[u << 8 | f]; int touch = Touch(at(Mode)); var x = new Tune { Act = at(Act), Down = Far(at(Down)), Up = Far(at(Up)), Rapid = touch >= 2 };
                if (aula) { x.Top = Real(at(Top), 0); x.Bottom = Real(at(Bottom), 0); if (touch == 0) { x.Act = shared[0]; x.Top = Real(shared[1], 0); x.Bottom = Real(shared[2], 0); } } x.Rel = x.Act; return x;
            }).ToArray();
            s.State = new MagState { Ids = ids, Tunes = t }; if (MaxPairs == 0) return s;
            foreach (int u in ids.Where(u => Job(raw[u << 8 | Mode]) == Socd)) // only keys that say so are asked
            {
                var r = k.Row(u); s.Rows[u] = r; int a = r[1], b = r[2], mode = ModeOf(r[8]); if (a == b || a != u && b != u || Array.IndexOf(ids, a) < 0 || Array.IndexOf(ids, b) < 0 || mode < 0 || Job(raw[a << 8 | Mode]) != Socd || Job(raw[b << 8 | Mode]) != Socd || s.State.Pairs.Any(p => p.Uses(a) || p.Uses(b))) continue;
                if (told.Any(p => p.A == b && p.B == a)) { int c = a; a = b; b = c; mode = mode == 1 ? 2 : mode == 2 ? 1 : mode; } s.State.Pairs.Add(new Pair { A = a, B = b, Mode = mode });
            }
            return s;
        }
        static int Real(int v, int none) { return v == Unset ? none : v; }
        static int Far(int v) { return v == Unset || v == 0 ? 200 : v; } // never set: offer a calm distance instead of the finest one
        public override MagState Read(IBus bus, Device d) { using (var k = new Link(bus, d)) return Look(k).State; }

        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            if (want.Same(now)) return; Seen old; var gone = now.Pairs.Where(p => !want.Pairs.Any(p.Same)).ToList(); var fresh = want.Pairs.Where(p => !now.Pairs.Any(p.Same)).ToList(); var before = told; var touched = new HashSet<int>();
            using (var k = new Link(bus, d)) { if (!Meet(k, d).Known) throw Hall.Odd(); old = Look(k); }
            if (!old.State.Same(now)) throw new Exception("설정 적용 확인 실패"); var cur = new Dictionary<int, int>(old.Raw);
            foreach (int u in fresh.SelectMany(p => new[] { p.A, p.B })) if (Job(cur[u << 8 | Mode]) != 0 && !gone.Any(p => p.Uses(u))) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다.");
            foreach (var p in fresh) if (p.Mode < 0 || p.Mode >= Modes.Length) throw Hall.Odd();
            for (int i = 0; i < ids.Length; i++) if (!want.Tunes[i].Same(now.Tunes[i]) && Touch(cur[ids[i] << 8 | Mode]) > 4) throw Hall.Odd();
            Action<List<KeyValuePair<int, int>>, int, int, bool> set = (l, at, v, always) => { if (!always && cur[at] == v) return; l.Add(new KeyValuePair<int, int>(at, v)); cur[at] = v; touched.Add(at >> 8); };
            try
            {
                using (var k = new Link(bus, d))
                {
                    var free = new List<KeyValuePair<int, int>>(); foreach (int u in gone.SelectMany(p => new[] { p.A, p.B })) set(free, u << 8 | Mode, cur[u << 8 | Mode] & 0xFFF0, false); k.Put(free, 14); // a pair ends when both keys lose the job
                    var l = new List<KeyValuePair<int, int>>(); for (int i = 0; i < ids.Length; i++) if (!want.Tunes[i].Same(now.Tunes[i])) if (aula) Own(l, set, cur, ids[i], want.Tunes[i], now.Tunes[i]); else Template(l, set, cur, ids[i], want.Tunes[i], now.Tunes[i]);
                    k.Put(l, aula ? 14 : 12); if (!aula) { var g = new List<KeyValuePair<int, int>>(); Groups(g, set, cur, want, now); k.Put(g, 1); } // groups last, one at a time
                    foreach (var p in fresh) { foreach (int u in new[] { p.A, p.B }) { cur[u << 8 | Mode] = cur[u << 8 | Mode] & 0xFFF0 | Socd; touched.Add(u); } k.PutRow(Entry(p, old)); } // the keyboard marks both keys itself
                    told = want.Pairs.Select(p => new Pair { A = p.A, B = p.B, Mode = p.Mode }).ToList(); k.Save(); var after = Look(k); if (!after.State.Same(want) || touched.Any(u => fields.Any(f => after.Raw[u << 8 | f] != cur[u << 8 | f]))) throw new Exception("설정 적용 확인 실패");
                }
            }
            catch { told = before; try { Settle.For(300); Restore(bus, d, old, touched); } catch { } throw; }
        }
        /// <summary>AULA: a key with its own values. Only fields that differ are sent.</summary>
        void Own(List<KeyValuePair<int, int>> l, Action<List<KeyValuePair<int, int>>, int, int, bool> set, Dictionary<int, int> cur, int u, Tune w, Tune n)
        {
            int m = cur[u << 8 | Mode], touch = Touch(m), to = w.Rapid ? touch >= 2 ? touch : 2 : 1; bool shared = touch == 0; set(l, u << 8 | Mode, (m & 0xFF0F) + (to << 4), false);
            Action<int, int, int, bool> one = (f, v, was, need) => { if (v != was || shared || need) set(l, u << 8 | f, v, false); }; one(Act, w.Act, n.Act, false); one(Down, w.Down, n.Down, w.Rapid); one(Up, w.Up, n.Up, w.Rapid); one(Top, w.Top, n.Top, false); one(Bottom, w.Bottom, n.Bottom, false);
        }
        /// <summary>Wallhack: the four values of a key always travel together, as its own page and the checked tool send them.</summary>
        void Template(List<KeyValuePair<int, int>> l, Action<List<KeyValuePair<int, int>>, int, int, bool> set, Dictionary<int, int> cur, int u, Tune w, Tune n)
        {
            int m = cur[u << 8 | Mode], touch = Touch(m), to = touch; if (w.Rapid && (!n.Rapid || w.Down != n.Down || w.Up != n.Up)) to = touch == 4 ? 4 : 3; else if (!w.Rapid && (n.Rapid || touch == 0 && w.Act != n.Act)) to = 1; // 4 is 3 with continuous rapid trigger, which stays on
            if (to != 0) set(l, u << 8 | Mode, (m & 0xFF0F) + (to << 4), true); set(l, u << 8 | Act, w.Act, true); set(l, u << 8 | Down, w.Down, true); set(l, u << 8 | Up, w.Up, true);
        }
        /// <summary>
        /// Wallhack: keeps the groups true. A group moves on as a whole when exactly its members changed; keys that now match the ungrouped rest leave their group; any others form a new group.
        /// Actuation and rapid trigger are grouped separately, and a key without rapid trigger is in no rapid trigger group.
        /// </summary>
        void Groups(List<KeyValuePair<int, int>> l, Action<List<KeyValuePair<int, int>>, int, int, bool> set, Dictionary<int, int> cur, MagState want, MagState now)
        {
            var all = Enumerable.Range(0, ids.Length).ToArray(); var act = all.Where(i => want.Tunes[i].Act != now.Tunes[i].Act).ToArray(); Sort(l, set, cur, ActSet, act, i => (long)want.Tunes[i].Act, free => free.Max(i => now.Tunes[i].Act));
            var rapid = all.Where(i => want.Tunes[i].Rapid != now.Tunes[i].Rapid || want.Tunes[i].Down != now.Tunes[i].Down || want.Tunes[i].Up != now.Tunes[i].Up).ToArray(); foreach (int i in rapid.Where(i => !want.Tunes[i].Rapid)) set(l, ids[i] << 8 | RapidSet, 0, false);
            Sort(l, set, cur, RapidSet, rapid.Where(i => want.Tunes[i].Rapid).ToArray(), i => want.Tunes[i].Down * 65536L + want.Tunes[i].Up, free => free.Max(i => now.Tunes[i].Down) * 65536L + free.Max(i => now.Tunes[i].Up), rapid);
        }
        void Sort(List<KeyValuePair<int, int>> l, Action<List<KeyValuePair<int, int>>, int, int, bool> set, Dictionary<int, int> cur, int field, int[] changed, Func<int, long> value, Func<int[], long> rest, int[] skip = null)
        {
            var was = ids.Select(u => cur[u << 8 | field]).ToArray(); int next = was.Max() + 1; var free = Enumerable.Range(0, ids.Length).Where(i => was[i] == 0 && !(skip ?? changed).Contains(i)).ToArray();
            foreach (var g in changed.GroupBy(value).ToArray())
            {
                int own = was[g.First()]; if (own != 0 && Enumerable.Range(0, ids.Length).Where(i => was[i] == own).OrderBy(i => i).SequenceEqual(g.OrderBy(i => i))) continue;
                int to = free.Length > 0 && rest(free) == g.Key ? 0 : next; if (to > 0xFFFE) throw Hall.Odd(); if (to != 0) next++; foreach (int i in g) set(l, ids[i] << 8 | field, to, false);
            }
        }
        byte[] Entry(Pair p, Seen old)
        {
            byte a = (byte)p.A, b = (byte)p.B, mode = (byte)Raw[p.Mode]; if (!aula) return new byte[] { 1, a, b, 0, b, a, 0, 0, mode, 0 };
            byte[] r; var q = new byte[] { 1, a, b, 0, 0, 0, 0, 0, mode, 0, 0 }; if (old.Rows.TryGetValue(p.A, out r) && (r[1] == b || r[2] == b)) { q[9] = r[9]; q[10] = r[10]; } return q; // the delay between the two keys stays as it was
        }
        /// <summary>Puts every touched key back over a fresh connection: values first, then pairs, then groups.</summary>
        void Restore(IBus bus, Device d, Seen old, HashSet<int> touched)
        {
            using (var k = new Link(bus, d))
            {
                Meet(k, d); var now = k.Get(touched.SelectMany(u => fields.Select(f => u << 8 | f))); var l = new List<KeyValuePair<int, int>>(); var g = new List<KeyValuePair<int, int>>(); foreach (int u in touched) foreach (int f in fields) { int at = u << 8 | f; if (now[at] != old.Raw[at]) (f == ActSet || f == RapidSet ? g : l).Add(new KeyValuePair<int, int>(at, old.Raw[at])); }
                k.Put(l, aula ? 14 : 12); var done = new HashSet<int>(); foreach (var x in old.Rows) if (touched.Contains(x.Key) && old.State.Pairs.Any(p => p.Uses(x.Key)) && done.Add(x.Value[1])) if (done.Add(x.Value[2])) k.PutRow(x.Value); k.Put(g, 1); k.Save();
            }
        }

        // ---- lighting (AULA) ----
        /// <summary>One 45-byte record: seven colours, flags, brightness, effect, speed, sleep, and which colour is used. The sources name the effects differently, so they are numbered.</summary>
        public class Glow : Zone
        {
            const int Colours = 5, Flags = 37, Level = 38, Kind = 39, Pace = 40, Still = 42, Moving = 43, Dark = 22;
            public Glow() { MaxBright = MaxSpeed = 4; HasMany = true; Values = Enumerable.Range(0, 23).ToArray(); Effects = Values.Select(v => v == 0 ? "단색" : v == 21 ? "사용자 지정" : v == Dark ? "꺼짐" : "Effect " + v).ToArray(); }
            public static byte[] Get(Link k) { var q = new byte[44]; for (int i = 0; i < 7; i++) q[8 + i * 4] = 0xFF; var r = k.Ask(0x18, x => x.Length == 45, q); if (r[Level] > 4 || r[Kind] > 21 || r[Pace] > 4 || r[Still] > 6 || r[Moving] > 7) throw Hall.Odd(); return r; }
            static int Slot(byte[] r) { int s = r[r[Kind] == 0 ? Still : Moving]; return s > 6 ? 0 : s; }
            static void Hue(byte[] r, int slot, out int h, out int s) { int at = Colours + slot * 4; Tint.Split(r[at + 2], r[at + 1], r[at], out h, out s); }
            public static Light From(byte[] r) { var l = new Light { Effect = (r[Flags] & 1) == 0 ? Dark : r[Kind], Bright = r[Level], Speed = r[Pace], Many = r[Kind] != 0 && r[Moving] == 7 }; Hue(r, Slot(r), out l.Hue, out l.Sat); return l; }
            public override Light Read(IBus bus, Device d) { using (var k = new Link(bus, d)) return From(Get(k)); }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                using (var k = new Link(bus, d))
                {
                    if (!Meet(k, d).Known) throw Hall.Odd(); var old = Get(k); var r = (byte[])old.Clone(); if (w.Effect == Dark) r[Flags] &= 0xFE; else { r[Flags] |= 1; r[Kind] = (byte)w.Effect; } r[Level] = (byte)w.Bright; r[Pace] = (byte)w.Speed;
                    if (r[Kind] != 0) { if (w.Many) r[Moving] = 7; else if (r[Moving] == 7) r[Moving] = 0; }
                    if (!w.Many) // a colour already in the palette is picked, otherwise the used place takes the new one
                    {
                        int h, s, use = Slot(r); Hue(r, use, out h, out s); if (h != w.Hue || s != w.Sat) { int hit = -1; for (int i = 0; i < 7 && hit < 0; i++) { Hue(r, i, out h, out s); if (h == w.Hue && s == w.Sat) hit = i; } if (hit >= 0) r[r[Kind] == 0 ? Still : Moving] = (byte)hit; else { var c = Tint.Mix(w.Hue, w.Sat); int at = Colours + use * 4; r[at] = c[2]; r[at + 1] = c[1]; r[at + 2] = c[0]; } }
                    }
                    if (r.Skip(1).SequenceEqual(old.Skip(1))) return; try { if (!Try(k, r)) throw new Exception("설정 적용 확인 실패"); } catch { try { Try(k, old); } catch { } throw; } k.Save();
                }
            }
            /// <summary>Lighting writes are sometimes dropped by the keyboard, so each is read back and repeated.</summary>
            static bool Try(Link k, byte[] r) { var q = (byte[])r.Clone(); q[0] = 1; for (int i = 0; i < 3; i++) { try { k.Ask(0x18, x => true, q); } catch { if (i == 2) throw; } Settle.For(30); if (Get(k).Skip(1).SequenceEqual(r.Skip(1))) return true; } return false; }
        }
    }

    /// <summary>
    /// Epomaker G84 HE (Japanese layout, cable). 64-byte feature reports whose eighth byte is a check; values sit in tables by key place, in hundredths of a millimetre. Writes are not answered,
    /// the last one of a series carries a save mark, and everything is read back. The switch type table is left alone: saving it partly would reset other keys.
    /// </summary>
    public class SparkLinkEpoKeys : Magnet
    {
        const int Slots = 128, FnSlot = 71, Act = 0, Rel = 1, Down = 2, Up = 3, Bottom = 6, Mode = 7, Mate = 9, Top = 251, Socd = 7;
        static readonly int[] Hz = { 8000, 4000, 2000, 1000, 500, 250, 125 }, Tables = { Act, Rel, Down, Up, Bottom, Mode, Mate, Top };
        const string Map = "0:41 6:58 12:59 18:60 24:61 30:62 36:63 42:64 48:65 54:66 60:67 66:68 72:69 78:76 84:70 90:72 1:53 7:30 13:31 19:32 25:33 31:34 37:35 43:36 49:37 55:38 61:39 67:45 73:46 87:137 79:42 85:74 91:75 "
            + "2:43 8:20 14:26 20:8 26:21 32:23 38:28 44:24 50:12 56:18 62:19 68:47 74:48 80:40 86:77 92:78 3:57 9:4 15:22 21:7 27:9 33:10 39:11 45:13 51:14 57:15 63:51 69:52 81:50 4:225 16:29 22:27 28:6 34:25 40:5 46:17 52:16 58:54 64:55 70:56 76:135 82:229 88:82 "
            + "5:224 11:227 17:226 23:139 41:44 59:138 65:136 71:0 77:228 83:80 89:81 95:79"; // place:key, 0 is Fn
        int[] ids;

        public class Link : IDisposable
        {
            readonly IPipe p; readonly Device d; public Link(IBus bus, Device dev) { d = dev; p = bus.Open(dev, true); } public void Dispose() { p.Dispose(); }
            static bool Allowed(byte[] q)
            {
                if (q[0] == 0x8F || q[0] == 0xE6 || q[0] == 0x83 || q[0] == 0x84 || q[0] == 0x87) return q.Length == 1; if (q[0] == 0xE5) return q.Length == 4 && Tables.Contains(q[1]) && q[2] == 1 && q[3] < Pages(q[1]);
                if (q[0] == 0x8A) return q.Length == 5 && q[1] < 4 && q[2] == 0xFF && q[3] < 8 && q[4] == 0; if (q[0] == 0x0A) return q.Length == 12 && q[1] < 4 && q[2] < Slots && q[2] != FnSlot && q[5] == 1 && Plain(q[10]) && q.Where((b, i) => i == 3 || i == 4 || i > 5 && i != 10).All(b => b == 0); // assignments: one plain key, first level, saved
                if (q[0] == 3) return q.Length == 3 && q[1] == 0 && q[2] < 7; if (q[0] == 7) return q.Length == 8; return q[0] == 0x65 && q.Length == 10 && Tables.Contains(q[1]) && q[2] == 0 && q[3] < Slots && q[4] < 2;
            }
            public void Send(params byte[] q)
            {
                if (!Allowed(q)) throw new Exception("Command not allowed"); var s = new byte[d.Feature]; q.CopyTo(s, 1); int at = q[0] == 7 ? 8 : 7, sum = 0; for (int i = 0; i < at; i++) sum += s[1 + i]; s[1 + at] = (byte)(255 - (sum & 255)); // lighting has its check one place later
                Settle.For(10); if (!p.SetFeature(s)) throw new Exception("키보드 응답 없음");
            }
            byte[] Take() { Settle.For(10); var r = new byte[d.Feature]; if (!p.GetFeature(r)) throw new Exception("키보드 응답 없음"); return r.Skip(1).ToArray(); }
            public byte[] Ask(byte cmd) { for (int i = 0; i < 4; i++) { Send(cmd); var r = Take(); if (r[0] == cmd && !(r[7] == 255 - cmd && r.Where((b, n) => n != 0 && n != 7).All(b => b == 0))) return r; Settle.For(60); } throw new Exception("키보드 응답 없음"); } // the question itself comes back while it is busy
            public static int Pages(int table) { return table == Mode || table == Mate || table == Top ? 2 : 4; }
            /// <summary>One value per key place. The data comes without any header.</summary>
            public int[] Table(int table)
            {
                var all = new List<byte>(); for (int n = 0; n < Pages(table); n++) { byte[] r = null; for (int i = 0; i < 4 && r == null; i++) { Send(0xE5, (byte)table, 1, (byte)n); r = Take(); if (r[0] == 0xE5 && r[1] == table && r[2] == 1 && r[3] == n && r.Skip(4).Take(3).All(b => b == 0) && r[7] == (byte)(255 - (0xE5 + table + 1 + n & 255)) && r.Skip(8).All(b => b == 0)) { r = null; Settle.For(60); } } if (r == null) throw new Exception("키보드 응답 없음"); all.AddRange(r); }
                return Pages(table) == 2 ? all.Select(b => (int)b).ToArray() : Enumerable.Range(0, Slots).Select(i => all[i * 2] | all[i * 2 + 1] << 8).ToArray();
            }
            public int Profile() { int p = Ask(0x84)[1]; if (p > 3) throw Hall.Odd(); return p; }
            /// <summary>Sixteen assignments of four bytes.</summary>
            public byte[] Page(int profile, int n)
            {
                for (int i = 0; i < 4; i++) { Send(0x8A, (byte)profile, 0xFF, (byte)n, 0); var r = Take(); if (!(r[0] == 0x8A && r[1] == profile && r[2] == 0xFF && r[3] == n && r[7] == (byte)(255 - (0x8A + profile + 0xFF + n & 255)) && r.Skip(8).All(b => b == 0))) return r; Settle.For(60); } throw new Exception("키보드 응답 없음");
            }
            public void PutKey(int profile, int slot, int code) { Send(0x0A, (byte)profile, (byte)slot, 0, 0, 1, 0, 0, 0, 0, (byte)code, 0); Settle.For(300); } // time to store it
            public void Put(int table, int slot, int v, bool save) { Send(0x65, (byte)table, 0, (byte)slot, (byte)(save ? 1 : 0), 0, 0, 0, (byte)v, (byte)(v >> 8)); }
        }
        /// <summary>Another keyboard on this USB number: three Akko and MonsGeek models have it too.</summary>
        public class Other : Exception { public Other() : base("키보드 정보 응답 미확인") { } }
        static void Meet(Link k) { var r = k.Ask(0x8F); if ((r[1] | r[2] << 8 | r[3] << 16 | r[4] << 24) != 3703) throw new Other(); r = k.Ask(0xE6); if (r[1] == 0xAA && r[2] != 0) throw Hall.Odd(); } // finer units are not documented for this model
        public static Definition Layout(IBus bus, Device d)
        {
            using (var k = new Link(bus, d)) Meet(k); var f = Definition.Standard("Epomaker G84 HE", d, Slots, Map.Split(' ').Select(s => s.Split(':')).ToDictionary(s => int.Parse(s[0]), s => s[1] == "0" ? Codes.Fn : int.Parse(s[1])));
            foreach (var x in f.Keys) x.Label = x.Col == 87 ? "Yen" : x.Col == 76 ? "Ro" : x.Col == 23 ? "Muhenkan" : x.Col == 59 ? "Henkan" : x.Col == 65 ? "Kana" : x.Label; return f;
        }
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var k = new Link(bus, d))
            {
                Meet(k); var m = new SparkLinkEpoKeys { ids = f.Keys.Select(Magnet.Id).ToArray(), Step = 10, RtStep = 10, MinAct = 100, MaxAct = 3300, MinRt = 10, MaxRt = 2000, MaxDead = 1000, HasRelease = true, HasTop = true, HasBottom = true, Modes = new[] { Last }, Raw = new[] { 0 } };
                var b = new Board { Mag = m, State = m.From(Load(k)), Keys = new SparkLinkEpoMap() }; try { int c = k.Ask(0x83)[2]; if (c < Hz.Length) { b.Rates = Hz.Reverse().ToArray(); b.Rate = Hz[c]; b.SetRate = SetHz; } } catch { }
                try { var l = Glow.From(k.Ask(0x87)); b.Zones.Add(new Glow()); b.Lights.Add(l); } catch { } return b;
            }
        }
        static void SetHz(IBus bus, Device d, int hz)
        {
            int to = Array.IndexOf(Hz, hz); if (to < 0) throw new Exception("폴링레이트 미확인"); using (var k = new Link(bus, d)) { Meet(k); int c = k.Ask(0x83)[2]; if (c == to) return; if (c >= Hz.Length) throw new Exception("폴링레이트 미확인"); k.Send(3, 0, (byte)to); }
            for (int i = 0; i < 32; i++) { Settle.For(250); int now; try { using (var k = new Link(bus, d)) { Meet(k); now = k.Ask(0x83)[2]; } } catch { continue; } if (now == to) return; if (i > 7) break; } throw new Exception("설정 적용 확인 실패"); // it may reconnect
        }

        // ---- keys ----
        static bool Plain(int c) { return c >= 4 && c <= 0xA4 || c >= 224 && c <= 231; }
        /// <summary>
        /// The base layer of the active profile. A plain key is 0, 0, code, 0; anything else in those bytes is a key with modifiers, a macro, media and so on.
        /// The Fn layers are left out: they are shared by all profiles, kept apart for Windows and Mac, and which of the three is in use is a setting of its own.
        /// </summary>
        public class SparkLinkEpoMap : KeyMap
        {
            static int Code(byte[] r, int slot, int[] mode) { int i = slot % 16 * 4, c = r[i + 2]; return slot == FnSlot ? Codes.Fn : (mode[slot] & 127) != 0 || r[i] != 0 || r[i + 1] != 0 || r[i + 3] != 0 || c != 0 && !Plain(c) ? Codes.Other : c; }
            public override int[] Read(IBus bus, Device d, int layer, int cols)
            {
                var m = new int[Math.Max(cols, Slots)]; using (var k = new Link(bus, d)) { int p = k.Profile(); var mode = k.Table(Mode); for (int n = 0; n < 8; n++) { var r = k.Page(p, n); for (int i = 0; i < 16; i++) m[n * 16 + i] = Code(r, n * 16 + i, mode); } } return m;
            }
            public override int Get(IBus bus, Device d, int layer, int slot) { if (slot >= Slots) throw new Exception("Invalid key"); using (var k = new Link(bus, d)) return Code(k.Page(k.Profile(), slot / 16), slot, k.Table(Mode)); }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (slot == FnSlot) throw new Exception("키보드가 잠근 키입니다."); if (!Plain(code)) throw new Exception("이 키보드에는 지정할 수 없는 키입니다."); int p, was, at = slot % 16 * 4 + 2; byte[] old;
                using (var k = new Link(bus, d)) { Meet(k); p = k.Profile(); old = k.Page(p, slot / 16); was = Code(old, slot, k.Table(Mode)); } if (!Plain(was)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); if (was == code) return; var want = (byte[])old.Clone(); want[at] = (byte)code;
                try { using (var k = new Link(bus, d)) { k.PutKey(p, slot, code); if (k.Profile() != p || !k.Page(p, slot / 16).SequenceEqual(want)) throw new Exception("설정 적용 확인 실패"); } }
                catch { try { Settle.For(300); using (var k = new Link(bus, d)) { Meet(k); k.PutKey(p, slot, was); } } catch { } throw; }
            }
        }

        static Dictionary<int, int[]> Load(Link k) { return Tables.ToDictionary(t => t, t => k.Table(t)); }
        static int Real(int v, int none) { return v == 0 ? none : v; } // 0: never set
        MagState From(Dictionary<int, int[]> v)
        {
            var s = new MagState { Ids = ids, Tunes = ids.Select(i => new Tune { Act = Real(v[Act][i], 200) * 10, Rel = Real(v[Rel][i], Real(v[Act][i], 200)) * 10, Down = Real(v[Down][i], 20) * 10, Up = Real(v[Up][i], 20) * 10, Top = v[Top][i] * 10, Bottom = v[Bottom][i] * 10, Rapid = (v[Mode][i] & 0x80) != 0 }).ToArray() };
            foreach (int a in ids) { int b = v[Mate][a]; if (a < b && ids.Contains(b) && v[Mate][b] == a && (v[Mode][a] & 127) == Socd && (v[Mode][b] & 127) == Socd) s.Pairs.Add(new Pair { A = a, B = b, Mode = 0 }); } foreach (var p in s.Pairs.Where(p => told.Contains(p.B << 8 | p.A))) { int c = p.A; p.A = p.B; p.B = c; } return s;
        }
        HashSet<int> told = new HashSet<int>(); // which way round pairs were last written; the keyboard does not say
        public override MagState Read(IBus bus, Device d) { using (var k = new Link(bus, d)) return From(Load(k)); }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            if (want.Same(now)) return; Dictionary<int, int[]> old; var before = told; using (var k = new Link(bus, d)) { Meet(k); old = Load(k); } if (!From(old).Same(now)) throw new Exception("설정 적용 확인 실패"); var to = old.ToDictionary(x => x.Key, x => (int[])x.Value.Clone());
            var gone = now.Pairs.Where(p => !want.Pairs.Any(p.Same)).ToList(); var fresh = want.Pairs.Where(p => !now.Pairs.Any(p.Same)).ToList(); foreach (int u in gone.SelectMany(p => new[] { p.A, p.B })) to[Mode][u] &= 0x80;
            foreach (var p in fresh) foreach (int u in new[] { p.A, p.B }) { if ((to[Mode][u] & 127) != 0) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); to[Mode][u] |= Socd; to[Mate][u] = u == p.A ? p.B : p.A; }
            for (int i = 0; i < ids.Length; i++)
            {
                Tune w = want.Tunes[i], n = now.Tunes[i]; int u = ids[i]; if (w.Rapid != n.Rapid) to[Mode][u] = to[Mode][u] & 127 | (w.Rapid ? 0x80 : 0); if (w.Act != n.Act) { to[Act][u] = w.Act / 10; to[Rel][u] = w.Rel / 10; } // a release point of 0 would follow
                if (w.Rel != n.Rel) to[Rel][u] = w.Rel / 10; if (w.Down != n.Down || w.Rapid && !n.Rapid) to[Down][u] = w.Down / 10; if (w.Up != n.Up || w.Rapid && !n.Rapid) to[Up][u] = w.Up / 10; if (w.Top != n.Top) to[Top][u] = w.Top / 10; if (w.Bottom != n.Bottom) to[Bottom][u] = w.Bottom / 10;
            }
            try { using (var k = new Link(bus, d)) { Send(k, old, to); told = new HashSet<int>(want.Pairs.Select(p => p.A << 8 | p.B)); var after = Load(k); if (Tables.Any(t => !after[t].SequenceEqual(to[t]))) throw new Exception("설정 적용 확인 실패"); } }
            catch { told = before; try { Settle.For(300); using (var k = new Link(bus, d)) { Meet(k); var left = Load(k); foreach (int t in Tables) for (int u = 0; u < Slots; u++) if (to[t][u] != old[t][u]) left[t][u] = -1; Send(k, left, old); } } catch { } throw; } // -1: send again even if it looks right, because it may not be saved yet
        }
        static void Send(Link k, Dictionary<int, int[]> from, Dictionary<int, int[]> to)
        {
            var l = Tables.SelectMany(t => Enumerable.Range(0, Slots).Where(u => from[t][u] != to[t][u]).Select(u => new[] { t, u, to[t][u] })).OrderBy(x => x[1]).ToArray(); for (int i = 0; i < l.Length; i++) k.Put(l[i][0], l[i][1], l[i][2], i == l.Length - 1); if (l.Length > 0) Settle.For(300); // time to store it
        }

        /// <summary>The light under the keys: effect, slowness, brightness, flags and one colour.</summary>
        public class Glow : Zone
        {
            static readonly string[] Names = "0:꺼짐|1:단색|2:숨쉬기|3:Neon|4:파도|5:Ripple|6:Raindrop|7:Snake|8:Press Action|9:Converge|10:Sine Wave|11:Kaleidoscope|12:Line Wave|14:Laser|15:Circle Wave|16:Dazzling|17:Rain Down|18:Meteor|19:Press Action Off|23:Train|24:Fireworks".Split('|');
            public Glow() { MaxBright = MaxSpeed = 4; HasMany = true; Values = Names.Select(s => int.Parse(s.Split(':')[0])).ToArray(); Effects = Names.Select(s => s.Split(':')[1]).ToArray(); }
            public static Light From(byte[] r) { if (r[2] > 4 || r[3] > 4) throw Hall.Odd(); var l = new Light { Effect = r[1], Speed = 4 - r[2], Bright = r[3], Many = (r[4] & 15) == 8 }; Tint.Split(r[5], r[6], r[7], out l.Hue, out l.Sat); if (r[5] == 250 && r[6] == 255 && r[7] == 250) l.Hue = l.Sat = 0; return l; } // its way of writing pure white
            public override Light Read(IBus bus, Device d) { using (var k = new Link(bus, d)) return From(k.Ask(0x87)); }
            static bool Try(Link k, byte[] q) { k.Send(q); Settle.For(100); return k.Ask(0x87).Skip(1).Take(7).SequenceEqual(q.Skip(1)); }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                using (var k = new Link(bus, d))
                {
                    Meet(k); var old = k.Ask(0x87).Take(8).ToArray(); From(old); old[0] = 7; var q = (byte[])old.Clone(); q[1] = (byte)w.Effect; q[2] = (byte)(4 - w.Speed); q[3] = (byte)w.Bright; q[4] = (byte)((w.Effect == now.Effect ? old[4] & 0xF0 : 0) | (w.Many == now.Many ? old[4] & 15 : w.Many ? 8 : 7)); // the upper half is the direction of this effect
                    if (w.Hue != now.Hue || w.Sat != now.Sat) { var c = Tint.Mix(w.Hue, w.Sat); if (c.All(x => x == 255)) c[0] = c[2] = 250; c.CopyTo(q, 5); } if (q.SequenceEqual(old)) return;
                    try { if (!Try(k, q)) throw new Exception("설정 적용 확인 실패"); } catch { try { Try(k, old); } catch { } throw; }
                }
            }
        }
    }

    /// <summary>The K-001 (default), or an AULA by product number: 1901 or 1902. Speaks the published frames and keeps its own idea of them.</summary>
    public class SimSparkLinkKeys : IFake
    {
        public readonly int Product; public int Vendor; public string Firmware, Title; public byte Lo = 9, RunMode; public Dictionary<int, int> F = new Dictionary<int, int>(), Flash; public Dictionary<int, byte[]> Rows = new Dictionary<int, byte[]>(); public byte[] Lamp, Shared = new byte[9];
        public List<string> Log = new List<string>(), Bad = new List<string>(); public int Writes, Saves, Rate, Away, Drops, DropLight, FailAt = -1, Mute = -1, Deaf = -1; public bool StuckRate, NoSave; public int[][] Matrix;
        public bool Aula { get { return Vendor == 0x1CA2; } }
        public SimSparkLinkKeys() : this(0x0806) { }
        public SimSparkLinkKeys(int product)
        {
            Product = product; Vendor = product == 0x1901 || product == 0x1902 ? 0x1CA2 : 0x3879; Firmware = Aula ? "App V1.1.3" : "App_V1.1.046000"; Title = product == 0x1901 ? "WIN 68 HE MAX" : "WIN 60 HE MAX"; Rate = 3;
            Matrix = new[] { new int[0], new[] { 41, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42, 0xD6 }, new[] { 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 49, 0xFA }, new[] { 57, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 0, 40, 0xFB }, new[] { 225, 0, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 229, 82, 0xFC }, new[] { 224, 227, 226, 0, 44, 0, 230, 1, 228, 80, 81, 79 } };
            if (Aula) for (int i = 1; i < 5; i++) Matrix[i][14] = new[] { 0, 73, 76, 75, 78 }[i];
            foreach (int k in Matrix.SelectMany(r => r).Where(k => k != 0)) foreach (var x in Aula ? new[] { new[] { 0, k }, new[] { 1, 1 }, new[] { 8, 0x20 }, new[] { 4, 1100 }, new[] { 0x14, 550 }, new[] { 0x15, 550 }, new[] { 0x16, 0 }, new[] { 0x17, 0xFFFF } } : new[] { new[] { 0, k }, new[] { 1, 1 }, new[] { 8, 0x10 }, new[] { 4, 1200 }, new[] { 0x14, 300 }, new[] { 0x15, 300 }, new[] { 0x16, 0x77 }, new[] { 0x17, 0x78 }, new[] { 0xFE, 0 }, new[] { 0xFF, 0 } }) F[k << 8 | x[0]] = x[1];
            for (int i = 0; i < 10; i++) F[30 + i << 8 | 1] = 58 + i; F[41 << 8 | 1] = 53; if (Aula) F[1 << 8] = 0xF001; // with Fn: the digits are F1 to F10 and Esc is the grave accent
            Shared[3] = 0xD0; Shared[4] = 7; Lamp = Hex("00000000000000FFFF00FF00FF007F7FFFFF0000FF7F007FFF7F7F00FF7F7F7FFF00000000C1040101020000FF"); Commit();
        }
        public static byte[] Hex(string s) { return Enumerable.Range(0, s.Length / 2).Select(i => Convert.ToByte(s.Substring(i * 2, 2), 16)).ToArray(); }
        void Commit() { Flash = new Dictionary<int, int>(F); }
        public Device Device { get { return new Device { Path = "sim-sparklink", Name = Aula ? "AULA" : "WALLHACK K-001", Vendor = Vendor, Product = Product, Page = 0xFFA0, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { if (Away > 0) { Away--; throw new Exception("gone"); } return new P { s = this }; }
        byte[] Answer(int cmd, byte[] q)
        {
            if (cmd == 1) { var r = new byte[60]; r[7] = RunMode; r[8] = 16; for (int i = 9; i < 25; i++) r[i] = 0x30; r[25] = 16; Encoding.ASCII.GetBytes(Firmware).CopyTo(r, 26); r[42] = 16; return r; }
            if (cmd == 0x2B && q.Length == 3 && q[2] == q[1] + 1) { var r = new byte[45]; r[1] = q[1]; r[23] = q[2]; for (int j = 0; j < 2; j++) for (int i = 0; i < Matrix[q[1 + j]].Length; i++) r[2 + j * 22 + i] = (byte)Matrix[q[1 + j]][i]; return r; }
            if (cmd == 0x23 && q.Length % 4 == 1 && q[0] < 2)
            {
                bool w = q[0] == 1; var r = (byte[])q.Clone(); r[0] = 0; if (w && !Aula && q.Length > 5 && q.Where((b, i) => i % 4 == 2).Any(b => b >= 0xFE)) Bad.Add("group records share a frame");
                for (int i = 1; i < q.Length; i += 4) { if (q[i] == 0xFF || w && q[i] == 0) continue; int at = q[i] << 8 | q[i + 1]; if (!F.ContainsKey(at)) { Bad.Add("unknown field " + at.ToString("X")); return null; } if (w && q[i] == 1 && q[i + 1] < 4) Bad.Add("the Fn key was assigned"); if (w && q[i] != Deaf) F[at] = q[i + 2] | q[i + 3] << 8; r[i + 2] = (byte)F[at]; r[i + 3] = (byte)(F[at] >> 8); } return r;
            }
            if (cmd == 0x2C && q.Length == (Aula ? 11 : 10))
            {
                if (q[0] == 1) { foreach (int k in new[] { (int)q[1], (int)q[2] }) { int m = k << 8 | 8; F[m] = F[m] & 0xFFF0 | 8; Rows[k] = (byte[])q.Clone(); } return Turn(q[1]); } return Rows.ContainsKey(q[1]) ? Turn(q[1]) : new byte[q.Length];
            }
            if (!Aula) return null; if (cmd == 0x29 && q.Length == 15 && q[0] == 0) return Shared;
            if (cmd == 0x18) { if (q.Length == 45 && q[0] == 1) { if (DropLight > 0) DropLight--; else { Lamp = (byte[])q.Clone(); Lamp[0] = 0; } } else if (q.Length != 44 || q[0] != 0) return null; return Lamp; }
            if (cmd != 0 || q[q.Length - 1] != 0xFF || q[q.Length - 2] != 0xFF) return null; if (q.Length == 4 && q[0] == 0x50) { if (q[1] == 7) return new byte[] { 0, 0x50, (byte)Rate, 0xFF }; if (!StuckRate) Rate = q[1]; Away = 3; F = new Dictionary<int, int>(Flash); return null; } if (q.Length != 3) return null;
            if (q[0] == 1) return new byte[] { 0, 1, Lo, 1, 0xFF }; if (q[0] == 2) { if (NoSave) return new byte[] { 0, 2, 0, 0 }; Saves++; Commit(); return new byte[] { 0, 2, 0xFF, 0xFF }; } if (q[0] == 0x25) return new byte[] { 0, 0x25, 10, 10, 0, 0x48, 0x0D }; if (q[0] == 0x26) return new byte[] { 0, 0x26 }.Concat(Encoding.ASCII.GetBytes(Title)).Concat(new byte[19]).ToArray(); return null;
        }
        /// <summary>The K-001 puts the asked key first and turns the winner round with it.</summary>
        byte[] Turn(int k) { var r = (byte[])Rows[k].Clone(); r[0] = 0; if (Aula || r[1] == k) return r; r[2] = r[1]; r[1] = (byte)k; r[4] = r[2]; r[5] = r[1]; r[8] = (byte)(r[8] == 1 ? 2 : r[8] == 2 ? 1 : r[8]); return r; }
        class P : IPipe
        {
            public SimSparkLinkKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0 || n != 65) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Say(int cmd, byte[] r) { var f = new byte[65]; f[1] = 0x5C; f[2] = (byte)r.Length; f[3] = (byte)cmd; r.CopyTo(f, 5); int sum = 0x35 + 0x5C + r.Length + cmd + r[r.Length - 1]; f[4] = (byte)sum; q.Enqueue(f); }
            public void Write(byte[] m)
            {
                if (s.Away > 0) throw new Exception("gone"); s.Log.Add(BitConverter.ToString(m, 1).Replace("-", "")); int n = m.Length == 65 ? m[2] : 0; if (m.Length != 65 || m[0] != 0 || m[1] != 0x5C || n == 0 || n > 60 || m.Skip(5 + n).Any(b => b != 0) || m[4] != (byte)(0x35 + 0x5C + n + m[3] + m[4 + n])) { s.Bad.Add("frame"); return; }
                var d = m.Skip(5).Take(n).ToArray(); int cmd = m[3]; bool change = d[0] == 1 && (cmd == 0x23 || cmd == 0x2C || cmd == 0x18) || cmd == 0 && (d[0] == 2 || d[0] == 0x50 && d[1] != 7); Say(0x80, new byte[] { 0, 0xBE, 1 });
                if (change) { s.Writes++; if (s.Writes == s.FailAt) { Say(0xFF, new byte[] { 1 }); return; } if (s.Writes == s.Mute) return; } var r = s.Answer(cmd, d); if (r != null) Say(cmd | 0x80, r); else if (!(cmd == 0 && d[0] == 0x50)) s.Bad.Add(s.Log.Last());
            }
        }
    }

    /// <summary>The Epomaker G84 HE: feature reports, tables of raw data.</summary>
    public class SimSparkLinkEpoKeys : IFake
    {
        public Dictionary<int, byte[]> T = new Dictionary<int, byte[]>(), Flash = new Dictionary<int, byte[]>(); public byte[] Lamp = { 1, 2, 4, 0x27, 0x11, 0x22, 0x33 }; public int Id = 3703, Rate = 3, Away, Busy, Deaf = -1, FailAt = -1, Writes, Saves; public bool StuckLight; public int Profile = 1; public byte[][] Keys = new byte[4][]; public List<string> Log = new List<string>(), Bad = new List<string>();
        public SimSparkLinkEpoKeys() { foreach (int t in new[] { 0, 1, 2, 3, 6 }) { T[t] = new byte[256]; for (int i = 0; i < 128; i++) T[t][i * 2] = (byte)(t < 2 ? 150 : t < 4 ? 30 : 5); } foreach (int t in new[] { 7, 9, 251 }) T[t] = new byte[128]; for (int p = 0; p < 4; p++) Keys[p] = Factory(); Commit(); }
        /// <summary>What the keys type, row by row; the memory runs down the columns, six places each.</summary>
        static byte[] Factory()
        {
            var rows = new[] { new[] { 41, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 76, 70, 72 }, new[] { 53, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42, 74, 75 }, new[] { 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 40, 77, 78 }, new[] { 57, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 0, 50, 137, 0 }, new[] { 225, 0, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 135, 229, 82, 0 }, new[] { 224, 227, 226, 139, 0, 0, 44, 0, 0, 138, 136, 0, 228, 80, 81, 79 } };
            var m = new byte[512]; for (int y = 0; y < 6; y++) for (int x = 0; x < 16; x++) m[(x * 6 + y) * 4 + 2] = (byte)rows[y][x]; m[71 * 4] = 0x0A; m[71 * 4 + 1] = 1; return m;
        }
        void Commit() { foreach (var x in T) Flash[x.Key] = (byte[])x.Value.Clone(); }
        public Device Device { get { return new Device { Path = "sim-epomaker", Name = "Epomaker G84 HE", Vendor = 0x39AB, Product = 0x9016, Page = 0xFFFF, Usage = 2, Feature = 65 }; } }
        public IPipe Open() { if (Away > 0) { Away--; throw new Exception("gone"); } return new P { s = this }; }
        class P : IPipe
        {
            public SimSparkLinkEpoKeys s; byte[] last; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output reports"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (last == null || b.Length != 65) return false; Array.Copy(last, 0, b, 1, 64); return true; }
            public bool SetFeature(byte[] b)
            {
                if (s.Away > 0 || b.Length != 65 || b[0] != 0) return false; var q = b.Skip(1).ToArray(); s.Log.Add(BitConverter.ToString(q, 0, 12).Replace("-", "")); int at = q[0] == 7 ? 8 : 7; if (q[at] != (byte)(255 - (q.Take(at).Sum(x => x) & 255))) { s.Bad.Add("check"); return false; } last = q; if (s.Busy > 0) { s.Busy--; return true; }
                var r = new byte[64]; r[0] = q[0];
                if (q[0] == 0x8F) { BitConverter.GetBytes(s.Id).CopyTo(r, 1); r[7] = 4; r[8] = 4; } else if (q[0] == 0xE6) { r[1] = 0xAA; } else if (q[0] == 0x83) r[2] = (byte)s.Rate; else if (q[0] == 0x87) s.Lamp.CopyTo(r, 1);
                else if (q[0] == 0x84) r[1] = (byte)s.Profile; else if (q[0] == 0x8A && q[1] < 4 && q[2] == 0xFF && q[3] < 8 && q[4] == 0) Array.Copy(s.Keys[q[1]], q[3] * 64, r, 0, 64);
                else if (q[0] == 0x0A && q[1] < 4 && q[2] < 128 && q[2] != 71 && q[3] == 0 && q[4] == 0 && q[5] == 1 && q[6] == 0) { s.Writes++; if (s.Writes == s.FailAt) return false; if (q[2] != s.Deaf) Array.Copy(q, 8, s.Keys[q[1]], q[2] * 4, 4); s.Saves++; return true; }
                else if (q[0] == 0xE5 && q[2] == 1 && s.T.ContainsKey(q[1]) && q[3] * 64 < s.T[q[1]].Length) Array.Copy(s.T[q[1]], q[3] * 64, r, 0, 64);
                else if (q[0] == 3 && q[2] < 7) { s.Writes++; s.Rate = q[2]; s.Away = 2; return true; } else if (q[0] == 7) { s.Writes++; if (!s.StuckLight) Array.Copy(q, 1, s.Lamp, 0, 7); return true; }
                else if (q[0] == 0x65 && q[2] == 0 && s.T.ContainsKey(q[1])) { s.Writes++; if (s.Writes == s.FailAt) return false; if (q[3] != s.Deaf) { var t = s.T[q[1]]; if (t.Length == 256) { t[q[3] * 2] = q[8]; t[q[3] * 2 + 1] = q[9]; } else t[q[3]] = q[8]; } if (q[4] == 1) { s.Saves++; s.Commit(); } return true; }
                else { s.Bad.Add(s.Log.Last()); return true; } last = r; return true;
            }
        }
    }
}
