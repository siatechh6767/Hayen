using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Vaxee wireless mice, by cable or receiver. One feature report each way, and the mouse says which model it is.</summary>
    public static class VaxeeMakers
    {
        static readonly int[] Receivers = { 0x0005, 0x1001, 0x1002, 0x2001, 0x2002 }, Mice = { 0x1003, 0x1004, 0x1005, 0x1006, 0x1007, 0x1008, 0x1009, 0x1010, 0x1011, 0x1012, 0x1013, 0x1014, 0x1015 };
        public static bool Air(Device d) { return Receivers.Contains(d.Product); }
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x3057 && (Receivers.Contains(d.Product) || Mice.Contains(d.Product)) && d.Page == 0xFF05 && d.Usage == 1 && d.Feature == 64, Air = Air, Open = (b, d) => new VaxeeMouse(b, d) } };
    }

    public class VaxeeMouse : MakerMouse
    {
        const byte Stage = 2, Dpi = 4, Click = 5, Rate = 7, Tracking = 8, Height = 9, Model = 10, Cell = 11, Plug = 16;
        static readonly Dictionary<int, string> Names = new Dictionary<int, string> { { 0x1003, "XE Wireless" }, { 0x1004, "NP-01S Wireless" }, { 0x1005, "AX Wireless" }, { 0x1006, "NP-01 Wireless" }, { 0x1007, "XE-S Wireless" }, { 0x1008, "XE-S-L Wireless" }, { 0x1009, "x Ninjutso Sora" }, { 0x1010, "E1 Wireless" }, { 0x1011, "NP-01S V2 Wireless" }, { 0x1012, "XE V2 Wireless" }, { 0x1013, "NP-01S Ergo Wireless" }, { 0x1014, "NP-01S V3 Wireless" }, { 0x1015, "NP-01 Ergo Wireless" } };
        int model, stage, tries = 3;
        public VaxeeMouse(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { string s; return Names.TryGetValue(model, out s) ? "VAXEE " + s : "VAXEE"; } } protected override string Url { get { return "https://vaxee.co/"; } }
        /// <summary>Report 14: A5, command, 1 to read or 2 to change, length, data.</summary>
        void Send(byte command, bool write, int len, byte[] data) { var q = new byte[64]; q[0] = 14; q[1] = 0xA5; q[2] = command; q[3] = (byte)(write ? 2 : 1); q[4] = (byte)len; data.CopyTo(q, 5); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep(100 * MouseSession.Pace); }
        byte[] Get(byte command, int len, params byte[] data)
        {
            // the receiver may still hold the answer to an earlier request
            for (int i = 0; i < tries; i++) { Send(command, false, len, data); var r = new byte[64]; r[0] = 14; if (pipe.GetFeature(r) && r[1] == 0xA5 && r[2] == command && r[3] == 1 && r[4] >= len && r[4] <= 59 && data.SequenceEqual(r.Skip(5).Take(data.Length))) return r.Skip(5).Take(r[4]).ToArray(); Thread.Sleep(150 * MouseSession.Pace); }
            throw new Exception("마우스 응답 없음");
        }
        void Put(byte command, params byte[] data) { if (command != Stage && command != Dpi && command != Rate && command != Height && command != Click && command != Tracking) throw new Exception("Command not allowed"); Send(command, true, data.Length, data); pipe.GetFeature(new byte[] { 14 }.Concat(new byte[63]).ToArray()); } // takes the acknowledgement away; not every firmware sends one
        /// <summary>The level comes in steps of 5 %, and charging is a question of its own.</summary>
        public override Power Battery()
        {
            try { tries = 2; int n = Get(Cell, 1)[0]; bool? on = null; tries = 1; try { byte c = Get(Plug, 1)[0]; if (c < 2) on = c == 1; } catch { } return Power.Of(n * 5, on); } finally { tries = 3; }
        }
        static readonly int[] Rates = { 500, 1000, 2000, 4000, 8000 };
        static readonly int[] Delays = { 2, 3, 4, 8, 0 }; int perf, motion;
        /// <summary>Performance mode and Motion Sync travel together: as two bytes on the newest ones, elsewhere as one number from 1 to 4.</summary>
        bool Pair { get { return dev.Product == 0x2002 || dev.Product == 0x1014 || dev.Product == 0x1015; } }
        void Track() { perf = motion = -1; var a = Get(Tracking, Pair ? 2 : 1); if (Pair) { if (a[0] < 2 && a[1] < 2) { perf = a[0]; motion = a[1]; } } else if (a[0] > 0 && a[0] < 5) { perf = a[0] & 1; motion = a[0] > 2 ? 1 : 0; } }
        void PutTrack() { if (Pair) Put(Tracking, (byte)perf, (byte)motion); else Put(Tracking, (byte)(2 - perf + 2 * motion)); }
        /// <summary>Above 1000 Hz needs a fast receiver and the performance mode.</summary>
        bool Fast() { perf = motion = -1; if (!new[] { 0x1002, 0x2001, 0x2002 }.Contains(dev.Product)) return false; Track(); return perf == 1; }
        protected override MouseProfile Values()
        {
            var m = Get(Model, 2); model = m[0] | m[1] << 8; if (!Names.ContainsKey(model)) throw new Refused(); stage = Get(Stage, 1)[0]; if (stage < 1 || stage > 4) throw new Refused();
            var d = Get(Dpi, 3, (byte)stage); X = Y = d[1] | d[2] << 8; int hz = Get(Rate, 1)[0], h = Get(Height, 1)[0]; if (X < 50 || X > 45000 || hz < 1 || hz > 5) throw new Refused(); hz = Rates[hz - 1]; bool known = h == 1 || h == 2;
            Describe("vaxee-" + dev.Product.ToString("x4") + "-" + model.ToString("x4"), false, Steps(100, 26000, 50), Rates.Take(Fast() ? 4 : 2).ToArray(), hz, known ? new[] { "Low", "High" } : null); More(); return new MouseProfile { DPI = X, Polling = hz, LOD = known ? h - 1 : 0 };
        }
        /// <summary>On the cable the performance mode is always on, so there it is no choice.</summary>
        void More()
        {
            int ms = -1; try { tries = 1; try { int i = Get(Click, 1)[0]; if (i > 0 && i < 6) ms = Delays[i - 1]; } catch { } try { if (perf < 0) Track(); } catch { } } finally { tries = 3; }
            if (VaxeeMakers.Air(dev)) Offer("mode", perf, Extra.OffOn, v => { perf = v; PutTrack(); }, new[] { "Standard", "Performance" }); if (perf >= 0) Offer("motion", motion, Extra.OffOn, v => { motion = v; PutTrack(); }); Offer("debounce", ms, new[] { 0, 2, 3, 4, 8 }, v => Put(Click, (byte)(Array.IndexOf(Delays, v) + 1)));
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.Polling > 1000 && w.Ask("mode", 1) == 0 && (w.Polling != now.Polling || now.Ask("mode", 1) != 0)) throw new Exception("프로필 값이 올바르지 않습니다."); // the standard mode ends at 1000 Hz
            if (w.DPI != now.DPI) { Put(Dpi, (byte)stage, (byte)w.DPI, (byte)(w.DPI >> 8)); Put(Stage, (byte)stage); } // the sensor takes the new value when its stage is chosen again
            if (w.Polling != now.Polling) Put(Rate, (byte)(Array.IndexOf(Rates, w.Polling) + 1)); if (Info.Lods != null && w.LOD != now.LOD) Put(Height, (byte)(w.LOD + 1));
        }
    }

    /// <summary>A simulated Vaxee mouse. Log holds requests with the report number.</summary>
    public class SimVaxee : IFake
    {
        public int Pid = 0x1003, Model = 0x1003, Stage = 2, Rate = 2, Lod = 1, Mode = 3, Click = 3, Cell = 16, Plug; bool Pair { get { return Pid == 0x2002 || Pid == 0x1014 || Pid == 0x1015; } } public int[] Dpis = { 400, 800, 1600, 3200 }; public int Live = 800; public bool On = true, Deaf; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-vaxee", Name = "VAXEE", Vendor = 0x3057, Product = Pid, Page = 0xFF05, Usage = 1, Feature = 64, FeatureIds = new[] { 14 } }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimVaxee s; byte[] last = new byte[64]; bool stale = true; public void Dispose() { } public void Write(byte[] m) { throw new Exception(); } public byte[] Read(int n) { throw new Exception(); } public byte[] Read(int n, int ms) { throw new Exception(); }
            public bool GetFeature(byte[] b) { last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, 9)); if (m.Length != 64 || m[0] != 14 || m[1] != 0xA5) return false; if (!s.On) return true; if (stale) { stale = false; last = new byte[64]; last[0] = 14; last[1] = 0xA5; last[2] = 11; last[3] = 1; last[4] = 1; return true; } // the first answer belongs to someone else
                var r = (byte[])m.Clone(); last = r; int c = m[2]; if (m[3] == 2) { r[3] = 3; r[4] = r[5] = 1; if (s.Deaf) return true; if (c == 4) s.Dpis[m[5] - 1] = m[6] | m[7] << 8; else if (c == 2) { s.Stage = m[5]; s.Live = s.Dpis[s.Stage - 1]; } else if (c == 7) s.Rate = m[5]; else if (c == 9) s.Lod = m[5]; else if (c == 5) s.Click = m[5]; else if (c == 8) s.Mode = s.Pair ? 2 - m[5] + 2 * m[6] : m[5]; return true; }
                if (c == 10) { r[5] = (byte)s.Model; r[6] = (byte)(s.Model >> 8); } else if (c == 2) r[5] = (byte)s.Stage; else if (c == 4) { r[6] = (byte)s.Dpis[m[5] - 1]; r[7] = (byte)(s.Dpis[m[5] - 1] >> 8); } else if (c == 7) r[5] = (byte)s.Rate; else if (c == 9) r[5] = (byte)s.Lod; else if (c == 5) r[5] = (byte)s.Click; else if (c == 8) { if (s.Pair) { r[5] = (byte)(s.Mode & 1); r[6] = (byte)(s.Mode > 2 ? 1 : 0); } else r[5] = (byte)s.Mode; } else if (c == 11) r[5] = (byte)s.Cell; else if (c == 16 && s.Plug >= 0) r[5] = (byte)s.Plug; else r[3] = 0; return true;
            }
        }
    }
}
