using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Incott Ghero, G23, G24, Zero 29 and Zero 39 over feature report 9. The mouse keeps one reply until it is replaced, so a reply counts only when it names the question.
    /// On the cable two interfaces look the same and one of them never answers; the app tries both.
    /// </summary>
    public static class IncottMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x093A && (d.Product == 0x522C || d.Product == 0x622C) && d.Page == 0xFF05 && d.Feature >= 9, Air = d => d.Product == 0x522C, Open = (b, d) => new IncottMouse(b, d) } };
    }

    public class IncottMouse : MakerMouse
    {
        public static int Pace = 50; // milliseconds; tests lower it
        public IncottMouse(IBus bus, Device d) : base(bus, d, false) { }
        string name = "Incott"; protected override string Name { get { return name; } } protected override string Url { get { return null; } }
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }, Codes = { 3, 2, 1, 0, 6, 5, 4 };
        void Send(params byte[] c)
        {
            if (c[0] < 0x80 && c[0] != 1 && c[0] != 2 && c[0] != 4 && !(c[0] == 5 && (c[1] == 1 || c[1] == 3))) throw new Exception("Command not allowed"); // 6 and 7 change buttons and macros, 5 with 2 the rapid fire button
            var q = new byte[Math.Max(9, dev.Feature)]; q[0] = 9; c.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep(Pace);
        }
        byte[] Get() { var r = new byte[Math.Max(9, dev.Feature)]; return pipe.GetFeature(r) ? r : null; }
        /// <summary>axis is 1 for sideways and 2 for up and down; 0 when the question is not about an axis. echo: the reply repeats the second byte too.</summary>
        byte[] Ask(byte command, byte sub, bool echo, byte axis = 0, int looks = 10)
        {
            Get(); Send(command, sub, 0, 0, 0, 0, 0, axis);
            for (int i = 0; i < looks; i++) { var r = Get(); if (r != null && r[0] == 9 && r[1] == command && (!echo || r[2] == sub) && (axis == 0 || r[8] == axis)) return r; Thread.Sleep(Pace); }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>One of the settings the mouse can also do without; asked once, -1 without an answer.</summary>
        int Maybe(byte command, byte sub) { try { var r = Ask(command, sub, true, 0, 3); return command == 0x85 && sub == 3 ? r[3] | r[4] << 8 : r[3]; } catch (Exception) { return -1; } }
        static readonly int[] Rests = new[] { 10 }.Concat(Extra.Range(30, 900, 30)).ToArray();
        int Axis(byte stage, byte axis) { var r = Ask(0x82, stage, true, axis); return ((r[3] | r[4] << 8) + 1) * 50; }
        int Option(byte sub, int most) { int v = Ask(0x84, sub, true)[3]; if (v > most) throw new Refused(); return v; }
        byte stage; int[] heights;
        static string Model(int code) { switch (code) { case 1: return "Ghero"; case 2: return "G23"; case 3: return "G24"; case 6: return "Zero 29"; case 8: case 0x0E: return "G23V2"; case 9: return "Zero 39"; } return null; }
        protected override MouseProfile Values()
        {
            var id = Ask(0x8F, 0, false); string m = Model(id[3]); if (id[2] != 1 || m == null) throw new Refused(); bool pro = id[5] == 0xF1 || id[6] == 0xF1; name = "Incott " + m + (pro ? " Pro" : ""); int most = pro ? 45000 : 32000;
            var s = Ask(0x83, 0, false); if (s[2] < 1 || s[2] > 6 || s[3] >= s[2]) throw new Refused(); stage = s[3]; X = Axis(stage, 1); Y = Axis(stage, 2); if (X > most || Y > most) throw new Refused();
            var p = new MouseProfile { DPI = X }; int r = Array.IndexOf(Codes, (int)Ask(0x81, 0, false)[2]); if (r < 0) throw new Refused(); p.Polling = Rates[r];
            heights = pro ? new[] { 2, 0, 1 } : new[] { 0, 1 }; int h = Array.IndexOf(heights, Option(1, 2)); if (h < 0) throw new Refused(); p.LOD = h; p.Hyper = Option(2, 1) == 1; p.Snap = Option(3, 1) == 1; p.Motion = Option(4, 1) == 1;
            Describe("incott-" + dev.Product.ToString("x4") + "-" + id[3].ToString("x2") + (pro ? "p" : ""), pro && id[3] == 0x0E, Steps(50, most, 50), Rates.Where(v => v <= (dev.Product == 0x522C ? 8000 : 1000)).ToArray(), p.Polling, pro ? new[] { "0.7 mm", "1 mm", "2 mm" } : new[] { "1 mm", "2 mm" }, Three); // changes were confirmed on the G23V2 Pro
            Offer("mode", Maybe(0x84, 5), new[] { 0, 1, 2 }, v => Send(4, 5, (byte)v), new[] { "Low Power", "Corded", "High Performance" }); Offer("debounce", Maybe(0x85, 1), Extra.Range(0, 30), v => Send(5, 1, (byte)v)); Offer("sleep", Maybe(0x85, 3), Rests, v => Send(5, 3, (byte)v, (byte)(v >> 8))); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { int v = w.DPI / 50 - 1; Send(2, stage, (byte)v, (byte)(v >> 8), 0, 0, 0, 0); } // last byte 0: both axes
            if (w.Polling != now.Polling) { Send(1, (byte)Codes[Array.IndexOf(Rates, w.Polling)]); Thread.Sleep(3 * Pace); }
            if (w.LOD != now.LOD) Send(4, 1, (byte)heights[w.LOD]); if (w.Hyper != now.Hyper) Send(4, 2, (byte)(w.Hyper ? 1 : 0)); if (w.Snap != now.Snap) Send(4, 3, (byte)(w.Snap ? 1 : 0)); if (w.Motion != now.Motion) Send(4, 4, (byte)(w.Motion ? 1 : 0));
        }
    }

    /// <summary>Simulated Incott. The first read after a question still gives the reply before it.</summary>
    public class SimIncott : IFake
    {
        public int Pid = 0x522C, Code = 0x0E, Sensor = 0xF1, Count = 4, Stage = 1, Rate = 0; public bool On = true, Deaf; public List<string> Log = new List<string>(); public int[] Xs = { 7, 15, 31, 47, 63, 127 }, Ys = { 7, 15, 31, 47, 63, 127 }; public byte[] Opt = { 0, 0, 0, 0, 1 }; public int Mode = 1, Bounce = 4, Rest = 300; public bool Plain;
        public Device Device { get { return new Device { Path = "sim-incott", Name = "incott 8K wireless mouse", Vendor = 0x093A, Product = Pid, Page = 0xFF05, Usage = 1, Feature = 64 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimIncott s; byte[] last = new byte[64], next; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (b.Length < 64) return false; last.CopyTo(b, 0); if (next != null) { last = next; next = null; } return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 8)); if (m.Length != 64 || m[0] != 9) return false; if (!s.On) return true; var r = new byte[64]; r[0] = 9; r[1] = m[1]; r[2] = m[2]; int c = m[1], k = m[2];
                if (c == 0x8F) { r[2] = 1; r[3] = (byte)s.Code; r[6] = (byte)s.Sensor; } else if (c == 0x83) { r[2] = (byte)s.Count; r[3] = (byte)s.Stage; } else if (c == 0x81) r[2] = (byte)s.Rate;
                else if (c == 0x82 && k < 6) { int v = (m[8] == 2 ? s.Ys : s.Xs)[k]; r[3] = (byte)v; r[4] = (byte)(v >> 8); r[8] = m[8]; } else if (c == 0x84 && k < 5) r[3] = s.Opt[k]; else if (c == 0x84 && k == 5 && !s.Plain) r[3] = (byte)s.Mode; else if (c == 0x85) { if (s.Plain) return true; if (k == 1) r[3] = (byte)s.Bounce; else if (k == 3) { r[3] = (byte)s.Rest; r[4] = (byte)(s.Rest >> 8); } else return true; }
                else { if (s.Deaf) return true; if (c == 2) { int v = m[3] | m[4] << 8; if (m[8] != 2) s.Xs[k] = v; if (m[8] != 1) s.Ys[k] = v; } else if (c == 1) s.Rate = k; else if (c == 4 && k == 5) s.Mode = m[3]; else if (c == 4) s.Opt[k] = m[3]; else if (c == 5 && k == 1) s.Bounce = m[3]; else if (c == 5 && k == 3) s.Rest = m[3] | m[4] << 8; return true; }
                next = r; return true;
            }
        }
    }
}
