using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// G-Wolves has three kinds: the newest mice keep their settings in memory rows, 17-byte reports whose bytes add up to 0x55.
    /// The two before that take 64-byte feature reports, one command per setting; the later of them puts a profile number in each.
    /// </summary>
    public static class GWolvesTable
    {
        public const string Url = "https://mouse.xyz/";
        // USB number, * when the maker's settings were changed and confirmed on that very model, then the name. Receivers of the last two lists have their own numbers.
        const string Rows = "5618* HTX Ultra|5619 HTX Ultra|5219 HTS Plus Pro|5418 HTS Plus|5419 HTS Plus|4718 Lycan|4719 Lycan|3619 Fenrir Pro|2719 HTX Mini|4219 WARG|2619 HTX Mini Asym|3519 Fenrir Asym";
        // a dash in front: also offers 0.7 mm
        const string Old = "3908 -VUK|3917 -VUK|7904 HT-S2|7913 HT-S2|3708 -Fenrir Max|3717 -Fenrir Max|5308 -HTS Ultra|5317 -HTS Ultra|7704 HTR|7713 HTR|3508 -Fenrir|3517 -Fenrir|7908 -HT-S2 Pro|7917 -HT-S2 Pro|5808 HSK Pro|5817 HSK Pro|2708 HTX Mini|2717* HTX Mini|7204 HSK Lite|7203 HSK Lite|5807* HSK Pro|5407 HTS Plus|5707 HTX|5907 HSK Plus|5408 HTS Plus|5417 HTS Plus|5708 HTX|5717 HTX|5908 HSK Plus|5917 HSK Plus|7708 HTR Pro|7717 HTR Pro|5804 HSK Pro ACE|5803 HSK Pro ACE|5404 HTS Plus ACE|5403 HTS Plus ACE|5704 HTX ACE|5703 HTX ACE|5904 HSK Plus ACE|5903 HSK Plus ACE|001a HT-S ACE|00aa HT-S ACE";
        const string New = "3808 HTM Plus|3817 HTM Plus|6808 HSK Pro 2.0|6817 HSK Pro 2.0|5608 HTX Ultra|5617 HTX Ultra|3608 Fenrir Pro|3617 Fenrir Pro";
        // the shared receiver asks the mouse for its model number
        static readonly string[] Behind = { null, null, "HTS Plus", null, "Lycan", "HTX Ultra", "Lycan", "HTX Ultra", "HTS Plus", "Fenrir Pro", "HTX Mini", "HTS Plus Pro", "WARG", "HTX Mini Asym", null, null, null, "Fenrir Asym" };
        public const int Receiver = 0x3854;
        public class Model { public string Name; public int Kind; public bool Safe, Short; } // Kind 0: memory rows, 1: one command per setting, 2: the same with a profile number
        static readonly Dictionary<int, Model> All = Load();
        static Dictionary<int, Model> Load()
        {
            var t = new Dictionary<int, Model>(); var lists = new[] { Rows, Old, New }; t[Receiver] = new Model { Name = "G-Wolves" };
            for (int k = 0; k < 3; k++) foreach (var x in lists[k].Split('|')) { int gap = x.IndexOf(' '); var id = x.Substring(0, gap); var name = x.Substring(gap + 1); t[int.Parse(id.TrimEnd('*'), NumberStyles.HexNumber)] = new Model { Kind = k, Safe = id.EndsWith("*"), Short = k == 2 || name[0] == '-', Name = "G-Wolves " + name.TrimStart('-') }; }
            return t;
        }
        public static int Count { get { return All.Count; } }
        public static Model Of(Device d) { Model m; return d.Vendor == 0x33E4 && All.TryGetValue(d.Product, out m) ? m : null; }
        /// <summary>The mouse behind the shared receiver. Only the HTX Ultra with number 5 is the one that was tried.</summary>
        public static Model Of(int number) { return number < Behind.Length && Behind[number] != null ? new Model { Name = "G-Wolves " + Behind[number], Safe = number == 5 } : null; }
        public static bool Air(Device d) { int low = d.Product & 255; return d.Product == Receiver || Of(d) != null && Of(d).Kind > 0 && (low == 0x17 || low == 0x13 || low == 7 || low == 3 || low == 0xAA); }
    }

    /// <summary>Kept apart from the table: Maker fills itself from this class, so nothing else may wake it first.</summary>
    public static class GWolvesMakers
    {
        static GWolvesTable.Model Of(Device d) { return GWolvesTable.Of(d); }
        static bool Pointer(Device d) { return d.Page == 1 && (d.Usage == 2 || d.Usage == 6); }
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => Of(d) != null && Of(d).Kind == 0 && d.Page == 0xFF02 && d.Input == 17 && d.Output == 17, Air = GWolvesTable.Air, Open = (b, d) => new GWolvesRows(b, d) },
            // the usage page is not published for these. The maker's own page finds the interface by its one 64-byte feature report
            new Maker { Owns = d => Of(d) != null && Of(d).Kind > 0 && d.Feature == 65, Air = GWolvesTable.Air, Shared = Pointer, Open = (b, d) => new GWolvesFrames(b, d) },
        };
    }

    public class GWolvesRows : MakerMouse
    {
        GWolvesTable.Model model; int number;
        public GWolvesRows(IBus bus, Device d) : base(bus, d, true) { model = GWolvesTable.Of(d); }
        protected override string Name { get { return model.Name; } } protected override string Url { get { return GWolvesTable.Url; } }
        byte[] Trade(byte cmd, int at, int len, byte[] data)
        {
            if (cmd != 1 && cmd != 4 && cmd != 8 && !(cmd == 7 && (at == 0 || at == 0x0A || at == 0xAB || at == 0xAF || at == 0xB1 || Magnet && (at == 0xEF || at == 0xF5 || dev.Product != GWolvesTable.Receiver && (at == 0xF1 || at == 0xF7))) && len == 2 || cmd == 7 && at >= 12 && at < 44 && at % 4 == 0 && len == 4)) throw new Exception("Command not allowed");
            var q = new byte[17]; q[0] = 8; q[1] = cmd; q[3] = (byte)(at >> 8); q[4] = (byte)at; q[5] = (byte)len; if (data != null) data.CopyTo(q, 6); q[16] = (byte)(0x55 - q.Sum(x => x));
            for (int i = 0; ; i++)
            {
                pipe.Write(q);
                try { var r = Wait(cmd == 4 || once ? 250 : 600, x => x[0] == 8 && x[1] == cmd && (x.Sum(v => v) & 255) == 0x55 && (cmd == 1 || cmd == 4 || x[3] == q[3] && x[4] == q[4])); if (r[2] != 0) throw new Refused(); return r; }
                catch (Refused) { throw; } catch { if (i == 1 || once) throw; }
            }
        }
        /// <summary>Percent, then 1 while charging, then the voltage.</summary>
        public override Power Battery() { var r = Trade(4, 0, 0, null); return Power.Of(r[6], r[7] < 2 ? r[7] == 1 : (bool?)null); }
        byte[] Get(int at, int len) { var r = Trade(8, at, len, null); if (r[5] != len) throw new Refused(); return r.Skip(6).Take(len).ToArray(); }
        /// <summary>One value and its complement. -1 when they do not belong together.</summary>
        int One(int at) { var b = Get(at, 2); return (b[0] + b[1] & 255) == 0x55 ? b[0] : -1; }
        void Put(int at, int v) { Trade(7, at, 2, new[] { (byte)v, (byte)(0x55 - v) }); Thread.Sleep((at == 0 ? 120 : 40) * MouseSession.Pace); }
        static readonly int[] Codes = { 8, 4, 2, 1, 16, 32, 64 }, Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }, Heights = { 3, 1, 2 };
        bool once; readonly int[] rapid = new int[2];
        bool Magnet { get { return model.Name == "G-Wolves HTS Plus Pro"; } }
        /// <summary>Magnetic buttons: EF and F5 hold the depth from 0 to 19, F1 and F7 a switch in the top bit and a level from 1 to 10. The maker changes the last two on the cable only.</summary>
        void Buttons()
        {
            once = true;
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    int k = i, at = 0xEF + i * 6; string side = i == 0 ? "L" : "R"; int depth = One(at); if (depth >= 0) Offer("act" + side, depth + 1, Extra.Range(1, 20), v => Put(at, v - 1));
                    if (dev.Product == GWolvesTable.Receiver) continue; int r = rapid[k] = One(at + 2); if (r < 0 || (r & 0x70) != 0 || (r & 15) < 1 || (r & 15) > 10) continue;
                    Offer("rapid" + side, r >> 7, Extra.OffOn, v => { rapid[k] = rapid[k] & 15 | v << 7; Put(at + 2, rapid[k]); }); Offer("rt" + side, r & 15, Extra.Range(1, 10), v => { rapid[k] = rapid[k] & 0x80 | v; Put(at + 2, rapid[k]); });
                }
            }
            catch { } finally { once = false; }
        }
        int stage;
        protected override MouseProfile Values()
        {
            if (dev.Product == GWolvesTable.Receiver)
            {
                var hello = new byte[8]; var four = new byte[4]; new Random().NextBytes(four); four.CopyTo(hello, 0); var r = Trade(1, 0, 8, hello); number = r[11] == 0 ? 2 : r[11]; var m = GWolvesTable.Of(number); if (m == null) throw new Refused(); model = m;
            }
            var p = new MouseProfile(); int hz = Array.IndexOf(Codes, One(0)), count = One(2); stage = One(4); if (hz < 0 || count < 1 || count > 8 || stage < 0 || stage >= count) throw new Refused(); p.Polling = Rates[hz];
            // X, Y, their high bits (2-3 and 6-7), and a byte that brings the sum to 0x55. Other bits would mean a scale this driver does not know
            var s = Get(12 + stage * 4, 4); if ((s.Sum(x => x) & 255) != 0x55 || (s[2] & 0x33) != 0) throw new Refused(); X = ((s[2] >> 2 & 3) << 8 | s[0]) * 50 + 50; Y = (s[2] >> 6 << 8 | s[1]) * 50 + 50; p.DPI = X;
            int h = Array.IndexOf(Heights, One(0x0A)), a = One(0xAB), b = One(0xB1), c = One(0xAF); if (h >= 0) p.LOD = h; bool sw = a >= 0 && a < 2 && b >= 0 && b < 2 && c >= 0 && c < 2; if (sw) { p.Motion = a == 1; p.Hyper = b == 1; p.Snap = c == 1; }
            Describe("gwolves-" + dev.Product.ToString("x4") + (number > 0 ? "-" + number : ""), model.Safe, Steps(50, 26000, 50), Rates, p.Polling, h < 0 ? null : new[] { "Low", "Medium", "High" }, sw ? Three : null);
            if (!sw) { Offer("motion", a, Extra.OffOn, v => Put(0xAB, v)); Offer("ripple", b, Extra.OffOn, v => Put(0xB1, v)); Offer("snap", c, Extra.OffOn, v => Put(0xAF, v)); } if (Magnet) Buttons(); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { int v = w.DPI / 50 - 1, high = v >> 8; var s = new[] { (byte)v, (byte)v, (byte)(high << 2 | high << 6), (byte)0 }; s[3] = (byte)(0x55 - s.Sum(x => x)); Trade(7, 12 + stage * 4, 4, s); Thread.Sleep(40 * MouseSession.Pace); }
            if (w.Polling != now.Polling) Put(0, Codes[Array.IndexOf(Rates, w.Polling)]); if (Info.Lods != null && w.LOD != now.LOD) Put(0x0A, Heights[w.LOD]);
            if (Info.Toggles.Length == 0) return; if (w.Motion != now.Motion) Put(0xAB, w.Motion ? 1 : 0); if (w.Hyper != now.Hyper) Put(0xB1, w.Hyper ? 1 : 0); if (w.Snap != now.Snap) Put(0xAF, w.Snap ? 1 : 0);
        }
    }

    public class GWolvesFrames : MakerMouse
    {
        readonly GWolvesTable.Model model; readonly bool air, late;
        public GWolvesFrames(IBus bus, Device d) : base(bus, d, false) { model = GWolvesTable.Of(d); air = GWolvesTable.Air(d); late = model.Kind == 2; }
        protected override string Name { get { return model.Name; } } protected override string Url { get { return GWolvesTable.Url; } }
        /// <summary>Requests are 0, 0, 2, length, group, command, data; replies repeat that with a state in front.</summary>
        byte[] Frame(int len, int group, int command, params byte[] data)
        {
            bool fine = group == 1 ? command >= 0x80 || command == 1 || late && new[] { 0, 4, 8, 9 }.Contains(command) : group == 0 && (command == 0x83 || command == 0x87 || command == 7); if (!fine) throw new Exception("Command not allowed");
            var q = new byte[65]; q[3] = 2; q[4] = (byte)len; q[5] = (byte)group; q[6] = (byte)command; data.CopyTo(q, 7); return Ask(q, 6);
        }
        /// <summary>The older short form: length, command, 1 through a receiver, data.</summary>
        byte[] Short(int len, int command, params byte[] data)
        {
            if (!new[] { 0x82, 0x86, 0x87, 0x8F, 0x91, 2, 6, 7, 0x11 }.Contains(command)) throw new Exception("Command not allowed");
            var q = new byte[65]; q[2] = (byte)len; q[3] = (byte)command; q[4] = (byte)(air ? 1 : 0); data.CopyTo(q, 5); return Ask(q, 3);
        }
        /// <summary>1 while charging, then percent. The later kind has its own command for it, without a profile number.</summary>
        public override Power Battery()
        {
            turns = 2; try { var r = late ? Frame(2, 0, 0x83) : Short(2, 0x8F); int at = late ? 7 : 5; return Power.Of(r[at + 1], r[at] < 2 ? r[at] == 1 : (bool?)null); } finally { turns = 4; }
        }
        int turns = 4;
        byte[] Ask(byte[] q, int echo)
        {
            bool refused = false;
            for (int turn = 0; turn < turns; turn++)
            {
                if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
                for (int i = 0; i < 12; i++)
                {
                    Thread.Sleep(20 * MouseSession.Pace); var r = new byte[65]; if (!pipe.GetFeature(r) || r[echo] != q[echo]) continue;
                    if (r[1] == 0xA1) return r; if (r[1] == 2) throw new Exception("마우스 응답 없음"); // asleep
                    refused = r[1] > 0xA1; if (refused) break; // A0: the receiver answers for a mouse that does not
                }
            }
            if (refused && (!air || turns == 1)) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }; static readonly byte[] Codes = { 8, 4, 2, 1, 32, 64, 128 };
        byte[] Heights { get { return late ? new byte[] { 0x87, 1, 2 } : model.Short ? new byte[] { 7, 1, 2 } : new byte[] { 1, 2 }; } }
        int Fastest { get { int low = dev.Product & 255; return late ? 8000 : !air || low == 3 || low == 0xAA ? 1000 : low == 7 ? 4000 : 8000; } }
        byte[] table; int stage; bool mute;
        /// <summary>For settings that not every firmware has: asked once, null when there is no answer. After one silence the others are not asked, so a mouse that dozes off holds nothing up.</summary>
        byte[] Maybe(Func<byte[]> ask) { if (mute) return null; turns = 1; try { return ask(); } catch (Refused) { return null; } catch { mute = true; return null; } finally { turns = 4; } }
        /// <summary>Sleep time in seconds, high byte first; the older kind has no profile number in front of it. Never sleeping is not offered, since the maker's own code for setting it is not known.</summary>
        void Extras()
        {
            mute = false; var s = Maybe(() => late ? Frame(3, 0, 0x87, 1) : Frame(3, 0, 0x87, 0)); int at = late ? 8 : 7;
            if (s != null) Offer("sleep", s[at] << 8 | s[at + 1], Extra.Range(30, 600, 30), v => { byte high = (byte)(v >> 8), low = (byte)v; if (late) Frame(3, 0, 7, 1, high, low); else Frame(3, 0, 7, high, low); });
            Flag("motion", 9, 0x11); Flag("snap", 4, 7);
        }
        void Flag(string key, byte frame, byte brief) { var r = Maybe(() => late ? Frame(2, 1, frame | 0x80, 1) : Short(1, brief | 0x80)); if (r != null) Offer(key, r[late ? 8 : 5], Extra.OffOn, v => { if (late) Frame(2, 1, frame, 1, (byte)v); else Short(1, brief, (byte)v); }); }
        protected override MouseProfile Values()
        {
            table = Frame(10, 1, 0x81, 1, 7); int count = table[8]; stage = Frame(2, 1, 0x82, 1)[8]; if (count < 1 || count > 7 || stage < 1 || stage > count) throw new Refused();
            int at = 5 + stage * 4; X = table[at] << 8 | table[at + 1]; Y = table[at + 2] << 8 | table[at + 3]; if (X < 50 || X > 32000 || Y < 50 || Y > 32000) throw new Refused();
            byte code = late ? Frame(2, 1, 0x80, 1)[8] : Short(2, 0x82)[5], high = late ? Frame(2, 1, 0x88, 1)[8] : Short(1, 0x86)[5]; if (late && code == 16 || !late && !air && code == 64) code = 1; // both are the maker's own readings of 1000 Hz
            int hz = Array.IndexOf(Codes, code), h = Array.IndexOf(Heights, high); if (hz < 0) throw new Refused(); hz = Rates[hz];
            Describe("gwolves-" + dev.Product.ToString("x4"), model.Safe, Steps(50, late ? 30000 : 26000, 50), Rates.Where(r => r <= Fastest).ToArray(), hz, h < 0 ? null : model.Short ? new[] { "0.7 mm", "1 mm", "2 mm" } : new[] { "1 mm", "2 mm" }); Extras(); return new MouseProfile { DPI = X, Polling = hz, LOD = Math.Max(h, 0) };
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var d = new byte[2 + table[8] * 4]; d[0] = 1; Array.Copy(table, 8, d, 1, d.Length - 1); int at = stage * 4 - 2; d[at] = d[at + 2] = (byte)(w.DPI >> 8); d[at + 1] = d[at + 3] = (byte)w.DPI; Frame(30, 1, 1, d); }
            if (w.Polling != now.Polling) { byte c = Codes[Array.IndexOf(Rates, w.Polling)]; if (late) Frame(2, 1, 0, 1, c); else Short(2, 2, c); Thread.Sleep(200 * MouseSession.Pace); }
            if (Info.Lods != null && w.LOD != now.LOD) { byte c = Heights[w.LOD]; if (late) Frame(2, 1, 8, 1, c); else Short(1, 6, c); }
        }
    }

    /// <summary>Simulated G-Wolves mice of all three kinds. Log holds requests without the report number.</summary>
    public class SimGWolves : IFake
    {
        public int Pid = 0x5618, Number = 5, Dpi = 800, DpiY = 800, Rate = 1, Lod = 1, Stage = 1, Cell = 82, Plug = 0, Sleep = 60, Motion = 1, Snap = 0, Hush = -1; /* Hush: a command that gets no answer */ public bool On = true, Deaf; public int[] Others = { 400, 0, 3200 }; public byte[] Memory = new byte[256]; public List<string> Log = new List<string>();
        public int Kind { get { return GWolvesTable.Of(new Device { Vendor = 0x33E4, Product = Pid }).Kind; } }
        public SimGWolves(int product) : this() { Pid = product; }
        public SimGWolves() { for (int i = 0; i < 256; i++) Memory[i] = (byte)(i * 3); Pair(0, 1); Pair(2, 3); Pair(4, 1); Pair(10, 1); Pair(0xAB, 1); Pair(0xAF, 0); Pair(0xB1, 0); Pair(0xEF, 9); Pair(0xF1, 0x83); Pair(0xF5, 11); Pair(0xF7, 4); new byte[] { 7, 7, 0, 0x47, 15, 15, 0, 0x37, 63, 63, 0, 0xD7 }.CopyTo(Memory, 12); } // stages 400, 800, 3200
        public void Pair(int at, int v) { Memory[at] = (byte)v; Memory[at + 1] = (byte)(0x55 - v); }
        public Device Device { get { return Kind == 0 ? new Device { Path = "sim-gwolves", Name = "G-Wolves", Vendor = 0x33E4, Product = Pid, Page = 0xFF02, Usage = 2, Input = 17, Output = 17 } : new Device { Path = "sim-gwolves", Name = "G-Wolves", Vendor = 0x33E4, Product = Pid, Page = 0xFFFF, Usage = 0, Feature = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimGWolves s; readonly Queue<byte[]> q = new Queue<byte[]>(); byte[] last; int late; public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1)); if (!s.On || m.Length != 17 || m[0] != 8 || (m.Sum(x => x) & 255) != 0x55) return; var r = (byte[])m.Clone(); var note = new byte[17]; note[0] = 8; note[1] = 10; q.Enqueue(note); int at = m[3] << 8 | m[4];
                if (m[1] == 1) r[11] = (byte)s.Number; else if (m[1] == 4) { r[6] = (byte)s.Cell; r[7] = (byte)s.Plug; r[8] = 0x0F; r[9] = 0xA3; } else if (m[1] == 8) Array.Copy(s.Memory, at, r, 6, m[5]); else if (m[1] == 7) { if (!s.Deaf) Array.Copy(m, 6, s.Memory, at, m[5]); } else return; r[16] = 0; r[16] = (byte)(0x55 - r.Sum(x => x)); q.Enqueue(r);
            }
            public bool GetFeature(byte[] b) { if (last == null) return false; if (late-- > 0) return true; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 20)); if (m.Length != 65) return false; var r = (byte[])m.Clone(); last = r; late = 1; r[1] = (byte)(s.On ? 0xA1 : 0xA0); if (!s.On) return true; bool frame = m[2] == 0; int c = frame ? m[6] : m[3], v = frame ? 8 : 5; bool two = s.Kind == 2; if (c == s.Hush) { last = new byte[65]; return true; }
                if (frame && m[3] == 2 && m[4] == 3 && m[5] == 0 && (c == 0x87 || c == 7)) { int p = two ? 8 : 7; if (two && m[7] != 1) r[1] = 0xA2; else if (c == 7) { if (!s.Deaf) s.Sleep = m[p] << 8 | m[p + 1]; } else { r[p] = (byte)(s.Sleep >> 8); r[p + 1] = (byte)s.Sleep; } return true; }
                if (two && frame && m[3] == 2 && m[4] == 2 && m[5] == 0 && c == 0x83 || !two && !frame && m[2] == 2 && c == 0x8F && m[4] == (GWolvesTable.Air(s.Device) ? 1 : 0)) { r[two ? 7 : 5] = (byte)s.Plug; r[two ? 8 : 6] = (byte)s.Cell; return true; }
                if (!frame && (two || m[4] != (GWolvesTable.Air(s.Device) ? 1 : 0)) || frame && (m[3] != 2 || m[5] != 1 || m[7] != 1)) { r[1] = 0xA2; return true; }
                if (frame && c == 0x81) { r[8] = 3; for (int i = 0; i < 3; i++) { int x = i == s.Stage ? s.Dpi : s.Others[i], y = i == s.Stage ? s.DpiY : x; r[9 + i * 4] = (byte)(x >> 8); r[10 + i * 4] = (byte)x; r[11 + i * 4] = (byte)(y >> 8); r[12 + i * 4] = (byte)y; } }
                else if (frame && c == 0x82) r[8] = (byte)(s.Stage + 1); else if (frame && c == 1) { if (!s.Deaf && m[8] == 3) for (int i = 0; i < 3; i++) { int x = m[9 + i * 4] << 8 | m[10 + i * 4]; if (i == s.Stage) { s.Dpi = x; s.DpiY = m[11 + i * 4] << 8 | m[12 + i * 4]; } else s.Others[i] = x; } }
                else if (c == (two ? 0x80 : 0x82)) r[v] = (byte)s.Rate; else if (c == (two ? 0x88 : 0x86)) r[v] = (byte)s.Lod; else if (c == (two ? 0 : 2)) s.Rate = m[v]; else if (c == (two ? 8 : 6)) s.Lod = m[v]; else if (c == (two ? 0x89 : 0x91)) r[v] = (byte)s.Motion; else if (c == (two ? 0x84 : 0x87)) r[v] = (byte)s.Snap; else if (c == (two ? 9 : 0x11)) s.Motion = m[v]; else if (c == (two ? 4 : 7)) s.Snap = m[v]; else r[1] = 0xA2; return true;
            }
        }
    }
}
