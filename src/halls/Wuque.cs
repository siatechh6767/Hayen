using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    public static class WuqueHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://drives-hid.wuquestudio.cn/", Owns = d => d.Page == 0xFFB0 && d.Usage == 1 && d.Input == 65 && d.Output == 65 && WuqueKeys.Known(d), Layout = WuqueKeys.Layout, Board = WuqueKeys.Board } };
    }

    /// <summary>
    /// Wuque Studio BABAO60 HE, BABAO80 HE and ZOOM TIGA HE: 64-byte messages that start with a group and a command. Each key has one 23-byte record in micrometres.
    /// A record is read, changed, written, read back and then saved. Reset, calibration, profiles and firmware commands are not implemented on purpose.
    /// </summary>
    public class WuqueKeys : Magnet
    {
        const int Tested = 0x1B10, Cols = 21, Rows = 6; // BABAO60 HE, the model on which travel, rapid trigger, dead zones and polling rate were changed by the protocol's authors
        static readonly Dictionary<int, string> Names = new Dictionary<int, string> { { 0x1CA61B10, "BABAO60 HE" }, { 0x1CA61B0A, "BABAO60 HE" }, { 0x1CA61B09, "ZOOM TIGA HE" }, { 0x36B575D4, "BABAO80 HE" }, { 0x36B575D2, "BABAO80 HE" } };
        public static bool Known(Device d) { return Names.ContainsKey(d.Id); }
        int[] ids;

        // ---- transport ----
        /// <summary>Group, command and, where the meaning depends on it, the next byte.</summary>
        static bool Allowed(byte[] q)
        {
            switch (q[0] << 8 | q[1])
            {
                case 0x101: case 0x102: case 0x103: case 0x301: case 0x306: case 0x401: case 0x402: return true; // identity, current and default keys, one key's record: read, write
                case 0x202: return q[2] == 2;             // save switch settings only
                case 0x204: return q[2] == 1;             // Windows or Mac, read only
                case 0x205: return q[2] <= 2;             // polling rates: list, read, write
                case 0x20C: return q[2] == 0; default: return false; // finest rapid trigger step
            }
        }
        /// <summary>Sends one message and returns its answer without the report number. The first "echo" bytes must come back unchanged.</summary>
        static byte[] Ask(IPipe p, Device d, int echo, params byte[] q)
        {
            if (!Allowed(q)) throw new Exception("Command not allowed"); var s = new byte[d.Output]; Array.Copy(q, 0, s, 1, q.Length); byte[] r = null;
            for (int i = 0; r == null; i++) try { p.Write(s); r = Hall.Wait(p, d.Input, 1000, x => x[1] == q[0] && (x[2] == 0xFF || Enumerable.Range(1, echo - 1).All(n => x[n + 1] == q[n]))); } catch { if (i == 2) throw; }
            if (r[2] == 0xFF) throw new Exception("키보드가 요청을 거부함"); return r.Skip(1).ToArray();
        }
        static int U16(byte[] b, int i) { return b[i] | b[i + 1] << 8; }
        static void W16(byte[] b, int i, int v) { b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); }

        // ---- who and which keys ----
        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                var v = Ask(p, d, 2, 1, 1); if (v[2] == 0) throw Hall.Odd(); var info = Ask(p, d, 2, 1, 2); int board = info[4] << 24 | info[5] << 16 | info[6] << 8 | info[7]; if (info[16] == 255 || board == 0 || d.Product == Tested && board != 0x001B0010) throw Hall.Odd(); // 255: waiting for new firmware
                if ((Ask(p, d, 2, 1, 3)[2] & 2) == 0) throw new Hall.Elsewhere("Wuque " + Names[d.Id]); // not magnetic
                int mac = 0; try { mac = Ask(p, d, 3, 2, 4, 1)[3] == 1 ? 1 : 0; } catch { } var use = new Dictionary<int, int>();
                for (int row = 0; row < Rows; row++)
                {
                    byte[] std = null, now = Ask(p, d, 4, 3, 1, 0, (byte)row); try { std = Ask(p, d, 4, 3, 6, (byte)(mac << 4), (byte)row); } catch { }
                    for (int c = 0; c < Cols; c++)
                    {
                        int k = std == null ? 0 : U16(std, 4 + c * 2); if (k == 0) k = U16(now, 4 + c * 2); if (k < 2) continue; if (k >= 0xF100 && k <= 0xF103) k = Codes.Fn;
                        if (k != Codes.Fn && !Codes.Basic(k) || use.ContainsValue(k)) k |= 0x10000; use[row * Cols + c] = k; // a second key with the same job is drawn apart
                    }
                }
                var f = Definition.Standard("Wuque " + Names[d.Id], d, Rows * Cols, use); return f; // never Safe: distances were changed on a real BABAO60 HE, but switching rapid trigger on and off and the save command were not
            }
        }

        // ---- board ----
        static readonly int[] Hertz = { 8000, 4000, 2000, 1000, 500, 250, 125 };
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                int fine = 0; try { fine = Ask(p, d, 3, 2, 12, 0)[3]; } catch { }
                var m = new WuqueKeys { ids = f.Keys.Select(Magnet.Id).ToArray(), Step = 10, MinAct = 100, RtStep = 10, MinRt = Math.Max(10, (fine + 9) / 10 * 10), MaxRt = 2000, MaxDead = 1000, HasTop = true, HasBottom = true, MaxPairs = 0 };
                var all = m.ids.Select(id => Get(p, d, id)).ToArray(); int low = all.Select(r => U16(r, Travel)).Where(x => x >= 1000).DefaultIfEmpty(3000).Min(); m.MaxAct = Math.Min(low, 4000) / 10 * 10; // the shortest switch sets the limit
                var b = new Board { Mag = m, State = m.State(all), Fleeting = true };
                try { var l = Ask(p, d, 3, 2, 5, 0); int hz = Rate(p, d); b.Rates = l.Skip(4).Take(l[3]).Where(x => x < Hertz.Length).Select(x => Hertz[x]).OrderBy(x => x).ToArray(); b.Rate = hz; b.SetRate = SetRate; } catch { } return b;
            }
        }
        static int Rate(IPipe p, Device d) { int n = Ask(p, d, 3, 2, 5, 1)[3]; if (n >= Hertz.Length) throw new Exception("폴링레이트 미확인"); return Hertz[n]; }
        static void SendRate(IBus bus, Device d, int hz) { int n = Array.IndexOf(Hertz, hz); if (n < 0) throw new Exception("폴링레이트 미확인"); using (var p = bus.Open(d, true)) Ask(p, d, 3, 2, 5, 2, (byte)n); }
        /// <summary>The keyboard may leave the bus for a moment, so a lost answer is not a failure until it has been asked again.</summary>
        static void SetRate(IBus bus, Device d, int hz)
        {
            int old; using (var p = bus.Open(d, true)) old = Rate(p, d); Exception fail = null; try { SendRate(bus, d, hz); } catch (Exception e) { fail = e; }
            int now = 0; for (int i = 0; now == 0; i++) { Settle.For(i == 0 ? 200 : 800); try { using (var p = bus.Open(d, true)) now = Rate(p, d); } catch { if (i == 4) throw; } }
            if (now == hz) return; if (now != old) try { SendRate(bus, d, old); } catch { } throw fail ?? new Exception("설정 적용 확인 실패");
        }

        // ---- switches ----
        // places inside a record, counted from the start of the message
        const int Mode = 4, Press = 5, Release = 7, Touch = 9, Down = 11, Up = 13, Top = 15, Bottom = 17, Travel = 23, End = 27;
        static byte[] Get(IPipe p, Device d, int id) { int s = id & 255; var r = Ask(p, d, 4, 4, 1, (byte)(s / Cols), (byte)(s % Cols)).Take(End).ToArray(); if (r[Mode] > 2) throw Hall.Odd(); return r; }
        static void Put(IPipe p, Device d, byte[] record) { var s = (byte[])record.Clone(); s[1] = 2; Ask(p, d, 4, s); }
        static void Save(IPipe p, Device d) { Ask(p, d, 2, 2, 2, 2); }
        /// <summary>With rapid trigger on, the key first acts at its own "first touch" depth instead of the normal press point.</summary>
        MagState State(byte[][] all)
        {
            return new MagState { Ids = ids, Tunes = all.Select(r => { int a = U16(r, r[Mode] == 0 ? Press : Touch); return new Tune { Act = a, Rel = a, Rapid = r[Mode] != 0, Down = U16(r, Down), Up = U16(r, Up), Top = U16(r, Top), Bottom = U16(r, Bottom) }; }).ToArray() };
        }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) return State(ids.Select(id => Get(p, d, id)).ToArray()); }
        static byte[] Change(byte[] was, Tune w, Tune o)
        {
            var v = (byte[])was.Clone(); if (w.Rapid != o.Rapid) v[Mode] = (byte)(w.Rapid ? 1 : 0);
            if (w.Act != o.Act || w.Rapid != o.Rapid) { W16(v, Release, U16(was, Release) == U16(was, Press) ? w.Act : Math.Min(U16(was, Release), w.Act)); W16(v, Press, w.Act); if (w.Rapid) W16(v, Touch, w.Act); }
            if (w.Down != o.Down) W16(v, Down, w.Down); if (w.Up != o.Up) W16(v, Up, w.Up); if (w.Top != o.Top) W16(v, Top, w.Top); if (w.Bottom != o.Bottom) W16(v, Bottom, w.Bottom); return v;
        }
        /// <summary>The firmware may tie the release point to the press point by itself, so that one is not compared.</summary>
        static bool Kept(byte[] a, byte[] b) { return !a.Where((x, i) => i != Release && i != Release + 1 && x != b[i]).Any(); }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            if (want.Pairs.Count > 0) throw new Exception("Command not allowed"); var undo = new List<byte[]>(); bool saved = false;
            using (var p = bus.Open(d, true))
                try
                {
                    for (int n = 0; n < ids.Length; n++)
                    {
                        if (want.Tunes[n].Same(now.Tunes[n])) continue; var was = Get(p, d, ids[n]); var v = Change(was, want.Tunes[n], now.Tunes[n]); if (v.SequenceEqual(was)) continue;
                        undo.Add(was); Put(p, d, v); if (!Kept(v, Get(p, d, ids[n]))) throw new Exception("설정 적용 확인 실패");
                    }
                    if (undo.Count > 0) { saved = true; Save(p, d); }
                }
                catch { undo.Reverse(); foreach (var u in undo) try { Put(p, d, u); } catch { } if (saved) try { Save(p, d); } catch { } throw; }
        }
    }

    /// <summary>A simulated BABAO60 HE, or another model by product number, for tests and the demo.</summary>
    public class SimWuqueKeys : IFake
    {
        public readonly int Product; public List<string> Log = new List<string>(); public Dictionary<int, byte[]> Ram = new Dictionary<int, byte[]>(), Flash = new Dictionary<int, byte[]>(); public int[,] Map = new int[6, 21], Now = new int[6, 21];
        public byte[] Version = { 1, 2, 1, 0 }, BoardId = { 0, 0x1B, 0, 0x10 }; public byte Axis = 2, Run; public int Rate, Deaf = -1, Refuse = -1, RefuseSave; public bool Bounce, NoDefault, Tied = true; // Deaf, Refuse: that key number is acknowledged but not kept, or turned down. Tied: release follows press
        public SimWuqueKeys() : this(0x1B10) { }
        public SimWuqueKeys(int product)
        {
            Product = product; if (product != 0x1B10) BoardId[3] = 0x20;
            int[][] k = { new[] { 41, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42 }, new[] { 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 49 }, new[] { 57, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 0, 40 }, new[] { 225, 0, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 0, 229 }, new[] { 224, 227, 226, 0, 0, 0, 44, 0, 0, 0, 230, 231, 0xF100, 228 } };
            for (int r = 0; r < 5; r++) for (int c = 0; c < k[r].Length; c++) Map[r + 1, c] = Now[r + 1, c] = k[r][c];
            for (int s = 0; s < 126; s++) { Ram[s] = new byte[] { 0, 0xD0, 7, 0xD0, 7, 0xF4, 1, 0x2C, 1, 0x2C, 1, 0xC8, 0, 0xC8, 0, 0, 0, 0xB0, 0x37, 0x7A, 0x0D, 0x80, 0x55 }; Flash[s] = (byte[])Ram[s].Clone(); }
        }
        public Device Device { get { return new Device { Path = "sim-wuque", Name = "BABAO60 HE", Vendor = Product >= 0x7000 ? 0x36B5 : 0x1CA6, Product = Product, Page = 0xFFB0, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimWuqueKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0 || n != 65) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Say(params byte[] b) { var r = new byte[65]; b.CopyTo(r, 1); q.Enqueue(r); }
            public void Write(byte[] m)
            {
                if (m.Length != 65 || m[0] != 0) throw new Exception("bad report"); s.Log.Add(BitConverter.ToString(m, 1, 28)); byte g = m[1], c = m[2], a = m[3], b = m[4]; int key = a * 21 + b, cmd = g << 8 | c; Say(9, 9, 9);
                if (cmd == 0x101) Say(new byte[] { 1, 1 }.Concat(s.Version).ToArray()); else if (cmd == 0x102) Say(new byte[] { 1, 2, 1, 0 }.Concat(s.BoardId).Concat(new byte[] { 2, 1, 1, 0, 1, 0, 0, 0, s.Run, 1, 2, 3 }).ToArray()); else if (cmd == 0x103) Say(1, 3, s.Axis, 1, 1, 0);
                else if (cmd == 0x204 && a == 1) Say(2, 4, 1, 0); else if (cmd == 0x20C && a == 0) Say(2, 12, 0, 1, 1); else if (cmd == 0x205 && a == 0) Say(2, 5, 0, 6, 0, 1, 2, 3, 4, 5); else if (cmd == 0x205 && a == 1) Say(2, 5, 1, (byte)s.Rate);
                else if (cmd == 0x205 && a == 2 && b < 6) { s.Rate = b; if (!s.Bounce) Say(2, 5, 2, b); }
                else if ((cmd == 0x301 && a < 4 || cmd == 0x306 && a == 0 && !s.NoDefault) && b < 6) { var r = new byte[46]; r[0] = 3; r[1] = c; r[2] = a; r[3] = b; for (int i = 0; i < 21; i++) { int v = c == 6 ? s.Map[b, i] : s.Now[b, i]; r[4 + i * 2] = (byte)v; r[5 + i * 2] = (byte)(v >> 8); } Say(r); }
                else if (cmd == 0x401 && a < 6 && b < 21) Say(new byte[] { 4, 1, a, b }.Concat(s.Ram[key]).ToArray());
                else if (cmd == 0x402 && a < 6 && b < 21 && key != s.Refuse && m[5] < 3) { var v = m.Skip(5).Take(23).ToArray(); if (s.Tied) { v[3] = v[1]; v[4] = v[2]; } if (key != s.Deaf) s.Ram[key] = v; Say(new byte[] { 4, 2, a, b }.Concat(v).ToArray()); }
                else if (cmd == 0x202 && a == 2 && s.RefuseSave-- <= 0) { foreach (var x in s.Ram) s.Flash[x.Key] = (byte[])x.Value.Clone(); Say(2, 2, 0, 2); }
                else Say(g, 0xFF);
            }
        }
    }
}
