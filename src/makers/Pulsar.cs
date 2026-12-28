using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Pulsar uses four kinds of protocol. The CrazyLight family and the 2.4 GHz models before it share the ATK memory layout and are handled in Atk.cs with the names below.
    /// Here: XS-1 (X3, X2A v3), one feature report each way, and Pro, 64-byte messages.
    /// </summary>
    public static class PulsarMakers
    {
        public const string Url = "https://www.pulsar.gg/";
        static readonly int[] Xs1 = { 0x3404, 0x3409, 0x3410, 0x5402, 0x5403, 0x5406 }, Pro = { 0x5405, 0x7401 };
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x3710 && Xs1.Contains(d.Product) && d.Page == 0xFFFF && d.Usage == 1 && d.Feature == 65, Air = d => d.Product >= 0x5000, Open = (b, d) => new PulsarXs1(b, d) },
            new Maker { Owns = d => d.Vendor == 0x3710 && Pro.Contains(d.Product) && d.Input == 65 && d.Output == 65 && (d.Product == 0x7401 || d.Page == 1 && d.Usage == 0), Air = d => d.Product == 0x5405, Open = (b, d) => new PulsarPro(b, d) },
        };
        // name:second model number(s). The first number is 57 for the newer kind and 06 for the older one.
        const string New = "X2 CrazyLight Mini:01,02,03,04,05,06,09,0a|TenZ Signature Edition:07,28|TenZ:08|X VSPO! Aizawa Ema:0b|X2 CrazyLight Mini T1 Edition:0c,0d|X2 CrazyLight Mini PRX Edition:0e|X2 CrazyLight Mini Boardzy Edition:0f|X2 CrazyLight Mini Randomfrankp Edition:10|Xlite CrazyLight Mini:11,12|X3 CrazyLight Mini:13,14|X3 LHD CrazyLight Mini:15,16|X2H CrazyLight Mini:17,18|X2N CrazyLight Mini:19,1a|X2 CrazyLight Medium:1b,46|X2 Mini Pulsar By You XS-1:1c|X2H CrazyLight Medium:1d,4c|X2H Medium Pulsar By You XS-1:1e|X2A Medium Pulsar By You XS-1:1f|X2A Mini Pulsar By You XS-1:20|Xlite Mini Pulsar By You XS-1:21|Xlite CrazyLight Medium:22,47|Xlite Large Pulsar By You XS-1:23|Lab. X2F:24|TenZ Signature RED:25|JV-X Pro Series:26|Susanto-X Pro Series:27|X2 CrazyLight 5th Anniversary Edition:29|X2 CrazyLight WildScape Desert Edition:2a|X2 CrazyLight Mini Forest:2b|X2 CrazyLight Mini WildScape Ocean Edition:2c|X VSPO! Asumi Sena:2d|X VSPO! Hanabusa Lisa:2e|X VSPO! Ichinose Uruha:2f|X VSPO! Kaga Sumire:30|X VSPO! Kisaragi Ren:31|X VSPO! Kogara Toto:32|X VSPO! Komori Met:33|X VSPO! Kurumi Noah:34|X VSPO! Kaga Nazuna:35|X VSPO! Nekota Tsuna:36|X VSPO! Kaminari Qpi:37|X VSPO! Sendo Yuuhi:38|X VSPO! Shinomiya Runa:39|X VSPO! Shiranami Ramune:3a|X VSPO! Tachibana Hinano:3b|X VSPO! Tosaki Mimi:3c|X VSPO! Tsumugi Kokage:3d|X VSPO! Yakumo Beni:3e|X VSPO! Yano Kuromu:3f|X VSPO! Yumeno Akari:40|X VSPO! Amayui Moka:41|X VSPO! Choya Hanabi:42|Lab. X2F 5th Anniversary Edition:43|ZywOo The Chosen Mouse Gen.2:44,45,64|X3 CrazyLight Medium:48,49|X3 LHD CrazyLight Medium:4a,4b|X2N CrazyLight Medium:4d,4e|X2 CrazyLight Medium The Finals Edition:4f|X2 CrazyLight Medium THE GRAND MAJOR 2025 Edition:50|X2 CrazyLight Medium Bruce Lee 85th Edition:51|X2 CrazyLight Mini Bruce Lee 85th Edition:52|X2 CrazyLight Medium PRX Pacific Gold Edition:53|X2 CrazyLight Medium Pokemon Pikachu Edition:54|X2 CrazyLight Mini Pokemon Pikachu Edition:55|X2 CrazyLight Mini Pokemon Mew-Two FF Edition:56,5f|X2 CrazyLight Medium BlueArchive Hoshino Edition:57|X2 CrazyLight Medium BlueArchive Shiroko Edition:58|X2 CrazyLight Medium BlueArchive Nonomi Edition:59|X2 CrazyLight Medium BlueArchive Hoshino FF Edition:5a|eS FS-1 Medium. Wireless Gaming mouse:5b|BUZZ-X Pro Series - MOON GRAY:5c|STA-X Pro Series - STEALTH BLACK:5d|CARPE-X Pro Series - CARP ORANGE:5e|X2 CrazyLight Mini PRX Pacific Gold Edition:60|X2H CrazyLight Mini BadSeedTech Edition:61|X2H CrazyLight Medium BadSeedTech Edition:62|Jinggg-X Pro Series:63|Feinmann F01 Noctua Edition:65|X3 CrazyLight Desert:66|X3 CrazyLight Medium Desert:67|X3 LHD CrazyLight Medium Desert:68|X2N CrazyLight Mini Ocean:69|X2N CrazyLight Medium Ocean:6a|TenZ 2.0 Mini Misty Blue:6b|X2 CrazyLight Medium Forest:6d|TenZ Signature Edition 2.0 Mini:6e|Susanto-X 2.0 Large Black:70|Xlite CrazyLight Rock:74|X2H CrazyLight Volcano:75|Xlite CrazyLight Medium Rock:76|X2H CrazyLight Medium Volcano:77|Susanto-X 2.0 Large Phantom Jungle:78|TenZ Signature Edition 2.0 Medium:7a|TenZ 2.0 Medium Misty Blue:7b|Susanto-X 2.0 Medium Phantom Jungle:7c|Susanto-X 2.0 Medium Black:7d|X2F CrazyLight Black:7e|eS FS-1 GT Silver:7f|eS FS-1 Tournament Red:80|eS FS-1 Tournament Blue:81|X2 CrazyLight Mini Shibuki:82|X2 CrazyLight Mini Yuni:83|X2 CrazyLight Mini Mashiro:84|ZywOo The Chosen Mouse Gen.3 Mini:85,86|ZywOo The Chosen Mouse Gen.3 Medium:87,88|X2 CrazyLight 2 Mini 2026 PRX Edition:92|X2 CrazyLight 2 Medium 2026 PRX Edition:93";
        const string Old = "Xlite Wireless:01|Xlite Mini Wireless:02|X2 Mini Wireless:03|X2 Wireless:04|X2 Mini Bruce Lee:05|X2 Bruce Lee:06|Xlite V3:07|X2A Wireless:08|X2A Mini Wireless:09|X2V2 Wireless:0a|X2V2 Mini Wireless:0b|X2H Wireless:0c|X2H Mini Wireless:0d|Xlite V3 Mini:0e|Xlite V3 Large:0f|Xlite V3 Custom Optical:10|Xlite V3 Custom Mech:11|X2 Custom Optical:12,14|X2 Custom Mech:13,15";
        static readonly Dictionary<int, string> Names = Load();
        static Dictionary<int, string> Load() { var t = new Dictionary<int, string>(); foreach (var part in new[] { new { S = New, C = 0x57 }, new { S = Old, C = 6 } }) foreach (var x in part.S.Split('|')) { var p = x.Split(':'); foreach (var i in p[1].Split(',')) t[part.C << 8 | int.Parse(i, NumberStyles.HexNumber)] = "Pulsar " + p[0]; } return t; }
        public static string Named(int cid, int mid) { string s; return Names.TryGetValue(cid << 8 | mid, out s) ? s : null; } public static int Count { get { return Names.Count; } }
    }

    public class PulsarXs1 : MakerMouse
    {
        public PulsarXs1(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return dev.Product == 0x3404 ? "Pulsar X2A v3" : dev.Product == 0x5402 ? "Pulsar X3" : dev.Product == 0x5403 ? "Pulsar 8K Dongle" : dev.Product == 0x5406 ? "Pulsar CrazyLight 8K Dongle" : "Pulsar"; } }
        protected override string Url { get { return PulsarMakers.Url; } }
        /// <summary>q[0] is the report number, q[1] always 0, then the command; a 16-bit sum of the first 62 bytes ends the message.</summary>
        void Send(params byte[] c)
        {
            bool read = c[1] >= 0x80; if (!read && !(c[0] == 5 && c[1] == 2 || c[0] == 7 && c[1] >= 2 && c[1] <= 5 || c[0] == 4 && c[1] == 3)) throw new Exception("Command not allowed");
            var q = new byte[65]; c.CopyTo(q, 2); int sum = q.Take(63).Sum(x => x); q[63] = (byte)sum; q[64] = (byte)(sum >> 8); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(25);
        }
        /// <summary>Asks and returns the message without its report number.</summary>
        byte[] Ask(params byte[] c) { for (int i = 0; i < 4; i++) { Send(c); var r = new byte[65]; if (pipe.GetFeature(r) && r.Skip(1).Any(x => x != 0)) return r.Skip(1).ToArray(); Settle.For(25); } throw new Exception("마우스 응답 없음"); }
        static readonly byte[] Heights = { 7, 10, 20 };
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); var d = Ask(5, 0x82, 5); X = d[7] | d[8] << 8; Y = d[9] | d[10] << 8; if (X < 50 || X > 32000 || Y < 50 || Y > 32000) throw new Refused(); p.DPI = X;
            int a = Ask(7, 0x85, 2)[7], b = Ask(7, 0x83, 2)[7], c = Ask(7, 0x84, 2)[7], h = Array.IndexOf(Heights, Ask(7, 0x82, 3)[8]), t = Ask(8, 0x85, 3)[7]; bool sw = a < 2 && b < 2 && c < 2; if (sw) { p.Motion = a == 1; p.Hyper = b == 1; p.Snap = c == 1; } if (h >= 0) p.LOD = h;
            int at = Array.IndexOf(new[] { 240, 120, 60, 30, 15, 8, 4 }, t), hz = at < 0 ? 0 : new[] { 125, 250, 500, 1000, 2000, 4000, 8000 }[at]; p.Polling = hz; // shown only: how to change it is not known
            Describe("pulsar-" + dev.Product.ToString("x4"), false, Steps(50, 26000, 50), new int[0], hz, h < 0 ? null : new[] { "0.7 mm", "1 mm", "2 mm" }, sw ? Three : null, false, "이 모델의 폴링레이트는 보기만 됩니다. 나머지 값은 바꿀 수 있습니다.");
            byte[] q = null; try { q = Ask(4, 0x83, 3); } catch { } if (q != null && q[1] == 4 && q[2] == 0x83) Offer("debounce", q[7], Extra.Range(0, 15), v => Send(4, 3, 3, 0, 0, 1, (byte)v)); return p; // the reply has to repeat the question, as with the battery
        }
        /// <summary>A reply left over from another question would look like a low level, so it has to repeat this one. Whether it charges is not told.</summary>
        public override Power Battery() { var d = Ask(8, 0x81, 1); return d[1] == 8 && d[2] == 0x81 ? Power.Of(d[6]) : null; }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            byte l = (byte)w.DPI, h = (byte)(w.DPI >> 8); if (w.DPI != now.DPI) Send(5, 2, 5, 0, 0, 1, l, h, l, h); if (Info.Lods != null && w.LOD != now.LOD) Send(7, 2, 3, 0, 0, 1, 2, Heights[w.LOD]);
            if (Info.Toggles.Length == 0) return; if (w.Motion != now.Motion) Send(7, 5, 2, 0, 0, 1, (byte)(w.Motion ? 1 : 0)); if (w.Hyper != now.Hyper) Send(7, 3, 2, 0, 0, 1, (byte)(w.Hyper ? 1 : 0)); if (w.Snap != now.Snap) Send(7, 4, 2, 0, 0, 1, (byte)(w.Snap ? 1 : 0));
        }
    }

    public class PulsarPro : MakerMouse
    {
        public PulsarPro(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return dev.Product == 0x7401 ? "Pulsar ZywOo The Chosen X" : "Pulsar Pro Series"; } } protected override string Url { get { return PulsarMakers.Url; } }
        /// <summary>First byte: command. Second: 0 to read, 1 to change. The reply repeats the command; A6 is a refusal, A7 means busy.</summary>
        byte[] Ask(byte command, params byte[] v) { return Ask(command == 0xB4 ? 400 : 1000, command, v); }
        byte[] Ask(int ms, byte command, byte[] v)
        {
            if (!new byte[] { 0xB1, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xC2, 0xC3, 0xC4 }.Contains(command)) throw new Exception("Command not allowed"); var q = new byte[65]; q[1] = command; v.CopyTo(q, 2);
            bool cell = command == 0xB4; for (int i = 0; i < (cell ? 3 : 8); i++) { pipe.Write(q); var r = Wait(ms, x => x[1] == command || x[1] == 0xA6 || x[1] == 0xA7); if (r[1] == 0xA6) { if (!stale) throw new Refused(); stale = false; continue; } if (r[1] == command) return r.Skip(1).ToArray(); Settle.For(50); }
            throw new Exception("마우스 응답 없음");
        }
        /// <summary>A setting not every model has. After the first silence the others are not asked, and one late refusal is skipped, since it names no question.</summary>
        byte[] Maybe(byte command) { if (mute) return null; try { return Ask(250, command, new byte[] { 0 }); } catch (Refused) { return null; } catch { mute = stale = true; return null; } }
        bool mute, stale; byte[] stages; int Flag(byte command) { try { int v = Ask(command, 0)[2]; return v < 2 ? v : -1; } catch (Refused) { return -1; } }
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); stages = Ask(0xB1, 0); int n = stages[2], at = 4 + stages[3] * 4; if (n < 1 || n > 6 || stages[3] >= n) throw new Refused(); X = stages[at] | stages[at + 1] << 8; Y = stages[at + 2] | stages[at + 3] << 8; if (X < 50 || X > 32000 || Y < 50 || Y > 32000) throw new Refused(); p.DPI = X;
            var rates = new[] { 125, 250, 500, 1000, 2000, 4000, 8000 }; var z = Ask(0xB2, 0); p.Polling = z[2] | z[3] << 8; if (!rates.Contains(p.Polling)) throw new Refused(); int h = Ask(0xB3, 0)[2]; bool high = h >= 1 && h <= 3; if (high) p.LOD = h - 1;
            int a = Flag(0xB5), b = Flag(0xB6), c = Flag(0xB7); bool sw = a >= 0 && b >= 0 && c >= 0; if (sw) { p.Motion = a == 1; p.Hyper = b == 1; p.Snap = c == 1; }
            Describe("pulsar-" + dev.Product.ToString("x4"), false, Steps(50, 32000, 50), rates, p.Polling, high ? new[] { "Low", "Medium", "High" } : null, sw ? Three : null);
            var t = Maybe(0xC4); if (t != null) Offer("turbo", t[2], Extra.OffOn, v => Set(0xC4, (byte)v)); t = Maybe(0xB8); if (t != null) Offer("angle", (sbyte)t[2], Extra.Range(-30, 30), v => Set(0xB8, (byte)v));
            t = Maybe(0xC2); if (t != null) { long ms = BitConverter.ToUInt32(t, 2); Offer("sleep", ms % 1000 == 0 && ms <= 1800000 ? (int)(ms / 1000) : -1, new[] { 10, 30, 60, 120, 300, 600, 1800 }, v => Set(0xC2, BitConverter.GetBytes(v * 1000))); } return p;
        }
        /// <summary>Unlike the other replies, this one has its value right after the command.</summary>
        public override Power Battery() { var r = Ask(0xB4, 0); return Power.Of(r[1], r[6] < 2 ? r[6] == 1 : (bool?)null); }
        void Set(byte command, params byte[] v) { Ask(command, new byte[] { 1 }.Concat(v).ToArray()); if (dev.Product != 0x7401) Ask(0xC3, 1); } // the receiver is told to keep it
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var s = stages.Skip(2).Take(2 + stages[2] * 4).ToArray(); int at = 2 + s[1] * 4; s[at] = s[at + 2] = (byte)w.DPI; s[at + 1] = s[at + 3] = (byte)(w.DPI >> 8); Set(0xB1, s); }
            if (w.Polling != now.Polling) { Set(0xB2, (byte)w.Polling, (byte)(w.Polling >> 8)); Settle.For(200); } if (Info.Lods != null && w.LOD != now.LOD) Set(0xB3, (byte)(w.LOD + 1));
            if (Info.Toggles.Length == 0) return; if (w.Motion != now.Motion) Set(0xB5, (byte)(w.Motion ? 1 : 0)); if (w.Hyper != now.Hyper) Set(0xB6, (byte)(w.Hyper ? 1 : 0)); if (w.Snap != now.Snap) Set(0xB7, (byte)(w.Snap ? 1 : 0));
        }
    }

    /// <summary>Simulated XS-1 and Pro mice. Log holds what was sent, without the report number.</summary>
    public class SimPulsar : IFake
    {
        public int Pid = 0x5402, Dpi = 800, DpiY = 800, Rate = 1000, Lod = 1, Stage = 1, Cell = 76, Plug = 1, Bounce = 3, Late, Turbo, Angle, Sleep = 60; public bool On = true, Deaf, NoSwitches, Stale; public bool[] Flags = { true, false, false }; public List<string> Log = new List<string>(); public int[] Others = { 400, 0, 3200 };
        bool Pro { get { return Pid == 0x5405 || Pid == 0x7401; } }
        public Device Device { get { return Pro ? new Device { Path = "sim-pulsar", Name = "Pulsar", Vendor = 0x3710, Product = Pid, Page = 1, Usage = 0, Input = 65, Output = 65 } : new Device { Path = "sim-pulsar", Name = "Pulsar", Vendor = 0x3710, Product = Pid, Page = 0xFFFF, Usage = 1, Feature = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimPulsar s; byte[] last = new byte[65]; readonly Queue<byte[]> q = new Queue<byte[]>(); int busy = 1; public void Dispose() { }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public bool GetFeature(byte[] b) { if (!s.On) return false; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 12)); if (!s.On || m.Length != 65 || m[0] != 0 || m[1] != 0 || (m.Take(63).Sum(x => x) & 0xFFFF) != (m[63] | m[64] << 8)) return s.On; var r = (byte[])m.Clone(); int g = m[2], c = m[3]; Func<int, int> v = i => m[8 + i];
                if (g == 5 && c == 0x82) { r[8] = (byte)s.Dpi; r[9] = (byte)(s.Dpi >> 8); r[10] = (byte)s.DpiY; r[11] = (byte)(s.DpiY >> 8); } else if (g == 5 && c == 2) { if (!s.Deaf) { s.Dpi = v(0) | v(1) << 8; s.DpiY = v(2) | v(3) << 8; } }
                else if (g == 7 && c == 0x82) r[9] = new byte[] { 7, 10, 20 }[s.Lod]; else if (g == 7 && c == 2) s.Lod = Array.IndexOf(new[] { 7, 10, 20 }, v(1)); else if (g == 8 && c == 0x81) { if (s.Stale) return true; r[7] = (byte)s.Cell; } else if (g == 8 && c == 0x85) r[8] = (byte)(s.Rate <= 1000 ? 30000 / s.Rate : s.Rate == 2000 ? 15 : 32000 / s.Rate);
                else if (g == 4 && c == 0x83) { if (s.Bounce < 0) return true; r[8] = (byte)s.Bounce; } else if (g == 4 && c == 3) s.Bounce = v(0); else if (g == 7) { int i = (c & 15) == 5 ? 0 : (c & 15) == 3 ? 1 : 2; if (c >= 0x80) r[8] = (byte)(s.Flags[i] ? 1 : 0); else s.Flags[i] = v(0) == 1; } last = r; return true;
            }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 16)); if (!s.On || m.Length != 65) return; var r = new byte[65]; r[1] = m[1]; q.Enqueue(new byte[65]); if (s.Late == 1 && m[1] == 0xC4) { s.Late = 2; q.Clear(); return; } if (s.Late == 2) { s.Late = 0; r[1] = 0xA6; q.Enqueue(r); r = new byte[65]; r[1] = m[1]; } if (busy-- > 0) { r[1] = 0xA7; q.Enqueue(r); return; } int c = m[1]; bool set = m[2] == 1;
                if (c == 0xB1) { if (set) { if (!s.Deaf) { int o = 5 + m[4] * 4; s.Stage = m[4]; s.Dpi = m[o] | m[o + 1] << 8; s.DpiY = m[o + 2] | m[o + 3] << 8; for (int i = 0; i < m[3]; i++) s.Others[i] = m[5 + i * 4] | m[6 + i * 4] << 8; } } else { r[3] = 3; r[4] = (byte)s.Stage; for (int i = 0; i < 3; i++) { int x = i == s.Stage ? s.Dpi : s.Others[i], y = i == s.Stage ? s.DpiY : x; r[5 + i * 4] = (byte)x; r[6 + i * 4] = (byte)(x >> 8); r[7 + i * 4] = (byte)y; r[8 + i * 4] = (byte)(y >> 8); } } }
                else if (c == 0xB2) { if (set) s.Rate = m[3] | m[4] << 8; else { r[3] = (byte)s.Rate; r[4] = (byte)(s.Rate >> 8); } } else if (c == 0xB4) { r[2] = (byte)s.Cell; r[7] = (byte)s.Plug; } else if (c == 0xB3) { if (set) s.Lod = m[3] - 1; else r[3] = (byte)(s.Lod + 1); } else if (c >= 0xB5 && c <= 0xB7) { if (s.NoSwitches) r[1] = 0xA6; else if (set) s.Flags[c - 0xB5] = m[3] == 1; else r[3] = (byte)(s.Flags[c - 0xB5] ? 1 : 0); } else if (c == 0xC4 && s.Turbo >= 0) { if (set) s.Turbo = m[3]; else r[3] = (byte)s.Turbo; } else if (c == 0xB8) { if (set) s.Angle = (sbyte)m[3]; else r[3] = (byte)s.Angle; } else if (c == 0xC2) { if (set) s.Sleep = BitConverter.ToInt32(m, 3) / 1000; else BitConverter.GetBytes(s.Sleep * 1000).CopyTo(r, 3); } else if (c != 0xC3) r[1] = 0xA6; q.Enqueue(r);
            }
        }
    }
}
