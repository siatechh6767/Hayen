using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Hayen
{
    /// <summary>MCHOSE magnetic keyboards of the Ace 68 Air family. Most other MCHOSE boards speak another protocol and are not listed.</summary>
    public static class AceHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://mchose.com/", Owns = d => AceKeys.Name(d) != null && d.Page == 1 && d.Usage == 0 && d.Input == 65 && d.Output == 65, Layout = AceKeys.Layout, Board = AceKeys.Board } };
    }

    /// <summary>
    /// 64 bytes behind report id 0: 55 (answers AA), command, 0, sum of all that follows, size, place low, place high, 0, up to 56 bytes. Every stored table is read and written as a piece of memory,
    /// and the keyboard repeats a write to confirm it. Each profile has its own tables; only the active one is touched. Reset, calibration, macro, profile and firmware commands are not implemented on purpose.
    /// </summary>
    public class AceKeys : Magnet
    {
        public static string Name(Device d) { switch (d.Id) { case 0x41E42132: return "MCHOSE Ace 68 Air III"; case 0x41E42120: return "MCHOSE Ace 68 Air II"; case 0x38373024: return "MCHOSE Ace 68 V2 III"; case 0x3837300D: return "MCHOSE Mix 87 III"; } return null; }
        const int Slots = 128, Pairing = 0x94;

        // ---- transport ----
        static readonly byte[] Gets = { 0x03, 0x04, 0x05, 0x07, 0x08, 0xA0, 0xA4 }, Puts = { 0x06, 0x09, 0xA1, 0xA5 };
        static byte Sum(byte[] b, int n) { int s = 0; for (int i = 5; i < 9 + n; i++) s += b[i]; return (byte)s; }
        /// <summary>One piece. A piece without an answer is sent again, twice at most: storing can take longer than the wait, and the same bytes at the same place do no harm.</summary>
        static byte[] Ask(IPipe p, Device d, byte cmd, int at, int n, byte[] data)
        {
            if (Array.IndexOf(data == null ? Gets : Puts, cmd) < 0) throw new Exception("Command not allowed");
            var s = new byte[d.Output]; s[1] = 0x55; s[2] = cmd; s[5] = (byte)n; s[6] = (byte)at; s[7] = (byte)(at >> 8); if (data != null) data.CopyTo(s, 9); s[4] = Sum(s, n);
            for (int go = 0; ; go++)
            {
                p.Write(s); byte[] r;
                try { r = Hall.Wait(p, d.Input, 1000, x => x[0] == 0 && x[1] == 0xAA && x[2] == cmd && x[5] <= n && x[6] == s[6] && x[7] == s[7] && x[4] == Sum(x, x[5]) && (data == null || x[5] == n && x.Skip(9).Take(n).SequenceEqual(data))); }
                catch { if (go == 2) throw; Settle.For(200); continue; }
                if (r[5] != n && !(cmd == 3 && r[5] >= 2)) throw Hall.Odd(); return r.Skip(9).Take(r[5]).ToArray(); // only the introduction may be shorter than asked
            }
        }
        /// <summary>One table: how to read it, how to write it, where it starts. Whole: always sent complete, as the settings are.</summary>
        class Area { public byte Get, Set; public int At, Size; public bool Whole; }
        static Area Config(int a) { return new Area { Get = 0x05, Set = 0x06, At = 64 * a, Size = 64, Whole = true }; }
        static Area Travel(int a) { return new Area { Get = 0xA0, Set = 0xA1, At = 1024 * a, Size = 1024 }; }
        static Area Map(int a, int layer) { return new Area { Get = 0x08, Set = 0x09, At = 512 * (4 * a + layer), Size = Slots * 3 }; }
        static Area Taps(int a) { return new Area { Get = 0xA4, Set = 0xA5, At = 256 * a, Size = 256 }; }
        static byte[] Load(IPipe p, Device d, Area m) { var o = new byte[m.Size]; for (int at = 0; at < m.Size; at += 56) { int n = Math.Min(56, m.Size - at); Ask(p, d, m.Get, m.At + at, n, null).CopyTo(o, at); } return o; }
        /// <summary>Sends the pieces that differ from what is there (all when that is unknown). The last piece moves back so that it is full as well.</summary>
        static void Send(IPipe p, Device d, Area m, byte[] there, byte[] want)
        {
            for (int at = 0; at < m.Size; at += 56) { int n = Math.Min(56, m.Size - at), from = Math.Min(at, m.Size - 56); if (m.Whole || there == null || !there.Skip(at).Take(n).SequenceEqual(want.Skip(at).Take(n))) Ask(p, d, m.Set, m.At + from, 56, want.Skip(from).Take(56).ToArray()); }
        }
        class Job { public Area Area; public byte[] Was, Want; }
        /// <summary>Writes and reads back one table after the other. If one fails, all touched ones get their old bytes again.</summary>
        static void Run(IPipe p, Device d, params Job[] list)
        {
            var l = list.Where(s => !s.Was.SequenceEqual(s.Want)).ToList(); int i = 0;
            try
            {
                for (; i < l.Count; i++)
                {
                    var s = l[i]; Send(p, d, s.Area, s.Was, s.Want); var back = Load(p, d, s.Area); if (back.SequenceEqual(s.Want)) continue;
                    Settle.For(2500); Send(p, d, s.Area, back, s.Want); if (!Load(p, d, s.Area).SequenceEqual(s.Want)) throw new Exception("설정 적용 확인 실패"); // a table written soon after another can come out garbled
                }
            }
            catch { Settle.For(200); for (; i >= 0; i--) try { Send(p, d, l[i].Area, null, l[i].Was); } catch { } throw; }
        }

        // ---- who it is ----
        /// <summary>True for the firmware on which changes were checked.</summary>
        static bool Check(IPipe p, Device d)
        {
            var r = Ask(p, d, 0x03, 0, 56, null); int version = r[0] | r[1] << 8; if (version == 0 || version == 0xFFFF) throw Hall.Odd(); string chip = r.Length > 22 ? Encoding.ASCII.GetString(r, 22, r.Length - 22) : "";
            return d.Id == 0x41E42132 && version == 0x0116 && chip.StartsWith("GL8KH-PRO", StringComparison.Ordinal);
        }
        static int Active(IPipe p, Device d)
        {
            var b = Ask(p, d, 0x04, 0, 56, null); if (b[1] < 1 || b[1] > 4 || b[0] >= b[1] || !b.Skip(2).Take(4).OrderBy(x => x).SequenceEqual(new byte[] { 0, 1, 2, 3 })) throw Hall.Odd(); return b[2 + b[0]];
        }
        static int Code(byte[] m, int s) { int t = m[s * 3], a = m[s * 3 + 1], b = m[s * 3 + 2]; if (t == 0xF0 && a == 0xFF) return Codes.Fn; if (t == 0x10 && a == 0) return b; if (t == 0x10 && b == 0) for (int i = 0; i < 8; i++) if (a == 1 << i) return 224 + i; return 0; }
        /// <summary>What the caps of the 68-key and 87-key models type.</summary>
        static HashSet<int> Caps(Device d)
        {
            var l = Enumerable.Range(4, 46).Concat(Enumerable.Range(51, 2)).Concat(Enumerable.Range(54, 4)).Concat(Enumerable.Range(79, 4)).Concat(Enumerable.Range(224, 7)).Concat(new[] { 73, 75, 76, 78, Codes.Fn });
            return new HashSet<int>(d.Product == 0x300D ? l.Concat(Enumerable.Range(58, 15)).Concat(new[] { 53, 74, 77, 101 }) : l);
        }
        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                bool safe = Check(p, d); Active(p, d); var m = Load(p, d, new Area { Get = 0x07, Size = Slots * 3 }); var left = Caps(d); var use = new Dictionary<int, int>(); // the factory keymap says which place each key has
                for (int s = 0; s < Slots; s++) { int c = Code(m, s); if (left.Remove(c)) use[s] = c; } if (left.Count > 0) throw Hall.Odd();
                var f = Definition.Standard(Name(d), d, Slots, use); f.Safe = safe; return f;
            }
        }

        // ---- board ----
        static readonly int[] Hz = { 1000, 2000, 4000, 8000 };
        int[] ids;
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); int a = Active(p, d); var c = Load(p, d, Config(a));
                var m = new AceKeys { Step = 10, MinAct = 100, MaxAct = 3400, RtStep = 10, MinRt = 20, MaxRt = 3400, MaxDead = 500, HasTop = true, HasBottom = true, MaxPairs = 16, Modes = new[] { Last, Neutral, First, Second }, Raw = new[] { 0, 3, 1, 2 }, ids = f.Keys.Select(Magnet.Id).ToArray() };
                var b = new Board { Mag = m, State = m.Read(p, d, a, c) }; int r = c[4] & 15; if (r >= 1 && r <= 4) { b.Rates = Hz; b.Rate = 8000 >> r - 1; b.SetRate = SetHz; }
                if (Windows(c, a)) b.Keys = new AceMap { Layers = 2, Profile = a };
                b.Zones.Add(new Glow(false)); if (d.Vendor == 0x41E4) b.Zones.Add(new Glow(true)); foreach (Glow z in b.Zones) b.Lights.Add(z.From(c)); return b;
            }
        }
        /// <summary>Changes a few bytes of the active profile's settings and leaves the rest as it was.</summary>
        static void Edit(IBus bus, Device d, Action<byte[]> change)
        {
            using (var p = bus.Open(d, true)) { Check(p, d); var m = Config(Active(p, d)); var was = Load(p, d, m); var want = (byte[])was.Clone(); change(want); Run(p, d, new Job { Area = m, Was = was, Want = want }); }
        }
        static void SetHz(IBus bus, Device d, int hz) { int i = Array.IndexOf(Hz, hz); if (i < 0) throw new Exception("폴링레이트 미확인"); Edit(bus, d, c => c[4] = (byte)(c[4] & 0xF0 | 4 - i)); }

        // ---- keymap: 3 bytes a key, four layers a profile: Windows, Windows Fn, Mac, Mac Fn ----
        /// <summary>True when the settings point at the Windows layers of this profile. In Mac mode keys are not offered.</summary>
        static bool Windows(byte[] c, int a) { return (c[1] & 15) == 4 * a; }
        /// <summary>What an entry does. Unlike Code it tells an empty place from a job Hayen has no name for.</summary>
        static int Does(byte[] m, int s)
        {
            int t = m[s * 3], a = m[s * 3 + 1], b = m[s * 3 + 2]; if (t == 0xF0 && a == 0xFF) return Codes.Fn; if (a == 0 && b == 0 && (t == 0 || t == 0x10)) return 0; if (t != 0x10) return Codes.Other;
            if (a == 0) return b >= 4 && b < 232 ? b : Codes.Other; if (b == 0) for (int i = 0; i < 8; i++) if (a == 1 << i) return 224 + i; return Codes.Other; // a key together with modifiers is a combination
        }
        class AceMap : KeyMap
        {
            public int Profile; // the one on screen: once the keyboard itself switches profile or mode, the page is out of date
            Area Open(IPipe p, Device d, int layer)
            {
                Check(p, d); int a = Active(p, d); if (a != Profile || !Windows(Load(p, d, Config(a)), a)) throw new Exception("현재 값이 변경되었습니다. 다시 읽으세요."); return Map(a, layer);
            }
            public override int[] Read(IBus bus, Device d, int layer, int cols) { using (var p = bus.Open(d, true)) { var m = Load(p, d, Open(p, d, layer)); return Enumerable.Range(0, Slots).Select(s => Does(m, s)).ToArray(); } }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (slot >= Slots || code >= 232) throw new Exception("Invalid key");
                using (var p = bus.Open(d, true))
                {
                    var area = Open(p, d, layer); var was = Load(p, d, area); if (!Codes.Basic(Does(was, slot)) || Enumerable.Range(0, Slots).Any(s => was[s * 3] >= 0x93 && was[s * 3] <= 0x95 && was[s * 3 + 2] == slot)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); // also when a pair names it as its partner
                    var want = (byte[])was.Clone(); (code >= 224 ? new byte[] { 0x10, (byte)(1 << code - 224), 0 } : new byte[] { 0x10, 0, (byte)code }).CopyTo(want, slot * 3); Run(p, d, new Job { Area = area, Was = was, Want = want });
                }
            }
        }

        // ---- switches: 8 bytes a key ----
        // 0 switch type, 1 mode (low half: 0 off, 1 or 2 rapid trigger) and SOCD rule (high half), then three 9-bit distances, each one less than meant: 2 press point, 4 press again, 6 release.
        // The upper bits of 3 hold how fine the last two count, those of 5 and 7 the dead zones at the top and at the bottom.
        static int Nine(byte[] t, int i) { return (t[i] | (t[i + 1] & 1) << 8) + 1; }
        static void Nine(byte[] t, int i, int v) { v--; t[i] = (byte)v; t[i + 1] = (byte)(t[i + 1] & ~1 | v >> 8); }
        static readonly int[] Units = { 10, 5, 1, 10 };
        /// <summary>Keeps the key's own fineness when it can express the distance, otherwise falls back to 0.01 mm.</summary>
        static void Fine(byte[] t, int o, int at, int shift, int um)
        {
            int k = t[o + 3] >> shift & 3, u = Units[k]; if (k == 3 || um % u != 0 || um / u < 2 || um / u > (k == 0 ? 340 : 500)) { t[o + 3] = (byte)(t[o + 3] & ~(3 << shift)); u = 10; } Nine(t, o + at, um / u);
        }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Check(p, d); int a = Active(p, d); return Read(p, d, a, Load(p, d, Config(a))); } }
        MagState Read(IPipe p, Device d, int a, byte[] c)
        {
            var t = Load(p, d, Travel(a)); var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++)
            {
                int o = (ids[n] & 255) * 8, act = Nine(t, o + 2) * 10; s.Tunes[n] = new Tune { Act = act, Rel = act, Rapid = (t[o + 1] & 15) != 0, Down = Nine(t, o + 4) * Units[t[o + 3] >> 3 & 3], Up = Nine(t, o + 6) * Units[t[o + 3] >> 1 & 3], Top = (t[o + 5] >> 1) * 10, Bottom = (t[o + 7] >> 1) * 10 };
            }
            s.Pairs = Find(Load(p, d, Map(a, Layer(c))), Load(p, d, Taps(a)), t); return s;
        }
        static int Layer(byte[] c) { return c[1] & 2; } // 0 Windows, 2 Mac; the Fn layers follow each

        // ---- SOCD: both keys point at a slot of the tap table (own action, partner's action) and at each other; the rule sits in the switch table, mirrored for the second key ----
        static int Mirror(int rule) { return rule == 1 ? 2 : rule == 2 ? 1 : rule; }
        /// <summary>Pairs that are complete and consistent. The key with the lower slot is the first one.</summary>
        List<Pair> Find(byte[] k, byte[] taps, byte[] t)
        {
            var l = new List<Pair>();
            for (int s = 0; s < Slots; s++)
            {
                if (k[s * 3] != Pairing) continue; int x = k[s * 3 + 1], q = k[s * 3 + 2]; if (q >= Slots || k[q * 3] != Pairing || k[q * 3 + 2] != s) continue; int y = k[q * 3 + 1], rule = t[s * 8 + 1] >> 4;
                if (x < y && y < 32 && rule < 4 && t[q * 8 + 1] >> 4 == Mirror(rule) && taps.Skip(x * 6).Take(3).SequenceEqual(taps.Skip(y * 6 + 3).Take(3)) && taps.Skip(x * 6 + 3).Take(3).SequenceEqual(taps.Skip(y * 6).Take(3)) && ids.Contains(s) && ids.Contains(q)) l.Add(new Pair { A = s, B = q, Mode = ModeOf(rule) });
            }
            return l;
        }
        static void Rule(byte[] t, int s, int rule) { t[s * 8 + 1] = (byte)(t[s * 8 + 1] & 15 | rule << 4); }

        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); int a = Active(p, d); var t = Load(p, d, Travel(a)); var w = (byte[])t.Clone();
                for (int n = 0; n < ids.Length; n++)
                {
                    var v = want.Tunes[n]; var was = now.Tunes[n]; int o = (ids[n] & 255) * 8; if (v.Rapid != was.Rapid) w[o + 1] = (byte)(w[o + 1] & 0xF0 | (v.Rapid ? 1 : 0)); if (v.Act != was.Act) Nine(w, o + 2, v.Act / 10);
                    if (v.Down != was.Down) Fine(w, o, 4, 3, v.Down); if (v.Up != was.Up) Fine(w, o, 6, 1, v.Up); if (v.Top != was.Top) w[o + 5] = (byte)(w[o + 5] & 1 | v.Top / 10 << 1); if (v.Bottom != was.Bottom) w[o + 7] = (byte)(w[o + 7] & 1 | v.Bottom / 10 << 1);
                }
                var travel = new Job { Area = Travel(a), Was = t, Want = w }; if (want.SamePairs(now)) { Run(p, d, travel); return; }
                int layer = Layer(Load(p, d, Config(a))); var maps = Enumerable.Range(0, 4).Select(i => Load(p, d, Map(a, i))).ToArray(); var old = maps[layer]; var k = maps[layer] = (byte[])old.Clone(); var slots = Load(p, d, Taps(a)); var u = (byte[])slots.Clone();
                Func<int, bool> used = x => maps.Any(m => Enumerable.Range(0, Slots).Any(s => m[s * 3] >= 0x92 && m[s * 3] <= 0x95 && m[s * 3 + 1] == x)), shared = s => Enumerable.Range(0, 4).Any(i => i != layer && maps[i][s * 3] == Pairing); // the rule of a key counts for all layers
                var there = Find(old, slots, t);
                foreach (var g in there.Where(g => !want.Pairs.Any(g.Same))) foreach (int s in new[] { g.A, g.B }) { int x = k[s * 3 + 1]; Array.Copy(u, x * 6, k, s * 3, 3); if (!used(x)) Array.Clear(u, x * 6, 6); if (!shared(s)) Rule(w, s, 0); } // each key gets back what it did before
                foreach (var g in want.Pairs.Where(g => !there.Any(g.Same)))
                {
                    var both = new[] { g.A, g.B }; if (both.Any(s => k[s * 3] != 0x10 || k[s * 3 + 1] == 0 && k[s * 3 + 2] == 0 || shared(s))) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다.");
                    var free = Enumerable.Range(0, 32).Where(x => !used(x)).Take(2).ToArray(); if (free.Length < 2) throw new Exception("고급 키 공간이 가득 찼습니다."); var does = both.Select(s => k.Skip(s * 3).Take(3).ToArray()).ToArray();
                    for (int i = 0; i < 2; i++) { does[i].CopyTo(u, free[i] * 6); does[1 - i].CopyTo(u, free[i] * 6 + 3); new byte[] { Pairing, (byte)free[i], (byte)both[1 - i] }.CopyTo(k, both[i] * 3); Rule(w, both[i], i == 0 ? Raw[g.Mode] : Mirror(Raw[g.Mode])); }
                }
                Run(p, d, new Job { Area = Taps(a), Was = slots, Want = u }, travel, new Job { Area = Map(a, layer), Was = old, Want = k });
            }
        }

        // ---- lighting: part of the settings ----
        class Glow : Zone
        {
            readonly int o; // first byte: effect, brightness, slowness, direction (backlight only), own colours, -, red, green, blue
            public Glow(bool box)
            {
                o = box ? 24 : 8; MaxBright = 100; MaxSpeed = 4; HasMany = true; if (box) { Name = "Light Box"; Effects = "흐름|Rainbow Cycle|숨쉬기|단색|꺼짐".Split('|'); Values = Enumerable.Range(0, 5).ToArray(); return; }
                Effects = "꺼짐|단색|Gradient|숨쉬기|Rainbow Cycle|Disco|Wave Left/Right|Wave Up/Down|Center Spread|Twinkle|Center Spin|Bottom Up|Rebound|Diagonal Flow|Laser Rain|Dots|Fireworks|Triangle|Reactive Ripple|Reactive Key|Reactive Trail|Reactive Firework|Reactive Beam|사용자 지정".Split('|'); Values = new[] { 255, 3, 2, 4, 1, 5, 6, 7, 8, 9, 10, 11, 12, 18, 19, 20, 21, 22, 14, 13, 15, 16, 17, 0 };
            }
            int Many { get { return o == 8 ? 12 : 27; } } int Red { get { return o == 8 ? 14 : 29; } }
            public Light From(byte[] c) { int h, s; Tint.Split(c[Red], c[Red + 1], c[Red + 2], out h, out s); return new Light { Effect = c[o], Bright = Math.Min(100, (int)c[o + 1]), Speed = Math.Max(0, 4 - c[o + 2]), Many = c[Many] != 0, Hue = h, Sat = s }; }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Check(p, d); return From(Load(p, d, Config(Active(p, d)))); } }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                Edit(bus, d, c => { if (w.Effect != now.Effect) c[o] = (byte)w.Effect; if (w.Bright != now.Bright) c[o + 1] = (byte)w.Bright; if (w.Speed != now.Speed) c[o + 2] = (byte)(4 - w.Speed); if (w.Many != now.Many) c[Many] = (byte)(w.Many ? 1 : 0); if (w.Hue != now.Hue || w.Sat != now.Sat) Tint.Mix(w.Hue, w.Sat).CopyTo(c, Red); });
            }
        }
    }

    /// <summary>Simulated keyboard of the Ace 68 family: Mem holds its tables by reading command. Profile 1 (the second) is active, as in the published captures.</summary>
    public class SimAceKeys : IFake
    {
        // slot : what the key types, as read from an Ace 68 Air III
        const string Places = "26:29 64:1E 22:1F 2:20 60:21 38:22 78:23 76:24 27:25 67:26 65:27 5:2D 28:2E 8:2A 55:49 66:2B 4:14 83:1A 0:08 40:15 18:17 16:1C 47:18 7:0C 25:12 45:13 68:2F 48:30 30:31 70:4C 46:39 81:04 80:16 82:07 58:09 36:0A 56:0B 3:0D 41:0E 12:0F 52:33 72:34 34:28 10:4B "
            + "6:E1 44:1D 49:1B 29:06 9:19 69:05 43:11 23:10 21:36 1:37 32:38 54:E5 53:52 50:4E 11:E0 71:E3 31:E2 63:2C 61:E6 14:FF 74:E4 33:50 73:51 13:4F";
        public Dictionary<int, byte[]> Mem = new Dictionary<int, byte[]>(); public List<string> Log = new List<string>(), Bad = new List<string>(); public int Writes, Deaf = -1, Garble = -1, Garbles = 1, Mute = -1; readonly int product;
        public SimAceKeys() : this(0x2132) { }
        public SimAceKeys(int product)
        {
            this.product = product; Mem[3] = new byte[] { 0x16, 1 }.Concat(Encoding.ASCII.GetBytes("Nov  8 2025,16:25:57GL8KH-PRO")).ToArray(); Mem[4] = new byte[] { 1, 3, 0, 1, 2, 3, 0xAA, 0xBB }.Concat(Enumerable.Repeat((byte)0xA2, 48)).ToArray();
            Mem[7] = new byte[2048]; Mem[8] = new byte[8192]; Mem[5] = new byte[256]; Mem[0xA0] = Enumerable.Range(0, 512).SelectMany(i => new byte[] { 0xA0, 1, 0x1E, 0, 9, 0x1E, 0x0C, 0x1E }).ToArray(); Mem[0xA4] = new byte[1024];
            for (int a = 0; a < 4; a++) { new byte[] { 0x50, (byte)(4 * a), 0xAA, 0xBB, 1, 1, 0, 6, 2, 0x64, 2, 0, 1, 0, 0xFF, 0, 0, 0, 0, 0, 5, 0, 0, 0, 1, 0x50, 2, 0, 1, 0x66, 0xE2, 0xFF }.CopyTo(Mem[5], a * 64); for (int i = 32; i < 64; i++) Mem[5][a * 64 + i] = 0x10; }
            var l = Places.Split(' ').Select(s => s.Split(':')).ToDictionary(s => int.Parse(s[0]), s => Convert.ToInt32(s[1], 16)); if (product == 0x300D) { int free = 90; foreach (int c in Enumerable.Range(58, 15).Concat(new[] { 53, 74, 77, 101 })) l[free++] = c; for (int i = 120; i < 123; i++) l[i] = 0; }
            for (int layer = 0; layer < 4; layer++) foreach (var x in l) { int c = x.Value; (c == 0xFF ? new byte[] { 0xF0, 0xFF, 1 } : c == 0 ? new byte[] { 0xF0, 0xFA, 0 } : c >= 0xE0 ? new byte[] { 0x10, (byte)(1 << c - 0xE0), 0 } : new byte[] { 0x10, 0, (byte)c }).CopyTo(Mem[7], layer * 512 + x.Key * 3); }
            for (int a = 0; a < 4; a++) Mem[7].CopyTo(Mem[8], a * 2048);
        }
        public Device Device { get { return new Device { Path = "sim-ace-" + product, Name = "MCHOSE Keyboard", Vendor = product < 0x3000 ? 0x41E4 : 0x3837, Product = product, Page = 1, Usage = 0, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimAceKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); var r = q.Dequeue(); if (r.Length != n) throw new Exception("Wrong size"); return r; }
            public void Write(byte[] m)
            {
                string line = BitConverter.ToString(m, 1); int cmd = m[2], n = m[5], at = m[6] | m[7] << 8, sum = 0; s.Log.Add(line); for (int i = 5; i < m.Length; i++) sum += m[i]; bool put = cmd == 6 || cmd == 9 || cmd == 0xA1 || cmd == 0xA5; int key = cmd == 9 ? 8 : put ? cmd - 1 : cmd;
                if (m.Length != 65 || m[0] != 0 || m[1] != 0x55 || m[3] != 0 || m[8] != 0 || m[4] != (byte)sum || n < 1 || n > 56 || !s.Mem.ContainsKey(key) || cmd != 3 && at + n > s.Mem[key].Length || !put && m.Skip(9).Any(b => b != 0)) { s.Bad.Add(line); return; }
                var a = s.Mem[key]; q.Enqueue(new byte[65]); var note = new byte[65]; note[1] = 0xA0; note[2] = 0x10; q.Enqueue(note); // idle noise and a moving key
                if (put) { s.Writes++; if (s.Mute >= 0 && s.Writes > s.Mute) return; if (s.Deaf != cmd) Array.Copy(m, 9, a, at, n); if (s.Garble == cmd) { a[at] ^= 0x40; if (--s.Garbles <= 0) s.Garble = -1; } }
                var r = new byte[65]; r[1] = 0xAA; r[2] = m[2]; r[6] = m[6]; r[7] = m[7]; int k = put ? n : Math.Min(n, a.Length - at); r[5] = (byte)k; if (put) Array.Copy(m, 9, r, 9, k); else Array.Copy(a, at, r, 9, k); int t = 0; for (int i = 5; i < 65; i++) t += r[i]; r[4] = (byte)t; q.Enqueue(r);
            }
        }
    }
}
