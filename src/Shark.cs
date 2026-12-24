using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Attack Shark X3. Report layout from the MIT-licensed notes at github.com/prodmutant/Attack-Shark-X3 (see THIRD-PARTY.txt).
    /// The mouse never answers reads, so nothing here can confirm a write; callers must say so.
    /// </summary>
    public class SharkState
    {
        public int[] Stages = { 800, 1600, 2400, 3200, 6400, 26000 }; public int Active, Polling = 1000, LOD = 1; public bool Motion, Ripple, Snap;
        public const int MaxDpi = 25600; // above this the two public analyses disagree
        public static readonly int[] Rates = { 125, 250, 500, 1000 };
        public MouseProfile View() { return new MouseProfile { DPI = Stages[Active], Polling = Polling, LOD = LOD, Motion = Motion, Hyper = Ripple, Snap = Snap }; }
        /// <summary>A DPI that is already a stage selects it; any other value replaces the active stage.</summary>
        public SharkState With(MouseProfile p)
        {
            var s = new SharkState { Stages = (int[])Stages.Clone(), Active = Active, Polling = p.Polling, LOD = p.LOD, Motion = p.Motion, Ripple = p.Hyper, Snap = p.Snap };
            int i = Array.IndexOf(s.Stages, p.DPI); if (i >= 0) s.Active = i; else s.Stages[s.Active] = p.DPI; return s;
        }
        public bool Valid { get { return Stages != null && Stages.Length >= 1 && Stages.Length <= 8 && Active >= 0 && Active < Stages.Length && Stages.All(d => d >= 50 && d <= 26000 && d % 50 == 0) && Stages[Active] <= MaxDpi && Rates.Contains(Polling) && (LOD == 0 || LOD == 1); } }
    }

    public static class Shark
    {
        static readonly double[] Volts = { 3.4, 3.55, 3.68, 3.78, 3.88, 3.98, 4.08, 4.18 }; static readonly int[] Levels = { 0, 5, 20, 40, 60, 75, 90, 100 };
        /// <summary>The interface next to the settings one, on which the receiver now and then says how the battery is.</summary>
        public static Device Teller(System.Collections.Generic.List<Device> l, Device d) { return l.Find(x => x.Vendor == d.Vendor && x.Product == d.Product && x.Page == 0x0A && x.Input >= 5); }
        /// <summary>03 10, voltage in sixteenths, flags. Windows may put a zero in front. The Attack Shark R1 uses the same start for a differently built message (40 01), which is left out.</summary>
        public static Power Heard(byte[] r)
        {
            int o = r.Length > 5 && r[0] == 0 ? 1 : 0; if (r.Length < o + 4 || r[o] != 3 || r[o + 1] != 0x10 || r[o + 2] == 0x40 && r[o + 3] == 1) return null; double v = r[o + 2] / 16.0; if (v < 3 || v > 4.6) return null;
            int n = 100; if (v < 4.18) { int i = 1; while (i < 7 && Volts[i] <= v) i++; n = v <= 3.4 ? 1 : Math.Max(1, (int)(Levels[i - 1] + (Levels[i] - Levels[i - 1]) * (v - Volts[i - 1]) / (Volts[i] - Volts[i - 1]))); } return Power.Of(n, (r[o + 3] & 2) != 0);
        }
        /// <summary>Only listens; nothing is sent. Null when the receiver had nothing to say in that time.</summary>
        public static Power Listen(IBus bus, Device d, int ms)
        {
            if (d == null) return null; try { using (var p = bus.Open(d, true)) { var until = DateTime.UtcNow.AddMilliseconds(ms); for (int i = 0; i < 100; i++) { int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; var w = Heard(p.Read(d.Input, left)); if (w != null) return w; } } } catch { } return null;
        }
        static readonly byte[] Colours = { 255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 0, 0, 255, 255, 255, 0, 255, 255, 64, 0, 255, 255, 255 };
        /// <summary>Report 4: every DPI stage, the active one, stage colours and sensor options, all replaced together.</summary>
        public static byte[] Sensor(SharkState s)
        {
            if (!s.Valid) throw new Exception("프로필 값이 올바르지 않습니다.");
            var b = new byte[56]; b[0] = 4; b[1] = 56; b[2] = 1; b[3] = (byte)s.LOD; b[4] = (byte)(s.Ripple ? 1 : 0); b[5] = (byte)((1 << s.Stages.Length) - 1); b[6] = (byte)(s.Snap ? 1 : 0); b[7] = (byte)(s.Motion ? 1 : 0);
            for (int i = 0; i < s.Stages.Length; i++) { int v = s.Stages[i] / 50 - 1; b[8 + i] = (byte)v; b[16 + i] = (byte)(v >> 8); }
            b[24] = (byte)(s.Active + 1); Array.Copy(Colours, 0, b, 25, 24); b[49] = 1; int sum = 0; for (int i = 3; i < 50; i++) sum += b[i]; b[50] = (byte)(sum >> 8); b[51] = (byte)sum; return b;
        }
        public static byte[] Rate(int hz)
        {
            if (!SharkState.Rates.Contains(hz)) throw new Exception("폴링레이트 미확인"); byte c = (byte)(1000 / hz); return new byte[] { 6, 9, 1, c, (byte)(255 - c), 0, 0, 0, 0 };
        }
        public static void Send(IBus bus, Device d, SharkState want, SharkState last)
        {
            if (d == null || !d.IsShark) throw new Exception("Attack Shark X3 인터페이스 미확인");
            var jobs = new List<byte[]>(); var sensor = Sensor(want); if (last == null || !sensor.SequenceEqual(Sensor(last))) jobs.Add(sensor); if (last == null || last.Polling != want.Polling) jobs.Add(Rate(want.Polling));
            using (var p = bus.Open(d, false)) foreach (var j in jobs)
                {
                    if (d.Feature < j.Length) throw new Exception("지원되지 않는 HID report 크기"); var b = new byte[d.Feature]; Array.Copy(j, b, j.Length);
                    if (!p.SetFeature(b)) throw new Exception("HID feature write 실패"); System.Threading.Thread.Sleep(30 * MouseSession.Pace);
                }
        }
    }
}
