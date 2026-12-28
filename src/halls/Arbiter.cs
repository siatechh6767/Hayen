using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Arbiter Studio keyboards: 64-byte frames whose bytes add up to 85. Actuation and rapid trigger are one table for the whole keyboard, read and written in packets of 29 keys.
    /// Rapid trigger is always on and has one distance for both directions. No save command is known; the maker's own page sends none.
    /// </summary>
    public static class ArbiterHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://app.arbiterstudio.com/", Owns = d => d.Usage == 1 && d.Input == 65 && d.Output == 65 && ArbiterKeys.Of(d) != null, Layout = ArbiterKeys.Layout, Board = ArbiterKeys.Board } };
    }

    public class ArbiterKeys : Magnet
    {
        internal class Model { public string Name; public int Vendor, Product, Page, Slots, Super, Layers = 1; public bool Tall; public int Keys { get { return Tall ? 81 : 68; } } } // Slots: places in the switch table; Keys: places in one layer of the keymap; Super: size of the SuperTap record, 0 = none
        static readonly Model[] Models =
        {
            M("Polar 65", 0x1A81, 0x2072, 0xFF01, 0), M("Polar 65", 0x1A81, 0x2072, 0xFF02, 6), M("Polar 65", 0x1A81, 0x208E, 0xFF02, 6), M("Nimbus 65", 0x1A81, 0x2077, 0xFF01, 0), M("Polar 65", 0x371C, 0xA005, 0xFF02, 6),
            new Model { Name = "Arbiter Polar 65", Vendor = 0x371C, Product = 0xA006, Page = 0xFF01 }, // the published readings of its table disagree by one key, so it is only recognised
            M("Polar 65 PRO", 0x371C, 0xA003, 0xFF02, 6, 2), M("Polar 65+", 0x371C, 0xA009, 0xFF02, 10, 2), new Model { Name = "Arbiter Polar 75 PRO", Vendor = 0x371C, Product = 0xA001, Page = 0xFF02, Slots = 82, Super = 6, Tall = true, Layers = 2 },
        };
        static Model M(string name, int vendor, int product, int page, int super, int layers = 1) { return new Model { Name = "Arbiter " + name, Vendor = vendor, Product = product, Page = page, Slots = 68, Super = super, Layers = layers }; }
        internal static Model Of(Device d) { return Models.FirstOrDefault(m => m.Vendor == d.Vendor && m.Product == d.Product && m.Page == d.Page); }
        // HID usage of every place in the table, 0 = no key
        static readonly int[] Small = Line("41 30-39 45 46 42 53 43 20 26 8 21 23 28 24 12 18 19 47 48 49 76 57 4 22 7 9 10 11 13 14 15 51 52 40 75 225 29 27 6 25 5 17 16 54 55 56 229 82 78 224 227 226 44 230 1 228 80 81 79");
        static readonly int[] Tall = Line("41 58-69 53 30-39 45 46 42 43 20 26 8 21 23 28 24 12 18 19 47 48 49 57 4 22 7 9 10 11 13 14 15 51 52 40 225 29 27 6 25 5 17 16 54 55 56 229 82 224 227 226 44 230 1 228 80 81 79 78 75 76 74 0");
        static int[] Line(string s) { return s.Split(' ').SelectMany(x => { var q = x.Split('-').Select(int.Parse).ToArray(); return Enumerable.Range(q[0], q[q.Length - 1] - q[0] + 1); }).Select(x => x == 1 ? Codes.Fn : x).ToArray(); }

        // ---- transport ----
        const byte SetTravel = 0, GetTravel = 1, Version = 2, SetKeys = 26, GetKeys = 27, SetSuper = 52, GetSuper = 53; const int Per = 29;
        static byte[] Trade(IPipe p, Device d, byte cmd, bool pages, byte[] v)
        {
            if (Array.IndexOf(new[] { SetTravel, GetTravel, Version, SetKeys, GetKeys, SetSuper, GetSuper }, cmd) < 0 || v.Length > 59) throw new Exception("Command not allowed");
            var q = new byte[d.Output]; q[2] = (byte)(cmd | (pages ? 0x40 : 0)); q[4] = (byte)v.Length; v.CopyTo(q, 5); q[64] = Sum(q); p.Write(q);
            var r = Hall.Wait(p, d.Input, 1500, x => !(x[1] == 4 && x[2] == 0xC9) && (x[2] & 63) == cmd && x[64] == Sum(x) && (cmd != GetTravel && cmd != GetKeys || x[3] != 0 || (x[5] & 15) == (v[0] & 15))); // 04 C9 announces a profile change
            if (r[3] != 0) throw new Exception("키보드가 요청을 거부함"); int n = r[4] == 255 ? 0 : r[4]; if (n > 59) throw Hall.Odd(); return r.Skip(5).Take(n).ToArray();
        }
        static byte Sum(byte[] f) { int s = 85; for (int i = 1; i < 64; i++) s -= f[i]; return (byte)s; }
        /// <summary>Two bytes per place. Switches: actuation and rapid trigger, in 0.1 mm. Keymap: key code and a parameter.</summary>
        static byte[] Table(IPipe p, Device d, int slots, byte get = GetTravel)
        {
            var t = new List<byte>(); int all = (slots + Per - 1) / Per;
            for (int i = 0; i < all; i++) { var r = Trade(p, d, get, true, new[] { (byte)(i | all << 4) }); int n = Math.Min(Per, slots - i * Per) * 2; if (r.Length != n + 1 || r[0] != (i | all << 4)) throw Hall.Odd(); t.AddRange(r.Skip(1)); }
            return t.ToArray();
        }
        static void Send(IPipe p, Device d, byte[] t, byte set = SetTravel) { int all = (t.Length / 2 + Per - 1) / Per; for (int i = 0; i < all; i++) Trade(p, d, set, true, new[] { (byte)(i | all << 4) }.Concat(t.Skip(i * Per * 2).Take(Per * 2)).ToArray()); }
        static byte[] Super(IPipe p, Device d, int size) { var r = Trade(p, d, GetSuper, false, new byte[size]); if (r.Length != size && !(size == 10 && r.Length >= 8)) throw Hall.Odd(); return r; }

        public static Definition Layout(IBus bus, Device d)
        {
            var m = Of(d); if (m.Slots == 0) throw new Hall.Elsewhere(m.Name);
            using (var p = bus.Open(d, true)) { if (Trade(p, d, Version, false, new byte[0]).Length < 8) throw Hall.Odd(); Table(p, d, m.Slots); }
            var keys = m.Tall ? Tall : Small; var use = new Dictionary<int, int>(); for (int i = 0; i < keys.Length; i++) if (keys[i] != 0) use[i] = keys[i]; return Definition.Standard(m.Name, d, m.Slots, use);
        }

        // ---- keymap: all keys of the main layer, then all of the Fn layer where there is one. Same order as the switches; the last, empty place of the 75 PRO is missing ----
        class ArbiterMap : KeyMap
        {
            public Model Model;
            // Windows virtual key codes, only those the maker's own layouts contain
            static readonly Dictionary<int, int> Usage = Codings();
            static Dictionary<int, int> Codings()
            {
                var t = new Dictionary<int, int>(); for (int i = 0; i < 26; i++) t[65 + i] = 4 + i; for (int i = 0; i < 9; i++) t[49 + i] = 30 + i; t[48] = 39; for (int i = 0; i < 12; i++) t[112 + i] = 58 + i;
                foreach (var s in "13:40 27:41 8:42 9:43 32:44 189:45 187:46 219:47 221:48 220:49 186:51 222:52 192:53 188:54 190:55 191:56 20:57 45:73 36:74 33:75 46:76 35:77 34:78 39:79 37:80 40:81 38:82 162:224 160:225 164:226 91:227 163:228 161:229 165:230".Split(' ')) { var q = s.Split(':'); t[int.Parse(q[0])] = int.Parse(q[1]); } return t;
            }
            static int Does(byte key, byte more) { int u; return more != 0 ? Codes.Other : key == 0 ? 0 : key == 242 || key == 245 ? Codes.Fn : Usage.TryGetValue(key, out u) ? u : Codes.Other; } // the second byte is always 0 in what the maker writes
            byte[] All(IPipe p, Device d) { return Table(p, d, Model.Keys * Layers, GetKeys); }
            public override int[] Read(IBus bus, Device d, int layer, int cols)
            {
                using (var p = bus.Open(d, true)) { var t = All(p, d); int o = layer * Model.Keys * 2; return Enumerable.Range(0, Math.Max(cols, Model.Keys)).Select(s => s < Model.Keys ? Does(t[o + s * 2], t[o + s * 2 + 1]) : 0).ToArray(); }
            }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (slot >= Model.Keys) throw new Exception("Invalid key"); int key = Usage.Where(x => x.Value == code).Select(x => x.Key).FirstOrDefault(); if (key == 0) throw new Exception("이 키보드에는 지정할 수 없는 키입니다."); // number pad, Print Screen and others: no source shows the code
                using (var p = bus.Open(d, true))
                {
                    if (Model.Super > 0) { var r = Super(p, d, Model.Super); int o = Model.Super == 10 ? 2 : 0; if (r[o + 2] != 0 && (r[o + 4] == slot || r[o + 5] == slot)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); }
                    var t = All(p, d); int at = (layer * Model.Keys + slot) * 2; if (!Codes.Basic(Does(t[at], t[at + 1]))) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); var w = (byte[])t.Clone(); w[at] = (byte)key; if (w.SequenceEqual(t)) return;
                    try { Send(p, d, w, SetKeys); if (!All(p, d).SequenceEqual(w)) throw new Exception("설정 적용 확인 실패"); } catch { try { Send(p, d, t, SetKeys); } catch { } throw; }
                }
            }
        }

        // ---- switches ----
        Model model; int[] ids;
        public static Board Board(IBus bus, Device d, Definition f)
        {
            var m = new ArbiterKeys { model = Of(d), ids = f.Keys.Select(Magnet.Id).ToArray(), Step = 100, MinAct = 100, MaxAct = 3800, RtStep = 100, MinRt = 100, MaxRt = 2400, MaxPairs = 0, OneRt = true, AlwaysRapid = true };
            using (var p = bus.Open(d, true))
            {
                bool pairs = m.model.Super == 0; // known which keys SuperTap holds, or there is none
                if (m.model.Super > 0) try { var r = Super(p, d, m.model.Super); pairs = true; if (m.Plain(r)) { m.MaxPairs = 1; m.Modes = new[] { Last }; m.Raw = new[] { 1 }; } } catch { } // a pair kept in a way that is not documented is neither shown nor touched
                return new Board { Mag = m, State = m.Read(p, d), Fleeting = true, Keys = pairs ? new ArbiterMap { Layers = m.model.Layers, Model = m.model } : null };
            }
        }
        // the longer record has two more bytes in front of the mode
        int Shift { get { return model.Super == 10 ? 2 : 0; } }
        bool Plain(byte[] r) { int o = Shift; return r[o + 2] == 0 || r[0] == 0 && r[o + 1] == 1 && r[o + 3] == 0 && r[o + 4] != r[o + 5] && ids.Contains(r[o + 4]) && ids.Contains(r[o + 5]); }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) return Read(p, d); }
        MagState Read(IPipe p, Device d)
        {
            var t = Table(p, d, model.Slots); var s = new MagState { Ids = ids, Tunes = ids.Select(k => new Tune { Act = t[k * 2] * 100, Rel = t[k * 2] * 100, Rapid = true, Down = t[k * 2 + 1] * 100, Up = t[k * 2 + 1] * 100 }).ToArray() };
            if (MaxPairs > 0) { var r = Super(p, d, model.Super); int o = Shift; if (!Plain(r)) throw Hall.Odd(); if (r[o + 2] != 0) s.Pairs.Add(new Pair { A = r[o + 4], B = r[o + 5], Mode = 0 }); } return s;
        }
        static byte Unit(int v, int max) { if (v < 100 || v > max || v % 100 != 0) throw new Exception("Invalid value"); return (byte)(v / 100); }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                if (!want.SameTunes(now))
                {
                    var t = Table(p, d, model.Slots); var w = (byte[])t.Clone();
                    for (int i = 0; i < ids.Length; i++)
                    {
                        var v = want.Tunes[i]; var was = now.Tunes[i]; if (v.Same(was)) continue; bool down = v.Down != was.Down, up = v.Up != was.Up; if (!v.Rapid || down && up && v.Down != v.Up) throw new Exception("설정 적용 확인 실패"); // it cannot be switched off, and one distance serves both directions
                        if (v.Act != was.Act) w[ids[i] * 2] = Unit(v.Act, MaxAct); if (down || up) w[ids[i] * 2 + 1] = Unit(down ? v.Down : v.Up, MaxRt);
                    }
                    if (!w.SequenceEqual(t)) try { Send(p, d, w); if (!Table(p, d, model.Slots).SequenceEqual(w)) throw new Exception("설정 적용 확인 실패"); } catch { try { Send(p, d, t); } catch { } throw; }
                }
                if (!want.SamePairs(now)) Pairs(p, d, want.Pairs);
            }
        }
        void Pairs(IPipe p, Device d, List<Pair> want)
        {
            if (MaxPairs == 0 || want.Count > 1) throw new Exception("고급 키 공간이 가득 찼습니다."); var r = Super(p, d, model.Super); if (!Plain(r)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); int o = Shift; var w = (byte[])r.Clone();
            if (want.Count == 0) w[o + 2] = 0; else { var x = want[0]; if (x.A == x.B || !ids.Contains(x.A) || !ids.Contains(x.B)) throw new Exception("Invalid key"); w[0] = 0; w[o + 1] = 1; w[o + 2] = 1; w[o + 3] = 0; w[o + 4] = (byte)x.A; w[o + 5] = (byte)x.B; }
            try { Trade(p, d, SetSuper, false, Fill(w)); if (!Super(p, d, model.Super).SequenceEqual(w)) throw new Exception("설정 적용 확인 실패"); } catch { try { Trade(p, d, SetSuper, false, Fill(r)); } catch { } throw; }
        }
        byte[] Fill(byte[] r) { var w = new byte[model.Super]; Array.Copy(r, w, Math.Min(r.Length, w.Length)); return w; }
    }

    /// <summary>Simulated Arbiter keyboard: Travel is its table, Super its SuperTap record, Map its keymap.</summary>
    public class SimArbiterKeys : IFake
    {
        public Device Dev; public byte[] Travel, Super, Map; public List<string> Log = new List<string>(); public int Bad, FailAt = -1, FailSuper = -1, FailMap = -1; public bool Forget, Refuse, NoMap; int packets, supers, maps;
        // key codes as the maker's layouts list them
        const string Main65 = "27 49 50 51 52 53 54 55 56 57 48 189 187 8 192 9 81 87 69 82 84 89 85 73 79 80 219 221 220 46 20 65 83 68 70 71 72 74 75 76 186 222 13 33 160 90 88 67 86 66 78 77 188 190 191 161 38 34 162 91 164 32 165 245 163 37 40 39",
            Fn65 = "224 112 113 114 115 116 117 118 119 120 121 122 123 8 45 9 81 87 69 82 84 89 85 177 176 179 174 175 173 42 20 65 83 68 70 71 72 74 75 76 186 222 148 36 249 90 88 67 86 66 78 77 188 190 191 202 204 35 162 243 242 32 242 245 163 206 205 207",
            Main75 = "27 112 113 114 115 116 117 118 119 120 121 122 123 192 49 50 51 52 53 54 55 56 57 48 189 187 8 9 81 87 69 82 84 89 85 73 79 80 219 221 220 20 65 83 68 70 71 72 74 75 76 186 222 13 160 90 88 67 86 66 78 77 188 190 191 161 38 162 91 164 32 165 245 163 37 40 39 34 33 46 36",
            Fn75 = "27 112 113 114 115 116 117 118 119 177 179 176 42 45 49 50 51 52 53 54 55 56 57 48 189 187 8 9 81 87 69 82 84 89 85 73 79 80 219 221 220 20 65 83 68 70 71 72 74 75 76 186 222 13 249 90 88 67 86 66 78 77 188 190 191 161 38 162 91 164 32 242 245 163 37 40 39 34 33 46 35";
        public SimArbiterKeys() : this(0x2072) { }
        public SimArbiterKeys(int product) : this(product, product == 0x2077 || product == 0xA006 ? 0xFF01 : 0xFF02) { }
        public SimArbiterKeys(int product, int page)
        {
            Dev = new Device { Path = "sim-arbiter", Name = "Gaming Keyboard", Vendor = product >> 12 == 0xA ? 0x371C : 0x1A81, Product = product, Page = page, Usage = 1, Input = 65, Output = 65 };
            Travel = Enumerable.Repeat((byte)10, (product == 0xA001 ? 82 : product == 0xA006 ? 69 : 68) * 2).ToArray(); Super = product == 0xA009 ? new byte[] { 0, 7, 8, 1, 0, 0, 3, 4, 0, 0 } : new byte[] { 0, 1, 0, 0, 3, 4 };
            Map = (product == 0xA001 ? Main75 + " " + Fn75 : product == 0xA003 || product == 0xA009 ? Main65 + " " + Fn65 : Main65).Split(' ').SelectMany(x => new byte[] { byte.Parse(x), 0 }).ToArray();
        }
        public Device Device { get { return Dev; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimArbiterKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Say(byte cmd, byte status, byte[] v) { var r = new byte[65]; r[2] = cmd; r[3] = status; r[4] = (byte)v.Length; v.CopyTo(r, 5); r[64] = (byte)(85 - r.Sum(x => (int)x)); q.Enqueue(r); }
            public void Write(byte[] m)
            {
                if (m.Length != 65 || m[0] != 0 || (m.Sum(x => (int)x) & 255) != 85 || m[4] > 59) { s.Bad++; return; } int n = m[4], all = (s.Travel.Length / 2 + 28) / 29; s.Log.Add(BitConverter.ToString(m, 1, 4 + n)); var v = m.Skip(5).Take(n).ToArray(); var note = new byte[65]; note[1] = 4; note[2] = 0xC9; q.Enqueue(note);
                if (m[2] == 2) Say(2, 0, new byte[] { 5, 0, 0, 0, 0, 0, 0, 1 });
                else if (m[2] == 0x41 && n == 1 && v[0] >> 4 == all) Say(0x41, 0, v.Concat(s.Travel.Skip((v[0] & 15) * 58).Take(58)).ToArray());
                else if (m[2] == 0x40 && v[0] >> 4 == all && n == 1 + s.Travel.Skip((v[0] & 15) * 58).Take(58).Count()) { if (s.packets++ == s.FailAt) { Say(0x40, 1, new byte[0]); return; } if (!s.Forget) Array.Copy(v, 1, s.Travel, (v[0] & 15) * 58, n - 1); Say(0x40, 0, new byte[] { 1, 0, 0, 0 }); }
                else if (m[2] == 0x5B && !s.NoMap && n == 1 && v[0] >> 4 == (s.Map.Length + 57) / 58) Say(0x5B, 0, v.Concat(s.Map.Skip((v[0] & 15) * 58).Take(58)).ToArray());
                else if (m[2] == 0x5A && v[0] >> 4 == (s.Map.Length + 57) / 58 && n == 1 + s.Map.Skip((v[0] & 15) * 58).Take(58).Count()) { if (s.maps++ == s.FailMap) { Say(0x5A, 1, new byte[0]); return; } if (!s.Forget) Array.Copy(v, 1, s.Map, (v[0] & 15) * 58, n - 1); Say(0x5A, 0, new byte[] { 1, 0, 0, 0 }); }
                else if (m[2] == 53) { if (s.Refuse) Say(53, 3, new byte[0]); else Say(53, 0, s.Super); }
                else if (m[2] == 52 && n == s.Super.Length) { if (s.supers++ == s.FailSuper) { s.Super[s.Super.Length - 1] = 99; Say(52, 2, new byte[0]); return; } s.Super = v; Say(52, 0, new byte[] { 1, 0, 0, 0 }); }
                else { s.Bad++; Say((byte)(m[2] & 63), 3, new byte[0]); }
            }
        }
    }
}
