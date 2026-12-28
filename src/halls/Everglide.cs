using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Everglide AE64 Max and AE64 Pro. A message is a family, a command and its arguments; the reply starts the same way. Every key has its own record, in micrometres.
    /// Firmware (family 8), calibration, profile, macro and gamepad commands are not implemented on purpose, and the fields that describe the sensor go back exactly as read.
    /// </summary>
    public static class EverglideHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://www.everglide.com/", Owns = d => d.Vendor == 0x1CA6 && (d.Product == 0x300D || d.Product == 0x300A) && d.Page == 0xFFB0 && d.Usage == 1 && d.Input == 65 && d.Output == 65, Layout = GlideKeys.Layout, Board = GlideKeys.Board } };
    }

    public class GlideKeys : Magnet
    {
        const int Wide = 21; // key number = row * 21 + column; rows run from 1 to 5
        // columns that hold a key, with the usual HID usage (1 = Fn)
        static readonly string[] Rows =
        {
            "0:41 1:30 2:31 3:32 4:33 5:34 6:35 7:36 8:37 9:38 10:39 11:45 12:46 13:42", "0:43 1:20 2:26 3:8 4:21 5:23 6:28 7:24 8:12 9:18 10:19 11:47 12:48 13:49", "0:57 1:4 2:22 3:7 4:9 5:10 6:11 7:13 8:14 9:15 10:51 11:52 13:40",
            "0:225 2:29 3:27 4:6 5:25 6:5 7:17 8:16 9:54 10:55 11:56 12:229 13:82 14:76", "0:224 1:227 2:226 6:44 9:230 10:1 12:80 13:81 14:79",
        };

        // ---- transport ----
        /// <summary>Reads, and the few writes this driver needs. Everything else is refused here.</summary>
        static bool Allowed(byte[] q)
        {
            switch (q[0] << 8 | q[1])
            {
                case 0x0102: return q.Length == 2; case 0x0208: case 0x020C: return q[2] == 0; case 0x0202: return q.Length == 3 && q[2] >= 2 && q[2] <= 5; case 0x0205: return q[2] < 2 || q[2] == 2 && q.Length == 4 && q[3] <= 5;
                case 0x0301: return q.Length == 4 && q[2] < 2 && q[3] >= 1 && q[3] <= 5; case 0x0304: return q.Length == 7 && q[2] < 2 && Key(q, 3) && Codes.Basic(U16(q, 5)); case 0x0303: case 0x0306: case 0x0401: case 0x0501: case 0x0601: return true; case 0x0402: return q.Length == 27 && Key(q, 2); case 0x0502: return q.Length == 10 && q[2] < 2 && q[3] == 0; case 0x0602: return Key(q, 2) && (q.Length == 5 && q[4] == 0 || q.Length == 14 && q[4] == 6 && Key(q, 5)); default: return false;
            }
        }
        static bool Key(byte[] q, int i) { return q[i] >= 1 && q[i] <= 5 && q[i + 1] < Wide; }
        static byte[] Trade(IPipe p, Device d, int ms, params byte[] q)
        {
            if (!Allowed(q)) throw new Exception("Command not allowed"); var s = new byte[d.Output]; q.CopyTo(s, 1); p.Write(s);
            bool echo = q[0] == 3 && (q[1] == 1 || q[1] == 3) || q[0] >= 4 && q[1] == 1; // these replies name the key or area they are about
            return Hall.Wait(p, d.Input, ms, r => r[1] == q[0] && r[2] == q[1] && (!echo || r[3] == q[2] && r[4] == q[3] && (q[0] != 3 || q[1] != 3 || r[5] == q[4]))).Skip(1).ToArray();
        }
        static byte[] Ask(IPipe p, Device d, params byte[] q) { return Trade(p, d, 1500, q); }
        static void Save(IPipe p, Device d, byte group) { Ask(p, d, 2, 2, group); }
        static int U16(byte[] b, int i) { return b[i] | b[i + 1] << 8; }
        static void W16(byte[] b, int i, int v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); }
        /// <summary>Only the board number the keyboard itself gives counts, and only while it runs its normal program.</summary>
        static void Check(IPipe p, Device d) { var r = Ask(p, d, 1, 2); if (r[16] != 0) throw Hall.Odd(); if (r[4] != 0 || r[5] != 0x30 || r[6] != 0 || r[7] != (d.Product & 255)) throw new Hall.Elsewhere(d.Name); }

        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); var use = new Dictionary<int, int>();
                for (int row = 1; row <= 5; row++)
                {
                    var r = Ask(p, d, 3, 6, 0, (byte)row); // the factory keymap
                    foreach (var x in Rows[row - 1].Split(' ')) { var q = x.Split(':'); int col = int.Parse(q[0]), std = int.Parse(q[1]), c = U16(r, 4 + col * 2); use[row * Wide + col] = c == 0xF101 || !Codes.Basic(c) && std == 1 ? Codes.Fn : Codes.Basic(c) ? c : std; }
                }
                return Definition.Standard(d.Product == 0x300D ? "Everglide AE64 Max" : "Everglide AE64 Pro", d, 6 * Wide, use);
            }
        }

        // ---- board ----
        int[] ids; List<Pair> sent = new List<Pair>();
        static byte Row(int id) { return (byte)(id / Wide); } static byte Col(int id) { return (byte)(id % Wide); }
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); int step = Math.Max(10, (int)Ask(p, d, 2, 0x0C, 0)[3]); if (step % 10 != 0) throw Hall.Odd();
                var m = new GlideKeys { ids = f.Keys.Select(Magnet.Id).ToArray(), Step = step, RtStep = step, HasTop = true, HasBottom = true, Modes = new[] { Last, First, Second, Neutral }, Raw = new[] { 0, 1, 2, 3 } };
                var all = m.ids.Select(k => m.Record(p, d, k)).ToArray(); int deep = all.Min(r => U16(r, 23)); if (deep < 1000 || deep > 5000) throw Hall.Odd(); // the switch with the shortest travel sets the limit
                m.MinAct = m.MinRt = (99 + step) / step * step; m.MaxAct = Math.Min(deep, 4000) / step * step; m.MaxRt = Math.Min(m.MaxAct, 2000 / step * step); m.MaxDead = Math.Min(1000, deep / 2) / step * step; // below 0.1 mm the firmware may pick its own value
                var b = new Board { Mag = m, State = m.State(all, m.Pairs(p, d)), Keys = new GlideMap { Layers = 2 } };
                try { var l = Ask(p, d, 2, 5, 0); var now = Ask(p, d, 2, 5, 1)[3]; var v = l.Skip(4).Take(Math.Min((int)l[3], 6)).Where(x => x <= 5).ToArray(); if (v.Contains(now)) { b.Rates = v.Select(x => 8000 >> x).OrderBy(x => x).ToArray(); b.Rate = 8000 >> now; b.SetRate = Rate; } } catch { }
                try { var a = Ask(p, d, 2, 8, 0); for (byte i = 0; i < Math.Min((int)a[3], 2); i++) { if (a[4 + i * 4] != i || a[5 + i * 4] == 0) break; var z = new Glow(i, a[5 + i * 4]); var l = z.Read(p, d); b.Zones.Add(z); b.Lights.Add(l); } } catch { }
                return b;
            }
        }
        /// <summary>The change makes the keyboard reconnect, sometimes before it has answered. It is then asked again until it is back.</summary>
        static void Rate(IBus bus, Device d, int hz)
        {
            byte v = 0; while (v < 5 && 8000 >> v != hz) v++; if (8000 >> v != hz) throw new Exception("폴링레이트 미확인");
            using (var p = bus.Open(d, true)) { Check(p, d); var l = Ask(p, d, 2, 5, 0); if (!l.Skip(4).Take(Math.Min((int)l[3], 6)).Contains(v)) throw new Exception("폴링레이트 미확인"); try { Trade(p, d, 500, 2, 5, 2, v); } catch { } }
            int now = -1; for (int i = 0; i < 16 && now < 0; i++) { Settle.For(500); try { using (var p = bus.Open(d, true)) now = Ask(p, d, 2, 5, 1)[3]; } catch { } } if (now != v) throw new Exception("폴링레이트 미확인");
        }

        // ---- switches ----
        // record: 4 mode, 5 actuation, 7 release, 9 actuation with rapid trigger, 11 and 13 sensitivity, 15 and 17 dead zones, from 19 on the sensor's own fields
        byte[] Record(IPipe p, Device d, int k) { return Ask(p, d, 4, 1, Row(k), Col(k)); }
        static void Put(IPipe p, Device d, byte[] r) { var q = r.Take(27).ToArray(); q[1] = 2; Ask(p, d, q); }
        static bool Rt(byte[] r) { return r[4] == 1 || r[4] == 2; }
        static Tune From(byte[] r) { int act = U16(r, Rt(r) ? 9 : 5); return new Tune { Act = act, Rel = act, Rapid = Rt(r), Down = U16(r, 11), Up = U16(r, 13), Top = U16(r, 15), Bottom = U16(r, 17) }; }
        MagState State(byte[][] all, List<Pair> pairs) { return new MagState { Ids = ids, Tunes = all.Select(From).ToArray(), Pairs = pairs }; }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Check(p, d); return State(ids.Select(k => Record(p, d, k)).ToArray(), Pairs(p, d)); } }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                Check(p, d); if (!want.SameTunes(now)) Tunes(p, d, want, now); if (!want.SamePairs(now)) Change(p, d, want.Pairs, now.Pairs);
            }
        }
        void Tunes(IPipe p, Device d, MagState want, MagState now)
        {
            var old = new List<byte[]>(); var next = new List<byte[]>();
            for (int i = 0; i < ids.Length; i++)
            {
                var v = want.Tunes[i]; var was = now.Tunes[i]; if (v.Same(was)) continue; var r = Record(p, d, ids[i]); var w = (byte[])r.Clone(); if (r[4] > 2) throw Hall.Odd(); // a mode nobody described
                int max = Math.Min(4000, U16(r, 23)); foreach (int x in new[] { v.Act, v.Down, v.Up, v.Top, v.Bottom }) if (x < 0 || x > max && !(v.Rapid == was.Rapid && x == 0)) throw new Exception("Invalid value"); if (v.Act <= 0 || v.Rapid && (v.Down <= 0 || v.Up <= 0)) throw new Exception("Invalid value");
                if (v.Rapid != was.Rapid) w[4] = (byte)(v.Rapid ? 1 : 0); if (v.Act != was.Act || v.Rapid != was.Rapid) { if (v.Rapid) W16(w, 9, v.Act); else { W16(w, 5, v.Act); W16(w, 7, v.Act); } } // the firmware keeps release equal to actuation
                if (v.Down != was.Down) W16(w, 11, v.Down); if (v.Up != was.Up) W16(w, 13, v.Up); if (v.Top != was.Top) W16(w, 15, v.Top); if (v.Bottom != was.Bottom) W16(w, 17, v.Bottom); old.Add(r); next.Add(w);
            }
            int done = 0;
            try { foreach (var w in next) { done++; Put(p, d, w); if (!Record(p, d, w[2] * Wide + w[3]).Take(27).SequenceEqual(w.Take(27))) throw new Exception("설정 적용 확인 실패"); } Save(p, d, 2); }
            catch { foreach (var r in old.Take(done)) try { Put(p, d, r); } catch { } try { Save(p, d, 2); } catch { } throw; }
        }

        // ---- SOCD ----
        // record: 4 kind (6 = SOCD), 5 row and 6 column of the partner, 7 and 9 the two key codes, 11 delay, 13 how this key wins
        byte[] Special(IPipe p, Device d, int k) { return Ask(p, d, 6, 1, Row(k), Col(k), 0); }
        static int Partner(byte[] r) { return r[4] == 6 && Key(r, 5) ? r[5] * Wide + r[6] : -1; }
        static readonly int[,] Sides = { { 0, 0 }, { 1, 2 }, { 2, 1 }, { 3, 3 } };
        List<Pair> Pairs(IPipe p, Device d)
        {
            var l = new List<Pair>(); var all = ids.ToDictionary(k => k, k => Special(p, d, k));
            foreach (int a in ids.OrderBy(k => k))
            {
                int b = Partner(all[a]); if (b <= a || !all.ContainsKey(b) || Partner(all[b]) != a) continue; int mode = Enumerable.Range(0, 4).Where(m => all[a][13] == Sides[m, 0] && all[b][13] == Sides[m, 1]).DefaultIfEmpty(-1).First(); if (mode < 0) continue;
                var x = new Pair { A = a, B = b, Mode = mode }; var y = new Pair { A = b, B = a, Mode = mode == 1 ? 2 : mode == 2 ? 1 : mode }; l.Add(sent.Any(y.Same) ? y : x); // the keyboard stores no order, so the one last chosen on the page is kept
            }
            return l;
        }
        void Change(IPipe p, Device d, List<Pair> want, List<Pair> now)
        {
            var add = want.Where(x => !now.Any(x.Same)).ToList(); var drop = now.Where(x => !want.Any(x.Same)).ToList(); var keys = add.Concat(drop).SelectMany(x => new[] { x.A, x.B }).Distinct().ToList();
            if (keys.Any(k => !ids.Contains(k)) || add.Any(x => x.A == x.B || x.Mode < 0 || x.Mode > 3)) throw new Exception("Invalid key");
            var old = keys.ToDictionary(k => k, k => Special(p, d, k)); var tune = keys.ToDictionary(k => k, k => Record(p, d, k)); var code = new Dictionary<int, int>();
            foreach (int k in keys)
            {
                bool ours = drop.Any(x => x.Uses(k) && Partner(old[k]) == (x.A == k ? x.B : x.A)); if (old[k][4] != 0 && !ours) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다.");
                if (add.Any(x => x.Uses(k))) { code[k] = U16(Ask(p, d, 3, 3, 0, Row(k), Col(k)), 5); if (code[k] < 4 || code[k] > 231) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); }
            }
            var next = keys.Where(k => !add.Any(x => x.Uses(k))).ToDictionary(k => k, k => new byte[] { 6, 2, Row(k), Col(k), 0 });
            foreach (var x in add) for (int i = 0; i < 2; i++)
                {
                    int a = i == 0 ? x.A : x.B, b = i == 0 ? x.B : x.A; var w = new byte[] { 6, 2, Row(a), Col(a), 6, Row(b), Col(b), 0, 0, 0, 0, 0, 0, (byte)Sides[x.Mode, i] }; W16(w, 7, code[a]); W16(w, 9, code[b]);
                    if (Partner(old[a]) == b) Array.Copy(old[a], 7, w, 7, 6); next[a] = w; // same two keys, new rule: codes and delay stay
                }
            var before = sent; bool begun = false;
            try
            {
                begun = true; foreach (int k in keys.OrderBy(k => next[k].Length)) Ask(p, d, next[k]);
                foreach (int k in keys) { var r = Special(p, d, k); if (!r.Skip(2).Take(next[k].Length - 2).SequenceEqual(next[k].Skip(2))) throw new Exception("설정 적용 확인 실패"); }
                foreach (int k in keys) Retune(p, d, k, tune[k]); Save(p, d, 5); Save(p, d, 2); sent = want.Select(x => new Pair { A = x.A, B = x.B, Mode = x.Mode }).ToList();
            }
            catch
            {
                if (begun) { foreach (int k in keys) try { var q = old[k].Take(old[k][4] == 0 ? 5 : 14).ToArray(); q[1] = 2; Ask(p, d, q); } catch { } foreach (int k in keys) try { Retune(p, d, k, tune[k]); } catch { } try { Save(p, d, 5); Save(p, d, 2); } catch { } } sent = before; throw;
            }
        }
        /// <summary>The firmware resets a key's depths when its special function changes, so they are put back. Sensor fields stay as they are now.</summary>
        void Retune(IPipe p, Device d, int k, byte[] was)
        {
            var r = Record(p, d, k); if (r.Skip(4).Take(15).SequenceEqual(was.Skip(4).Take(15))) return; var w = (byte[])r.Clone(); Array.Copy(was, 4, w, 4, 15); Put(p, d, w); if (!Record(p, d, k).Take(27).SequenceEqual(w.Take(27))) throw new Exception("설정 적용 확인 실패");
        }

        // ---- key assignments ----
        /// <summary>Main and Fn1 layer of the active profile, one 16-bit code per key. 1 falls through to the layer below, 0xF101 to 0xF103 hold a layer, everything else above 255 is some special job.</summary>
        class GlideMap : KeyMap
        {
            const string Taken = "다른 기능이 지정된 키는 바꾸지 않습니다.";
            static bool Holds(int c) { return c >= 0xF101 && c <= 0xF103; }
            static int Name(int c) { return c < 2 || Codes.Basic(c) ? c : Holds(c) ? Codes.Fn : Codes.Other; }
            static int One(IPipe p, Device d, int layer, int slot) { return U16(Ask(p, d, 3, 3, (byte)layer, Row(slot), Col(slot)), 5); }
            static void Send(IPipe p, Device d, int layer, int slot, int code) { Ask(p, d, 3, 4, (byte)layer, Row(slot), Col(slot), (byte)code, (byte)(code >> 8)); }
            public override int[] Read(IBus bus, Device d, int layer, int cols)
            {
                var o = new int[Math.Max(cols, 6 * Wide)];
                using (var p = bus.Open(d, true)) { Check(p, d); for (int row = 1; row <= 5; row++) { var r = Ask(p, d, 3, 1, (byte)layer, (byte)row); for (int c = 0; c < Wide; c++) o[row * Wide + c] = Name(U16(r, 4 + c * 2)); } } return o;
            }
            public override int Get(IBus bus, Device d, int layer, int slot) { using (var p = bus.Open(d, true)) { Check(p, d); return Name(One(p, d, layer, slot)); } }
            /// <summary>Special functions hold copies of key codes, so a key that has one, or that another key's one names as partner, is left alone.</summary>
            static bool Busy(IPipe p, Device d, int slot)
            {
                for (int row = 1; row <= 5; row++) foreach (var x in Rows[row - 1].Split(' '))
                    {
                        int k = row * Wide + int.Parse(x.Split(':')[0]); var r = Ask(p, d, 6, 1, Row(k), Col(k), 0); if (k == slot ? r[4] != 0 : (r[4] == 6 || r[4] == 7) && r[5] == Row(slot) && r[6] == Col(slot)) return true;
                    }
                return false;
            }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                using (var p = bus.Open(d, true))
                {
                    Check(p, d); int old = One(p, d, layer, slot); if (!Codes.Basic(old)) throw new Exception(Taken); if (old == code) return;
                    if (layer > 0 && Holds(One(p, d, 0, slot))) throw new Exception("키보드가 잠근 키입니다."); // above a layer key only "same as below" may stand, or the layer may never let go
                    if (Busy(p, d, slot)) throw new Exception(Taken);
                    try { Send(p, d, layer, slot, code); if (One(p, d, layer, slot) != code) throw new Exception("설정 적용 확인 실패"); Save(p, d, 4); }
                    catch { try { Send(p, d, layer, slot, old); } catch { } try { Save(p, d, 4); } catch { } throw; }
                }
            }
        }

        // ---- lighting ----
        class Glow : Zone
        {
            readonly byte area;
            static readonly string[] Board = "단색|Horizontal Wave|Vertical Wave|Ripple|Spiral|||숨쉬기||Color Wipe|Arc Wave|Sine Wave|Random Colors|Twinkle|Starlight|Bouncing Glow|Reactive|Reactive Spread|Reactive Row".Split('|'), Edge = "단색|Chase|숨쉬기|Mirrored Wave|Mirrored Chase".Split('|');
            public Glow(byte area, int modes)
            {
                this.area = area; if (area == 1) Name = "언더글로"; var n = area == 0 ? Board : Edge; Values = Enumerable.Range(0, modes).ToArray(); Effects = Values.Select(i => i < n.Length && n[i] != "" ? n[i] : "Effect " + (i + 1)).ToArray(); MaxBright = MaxSpeed = 100; HasColour = false; // colours are palettes and single lights, kept as they are
            }
            byte[] Get(IPipe p, Device d) { return Ask(p, d, 5, 1, area, 0); }
            static Light From(byte[] r) { return new Light { Effect = r[5], Bright = r[4] == 0 ? 0 : r[6], Speed = r[7] }; } // 4 is the on switch
            public Light Read(IPipe p, Device d) { return From(Get(p, d)); }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Check(p, d); return Read(p, d); } }
            static void Put(IPipe p, Device d, byte[] r) { var q = r.Take(10).ToArray(); q[1] = 2; Ask(p, d, q); }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                if (w.Same(now)) return; if (w.Effect != now.Effect && Array.IndexOf(Values, w.Effect) < 0 || w.Bright < 0 || w.Bright > 100 || w.Speed < 0 || w.Speed > 100 && w.Speed != now.Speed) throw new Exception("Invalid value");
                using (var p = bus.Open(d, true))
                {
                    Check(p, d); var r = Get(p, d); var q = (byte[])r.Clone(); if (w.Effect != now.Effect) q[5] = (byte)w.Effect; if (w.Speed != now.Speed) q[7] = (byte)w.Speed;
                    if (w.Bright != now.Bright) { q[6] = (byte)w.Bright; if (q[4] == 0) q[4] = (byte)(area == 0 ? 3 : 1); } if (q.SequenceEqual(r)) return;
                    try { Put(p, d, q); if (!Get(p, d).Take(10).SequenceEqual(q.Take(10))) throw new Exception("설정 적용 확인 실패"); Save(p, d, 3); } catch { try { Put(p, d, r); Save(p, d, 3); } catch { } throw; }
                }
            }
        }
    }

    /// <summary>Simulated AE64: Perf and Adv hold the bytes after row and column, by row * 100 + column.</summary>
    public class SimGlideKeys : IFake
    {
        public Device Dev; public List<string> Log = new List<string>(), Saved = new List<string>(); public Dictionary<int, byte[]> Perf = new Dictionary<int, byte[]>(), Adv = new Dictionary<int, byte[]>(); public Dictionary<int, int> Map = new Dictionary<int, int>(); public Dictionary<int, int>[] Now = new Dictionary<int, int>[4]; // factory keys, and the present ones of each layer
        public byte[][] Lamp = { new byte[] { 3, 1, 80, 50, 0, 2 }, new byte[] { 1, 0, 80, 50, 0, 0 } }; public byte Rate, Mode, BoardId, Precision = 1; public int Bad, FailPerf = -1, FailAdv = -1, FailKey = -1, FailSave = -1; public bool Forget, DropRate, DeafKey, NoMap; int perfs, advs, keys, saves;
        public SimGlideKeys() : this(0x300D) { }
        public SimGlideKeys(int product)
        {
            Dev = new Device { Path = "sim-ae64", Name = "AE64", Vendor = 0x1CA6, Product = product, Page = 0xFFB0, Usage = 1, Input = 65, Output = 65 }; BoardId = (byte)product; if (product == 0x300A) Precision = 10;
            string[] rows = { "29 1e 1f 20 21 22 23 24 25 26 27 2d 2e 2a", "2b 14 1a 08 15 17 1c 18 0c 12 13 2f 30 31", "39 04 16 07 09 0a 0b 0d 0e 0f 33 34 00 28", "e1 00 1d 1b 06 19 05 11 10 36 37 38 e5 52 4c", "e0 e3 e2 0 0 0 2c 0 0 e6 f101 0 50 51 4f" };
            for (int r = 0; r < 5; r++) { var c = rows[r].Split(' '); for (int i = 0; i < c.Length; i++) { int v = Convert.ToInt32(c[i], 16); if (v == 0) continue; int k = (r + 1) * 100 + i; Map[k] = v; Adv[k] = new byte[] { 0 }; Perf[k] = new byte[] { 1, 0xD0, 7, 0xD0, 7, 0xE8, 3, 0x20, 3, 0x2C, 1, 100, 0, 100, 0, 0, 1, 0x90, 0x30, 0xEE, 0x0C, 0x14, 0x50 }; } }
            for (int l = 0; l < 4; l++) Now[l] = Map.ToDictionary(x => x.Key, x => l == 0 ? x.Value : l == 1 && x.Key > 100 && x.Key < 113 ? x.Key - 43 : l == 1 && x.Key == 201 ? 0xF300 : 1); // Fn1: F1 to F12 on the number row
        }
        public Device Device { get { return Dev; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimGlideKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Say(byte[] head, params byte[] v) { var r = new byte[65]; head.CopyTo(r, 1); v.Take(64 - head.Length).ToArray().CopyTo(r, 1 + head.Length); q.Enqueue(r); }
            public void Write(byte[] x)
            {
                if (x.Length != 65 || x[0] != 0) { s.Bad++; return; } var m = x.Skip(1).ToArray(); s.Log.Add(BitConverter.ToString(m)); int cmd = m[0] << 8 | m[1], k = m[2] * 100 + m[3]; Func<int, byte[]> h = n => m.Take(n).ToArray();
                Say(new byte[] { 4, 1, 9, 9 }); // a late answer about some other key
                switch (cmd)
                {
                    case 0x0102: Say(h(2), new byte[] { 1, 0, 0, 0x30, 0, s.BoardId, 0, 0, 4, 0, 1, 0, 0, 0, s.Mode, 0x36 }); return; case 0x020C: Say(h(3), s.Precision); return; case 0x0208: Say(h(3), 2, 0, (byte)(s.BoardId == 0x0A ? 20 : 19), 6, 15, 1, 5, 1, 38); return;
                    case 0x0202: if (m[2] == 4 && s.saves++ == s.FailSave) return; s.Saved.Add(m[2].ToString()); Say(h(3)); return; case 0x0205: if (m[2] == 0) Say(h(3), 6, 0, 1, 2, 3, 4, 5); else if (m[2] == 1) Say(h(3), s.Rate); else { s.Rate = m[3]; if (!s.DropRate) Say(h(4)); } return;
                    case 0x0301: case 0x0306: if (cmd == 0x0301 && s.NoMap) break; Say(h(4), Enumerable.Range(0, 30).SelectMany(c => { int v; (cmd == 0x0306 ? s.Map : s.Now[m[2]]).TryGetValue(m[3] * 100 + c, out v); return new[] { (byte)v, (byte)(v >> 8) }; }).ToArray()); return; case 0x0303: { int v = s.Now[m[2]][m[3] * 100 + m[4]]; Say(new byte[] { 3, 3, m[2], m[3], 99, 9, 0 }); Say(h(5), (byte)v, (byte)(v >> 8)); return; }
                    case 0x0304: if (s.keys++ == s.FailKey) return; if (!s.DeafKey) s.Now[m[2]][m[3] * 100 + m[4]] = m[5] | m[6] << 8; Say(m); return;
                    case 0x0401: Say(h(4), s.Perf[k]); return; case 0x0601: Say(h(4), s.Adv[k]); return; case 0x0501: Say(h(4), s.Lamp[m[2]]); return;
                    case 0x0402: if (s.perfs++ == s.FailPerf) return; if (!s.Forget) { var v = m.Skip(4).Take(23).ToArray(); v[3] = v[1]; v[4] = v[2]; s.Perf[k] = v; } Say(m); return;
                    case 0x0602: if (s.advs++ == s.FailAdv) return; s.Adv[k] = m[4] == 0 ? new byte[] { 0 } : m.Skip(4).Take(10).ToArray(); new byte[] { 0, 0xB0, 4, 0xB0, 4 }.CopyTo(s.Perf[k], 0); Say(m); return; // changing the special function resets the depths
                    case 0x0502: if (m[3] != 0) break; s.Lamp[m[2]] = m.Skip(4).Take(6).ToArray(); Say(m); return;
                }
                s.Bad++; Say(new[] { m[0], (byte)255 });
            }
        }
    }
}
