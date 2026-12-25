using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Finalmouse UltralightX through its receiver. Asking for the state brings a burst of short messages, one per setting.
    /// Starlight X speaks alike with other report numbers. Nobody has confirmed those on the mouse, so only proper replies on them count.
    /// </summary>
    public static class FinalmouseMakers
    {
        public static readonly Maker[] List =
        {
            // the receiver sends several kinds of input report, so their length is only checked for being long enough
            new Maker { Owns = d => d.Vendor == 0x361D && d.Product == 0x0100 && d.Page == 0xFF00 && d.Usage == 1 && d.Output == 64 && d.Input >= 16, Air = d => true, Open = (b, d) => new FinalmouseUlx(b, d) },
            // receivers and the mouse on its cable; the usage is not published
            new Maker { Owns = d => d.Vendor == 0x361D && (d.Product == 0x0300 || d.Product == 0x0301 || d.Product == 0x0310 || d.Product == 0x0311) && d.Page == 0xFF00 && d.Output == 64 && d.Input >= 16, Air = d => d.Product < 0x0310, Open = (b, d) => new FinalmouseSlx(b, d) },
        };
    }

    public class FinalmouseUlx : MakerMouse
    {
        const byte Dpi = 16, Rate = 17, Height = 21, Everything = 96;
        public FinalmouseUlx(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Finalmouse UltralightX"; } } protected override string Url { get { return "https://xpanel.finalmouse.com/"; } }
        /// <summary>Report 4: length of the rest, command with the top bit set, length of the data, data. Without data it is a question.</summary>
        void Send(byte command, params byte[] data)
        {
            if (!(data.Length == 0 && (command == Height || command == Everything) || data.Length == 2 && (command == Dpi || command == Rate) || data.Length == 1 && command == Height)) throw new Exception("Command not allowed");
            var q = new byte[64]; q[0] = 4; q[1] = (byte)(2 + data.Length); q[2] = (byte)(0x80 | command); q[3] = (byte)data.Length; data.CopyTo(q, 4); pipe.Write(q);
        }
        // the maker's own curve for this mouse; far above its end the number is no battery voltage
        static readonly double[] Volts = { 3, 3.62, 3.66, 3.74, 3.88, 4.17, 4.38 }, Levels = { 0.2, 5, 10, 25, 50, 75, 100 };
        static int Level(int mv)
        {
            double v = mv / 1000.0; if (v <= 3 || v > 4.5) return -1; if (v >= 4.38) return 100; int i = 0; while (v > Volts[i + 1]) i++;
            return (int)Math.Round(Levels[i] + (Levels[i + 1] - Levels[i]) * (v - Volts[i]) / (Volts[i + 1] - Volts[i]), MidpointRounding.AwayFromZero);
        }
        int cell; bool? plug;
        /// <summary>The level comes in the same burst as the settings, as a voltage and from some firmware also as a percentage.</summary>
        public override Power Battery() { return Power.Of(cell, plug); }
        static readonly int[] Rates = { 500, 1000, 2000, 4000, 8000 };
        protected override MouseProfile Values()
        {
            for (int i = 0; i < 64; i++) try { pipe.Read(dev.Input, 1); } catch { break; } // messages from before the question may be out of date
            Send(Height); Send(Everything); int dpi = -1, hz = -1, high = -1, mv = -1, soc = -1; cell = -1; plug = null; var start = DateTime.UtcNow;
            while (true)
            {
                // the burst has no end mark: once both values are in, a short silence ends it
                int spent = (int)(DateTime.UtcNow - start).TotalMilliseconds, left = dpi >= 0 && hz >= 0 ? Math.Min(75, 1500 - spent) : 1000 - spent; if (left <= 0) break; byte[] r; try { r = pipe.Read(dev.Input, left); } catch { break; }
                int n = r[3]; if (r[0] != 5 || n + 2 > r[1] || n + 4 > r.Length) continue;
                if (r[2] == 3 && n >= 2) dpi = r[4] | r[5] << 8; else if (r[2] == 4 && n >= 2) hz = r[4] | r[5] << 8; else if (r[2] == Height && n >= 1) high = r[4];
                else if (r[2] == 5 && n >= 2) mv = r[4] | r[5] << 8; else if (r[2] == 38 && n >= 3) soc = r[4]; else if (r[2] == 37 && n >= 1) plug = r[4] < 2 ? r[4] == 1 : (bool?)null;
            }
            cell = soc >= 0 ? soc : Level(mv);
            if (dpi < 0 || hz < 0) throw new Exception("마우스 응답 없음"); if (dpi < 50 || dpi > 26000 || !Rates.Contains(hz)) throw new Refused();
            X = Y = dpi; bool known = high == 1 || high == 2; Describe("finalmouse-ulx", false, Steps(50, 26000, 50), Rates, hz, known ? new[] { "1 mm", "2 mm" } : null); return new MouseProfile { DPI = dpi, Polling = hz, LOD = known ? high - 1 : 0 };
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) Send(Dpi, (byte)w.DPI, (byte)(w.DPI >> 8)); if (w.Polling != now.Polling) Send(Rate, (byte)w.Polling, (byte)(w.Polling >> 8)); if (Info.Lods != null && w.LOD != now.LOD) Send(Height, (byte)(w.LOD + 1));
            Thread.Sleep(200 * MouseSession.Pace); // changes are not acknowledged
        }
    }

    /// <summary>Starlight X: its polling rate is fixed, and each main button can work as a switch or by a magnet (TMR) with an adjustable depth. Calibration, pairing and profiles are never touched.</summary>
    public class FinalmouseSlx : MakerMouse
    {
        const byte Dpi = 16, Rate = 17, Height = 25, Mode = 31, Link = 36, Plug = 37, Charge = 38, Depth = 53, Everything = 96;
        public FinalmouseSlx(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Finalmouse Starlight X"; } } protected override string Url { get { return "https://xpanel.finalmouse.com/"; } }
        static int U16(byte[] b, int o) { return b[o] | b[o + 1] << 8; }
        /// <summary>Which data a command may carry. Both switches always go together, right one first.</summary>
        static bool Fine(byte command, byte[] v)
        {
            if (command == Mode) return (v.Length == 2 || v.Length == 4 || v.Length == 6) && v.Select((x, i) => x <= (i == 2 || i == 3 ? 2 : 1)).All(x => x);
            if (command == Depth) return (v.Length == 8 || v.Length == 12) && new[] { 0, 2 }.All(i => U16(v, i) >= 1 && U16(v, i) <= 40) && new[] { 4, 6 }.All(i => U16(v, i) >= 150 && U16(v, i) <= 250);
            return command == Dpi && v.Length == 2 || command == Height && v.Length == 1 && Raw.Contains(v[0]);
        }
        /// <summary>Report 1, laid out like that of the UltralightX. Without data it is a question.</summary>
        void Send(byte command, params byte[] data)
        {
            if (!(data.Length == 0 ? command == Height || command == Mode || command == Depth || command == Everything : Fine(command, data))) throw new Exception("Command not allowed");
            var q = new byte[64]; q[0] = 1; q[1] = (byte)(2 + data.Length); q[2] = (byte)(0x80 | command); q[3] = (byte)data.Length; data.CopyTo(q, 4); pipe.Write(q); if (data.Length > 0) Thread.Sleep(200 * MouseSession.Pace); // changes are not acknowledged
        }
        // the four heights offered: 1 and 2 mm have numbers of their own, the others are tenths of a millimetre
        static readonly byte[] Raw = { 7, 2, 15, 3 }; static readonly string[] Heights = { "0.7 mm", "1 mm", "1.5 mm", "2 mm" };
        static int High(int raw) { return raw == 1 ? 0 : raw == 10 ? 1 : raw == 20 ? 3 : Array.IndexOf(Raw, (byte)raw); }
        int cell; bool? plug; byte[] mode, depth;
        /// <summary>Only the mouse's own percentage: the voltage curve is that of the UltralightX.</summary>
        public override Power Battery() { return Power.Of(cell, plug); }
        protected override MouseProfile Values()
        {
            for (int i = 0; i < 64; i++) try { pipe.Read(dev.Input, 1); } catch { break; } // messages from before the question may be out of date
            Send(Mode); Send(Depth); Send(Height); Send(Everything); var got = new Dictionary<byte, byte[]>(); var start = DateTime.UtcNow;
            while (true)
            {
                int spent = (int)(DateTime.UtcNow - start).TotalMilliseconds, left = Math.Min(1000 - spent, !got.ContainsKey(Dpi) ? 1000 : new[] { Rate, Mode, Depth, Height }.All(got.ContainsKey) ? 75 : 250); if (left <= 0) break; byte[] r; try { r = pipe.Read(dev.Input, left); } catch { break; }
                if (r[0] == 2 && r[3] > 0 && r[3] + 2 == r[1] && r[3] + 4 <= r.Length) got[r[2]] = r.Skip(4).Take(r[3]).ToArray();
            }
            Func<byte, int, byte[]> take = (c, n) => { byte[] v; return got.TryGetValue(c, out v) && v.Length >= n ? v : null; }; byte[] a = take(Dpi, 2), hz = take(Rate, 2), h = take(Height, 1), on = take(Link, 1), p = take(Plug, 1), soc = take(Charge, 3);
            if (a == null || on != null && on[0] == 0) throw new Exception("마우스 응답 없음"); X = Y = U16(a, 0); if (X < 50 || X > 26000) throw new Refused();
            cell = soc == null ? -1 : soc[0]; plug = p == null || p[0] > 1 ? (bool?)null : p[0] == 1; int rate = hz == null ? 0 : U16(hz, 0), high = h == null ? -1 : High(h[0]); if (!new[] { 500, 1000, 2000, 4000, 8000 }.Contains(rate)) rate = 0;
            Describe("finalmouse-slx", false, Steps(50, 26000, 50), new int[0], rate, high < 0 ? null : Heights);
            // a block that is not understood as a whole could not be sent back whole, so nothing of it is offered
            mode = take(Mode, 2); if (mode != null && Fine(Mode, mode)) foreach (int at in new[] { 1, 0 }) { int i = at; Offer(i == 1 ? "clickL" : "clickR", mode[i], Extra.OffOn, v => { mode[i] = (byte)v; Send(Mode, mode); }, new[] { "Mechanical", "TMR" }); }
            depth = take(Depth, 8); if (depth != null && Fine(Depth, depth)) foreach (int at in new[] { 1, 0 }) { string side = at == 1 ? "L" : "R"; Two("actmm" + side, at * 2, Extra.Range(1, 40)); Two("rtum" + side, 4 + at * 2, Extra.Range(150, 250, 10)); }
            return new MouseProfile { DPI = X, Polling = rate, LOD = Math.Max(0, high) };
        }
        void Two(string key, int at, int[] values) { Offer(key, U16(depth, at), values, v => { depth[at] = (byte)v; depth[at + 1] = (byte)(v >> 8); Send(Depth, depth); }); }
        protected override void Write(MouseProfile w, MouseProfile now) { if (w.DPI != now.DPI) Send(Dpi, (byte)w.DPI, (byte)(w.DPI >> 8)); if (Info.Lods != null && w.LOD != now.LOD) Send(Height, Raw[w.LOD]); }
    }

    /// <summary>A simulated Starlight X, by receiver or cable. Click and Tmr are the two blocks as they travel, right button first.</summary>
    public class SimStarlight : IFake
    {
        public int Pid = 0x0300, Dpi = 800, Rate = 8000, Lod = 2, Soc = 82, Link = 1; public byte Speaks = 2; public bool On = true, Deaf; public byte[] Click = { 1, 0, 2, 1, 0, 1 }, Tmr = { 12, 0, 9, 0, 220, 0, 200, 0, 44, 1, 94, 1 }; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-starlight", Name = "Finalmouse", Vendor = 0x361D, Product = Pid, Page = 0xFF00, Usage = 1, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimStarlight s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Tell(byte command, params byte[] v) { var r = new byte[64]; r[0] = s.Speaks; r[1] = (byte)(2 + v.Length); r[2] = command; r[3] = (byte)v.Length; v.CopyTo(r, 4); q.Enqueue(r); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 16)); if (!s.On || m.Length != 64 || m[0] != 1 || m[1] != m[3] + 2 || m[2] < 0x80) return; int c = m[2] & 127, n = m[3]; var v = m.Skip(4).Take(n).ToArray();
                if (n == 0) { if (c == 31) Tell(31, s.Click); else if (c == 53) Tell(53, s.Tmr); else if (c == 25) Tell(25, (byte)s.Lod); else if (c == 96) { Tell(36, (byte)s.Link); Tell(16, (byte)s.Dpi, (byte)(s.Dpi >> 8)); Tell(17, (byte)s.Rate, (byte)(s.Rate >> 8)); Tell(37, 0); Tell(38, (byte)s.Soc, 0x10, 0x0F); } }
                else if (s.Deaf) return; else if (c == 16) s.Dpi = v[0] | v[1] << 8; else if (c == 25) s.Lod = v[0]; else if (c == 31) s.Click = v; else if (c == 53) s.Tmr = v;
            }
        }
    }

    /// <summary>A simulated UltralightX receiver. Log holds requests with the report number.</summary>
    public class SimFinalmouse : IFake
    {
        public int Dpi = 800, Rate = 1000, Lod = 1, Volt = 3856, Soc = -1, Plug = -1; public bool On = true, Deaf, NoHeight; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-finalmouse", Name = "Finalmouse", Vendor = 0x361D, Product = 0x0100, Page = 0xFF00, Usage = 1, Input = 64, Output = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimFinalmouse s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            void Tell(byte report, byte command, params byte[] v) { var r = new byte[64]; r[0] = report; r[1] = (byte)(2 + v.Length); r[2] = command; r[3] = (byte)v.Length; v.CopyTo(r, 4); q.Enqueue(r); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 8)); Tell(3, 10, 0x31, 0x2E, 0x30); if (!s.On || m.Length != 64 || m[0] != 4 || m[1] != m[3] + 2 || m[2] < 0x80) return; int c = m[2] & 127, n = m[3], v = m[4] | m[5] << 8;
                if (c == 96) { Tell(5, 13, 0xC4); Tell(5, 3, (byte)s.Dpi, (byte)(s.Dpi >> 8)); Tell(5, 5, (byte)s.Volt, (byte)(s.Volt >> 8)); if (s.Plug >= 0) Tell(5, 37, (byte)s.Plug); if (s.Soc >= 0) Tell(5, 38, (byte)s.Soc, (byte)s.Volt, (byte)(s.Volt >> 8)); Tell(5, 4, (byte)s.Rate, (byte)(s.Rate >> 8)); Tell(5, 18, 1); } else if (c == 21 && n == 0) { if (!s.NoHeight) Tell(5, 21, (byte)s.Lod); }
                else if (s.Deaf) return; else if (c == 16) s.Dpi = v; else if (c == 17) s.Rate = v; else if (c == 21) s.Lod = m[4];
            }
        }
    }
}
