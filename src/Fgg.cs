using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Magnetic keyboards that use the FGG HUB protocol (MAD 60 V2 and relatives): 64-byte reports with id 6, whole areas read and written in 56-byte pieces.
    /// Every write follows read, change, write, read back. Reset, calibration and firmware commands are not implemented on purpose.
    /// </summary>
    public class Fgg : Magnet
    {
        const int Tested = 0x3256; // MAD 60 V2, the model the protocol was checked on
        class Info
        {
            public int Keymap, Slots, Advanced, Slot, Func, Bright, Speed, Step, MaxAct, MinAct, MaxRt, MinRt, MaxDead;
            public Info(byte[] d, Device dev)
            {
                if (d[0] != 0xAA || d[1] != 0xBB || (d[2] | d[3] << 8) != dev.Product) throw new Exception("키보드 정보 응답 미확인");
                Keymap = d[4] * 3; Slots = d[7]; Advanced = d[8] * 64; Bright = d[12] == 0 ? 4 : d[12]; Speed = d[13] == 0 ? 4 : d[13]; Step = ((d[16] & 0x80) != 0 ? 1 : 10) * Math.Max(1, d[16] & 0x7F); Slot = d[44] == 0 ? 10 : d[44]; Func = d[47] == 0 ? 64 : d[47];
                Func<int, int> um = i => (d[i] | d[i + 1] << 8) * Step; MaxAct = um(19); MinAct = um(21); MaxRt = um(23); MinRt = um(25); MaxDead = um(27);
                if (Keymap < 180 || Slots < 60 || Slots * 3 > Keymap || Slot != 10 && Slot != 12 || Func < 64 || Func > 256 || Advanced < 64 || MaxAct < 1000 || MaxAct > 10000 || MinAct < 1 || MinAct >= MaxAct || MaxRt <= MinRt || MaxRt > MaxAct || MaxDead > MaxAct) throw new Exception("키보드 정보 응답 미확인");
            }
        }
        Info info; int preset;

        // ---- transport ----
        static byte[] Trade(IPipe p, byte cmd, int at, int n, byte[] data)
        {
            var s = new byte[64]; s[0] = 6; s[1] = cmd; s[2] = (byte)at; s[3] = (byte)(at >> 8); s[4] = (byte)n; if (data != null) Array.Copy(data, at, s, 8, n);
            int sum = 0; for (int i = 1; i < 64; i++) sum += s[i]; s[5] = (byte)sum; s[6] = (byte)(sum >> 8); p.Write(s);
            for (int i = 0; i < 40; i++) { var r = p.Read(64, 2000); if (r[0] != 6 || r[1] != cmd || r[2] != s[2] || r[3] != s[3]) continue; if (r[7] != 0x55) throw new Exception("키보드가 요청을 거부함"); return r; } // key reports share the interface
            throw new Exception("키보드 응답 없음");
        }
        static byte[] Get(IPipe p, byte cmd, int size)
        {
            if (Array.IndexOf(new byte[] { 0x12, 0x14, 0x16, 0x17, 0x33, 0x35, 0x38, 0x3A }, cmd) < 0) throw new Exception("Command not allowed");
            var o = new byte[size]; for (int at = 0; at < size; at += 56) { int n = Math.Min(56, size - at); Array.Copy(Trade(p, cmd, at, n, null), 8, o, at, n); } return o;
        }
        /// <summary>Writes a whole area and reads it back. On a mismatch the old bytes are put back.</summary>
        static void Put(IPipe p, byte read, byte write, byte[] now, byte[] want)
        {
            if (Array.IndexOf(new byte[] { 0x15, 0x18, 0x34, 0x39, 0x3B }, write) < 0) throw new Exception("Command not allowed"); if (now.SequenceEqual(want)) return;
            try { Send(p, write, want); if (!Get(p, read, want.Length).SequenceEqual(want)) throw new Exception("설정 적용 확인 실패"); }
            catch { try { Send(p, write, now); } catch { } throw; }
        }
        static void Send(IPipe p, byte cmd, byte[] d) { for (int at = 0; at < d.Length; at += 56) Trade(p, cmd, at, Math.Min(56, d.Length - at), d); }
        static Info Ask(IPipe p, Device d) { return new Info(Get(p, 0x12, 64), d); }
        static int U16(byte[] b, int i) { return b[i] | b[i + 1] << 8; }
        static void W16(byte[] b, int i, int mask, int v) { v = U16(b, i) & ~mask | v & mask; b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); }

        // ---- keys ----
        static int Code(byte[] m, int slot)
        {
            int t = m[slot * 3], a = m[slot * 3 + 1], b = m[slot * 3 + 2]; if (t == 0x10 && a == 0) return b; if (t == 0x10 && b == 0) for (int i = 0; i < 8; i++) if (a == 1 << i) return 224 + i;
            return t == 0 ? 0 : 0x8000 | t << 4 & 0x7F0 | b & 15;
        }
        static byte[] Triple(int code) { return code >= 224 && code < 232 ? new byte[] { 0x10, (byte)(1 << code - 224), 0 } : new byte[] { 0x10, 0, (byte)code }; }
        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                var i = Ask(p, d); var m = Get(p, 0x16, i.Keymap); var use = new Dictionary<int, int>();
                for (int s = 0; s < i.Slots; s++) { int c = m[s * 3] == 0x60 && m[s * 3 + 1] == 1 && m[s * 3 + 2] == 0 ? Codes.Fn : Code(m, s); if (c == Codes.Fn || Codes.Basic(c)) use[s] = c; }
                var f = Definition.Standard(d.Name, d, i.Slots, use); f.Safe = d.Product == Tested; return f;
            }
        }
        static byte[] Layer(IPipe p, int l, Info i) { if (l < 0 || l > 1) throw new Exception("Invalid layer"); return Get(p, (byte)(l == 0 ? 0x17 : 0x33), i.Keymap); }
        public static byte[] Map(IBus bus, Device d, int cols, int layers)
        {
            using (var p = bus.Open(d, true)) { var i = Ask(p, d); var o = new byte[cols * layers * 2]; for (int l = 0; l < layers; l++) { var m = Layer(p, l, i); for (int s = 0; s < cols; s++) { int c = Code(m, s); o[(l * cols + s) * 2] = (byte)(c >> 8); o[(l * cols + s) * 2 + 1] = (byte)c; } } return o; }
        }
        public static int GetKey(IBus bus, Device d, int l, int slot) { using (var p = bus.Open(d, true)) return Code(Layer(p, l, Ask(p, d)), slot); }
        public static void SetKey(IBus bus, Device d, int l, int slot, int code)
        {
            if (!Codes.Basic(code)) throw new Exception("이 키보드에는 지정할 수 없는 키입니다.");
            using (var p = bus.Open(d, true))
            {
                var i = Ask(p, d); if (slot < 0 || slot >= i.Slots) throw new Exception("Invalid key"); var now = Layer(p, l, i); if (now[slot * 3] != 0x10) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다.");
                if (l == 1) { var k = Get(p, 0x35, 256); for (int n = 0; n < 256; n += 4) if (k[n] == slot && !(k[n] == 255 && k[n + 1] == 255)) throw new Exception("키보드가 잠근 키입니다."); }
                var want = (byte[])now.Clone(); Array.Copy(Triple(code), 0, want, slot * 3, 3); Put(p, (byte)(l == 0 ? 0x17 : 0x33), (byte)(l == 0 ? 0x18 : 0x34), now, want);
            }
        }

        // ---- board ----
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                var i = Ask(p, d); var g = Get(p, 0x14, i.Func); int[] rt = { 1, 5, 10, 20 }; if (g[63] > 3) throw new Exception("키보드 정보 응답 미확인"); int grid = Math.Max(i.Step, rt[g[63]]);
                var m = new Fgg { info = i, Step = i.Step < 10 ? 10 : i.Step, MinAct = i.MinAct, MaxAct = i.MaxAct, RtStep = Math.Max(grid, 10), MinRt = i.MinRt, MaxRt = i.MaxRt, MaxDead = i.MaxDead, HasRelease = true, HasBottom = true, HasTop = i.Slot >= 12, Modes = new[] { Last, Neutral, First, Second }, Raw = new[] { 0, 1, 2, 3 } }; m.ids = f.Keys.Select(Magnet.Id).ToArray();
                m.MinAct = (m.MinAct + m.Step - 1) / m.Step * m.Step; m.MaxAct = m.MaxAct / m.Step * m.Step; m.MaxDead = m.MaxDead / m.Step * m.Step;
                var b = new Board { Mag = m, State = m.Read(p) }; if (g[45] <= 3) { b.Rates = new[] { 1000, 2000, 4000, 8000 }; b.Rate = 8000 >> g[45]; b.SetRate = Rate; }
                var z = new Glow { MaxBright = i.Bright, MaxSpeed = i.Speed }; b.Zones.Add(z); b.Lights.Add(Glow.From(g, i)); return b;
            }
        }
        int[] ids;
        static void Rate(IBus bus, Device d, int hz) { Edit(bus, d, (g, i) => { int n = 0; while (n < 3 && 8000 >> n != hz) n++; if (8000 >> n != hz) throw new Exception("폴링레이트 미확인"); g[45] = (byte)n; }); }
        /// <summary>Changes a few bytes of the settings area and leaves the rest as it was.</summary>
        static void Edit(IBus bus, Device d, Action<byte[], Info> change) { using (var p = bus.Open(d, true)) { var i = Ask(p, d); var now = Get(p, 0x14, i.Func); var want = (byte[])now.Clone(); change(want, i); Put(p, 0x14, 0x15, now, want); } }

        // ---- switches ----
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Ask(p, d); return Read(p); } }
        MagState Read(IPipe p)
        {
            var t = Get(p, 0x38, info.Slots * info.Slot); var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++)
            {
                int o = (ids[n] & 255) * info.Slot; Func<int, int, int> um = (at, mask) => (U16(t, o + at) & mask) * info.Step;
                s.Tunes[n] = new Tune { Act = um(0, 0xFFFF), Rel = um(2, 0xFFFF), Rapid = (t[o + 5] & 0x40) != 0, Down = um(4, 0x1FFF), Up = um(6, 0x1FFF), Bottom = um(8, 0x0FFF), Top = info.Slot >= 12 ? um(10, 0xFFFF) : 0 };
            }
            foreach (var g in Records(Get(p, 0x17, info.Keymap), Get(p, 0x3A, info.Advanced))) if (g.Kind == 0x83) s.Pairs.Add(new Pair { A = g.Data[2], B = g.Data[5], Mode = ModeOf(g.Data[1] >> 4) });
            return s;
        }
        class Record { public int Start; public byte Kind; public byte[] Data; public List<int> Slots = new List<int>(); }
        /// <summary>Special key records and the keys that point at them. Anything inconsistent stops the edit.</summary>
        List<Record> Records(byte[] keys, byte[] area)
        {
            var l = new List<Record>();
            for (int s = 0; s < info.Slots; s++)
            {
                byte k = keys[s * 3]; if (k < 0x80 || k > 0x85) continue; int at = U16(keys, s * 3 + 1); var r = l.Find(x => x.Start == at);
                if (r == null)
                {
                    if (at + 2 > area.Length || area[at] != k) throw new Exception("고급 키 정보가 맞지 않아 건드리지 않았습니다."); int n = 2 + (k == 0x83 ? area[at + 1] & 15 : area[at + 1]); if (at + n > area.Length || k == 0x83 && n != 8) throw new Exception("고급 키 정보가 맞지 않아 건드리지 않았습니다.");
                    r = new Record { Start = at, Kind = k, Data = area.Skip(at).Take(n).ToArray() }; l.Add(r);
                }
                r.Slots.Add(s);
            }
            foreach (var r in l) if (r.Kind == 0x83 && !(r.Slots.Count == 2 && r.Slots.Contains(r.Data[2]) && r.Slots.Contains(r.Data[5]) && ModeOf(r.Data[1] >> 4) >= 0)) throw new Exception("고급 키 정보가 맞지 않아 건드리지 않았습니다.");
            return l.OrderBy(r => r.Start).ToList();
        }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                Ask(p, d);
                if (!want.SameTunes(now))
                {
                    var g = Get(p, 0x14, info.Func); if (g[58] != 0) { preset = g[58]; var c = (byte[])g.Clone(); c[58] = 0; Put(p, 0x14, 0x15, g, c); } // ready-made presets override per-key values
                    var t = Get(p, 0x38, info.Slots * info.Slot); var w = (byte[])t.Clone();
                    for (int n = 0; n < ids.Length; n++)
                    {
                        var v = want.Tunes[n]; var was = now.Tunes[n]; if (v.Same(was)) continue; int o = (ids[n] & 255) * info.Slot; Action<int, int, int, int> um = (at, mask, x, old) => { if (x != old) W16(w, o + at, mask, x / info.Step); };
                        um(0, 0xFFFF, v.Act, was.Act); um(2, 0xFFFF, v.Rel, was.Rel); um(4, 0x1FFF, v.Down, was.Down); um(6, 0x1FFF, v.Up, was.Up); um(8, 0x0FFF, v.Bottom, was.Bottom); if (info.Slot >= 12) um(10, 0xFFFF, v.Top, was.Top); w[o + 5] = (byte)(w[o + 5] & ~0x40 | (v.Rapid ? 0x40 : 0));
                    }
                    Put(p, 0x38, 0x39, t, w);
                }
                if (!want.SamePairs(now)) Pairs(p, want.Pairs);
            }
        }
        void Pairs(IPipe p, List<Pair> want)
        {
            var keys = Get(p, 0x17, info.Keymap); var area = Get(p, 0x3A, info.Advanced); var std = Get(p, 0x16, info.Keymap); var all = Records(keys, area); var k = (byte[])keys.Clone();
            Func<Pair, Record, bool> same = (x, r) => r.Kind == 0x83 && r.Data[2] == (x.A & 255) && r.Data[5] == (x.B & 255) && r.Data[1] >> 4 == Raw[x.Mode];
            foreach (var r in all.Where(r => r.Kind == 0x83 && !want.Any(x => same(x, r))).ToList()) { all.Remove(r); foreach (int s in r.Slots) Array.Copy(std, s * 3, k, s * 3, 3); }
            foreach (var x in want.Where(x => !all.Any(r => same(x, r))))
            {
                var r = new Record { Kind = 0x83, Data = new byte[8] }; r.Data[0] = 0x83; r.Data[1] = (byte)(Raw[x.Mode] << 4 | 6); int n = 2;
                foreach (int s in new[] { x.A & 255, x.B & 255 }) { if (k[s * 3] != 0x10) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); r.Data[n++] = (byte)s; bool mod = k[s * 3 + 2] == 0; r.Data[n++] = (byte)(mod ? 2 : 1); r.Data[n++] = mod ? k[s * 3 + 1] : k[s * 3 + 2]; r.Slots.Add(s); }
                all.Add(r);
            }
            var a = new byte[area.Length]; int at = 0;
            foreach (var r in all) { if (at + r.Data.Length > a.Length) throw new Exception("고급 키 공간이 가득 찼습니다."); Array.Copy(r.Data, 0, a, at, r.Data.Length); foreach (int s in r.Slots) { k[s * 3] = r.Kind; k[s * 3 + 1] = (byte)at; k[s * 3 + 2] = (byte)(at >> 8); } at += r.Data.Length; }
            Put(p, 0x3A, 0x3B, area, a); try { Put(p, 0x17, 0x18, keys, k); } catch { try { Put(p, 0x3A, 0x3B, a, area); } catch { } throw; } // the two areas belong together
        }

        class Glow : Zone
        {
            public Glow() { Effects = "파도|구름|네온|소용돌이|꽃|비행|비|흐름|색 섞기|숨쉬기|단색|물결|레이저|한 점|퍼짐|스캔|전환|사용자 지정|꺼짐".Split('|'); Values = Enumerable.Range(0, 19).ToArray(); HasMany = true; }
            public static Light From(byte[] g, Info i) { int h, s; Tint.Split(g[6], g[7], g[8], out h, out s); return new Light { Effect = g[1], Bright = Math.Min((int)g[2], i.Bright), Speed = Math.Max(0, i.Speed - g[3]), Many = g[5] == 1, Hue = h, Sat = s }; }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { var i = Ask(p, d); return From(Get(p, 0x14, i.Func), i); } }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                Edit(bus, d, (g, i) => { g[1] = (byte)w.Effect; g[2] = (byte)w.Bright; if (w.Speed != now.Speed) g[3] = (byte)(i.Speed - w.Speed); g[5] = (byte)(w.Many ? 1 : 0); if (w.Hue != now.Hue || w.Sat != now.Sat) { var c = Tint.Mix(w.Hue, w.Sat); g[6] = c[0]; g[7] = c[1]; g[8] = c[2]; } });
            }
        }
    }

    /// <summary>Hue and saturation, 0-255 as QMK counts them, to and from full-brightness RGB.</summary>
    public static class Tint
    {
        public static byte[] Mix(int hue, int sat)
        {
            double h = hue / 256.0 * 6, s = sat / 255.0; int i = (int)h; double f = h - i, p = 1 - s, q = 1 - s * f, t = 1 - s * (1 - f); double[][] c = { new[] { 1, t, p }, new[] { q, 1, p }, new[] { p, 1, t }, new[] { p, q, 1 }, new[] { t, p, 1 }, new[] { 1, p, q } }; return c[i % 6].Select(x => (byte)Math.Round(x * 255)).ToArray();
        }
        public static void Split(int r, int g, int b, out int hue, out int sat)
        {
            int hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)); double d = hi - lo; hue = 0; sat = hi == 0 ? 0 : (int)Math.Round(d / hi * 255); if (d == 0) return;
            double h = hi == r ? (g - b) / d : hi == g ? 2 + (b - r) / d : 4 + (r - g) / d; hue = (int)Math.Round((h < 0 ? h + 6 : h) / 6 * 256) & 255;
        }
    }
}
