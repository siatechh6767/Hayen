using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Finalmouse UltralightX through its receiver. Asking for the state brings a burst of short messages, one per setting.
    /// Left out: Starlight X, whose report numbers nobody has confirmed.
    /// </summary>
    public static class FinalmouseMakers
    {
        public static readonly Maker[] List =
        {
            // the receiver sends several kinds of input report, so their length is only checked for being long enough
            new Maker { Owns = d => d.Vendor == 0x361D && d.Product == 0x0100 && d.Page == 0xFF00 && d.Usage == 1 && d.Output == 64 && d.Input >= 16, Air = d => true, Open = (b, d) => new FinalmouseUlx(b, d) },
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
