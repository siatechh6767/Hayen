using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Hayen
{
    /// <summary>
    /// SteelSeries Apex Pro with OmniPoint switches. Everything goes through one interface: short requests as output reports answered by input reports, long ones as feature reports.
    /// TKL Gen 3 and TKL 2023 keep running values in tables that name every key. The Mini is set by rewriting its first stored profile as one image with a checksum.
    /// Lighting is drawn by the computer on these boards, so it is left out. What the four Rapid Tap modes mean is not documented, so SOCD is left out too.
    /// </summary>
    public static class ApexHalls
    {
        class Model { public string Name; public int Long; public bool Mini, View; } // Long: size of the feature report, 0 for models that are only recognised
        static readonly Dictionary<int, Model> Models = new Dictionary<int, Model> {
            { 0x1642, new Model { Name = "Apex Pro TKL Gen 3", Long = 645 } },
            { 0x1628, new Model { Name = "Apex Pro TKL (2023)", Long = 645, View = true } }, // running values were seen not to reach its stored profile
            { 0x161E, new Model { Name = "Apex Pro Mini", Long = 513, Mini = true } },
            { 0x1610, new Model { Name = "Apex Pro" } }, { 0x1614, new Model { Name = "Apex Pro TKL" } }, { 0x1640, new Model { Name = "Apex Pro" } }, { 0x1644, new Model { Name = "Apex Pro Gen 3" } },
            { 0x1620, new Model { Name = "Apex Pro Mini Wireless" } }, { 0x162A, new Model { Name = "Apex Pro Mini" } }, { 0x162C, new Model { Name = "Apex Pro Mini Wireless" } },
            { 0x1630, new Model { Name = "Apex Pro TKL Wireless (2023)" } }, { 0x1632, new Model { Name = "Apex Pro TKL Wireless (2023)" } } };
        static bool Owns(Device d)
        {
            Model m; if (d.Vendor != 0x1038 || d.Page != 0xFFC0 || d.Usage != 1 || !Models.TryGetValue(d.Product, out m)) return false;
            return m.Long == 0 || d.Input == 65 && d.Output == 65 && d.Feature == m.Long;
        }
        public static readonly Hall[] List = { new Hall { Url = "https://steelseries.com/gg", Owns = Owns, Layout = Layout, Board = Board } };

        static Definition Layout(IBus bus, Device d)
        {
            var m = Models[d.Product]; if (m.Long == 0) throw new Hall.Elsewhere("SteelSeries " + m.Name);
            using (var p = bus.Open(d, true))
            {
                string firm = ApexWire.Firmware(p, d); int[] missing;
                if (m.Mini) missing = new[] { 0x87, 0x88, 0x89, 0x8A, 0x8B }; // it is not known how to ask a Mini for its layout, so the ISO keys are shown on every one
                else { int kind = ApexWire.Ask(p, d, 0xF2)[3]; if (kind != 0 && kind != 1 && kind != 3) throw Hall.Odd(); missing = kind == 0 ? new[] { 0x32, 0x64, 0x87, 0x88, 0x89, 0x8A, 0x8B } : kind == 1 ? new[] { 0x31, 0x87, 0x88, 0x89, 0x8A, 0x8B } : new[] { 0x31, 0x64 }; }
                var f = Definition.Standard("SteelSeries " + m.Name, d, 256, (m.Mini ? ApexMiniKeys.Slots : ApexTableKeys.Order).Where(u => !missing.Contains(u)).ToDictionary(u => (int)u, u => u == 0xF0 ? Codes.Fn : u));
                f.Safe = d.Product == 0x1642 && firm == "1.19.7"; return f; // the one model and firmware on which writing all three tables was measured
            }
        }
        static Board Board(IBus bus, Device d, Definition f)
        {
            var m = Models[d.Product]; var ids = f.Keys.Select(Magnet.Id).ToArray(); if (!m.Mini) { var t = new ApexTableKeys(d, ids); return new Board { Mag = t, State = t.Read(bus, d), View = m.View, Fleeting = true }; }
            using (var p = bus.Open(d, true)) { ApexWire.Firmware(p, d); var k = new ApexMiniKeys(ids); var image = ApexMiniKeys.Image(p, d); return new Board { Mag = k, State = k.From(image), View = !ApexMiniKeys.Plain(image) }; }
        }
    }

    static class ApexWire
    {
        /// <summary>Only the exact messages this driver needs, each only on the model it is known for. Erase, chunk and load are tied to the first stored profile (80).</summary>
        static bool Allowed(int product, bool big, byte[] m)
        {
            byte a = m[0], b = m.Length > 1 ? m[1] : (byte)0; bool mini = product == 0x161E, table = b == 0x61 || b == 0x62 || b == 0x65;
            if (big) return mini ? (a == 0x83 || a == 3) && b == 1 && m[2] == 0x80 : table && (a == 0xB8 || a == 0x38 && product == 0x1642);
            return a == 0x90 && b == 0 || !mini && a == 0xF2 && b == 0 || mini && (a == 2 && b == 1 && m[2] == 0x80 || (a == 0xB1 || a == 0xB2 || a == 0x34) && b == 0);
        }
        static byte[] Frame(Device d, bool big, byte[] m) { if (!Allowed(d.Product, big, m)) throw new Exception("Command not allowed"); var s = new byte[big ? d.Feature : d.Output]; m.CopyTo(s, 1); return s; }
        public static void Say(IPipe p, Device d, params byte[] m) { p.Write(Frame(d, false, m)); Settle.For(13); }
        /// <summary>The answer repeats the command and then has 0 when all is well.</summary>
        public static byte[] Answer(IPipe p, Device d, byte command, int ms) { var r = Hall.Wait(p, d.Input, ms, x => x[0] == 0 && x[1] == command); if (r[2] != 0) throw new Exception("키보드가 요청을 거부함"); return r; }
        public static byte[] Ask(IPipe p, Device d, params byte[] m) { Say(p, d, m); return Answer(p, d, m[0], 1000); }
        public static void Put(IPipe p, Device d, byte[] m) { if (!p.SetFeature(Frame(d, true, m))) throw new Exception("키보드가 요청을 거부함"); Settle.For(13); }
        /// <summary>A long question. An answer fetched too early has its beginning blank, so it is fetched again.</summary>
        public static byte[] Get(IPipe p, Device d, byte[] m, Func<byte[], bool> good)
        {
            for (int i = 0; i < 3; i++) { Put(p, d, m); var r = new byte[d.Feature]; if (p.GetFeature(r) && r[1] == m[0] && good(r)) return r; Settle.For(50); } throw new Exception("키보드 응답 없음");
        }
        public static string Firmware(IPipe p, Device d)
        {
            var r = Ask(p, d, 0x90, 0); int end = Array.IndexOf(r, (byte)0, 3); string s = Encoding.ASCII.GetString(r, 3, (end < 0 ? r.Length : end) - 3); if (!System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d+\.\d+\.\d+$")) throw Hall.Odd(); return s;
        }
    }

    /// <summary>Apex Pro TKL Gen 3 and 2023: tables 61 (trigger and reset level), 62 (release mode) and 65 (sensitivity), always sent for all 68 keys.</summary>
    public class ApexTableKeys : Magnet
    {
        /// <summary>The keys with magnetic switches by HID usage, in the order every table lists them. Keys a layout lacks are listed too.</summary>
        public static readonly int[] Order = Enumerable.Range(4, 0x25).Concat(Enumerable.Range(0x2A, 0x10)).Concat(new[] { 0x64, 0x87, 0x88, 0x89, 0x8A, 0x8B }).Concat(Enumerable.Range(0xE0, 8)).Concat(new[] { 0xF0 }).ToArray();
        // depth in tenths of a millimetre : trigger level , reset level. The sensor is not linear and each model has its own list.
        static readonly int[][] Gen3 = Parse("1:4,4 2:4,3 4:7,5 6:10,8 8:13,11 10:17,15 12:22,19 14:27,24 16:34,30 18:40,37 20:49,44 22:59,54 24:72,65 26:86,79 28:103,94 30:124,113 32:148,136 34:180,164 37:209,199 40:219,213");
        static readonly int[][] Old = Parse("1:5,5 2:5,4 3:6,5 4:8,6 5:10,8 6:12,10 7:14,12 8:16,14 9:18,16 10:21,18 11:24,21 12:27,24 13:30,27 14:33,29 15:36,33 16:39,36 17:43,40 18:47,42 19:52,47 20:57,52 21:62,57 22:68,62 23:74,68 24:81,74 25:88,81 26:95,87 27:104,95 28:114,104 29:124,114 30:134,123 31:147,134 32:161,147 33:175,161 34:189,174 35:197,189 36:206,197 37:215,206 38:224,215 39:224,217 40:224,219");
        /// <summary>Fills in the steps the keyboard's own menu leaves out, halfway between measured neighbours. The keyboard was seen to take and keep such values.</summary>
        static int[][] Parse(string s)
        {
            var known = s.Split(' ').Select(x => x.Split(':', ',').Select(int.Parse).ToArray()).ToArray(); Func<int, int, int> at = (t, col) => { int n = Array.FindIndex(known, x => x[0] >= t); var b = known[n]; if (b[0] == t) return b[col]; var a = known[n - 1]; return a[col] + (b[col] - a[col]) * (t - a[0]) / (b[0] - a[0]); };
            return Enumerable.Range(1, 40).Select(t => new[] { t, at(t, 1), at(t, 2) }).ToArray();
        }
        readonly int[][] depths; readonly int[] ids;
        public ApexTableKeys(Device d, int[] ids)
        {
            this.ids = ids; depths = d.Product == 0x1642 ? Gen3 : Old; MaxPairs = 0; MaxAct = 4000; MaxRt = 1000; OneRt = true;
        }
        int Depth(int high, int low)
        {
            var hit = depths.FirstOrDefault(x => x[1] == high && x[2] == low) ?? depths.FirstOrDefault(x => x[1] == high); return (hit ?? depths.OrderBy(x => Math.Abs(x[1] - high)).First())[0] * 100; // anything else is shown as the nearest step
        }
        static int Head(byte table) { return table == 0x61 ? 4 : 3; }
        static int Wide(byte table) { return table == 0x61 ? 3 : 2; }
        static byte[] Message(byte command, byte table, byte[] rows) { var m = new byte[Head(table) + rows.Length]; m[0] = command; m[1] = table; m[2] = (byte)Order.Length; rows.CopyTo(m, Head(table)); return m; } // 61 has the layer after the count: 0 is the normal one
        static byte[] Table(IPipe p, Device d, byte table)
        {
            int w = Wide(table), at = Head(table) + 2; var q = new byte[Order.Length * w]; for (int i = 0; i < Order.Length; i++) q[i * w] = (byte)Order[i];
            var r = ApexWire.Get(p, d, Message(0xB8, table, q), x => x[2] == 0 && x[3] == table && x[4] == Order.Length && (table != 0x61 || x[5] == 0) && !Order.Where((u, i) => x[at + i * w] != u).Any()); return r.Skip(at).Take(q.Length).ToArray();
        }
        public override MagState Read(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                ApexWire.Firmware(p, d); var a = Table(p, d, 0x61); var b = Table(p, d, 0x62); var c = Table(p, d, 0x65);
                return new MagState { Ids = ids, Tunes = ids.Select(id => { int n = Array.IndexOf(Order, id), act = Depth(a[n * 3 + 1], a[n * 3 + 2]), s = c[n * 2 + 1] * 100; return new Tune { Act = act, Rel = act, Rapid = b[n * 2 + 1] == 2, Down = s, Up = s }; }).ToArray() };
            }
        }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                ApexWire.Firmware(p, d); var tables = new byte[] { 0x61, 0x65, 0x62 }; var old = tables.Select(t => Table(p, d, t)).ToArray(); var next = old.Select(x => (byte[])x.Clone()).ToArray();
                for (int i = 0; i < ids.Length; i++)
                {
                    var v = want.Tunes[i]; var was = now.Tunes[i]; int n = Array.IndexOf(Order, ids[i]);
                    if (v.Act != was.Act) { var x = depths.FirstOrDefault(y => y[0] * 100 == v.Act); if (x == null) throw Hall.Odd(); next[0][n * 3 + 1] = (byte)x[1]; next[0][n * 3 + 2] = (byte)x[2]; }
                    ApexRapid.Change(next[1], n * 2 + 1, next[2], n * 2 + 1, v, was, MaxRt);
                }
                int done = 0;
                try { for (; done < 3; done++) if (!next[done].SequenceEqual(old[done])) { ApexWire.Put(p, d, Message(0x38, tables[done], next[done])); if (!Table(p, d, tables[done]).SequenceEqual(next[done])) throw new Exception("설정 적용 확인 실패"); } }
                catch { for (int i = Math.Min(done, 2); i >= 0; i--) if (!next[i].SequenceEqual(old[i])) try { ApexWire.Put(p, d, Message(0x38, tables[i], old[i])); } catch { } throw; }
            }
        }
    }

    static class ApexRapid
    {
        /// <summary>One sensitivity serves both directions, so whichever slider moved counts. Release modes: 0 plain, 2 rapid trigger; others are features of their own.</summary>
        public static void Change(byte[] sense, int s, byte[] mode, int m, Tune v, Tune was, int max)
        {
            int um = v.Down != was.Down ? v.Down : v.Up; if (um != was.Up) { if (um < 100 || um > max || um % 100 != 0) throw Hall.Odd(); sense[s] = (byte)(um / 100); }
            if (v.Rapid == was.Rapid) return; if (mode[m] != 0 && mode[m] != 2) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); mode[m] = (byte)(v.Rapid ? 2 : 0);
        }
    }

    /// <summary>
    /// Apex Pro Mini: the first stored profile is read whole, checked, changed in place and written back whole, because the keyboard erases it before writing.
    /// It is loaded afterwards, so the keyboard ends up on its first profile.
    /// </summary>
    public class ApexMiniKeys : Magnet
    {
        const int Size = 11500, Sum = 11296, Kind = 780, Act = 784, Rel = 854, Mode = 1064, Sense = 1134; const double PerMm = 56.5;
        /// <summary>Which key each place in the image belongs to, row by row. The image also has the owner's key assignments, which must not be mistaken for this.</summary>
        public static readonly int[] Slots = { 0x29, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x2D, 0x2E, 0x89, 0x2B, 0x14, 0x1A, 0x08, 0x15, 0x17, 0x1C, 0x18, 0x0C, 0x12, 0x13, 0x2F, 0x30, 0x31, 0x39, 0x04, 0x16, 0x07, 0x09, 0x0A, 0x0B, 0x0D, 0x0E, 0x0F, 0x33, 0x34, 0x32, 0x28, 0xE1, 0x64, 0x1D, 0x1B, 0x06, 0x19, 0x05, 0x11, 0x10, 0x36, 0x37, 0x38, 0x87, 0xE5, 0xE0, 0xE3, 0xE2, 0x8B, 0x2C, 0x8A, 0x88, 0xE6, 0xE7, 0xF0, 0xE4, 0x2A };
        readonly int[] ids;
        public ApexMiniKeys(int[] ids) { this.ids = ids; MaxAct = MaxRt = 4000; MaxPairs = 0; OneRt = true; }

        /// <summary>CRC-32 as STM32 chips count it: whole little-endian words, highest bit first, nothing flipped at the end.</summary>
        static uint Crc(byte[] b) { uint c = 0xFFFFFFFF; for (int i = 0; i < Sum; i += 4) { c ^= BitConverter.ToUInt32(b, i); for (int k = 0; k < 32; k++) c = (c & 0x80000000) != 0 ? c << 1 ^ 0x04C11DB7 : c << 1; } return c; }
        static int Near(double v) { return (int)Math.Floor(v + .5); }
        static byte[] Header(byte command, int at) { return new byte[] { command, 1, 0x80, 0xF4, 1, (byte)at, (byte)(at >> 8), 0, 0 }; }
        static byte[] Bytes(IPipe p, Device d) { var o = new byte[Size]; for (int at = 0; at < Size; at += 500) Array.Copy(ApexWire.Get(p, d, Header(0x83, at), r => true), 3, o, at, 500); return o; }
        /// <summary>The stored profile. A checksum or version that does not fit means the places above cannot be trusted.</summary>
        public static byte[] Image(IPipe p, Device d)
        {
            for (int i = 0; i < 3; i++) { var b = Bytes(p, d); if (Crc(b) != BitConverter.ToUInt32(b, Sum)) { Settle.For(80); continue; } if (b[Kind] != 6) break; return b; } throw Hall.Odd();
        }
        /// <summary>The write that was checked on hardware leaves the last two bytes of each piece blank. Only a profile that is blank there gives exactly the same messages, so others are not written.</summary>
        public static bool Plain(byte[] b) { for (int at = 498; at < Sum; at += 500) if (b[at] != 0 || b[at + 1] != 0) return false; return true; }
        public MagState From(byte[] b)
        {
            return new MagState { Ids = ids, Tunes = ids.Select(id => { int n = Array.IndexOf(Slots, id), act = Math.Max(100, Math.Min(4000, (int)Math.Round(b[Act + n] / PerMm * 10) * 100)), s = b[Sense + n] * 100; return new Tune { Act = act, Rel = act, Rapid = b[Mode + n] == 2, Down = s, Up = s }; }).ToArray() };
        }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { ApexWire.Firmware(p, d); return From(Image(p, d)); } }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                ApexWire.Firmware(p, d); var old = Image(p, d); if (!Plain(old)) throw Hall.Odd(); var b = (byte[])old.Clone();
                for (int i = 0; i < ids.Length; i++)
                {
                    var v = want.Tunes[i]; var was = now.Tunes[i]; int n = Array.IndexOf(Slots, ids[i]);
                    if (v.Act != was.Act) { if (v.Act < MinAct || v.Act > MaxAct) throw Hall.Odd(); int a = Near(v.Act / 1000.0 * PerMm); b[Act + n] = (byte)a; b[Rel + n] = (byte)(a - Math.Max(2, Math.Min(8, Near(a * .06)))); } // resets a little above where it triggers
                    ApexRapid.Change(b, Sense + n, b, Mode + n, v, was, MaxRt);
                }
                if (b.SequenceEqual(old)) return; BitConverter.GetBytes(Crc(b)).CopyTo(b, Sum);
                try { Store(p, d, b); }
                catch { for (int i = 0; i < 3; i++) try { if (i > 0 || !Bytes(p, d).SequenceEqual(old)) Store(p, d, old); break; } catch { } throw; } // never leave an erased profile behind
            }
        }
        /// <summary>Erase, write, close, compare, and only then load it.</summary>
        static void Store(IPipe p, Device d, byte[] b)
        {
            Tell(p, d, 2, 1, 0x80); Settle.For(1000); // pieces sent while it is still erasing are lost
            for (int at = 0; at < Size; at += 500) { ApexWire.Put(p, d, Header(3, at).Concat(b.Skip(at).Take(500)).ToArray()); Settle.For(10); }
            Tell(p, d, 0xB1, 0); Settle.For(50); if (!Bytes(p, d).SequenceEqual(b)) throw new Exception("설정 적용 확인 실패");
            Tell(p, d, 0xB2, 0); ApexWire.Say(p, d, 0x34, 0); ApexWire.Firmware(p, d);
        }
        /// <summary>A clear refusal stops; silence does not, because the comparison afterwards decides.</summary>
        static void Tell(IPipe p, Device d, params byte[] m)
        {
            ApexWire.Say(p, d, m); byte[] r; try { r = Hall.Wait(p, d.Input, 5000, x => x[0] == 0 && x[1] == m[0]); } catch { return; } if (r[2] != 0) throw new Exception("키보드가 요청을 거부함");
        }
    }

    /// <summary>Simulated Apex Pro: 1642 and 1628 with tables, 161E with a stored profile. Anything a real one is not known to take is noted in Bad.</summary>
    public class SimApexKeys : IFake
    {
        public readonly int Product; public string Firm = "1.19.7"; public byte Region; public bool On = true, Deaf, Silent; public int Fail, Lose = -1; // Fail: spoil that many writes. Lose: this piece of the image never arrives
        public List<string> Log = new List<string>(), Bad = new List<string>(); public List<byte[]> Sent = new List<byte[]>(); public int Loads, Erased;
        public Dictionary<int, byte[]> Levels = new Dictionary<int, byte[]>(); public Dictionary<int, byte> Modes = new Dictionary<int, byte>(), Sense = new Dictionary<int, byte>(); public byte[] Flash = new byte[11500];
        public SimApexKeys() : this(0x1642) { }
        public SimApexKeys(int product)
        {
            Product = product; bool gen3 = product == 0x1642;
            foreach (int u in ApexTableKeys.Order) { Levels[u] = gen3 ? new byte[] { 40, 37 } : new byte[] { 47, 42 }; Modes[u] = 0; Sense[u] = 2; }
            for (int i = 11300; i < 11500; i++) Flash[i] = 0xFF; Flash[0] = 3; Encoding.ASCII.GetBytes("Config 1").CopyTo(Flash, 4);
            for (int i = 0; i < 68; i++) { Flash[80 + i * 5] = 0x51; Flash[81 + i * 5] = 4; Flash[784 + i] = 97; Flash[854 + i] = 91; Flash[1134 + i] = 2; Flash[1208 + i] = 0x14; } Flash[780] = 6; Flash[1678] = 1; Seal();
        }
        /// <summary>The checksum again, byte by byte this time.</summary>
        public static uint Check(byte[] b, int n) { uint c = 0xFFFFFFFF; for (int i = 0; i < n; i++) { c ^= (uint)b[i ^ 3] << 24; for (int k = 0; k < 8; k++) c = c >> 31 == 1 ? c * 2 ^ 0x04C11DB7 : c * 2; } return c; }
        public void Seal() { uint c = Check(Flash, 11296); for (int i = 0; i < 4; i++) Flash[11296 + i] = (byte)(c >> 8 * i); }
        int Long { get { return Product == 0x161E ? 513 : 645; } }
        public Device Device { get { return new Device { Path = "sim-apex-" + Product.ToString("x4"), Name = "SteelSeries Apex", Vendor = 0x1038, Product = Product, Page = 0xFFC0, Usage = 1, Input = 65, Output = 65, Feature = Long }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimApexKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); byte[] big;
            public void Dispose() { }
            public byte[] Read(int n) { return Read(n, 900); }
            public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); if (n != 65) throw new Exception("Unexpected HID size"); return q.Dequeue(); }
            void Note(byte[] m) { s.Log.Add(BitConverter.ToString(m, 1, 10)); s.Sent.Add((byte[])m.Clone()); }
            void Reply(params byte[] a) { var r = new byte[65]; a.CopyTo(r, 1); q.Enqueue(new byte[65]); q.Enqueue(r); }
            public void Write(byte[] m)
            {
                Note(m); if (!s.On) return; if (m.Length != 65 || m[0] != 0) { s.Bad.Add("size"); return; } bool mini = s.Product == 0x161E;
                if (m[1] == 0x90 && m[2] == 0) Reply(new byte[] { 0x90, 0 }.Concat(Encoding.ASCII.GetBytes(s.Firm)).ToArray());
                else if (m[1] == 0xF2 && !mini) Reply(0xF2, 0, s.Region);
                else if (mini && m[1] == 2 && m[2] == 1 && m[3] == 0x80) { s.Erased++; for (int i = 0; i < 11500; i++) s.Flash[i] = 0xFF; if (!s.Silent) Reply(2, 0); }
                else if (mini && m[1] == 0xB1 && m[2] == 0) { if (!s.Silent) Reply(0xB1, 0); }
                else if (mini && m[1] == 0xB2 && m[2] == 0) { s.Loads++; if (!s.Silent) Reply(0xB2, 0); }
                else if (mini && m[1] == 0x34 && m[2] == 0) { }
                else { s.Bad.Add(BitConverter.ToString(m, 1, 4)); Reply(m[1], 0xFF); }
            }
            public bool SetFeature(byte[] m)
            {
                Note(m); big = null; if (!s.On) return false; if (m.Length != s.Long || m[0] != 0) { s.Bad.Add("size"); return false; }
                if (s.Product == 0x161E)
                {
                    int n = m[4] | m[5] << 8, at = m[6] | m[7] << 8 | m[8] << 16 | m[9] << 24; if (m[1] != 0x83 && m[1] != 3 || m[2] != 1 || m[3] != 0x80 || n != 500 || at < 0 || at + n > 11500) { s.Bad.Add(BitConverter.ToString(m, 1, 9)); return false; }
                    if (m[1] == 0x83) { big = new byte[s.Long]; big[1] = 0x83; Array.Copy(s.Flash, at, big, 3, n); return true; }
                    if (s.Lose == at / 500) { s.Lose = -1; return true; } if (s.Fail > 0) { s.Fail--; return false; } Array.Copy(m, 10, s.Flash, at, n); return true;
                }
                int t = m[2], w = t == 0x61 ? 3 : 2, head = t == 0x61 ? 5 : 4; if (m[1] != 0xB8 && m[1] != 0x38 || t != 0x61 && t != 0x62 && t != 0x65 || m[3] != 68 || t == 0x61 && m[4] != 0 || m.Skip(head + 68 * w).Any(x => x != 0)) { s.Bad.Add(BitConverter.ToString(m, 1, 4)); return false; }
                var seen = new HashSet<int>(); for (int i = 0; i < 68; i++) { int u = m[head + i * w]; if (!s.Modes.ContainsKey(u) || !seen.Add(u)) { s.Bad.Add("key " + u); return false; } }
                if (m[1] == 0x38)
                {
                    if (s.Fail > 0) { s.Fail--; return false; } if (s.Deaf) return true;
                    for (int i = 0; i < 68; i++) { int o = head + i * w; if (t == 0x61) s.Levels[m[o]] = new[] { m[o + 1], m[o + 2] }; else (t == 0x62 ? s.Modes : s.Sense)[m[o]] = m[o + 1]; } return true;
                }
                big = new byte[s.Long]; big[1] = 0xB8; Array.Copy(m, 2, big, 3, s.Long - 3); // 00 B8 00, then the question with its blanks filled in
                for (int i = 0; i < 68; i++) { int o = head + 1 + i * w; int u = big[o]; if (t == 0x61) s.Levels[u].CopyTo(big, o + 1); else big[o + 1] = (t == 0x62 ? s.Modes : s.Sense)[u]; } return true;
            }
            public bool GetFeature(byte[] r) { if (!s.On || big == null || r.Length != s.Long) return false; big.CopyTo(r, 0); return true; }
        }
    }
}
