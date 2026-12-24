using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Hayen
{
    /// <summary>Redragon K721WRB (board M484). Other keyboards share its USB number, so the product name it reports decides.</summary>
    public static class RedragonKeysHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://www.redragon.com/", Owns = d => d.Vendor == 0x0416 && d.Product == 0x7372 && d.Page == 0xFF1B && d.Usage == 0x91 && d.Input == 64 && d.Output == 64 && !DurgodHalls.Named(d), Layout = RedragonKeys.Layout, Board = RedragonKeys.Board } };
    }

    /// <summary>
    /// 64-byte reports with id 1. Below, places are counted after the id: command, 0, 0, page, length or kind, data. Each key has its own record, and answers do not say which key they belong to,
    /// so one question is asked at a time and a silent keyboard ends the exchange. Changes are only made on the one firmware build they were checked on; any other build is shown, not changed.
    /// Calibration, travel test, keymap, macro and firmware commands are not implemented on purpose.
    /// </summary>
    public class RedragonKeys : Magnet
    {
        const string Name = "Redragon K721WRB", Who = "M484,22,KB,FR,7272USZAXNHJHERGB,", Firmware = "V1_13_00", Build = "Aug 19 2024,13:42:28";
        const int Row = 22, Off = 0, Linked = 0x0C, Split = 0x0D; // Linked: one distance for press and release
        // place = row * 22 + column : what the key types from the factory (Fn is the keyboard's own)
        const string Map = "0:41 2:58 3:59 4:60 5:61 7:62 8:63 9:64 10:65 11:66 12:67 13:68 14:69 22:53 23:30 24:31 25:32 26:33 27:34 28:35 29:36 30:37 31:38 32:39 33:45 34:46 36:42 37:73 "
            + "44:43 45:20 46:26 47:8 48:21 49:23 50:28 51:24 52:12 53:18 54:19 55:47 56:48 58:49 59:76 66:57 68:4 69:22 70:7 71:9 72:10 73:11 74:13 75:14 76:15 77:51 78:52 80:40 81:75 "
            + "88:225 90:29 91:27 92:6 93:25 94:5 95:17 96:16 97:54 98:55 99:56 101:229 102:82 103:78 110:224 111:227 112:226 116:44 120:230 121:Fn 122:228 123:80 124:81 125:79";

        // ---- transport ----
        static bool Allowed(byte[] q)
        {
            if (q[0] == 0x0D || q[0] == 1 || q[0] == 0x0A) return q.Length == 1; if (q[0] == 7) return q.Length == 2 && q[1] == 1 || q.Length == 19 && q[1] == 0 && q[4] == 14;
            if (q[0] != 0x21 || q.Length < 6) return false; if (q[5] == 9) return q[4] == 1 && q.Length == 6 || q[4] == 0 && q.Length == 8 && q[6] == 1 && (q[7] == 1 || q[7] == 2 || q[7] == 4 || q[7] == 8);
            return q[4] == 0x18 && (q[5] == 4 && q.Length == 6 || q[5] == 5 && q.Length == 8 || (q[5] == Off || q[5] == Linked || q[5] == Split) && q.Length == 36); // calibration and travel test are neighbours of these
        }
        static void Send(IPipe p, Device d, params byte[] q) { if (!Allowed(q)) throw new Exception("Command not allowed"); var s = new byte[d.Output]; s[0] = 1; q.CopyTo(s, 1); p.Write(s); }
        static byte[] Wait(IPipe p, Device d, Func<byte[], bool> mine) { return Hall.Wait(p, d.Input, 1000, x => x[0] == 1 && mine(x.Skip(1).ToArray())).Skip(1).ToArray(); }
        static bool Head(byte[] r, int cmd) { return r[0] == cmd && r[1] == 0 && r[2] == 0 && r[3] == 0; }
        /// <summary>The magnetic commands answer with a kind number and a fixed length.</summary>
        static byte[] Ask(IPipe p, Device d, int length, params byte[] q) { Send(p, d, q); return Wait(p, d, r => Head(r, 0x21) && r[4] == length && r[5] == q[5]); }
        static byte[] Body(IPipe p, Device d, params byte[] q) { Send(p, d, q); var r = Wait(p, d, x => Head(x, q[0])); if (r[4] > 58) throw Hall.Odd(); return r.Skip(5).Take(r[4]).ToArray(); }

        /// <summary>Two text pages: names and firmware, then the build time. True for the build on which changes were checked.</summary>
        static bool Identity(IPipe p, Device d)
        {
            var page = new string[2]; Send(p, d, 0x0D);
            while (page[0] == null || page[1] == null) { var r = Wait(p, d, x => x[0] == 0x0D && x[1] == 0 && x[2] == 0 && x[3] < 2 && x[4] > 0 && x[4] <= 58 && page[x[3]] == null); page[r[3]] = Encoding.ASCII.GetString(r, 5, r[4]).Split('\0')[0]; }
            if (!page[0].StartsWith(Who, StringComparison.Ordinal)) throw Hall.Odd(); return page[0] == Who + Firmware && page[1] == Build;
        }
        static void Checked(IPipe p, Device d) { if (!Identity(p, d)) throw Hall.Odd(); }

        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                bool safe = Identity(p, d); var use = Map.Split(' ').Select(s => s.Split(':')).ToDictionary(s => int.Parse(s[0]), s => s[1] == "Fn" ? Codes.Fn : int.Parse(s[1]));
                var f = Definition.Standard(Name, d, Row * 6, use); f.Model = "k721wrb"; f.Safe = safe; return f;
            }
        }
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                bool safe = Identity(p, d); Send(p, d, 1); var s = Wait(p, d, x => Head(x, 1)); if (s[4] < 6) throw Hall.Odd(); // the flags sit at fixed places behind the stated length
                var t = Ask(p, d, 2, 0x21, 0, 0, 0, 0x18, 4); int most = t[6] | t[9] << 8, least = Math.Max(1, (int)t[10]), step = (t[7] == 0 ? 10 : t[7]) * ((s[18] & 1) != 0 ? 1 : 10); if (most * step < 1000 || most * step > 10000 || least >= most) throw Hall.Odd();
                var m = new RedragonKeys { Step = step, RtStep = step, MinAct = least * step, MaxAct = most * step, MinRt = 1, MaxRt = (most + 1) / 2 * step, MaxPairs = 0, ids = f.Keys.Select(Magnet.Id).ToArray() }; // Snap raises MinRt to the next whole step, so 1 means one step
                var b = new Board { Mag = m, State = m.Read(p, d), View = !safe, Fleeting = true };
                if (safe || (s[17] & 8) != 0) try { int hz = Rate(p, d); if (Rates.Contains(hz)) { b.Rates = Rates; b.Rate = hz; b.SetRate = SetHz; } } catch { }
                try { var z = Glow.Find(p, d); if (z != null) { var l = Glow.From(Glow.Get(p, d)); b.Zones.Add(z); b.Lights.Add(l); } } catch { }
                return b;
            }
        }

        // ---- polling rate ----
        static readonly int[] Rates = { 1000, 2000, 4000, 8000 };
        static int Rate(IPipe p, Device d) { return Ask(p, d, 2, 0x21, 0, 0, 0, 1, 9)[6] * 1000; }
        static bool Try(IPipe p, Device d, int hz) { Send(p, d, 0x21, 0, 0, 0, 0, 9, 1, (byte)(hz / 1000)); Settle.For(100); return Rate(p, d) == hz; }
        static void SetHz(IBus bus, Device d, int hz)
        {
            if (!Rates.Contains(hz)) throw new Exception("폴링레이트 미확인"); int was;
            using (var p = bus.Open(d, true)) { Checked(p, d); was = Rate(p, d); if (!Rates.Contains(was)) throw new Exception("폴링레이트 미확인"); }
            Guard(bus, d, p => { if (was != hz && !Try(p, d, hz)) throw new Exception("설정 적용 확인 실패"); }, p => { if (Rate(p, d) != was) Try(p, d, was); });
        }
        /// <summary>Makes a change. If it fails, puts the old values back over a fresh connection, where late answers cannot be mistaken for new ones.</summary>
        static void Guard(IBus bus, Device d, Action<IPipe> change, Action<IPipe> restore)
        {
            try { using (var p = bus.Open(d, true)) change(p); }
            catch { try { Settle.For(300); using (var p = bus.Open(d, true)) { Checked(p, d); restore(p); } } catch { } throw; }
        }

        // ---- switches ----
        int[] ids;
        /// <summary>What the keyboard stores for one key, in its own steps. Second repeats the actuation point on every key seen so far.</summary>
        struct Record
        {
            public int Mode, Act, Second, Down, Up; public bool Same(Record o) { return Mode == o.Mode && Act == o.Act && Second == o.Second && Down == o.Down && Up == o.Up; }
            public bool Known { get { return Mode == Off || Mode == Linked || Mode == Split; } }
        }
        static Record Get(IPipe p, Device d, int slot)
        {
            var r = Ask(p, d, 4, 0x21, 0, 0, 0, 0x18, 5, (byte)(slot / Row), (byte)(slot % Row)); Func<int, int> v = i => r[i] | r[i + 4] << 8; return new Record { Mode = r[6], Act = v(7), Second = v(8), Down = v(9), Up = v(10) };
        }
        static void Put(IPipe p, Device d, int slot, Record w)
        {
            var q = new byte[36]; q[0] = 0x21; q[4] = 0x18; q[5] = (byte)w.Mode; q[6 + slot % Row] = (byte)(1 << slot / Row); int i = 28; foreach (int v in new[] { w.Act, w.Second, w.Down, w.Up }) { q[i] = (byte)v; q[i + 4] = (byte)(v >> 8); i++; } // low bytes first, then the high ones
            Send(p, d, q); Wait(p, d, r => Head(r, 0x21) && r[4] == 1 && r[5] == 0); if (!Get(p, d, slot).Same(w)) throw new Exception("설정 적용 확인 실패");
        }
        /// <summary>Distances of a key without rapid trigger are stored while it is on, then it is switched off.</summary>
        static void Change(IPipe p, Device d, int slot, Record was, Record w)
        {
            if (w.Same(was)) return; if (w.Mode == Off && (w.Down != was.Down || w.Up != was.Up)) { var on = w; on.Mode = Split; Put(p, d, slot, on); } Put(p, d, slot, w);
        }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Identity(p, d); return Read(p, d); } }
        MagState Read(IPipe p, Device d)
        {
            var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++)
            {
                var r = Get(p, d, ids[n] & 255); bool rapid = r.Mode == Linked || r.Mode == Split; Func<int, int> um = v => rapid ? v * Step : Math.Max(Step, Math.Min(MaxRt, v * Step)); // an unused distance may be stored as 0
                s.Tunes[n] = new Tune { Act = r.Act * Step, Rel = r.Act * Step, Rapid = rapid, Down = um(r.Down), Up = um(r.Up) };
            }
            return s;
        }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            var plan = new List<Tuple<int, Record, Record>>(); // key, old, new. All are prepared before the first one is sent
            using (var p = bus.Open(d, true))
            {
                Checked(p, d);
                for (int n = 0; n < ids.Length; n++)
                {
                    var v = want.Tunes[n]; var t = now.Tunes[n]; if (v.Same(t)) continue; int slot = ids[n] & 255; var old = Get(p, d, slot); var w = old; if (!old.Known || v.Act != t.Act && old.Act != old.Second) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다.");
                    if (v.Act != t.Act) w.Act = w.Second = v.Act / Step; if (v.Rapid || v.Down != t.Down) w.Down = v.Down / Step; if (v.Rapid || v.Up != t.Up) w.Up = v.Up / Step;
                    w.Mode = !v.Rapid ? Off : old.Mode == Linked && w.Down == w.Up ? Linked : Split; plan.Add(Tuple.Create(slot, old, w));
                }
            }
            var begun = new List<Tuple<int, Record, Record>>();
            Guard(bus, d, p => { foreach (var x in plan) { begun.Add(x); Change(p, d, x.Item1, x.Item2, x.Item3); } }, p => { foreach (var x in Enumerable.Reverse(begun)) Change(p, d, x.Item1, Get(p, d, x.Item1), x.Item2); });
        }

        // ---- lighting ----
        /// <summary>Twelve bytes: effect, brightness, speed, colour, second colour, direction, many colours, 0 = on. Second colour and direction stay as they are where the effect allows it.</summary>
        class Glow : Zone
        {
            const int Dark = 255; static readonly int[] Tested = { 0, 1, 2, 3, 4, 6, 7, 8, 9, 11, 12, 14, 15, 16 };
            static string Title(int e) { return e == 2 ? "파도" : e == 4 ? "Radar" : e == 15 ? "Striation" : "Effect " + e; } // the only names the sources give
            /// <summary>The effects this keyboard lists, as far as each was checked. The list ends in A5 5A, highest speed, highest brightness.</summary>
            public static Glow Find(IPipe p, Device d)
            {
                var b = Body(p, d, 0x0A); int n = b.Length - 4; if (n < 1 || b[n] != 0xA5 || b[n + 1] != 0x5A || b[n + 2] == 0 || b[n + 3] == 0) return null; var v = b.Take(n).Select(x => (int)x).Where(x => Tested.Contains(x)).ToArray(); if (v.Length == 0) return null;
                return new Glow { MaxSpeed = b[n + 2], MaxBright = b[n + 3], HasMany = true, Values = v.Concat(new[] { Dark }).ToArray(), Effects = v.Select(Title).Concat(new[] { "꺼짐" }).ToArray() };
            }
            public static byte[] Get(IPipe p, Device d) { var b = Body(p, d, 7, 1); if (b.Length != 12 || b[11] > 1) throw Hall.Odd(); return b; }
            public static Light From(byte[] g) { int h, s; Tint.Split(g[3], g[4], g[5], out h, out s); return new Light { Effect = g[11] == 1 ? Dark : g[0], Bright = g[1], Speed = g[2], Many = g[10] == 1, Hue = h, Sat = s }; }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Identity(p, d); return From(Get(p, d)); } }
            /// <summary>Radar and Striation report direction 6 or 7 for what is sent as 0 or 1.</summary>
            static byte[] Outgoing(byte[] g) { var q = (byte[])g.Clone(); if ((q[0] == 4 || q[0] == 15) && (q[9] == 6 || q[9] == 7)) q[9] -= 6; return q; }
            /// <summary>What the keyboard makes of a request, as seen on the checked build.</summary>
            static byte[] Stored(byte[] q)
            {
                var g = (byte[])q.Clone(); if (g[0] == 0) g[10] = 0; if ((g[0] == 4 || g[0] == 15) && g[9] < 2) g[9] += 6; if (g[0] == 7 && g[9] == 0) g[9] = 4; if (g[0] == 12 && g[9] == 0) { g[2] = 2; g[9] = 2; } return g;
            }
            static bool Try(IPipe p, Device d, byte[] q, byte[] expect) { Send(p, d, new byte[] { 7, 0, 0, 0, 14 }.Concat(q).Concat(new byte[2]).ToArray()); Settle.For(100); return Get(p, d).SequenceEqual(expect); }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                byte[] g; using (var p = bus.Open(d, true)) { Checked(p, d); g = Get(p, d); }
                bool dark = w.Effect == Dark; int e = dark ? g[0] : w.Effect; if (Array.IndexOf(Values, e) < 0 || e == Dark) throw new Exception("키보드가 조명 요청을 거부함"); var q = Outgoing(g); q[0] = (byte)e; q[11] = (byte)(dark ? 1 : 0);
                if (w.Bright != now.Bright) q[1] = (byte)Math.Max(0, Math.Min(MaxBright, w.Bright)); if (w.Speed != now.Speed && e != 0 && e != 12) q[2] = (byte)Math.Max(0, Math.Min(MaxSpeed, w.Speed)); if (w.Many != now.Many && e != 0) q[10] = (byte)(w.Many ? 1 : 0); // effects 0 and 12 have no speed, 0 has one colour
                if (w.Hue != now.Hue || w.Sat != now.Sat) Tint.Mix(w.Hue, w.Sat).CopyTo(q, 3);
                if (e != g[0]) { q[9] = (byte)(e == 4 || e == 7 || e == 12 || e == 15 || g[9] > 5 ? 0 : g[9]); if (e == 12) q[2] = 3; } // a new effect starts with a direction it knows
                var expect = Stored(q); if (expect.SequenceEqual(g)) return;
                Guard(bus, d, p => { if (!Try(p, d, q, expect)) throw new Exception("설정 적용 확인 실패"); }, p => { if (!Get(p, d).SequenceEqual(g)) Try(p, d, Outgoing(g), g); });
            }
        }
    }

    /// <summary>Simulated K721WRB. Keys holds mode, actuation, second actuation, press, release of each place; Lamp the lighting bytes.</summary>
    public class SimRedragonKeys : IFake
    {
        public string Product = "7272USZAXNHJHERGB", Firmware = "V1_13_00", Build = "Aug 19 2024,13:42:28"; public int[][] Keys = Enumerable.Range(0, 132).Select(i => new[] { 13, 5, 5, 1, 2 }).ToArray(); public byte[] Lamp = { 2, 0, 3, 255, 0, 0, 0, 0, 9, 5, 1, 0 };
        public int Rate = 8, Deaf = -1, MuteAt = -1, Writes; public bool DeafLamp, DeafRate; public List<string> Log = new List<string>(), Bad = new List<string>(); // Deaf: a key that acknowledges and changes nothing. MuteAt: the write that gets no acknowledgement
        public Device Device { get { return new Device { Path = "sim-redragon-keys", Name = "Gaming Keyboard", Vendor = 0x0416, Product = 0x7372, Page = 0xFF1B, Usage = 0x91, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimRedragonKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Say(params byte[] b) { var r = new byte[64]; r[0] = 1; b.CopyTo(r, 1); q.Enqueue(r); }
            void Text(byte page, string t) { Say(new byte[] { 13, 0, 0, page, 50 }.Concat(Encoding.ASCII.GetBytes(t)).ToArray()); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 40)); if (m.Length != 64 || m[0] != 1) { s.Bad.Add("size"); return; } var b = m.Skip(1).ToArray(); string h = BitConverter.ToString(b, 0, 6);
                if (b[0] == 13) { Text(1, s.Build + "\0\0Aug "); Text(0, "M484,22,KB,FR," + s.Product + "," + s.Firmware); }
                else if (b[0] == 1) Say(1, 0, 0, 0, 6, 0, 2, 1, 0, 100);
                else if (b[0] == 10) Say(10, 0, 0, 0, 18, 2, 1, 3, 9, 4, 0, 14, 15, 6, 7, 11, 12, 16, 8, 0xA5, 0x5A, 4, 4);
                else if (b[0] == 7 && b[1] == 1) Say(new byte[] { 7, 0, 0, 0, 12 }.Concat(s.Lamp).ToArray());
                else if (b[0] == 7 && b[4] == 14)
                {
                    s.Writes++; if (s.DeafLamp) return; s.Lamp = b.Skip(5).Take(12).ToArray(); var g = s.Lamp;
                    if (g[0] == 0) g[10] = 0; else if (g[0] == 4 || g[0] == 15) { if (g[9] < 2) g[9] += 6; } else if (g[0] == 7) { if (g[9] == 0) g[9] = 4; } else if (g[0] == 12 && g[9] == 0) { g[2] = 2; g[9] = 2; }
                }
                else if (h == "21-00-00-00-18-04") Say(0x21, 0, 0, 0, 2, 4, 40);
                else if (h == "21-00-00-00-18-05") { var k = s.Keys[b[6] * 22 + b[7]]; Say(0x21, 0, 0, 0, 3, 1, 3, 2, 24); Say(0x21, 0, 0, 0, 4, 5, (byte)k[0], (byte)k[1], (byte)k[2], (byte)k[3], (byte)k[4], (byte)(k[1] >> 8), (byte)(k[2] >> 8), (byte)(k[3] >> 8), (byte)(k[4] >> 8)); }
                else if (h == "21-00-00-00-01-09") Say(0x21, 0, 0, 0, 2, 9, (byte)s.Rate);
                else if (h == "21-00-00-00-00-09" && b[6] == 1) { s.Writes++; if (!s.DeafRate) s.Rate = b[7]; }
                else if (h == "21-00-00-00-18-00" || h == "21-00-00-00-18-0C" || h == "21-00-00-00-18-0D")
                {
                    s.Writes++; var hit = Enumerable.Range(0, 132).Where(i => (b[6 + i % 22] >> i / 22 & 1) != 0).ToArray(); if (hit.Length != 1) s.Bad.Add("mask");
                    foreach (int i in hit) if (i != s.Deaf) s.Keys[i] = new[] { (int)b[5], b[28] | b[32] << 8, b[29] | b[33] << 8, b[30] | b[34] << 8, b[31] | b[35] << 8 }; if (s.Writes != s.MuteAt) Say(0x21, 0, 0, 0, 1, 0);
                }
                else s.Bad.Add(h);
            }
        }
    }
}
