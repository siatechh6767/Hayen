using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Ninjutso Sora V3 speaks like the Ten Air (Protocol.cs) but takes its DPI as it is. Sora V2 has an older protocol that sends all settings in one long report.
    /// The Ten and Ten Air themselves stay with MouseSession, so their USB numbers are not listed here.
    /// </summary>
    public static class NinjutsoMakers
    {
        public static readonly int[] V2 = { 0xAE11, 0xAE12, 0xAE13, 0xAE14, 0xAE15, 0xAE16 }, V2Air = { 0xAE1C, 0xAE8C, 0xAE8A };
        static bool Has(Device d, params int[] ids) { return ids.All(i => d.FeatureIds.Contains(i)); }
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x093A && (d.Product == 0xE010 || d.Product == 0xEB02) && d.Page >= 0xFF00 && d.Feature >= 16 && d.Feature <= 256 && Has(d, 6), Air = d => d.Product == 0xEB02, Open = (b, d) => new NinjutsoV3(b, d) },
            // the usage page is not published: the two report numbers together mark the interface
            new Maker { Owns = d => d.Vendor == 0x1915 && (V2.Contains(d.Product) || V2Air.Contains(d.Product)) && d.Feature >= 74 && Has(d, 4, 5), Air = d => V2Air.Contains(d.Product), Shared = d => d.Page == 1 && (d.Usage == 2 || d.Usage == 6), Open = (b, d) => new NinjutsoV2(b, d) },
        };
    }

    public class NinjutsoV3 : MakerMouse
    {
        const string Site = "https://ninjutso.com/pages/download"; readonly IBus bus; readonly Device gate; byte profile, stage;
        public NinjutsoV3(IBus bus, Device d) : base(bus, d, false)
        {
            this.bus = bus; gate = d.FeatureIds.Contains(3) && d.Feature >= 64 ? d : bus.List().FirstOrDefault(x => x.Vendor == d.Vendor && x.Product == d.Product && Unit(x) == Unit(d) && x.Feature >= 64 && x.FeatureIds.Contains(3)); // takes the report that pauses input
        }
        static string Unit(Device d) { return Regex.Match(d.Path, @"mi_\w\w", RegexOptions.IgnoreCase).Value.ToLowerInvariant(); }
        protected override string Name { get { return "Ninjutso Sora V3"; } } protected override string Url { get { return Site; } }
        static void Nap(int ms) { Thread.Sleep(ms * MouseSession.Pace); }
        void Send(byte command, params byte[] v)
        {
            if (!new byte[] { 0xA7, 0x13, 0x10, 0x11, 0x12, 0x1C, 4, 6, 8, 0x0E, 0x17, 3, 5, 7, 0x0D, 0x16, 0x0C, 0x0B, 0x2A, 0x29, 0x32, 0x31, 0x19, 0x18 }.Contains(command)) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; q[0] = 6; q[1] = command; q[4] = 1; q[6] = (byte)v.Length; q[7] = command == 0xA7 || command == 0x13 || command >= 0x10 && command <= 0x12 ? (byte)0 : profile; v.CopyTo(q, 8); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        byte[] Get(byte command, int tries, params byte[] v)
        {
            for (int i = 0; i < tries; i++) { Send(command, v); Nap(30 + 30 * i); var r = new byte[dev.Feature]; r[0] = 6; if (pipe.GetFeature(r) && r[1] == command) return r.Skip(8).ToArray(); }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>Some firmware does not have every switch and answers with nothing but zeros.</summary>
        int Flag(byte command) { try { int v = Get(command, 1)[0]; return v < 2 ? v : -1; } catch { return -1; } }
        void Option(string key, byte set, byte get, int[] values, string[] names, int unit = 1) { int v; try { v = Get(get, 1)[0]; } catch { return; } Offer(key, v * unit, values, n => { Send(set, (byte)(n / unit)); Nap(60); }, names); }
        static readonly int[] Rates = { 1000, 2000, 4000, 8000 };
        protected override MouseProfile Values()
        {
            if (dev.Product == 0xEB02) { var m = Get(0xA7, 4); if ((m[0] | m[1] << 8) != 0xE010) throw new Refused(); if (Get(0x13, 4)[0] != 1) throw new Exception("마우스 응답 없음"); }
            profile = Get(0x10, 4)[0]; if (profile > 3) throw new Refused(); if (profile == 0) profile = 1; stage = Get(0x1C, 4)[0]; if (stage > 3) throw new Refused();
            var d = Get(4, 4, stage); X = Y = d[0] | d[1] << 8; int hz = Get(6, 4)[0], h = Get(8, 4)[0]; if (X < 1 || X > 45000 || hz < 1 || hz > 4) throw new Refused();
            int a = Flag(0x0E), b = Flag(0x17); bool sw = a >= 0 && b >= 0; var p = new MouseProfile { DPI = X, Polling = Rates[hz - 1], LOD = h < 3 ? h : 0, Motion = sw && a == 1, Hyper = sw && b == 1 };
            Describe("ninjutso-v3", false, gate == null ? new int[0] : Steps(50, 45000, 50), Rates, p.Polling, h < 3 ? new[] { "Low", "Medium", "High" } : null, sw ? new[] { "Motion Sync", "HyperClick" } : null);
            Option("mode", 0x0B, 0x0C, new[] { 0, 1, 2 }, new[] { "High Speed", "Competitive", "Ultra" }); Option("engine", 0x31, 0x32, Extra.OffOn, new[] { "Standard", "Burst" }); Option("slam", 0x29, 0x2A, new[] { 0, 1, 2 }, Extra.Three); Option("sleep", 0x18, 0x19, Extra.Minutes(Extra.Range(1, 15)), null, 60); return p;
        }
        public override Power Battery() { int n = Get(0x12, 2)[0]; bool? on = null; try { byte c = Get(0x11, 1)[0]; if (c < 3) on = c != 0; } catch { } return Power.Of(n, on); }
        void Pause(IPipe to, bool on) { var q = new byte[gate.Feature]; q[0] = 3; q[1] = (byte)(on ? 0x1B : 0x1C); q[2] = (byte)(on ? 0x1A : 0x1B); q[5] = 1; if (!to.SetFeature(q)) throw new Exception("마우스 응답 없음"); }
        /// <summary>The mouse wants its input paused while a DPI stage is stored. Whatever happens, input is resumed.</summary>
        void Dpi(int v)
        {
            var to = gate == dev ? pipe : bus.Open(gate, false);
            try
            {
                Exception failed = null; try { Pause(to, true); Nap(30); Send(3, stage, (byte)v, (byte)(v >> 8), 0); } catch (Exception e) { failed = e; }
                Nap(30); bool free = false; for (int i = 0; i < 3 && !free; i++) { try { Pause(to, false); free = true; } catch { } Nap(30); }
                if (!free) throw new Exception("입력 복구 응답 실패 · USB 연결을 다시 연결하세요"); if (failed != null) throw failed;
            }
            finally { if (to != pipe) to.Dispose(); }
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) Dpi(w.DPI); if (w.Polling != now.Polling) { Send(5, (byte)(Array.IndexOf(Rates, w.Polling) + 1)); Nap(200); } if (Info.Lods != null && w.LOD != now.LOD) { Send(7, (byte)w.LOD); Nap(60); }
            if (Info.Toggles.Length == 0) return; if (w.Motion != now.Motion) { Send(0x0D, (byte)(w.Motion ? 1 : 0)); Nap(60); } if (w.Hyper != now.Hyper) { Send(0x16, (byte)(w.Hyper ? 1 : 0)); Nap(60); }
        }
    }

    public class NinjutsoV2 : MakerMouse
    {
        public NinjutsoV2(IBus bus, Device d) : base(bus, d, false) { compact = d.Name == "Ninjutso Sora V2 8K"; }
        readonly bool compact; byte[] all; byte profile;
        protected override string Name { get { return "Ninjutso Sora V2"; } } protected override string Url { get { return "https://ninjutso.com/pages/download"; } }
        void Send(byte report, byte command, byte number, byte kind, params byte[] v)
        {
            if (report == 5 ? !new byte[] { 13, 40, 5, 10, 11, 6, 23, 36 }.Contains(command) : report != 4 || command != 38) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; q[0] = report; q[1] = command; q[4] = 1; q[6] = number; q[7] = kind; v.CopyTo(q, 9); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Thread.Sleep((report == 4 ? 90 : 15) * MouseSession.Pace);
        }
        byte[] Get(byte report, byte command, byte number, byte kind, Func<byte[], bool> fits)
        {
            for (int i = 0; i < 3; i++) { Send(report, command, number, kind); var r = new byte[dev.Feature]; r[0] = report; if (pipe.GetFeature(r) && r[1] == command && fits(r)) return r; Thread.Sleep(60 * MouseSession.Pace); }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>The last two bytes hold the sum of the report without the byte before them.</summary>
        bool Sound(byte[] r) { int end = compact ? 71 : 701; return r.Length >= end + 3 && (r.Take(end).Sum(x => x) & 0xFFFF) == (r[end + 1] | r[end + 2] << 8); }
        static readonly int[] Rates = { 1000, 2000, 4000, 8000 };
        protected override MouseProfile Values()
        {
            int model = dev.Product; if (NinjutsoMakers.V2Air.Contains(model)) { var m = Get(5, 40, 0, 2, r => r[9] != 0 || r[10] != 0); model = m[9] | m[10] << 8; if (!NinjutsoMakers.V2.Contains(model)) throw new Refused(); }
            profile = Get(5, 13, 0, 22, r => r[9] != 0)[9]; var s = all = Get(4, 38, profile, 0, Sound);
            int count = s[20], stage = s[29]; if (count < 1 || count > 4 || stage >= count) throw new Refused(); X = Y = (s[21 + stage * 2] | s[22 + stage * 2] << 8) * 50 + 50; if (X > 30000) throw new Refused();
            bool fast = dev.Product == 0xAE8C || dev.Product == 0xAE8A, low = model >= 0xAE14; int hz = 1000; if (fast) { if (s[33] > 3) throw new Refused(); hz = Rates[s[33]]; } // everything else runs at 1000 Hz only
            first = low ? 0 : 1; int h = s[31] - first; bool known = h >= 0 && s[31] < 3; Describe("ninjutso-v2-" + dev.Product.ToString("x4") + "-" + model.ToString("x4"), false, Steps(50, 30000, 50), fast ? Rates : new int[0], hz, !known ? null : low ? new[] { "Low", "Medium", "High" } : new[] { "Medium", "High" });
            Offer("mode", s[30], new[] { 1, 2 }, v => Send(5, 23, profile, 22, (byte)v), new[] { "High Speed", "Competitive" }); Offer("motion", s[32], Extra.OffOn, v => Send(5, 6, profile, 22, (byte)v)); Offer("slam", s[34], new[] { 0, 1, 2 }, v => Send(5, 36, profile, 1, (byte)v), Extra.Three);
            return new MouseProfile { DPI = X, Polling = hz, LOD = known ? h : 0 };
        }
        /// <summary>Part of the settings report. On the cable the charging mark is not to be trusted.</summary>
        public override Power Battery() { return Power.Of(all[16], NinjutsoMakers.V2Air.Contains(dev.Product) && all[17] < 2 ? all[17] == 1 : (bool?)null); }
        int first;
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var d = all.Skip(20).Take(9).ToArray(); int at = 1 + all[29] * 2, v = w.DPI / 50 - 1; d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); Send(5, 5, profile, 22, d); } // stage count and all four stages as they were read
            if (w.Polling != now.Polling) { Send(5, 10, profile, 22, (byte)Array.IndexOf(Rates, w.Polling)); Thread.Sleep(200 * MouseSession.Pace); } if (Info.Lods != null && w.LOD != now.LOD) Send(5, 11, profile, 22, (byte)(w.LOD + first)); Thread.Sleep(50 * MouseSession.Pace);
        }
    }

    /// <summary>Simulated Sora V3 and V2. Log holds requests with the report number.</summary>
    public class SimNinjutso : IFake
    {
        public int Pid = 0xE010, Behind = 0xE010, Rate = 1, Lod = 1, Motion = 1, Hyper, Stage = 1, Cell = 77, Plug = 1, Mode = 1, Slam = 1, Engine, Sleep = 5; public int[] Dpis = { 400, 800, 1600, 3200 }; public bool On = true, Deaf, NoMotion, Split, Broken, Paused; public string Name = "Sora"; public List<string> Log = new List<string>();
        bool Old { get { return Pid >= 0xAE00 && Pid < 0xAF00; } } bool Compact { get { return Name == "Ninjutso Sora V2 8K"; } }
        public Device Device { get { return Old ? new Device { Path = "sim-sora", Name = Name, Vendor = 0x1915, Product = Pid, Page = 0xFF00, Usage = 1, Feature = Compact ? 74 : 704, FeatureIds = new[] { 4, 5 } } : new Device { Path = "sim-sora", Name = Name, Vendor = 0x93A, Product = Pid, Page = 0xFF01, Usage = 1, Feature = Split ? 16 : 64, FeatureIds = Split ? new[] { 6 } : new[] { 3, 6 } }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimNinjutso s; byte[] last; public void Dispose() { } public void Write(byte[] m) { throw new Exception(); } public byte[] Read(int n) { throw new Exception(); } public byte[] Read(int n, int ms) { throw new Exception(); }
            public bool GetFeature(byte[] b) { if (last == null || last.Length != b.Length) return false; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, Math.Min(m.Length, 18))); if (m.Length != s.Device.Feature || !s.Device.FeatureIds.Contains(m[0])) return false; if (!s.On && s.Old) return true; var r = (byte[])m.Clone(); return s.Old ? Second(m, r) : Third(m, r);
            }
            bool Third(byte[] m, byte[] r)
            {
                if (m[0] == 3) { s.Paused = m[1] == 0x1B; return true; } int c = m[1], v = -1; last = r; bool deaf = s.Deaf;
                if (c == 0xA7) { r[8] = (byte)s.Behind; r[9] = (byte)(s.Behind >> 8); } else if (c == 0x13) v = s.On ? 1 : 0; else if (c == 0x10) v = 2; else if (c == 0x12 && m[7] == 0) v = s.Cell; else if (c == 0x11 && m[7] == 0) v = s.Plug; else if (m[7] != 2) last = new byte[m.Length];
                else if (c == 0x1C) v = s.Stage; else if (c == 4) { r[8] = (byte)s.Dpis[m[8]]; r[9] = (byte)(s.Dpis[m[8]] >> 8); } else if (c == 3) { if (!deaf && (s.Paused || s.Split)) s.Dpis[m[8]] = m[9] | m[10] << 8; } else if (c == 6) v = s.Rate; else if (c == 5) s.Rate = m[8]; else if (c == 8) v = s.Lod; else if (c == 7) s.Lod = m[8];
                else if (c == 0x0E && !s.NoMotion) v = s.Motion; else if (c == 0x0D) s.Motion = m[8]; else if (c == 0x17) v = s.Hyper; else if (c == 0x16) s.Hyper = m[8]; else if (c == 0x0C) v = s.Mode; else if (c == 0x2A) v = s.Slam; else if (c == 0x32) v = s.Engine; else if (c == 0x19) v = s.Sleep; else if (c == 0x0B) s.Mode = m[8]; else if (c == 0x29) s.Slam = m[8]; else if (c == 0x31) s.Engine = m[8]; else if (c == 0x18) s.Sleep = m[8]; else last = new byte[m.Length]; if (v >= 0) r[8] = (byte)v; return true;
            }
            bool Second(byte[] m, byte[] r)
            {
                int c = m[1]; last = r; if (m[0] == 5) { if (c == 40) { r[9] = (byte)s.Behind; r[10] = (byte)(s.Behind >> 8); } else if (c == 13) r[9] = 1; else if (m[6] != 1 || m[7] != (c == 36 ? 1 : 22) || s.Deaf) return true; else if (c == 6) s.Motion = m[9]; else if (c == 23) s.Mode = m[9]; else if (c == 36) s.Slam = m[9]; else if (c == 5) for (int i = 0; i < 4; i++) s.Dpis[i] = ((m[10 + i * 2] | m[11 + i * 2] << 8) + 1) * 50; else if (c == 10) s.Rate = m[9]; else if (c == 11) s.Lod = m[9]; return true; }
                if (c != 38 || m[6] != 1) { last = null; return true; } r[16] = (byte)s.Cell; r[17] = (byte)s.Plug; r[20] = 3; for (int i = 0; i < 4; i++) { int v = s.Dpis[i] / 50 - 1; r[21 + i * 2] = (byte)v; r[22 + i * 2] = (byte)(v >> 8); } r[29] = (byte)s.Stage; r[30] = (byte)s.Mode; r[32] = (byte)s.Motion; r[34] = (byte)s.Slam; r[31] = (byte)s.Lod; r[33] = (byte)s.Rate; int end = s.Compact ? 71 : 701; for (int i = 40; i < end; i++) r[i] = (byte)i; r[end] = 99; int sum = r.Take(end).Sum(x => x) + (s.Broken ? 1 : 0); r[end + 1] = (byte)sum; r[end + 2] = (byte)(sum >> 8); return true;
            }
        }
    }
}
