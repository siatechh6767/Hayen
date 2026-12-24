using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Redragon uses three kinds of protocol. Holtek: one flat memory behind a 16-byte feature report. SinoWealth (M690 PRO, M910-KS): whole blocks behind a 520-byte one.
    /// CompX (M719RGB-PRO, and the AQIRYS Polaris from the same factory): 17-byte requests as feature reports, answered on a second interface.
    /// Not here: 25A7:FA07 and FA08, which M991 and M913 share although their DPI codes differ.
    /// </summary>
    public static class RedragonMakers
    {
        public const string Url = "https://redragonshop.com/pages/download";
        static readonly int[] CompX = { 0xFA7E, 0xFAB0, 0xFA0C, 0xFA0F };
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x04D9 && RedragonHoltek.Knows(d.Product) && d.Page == 0xFFA0 && d.Usage == 1 && d.Feature >= 16, Air = d => false, Open = (b, d) => new RedragonHoltek(b, d) },
            new Maker { Owns = d => d.Vendor == 0x258A && (d.Product == 0x002E || d.Product == 0x002F) && d.Page == 0xFF00 && d.Usage == 1 && d.Feature == 520, Air = d => d.Product == 0x002F, Open = (b, d) => new RedragonBlocks(b, d) },
            new Maker { Owns = d => d.Vendor == 0x25A7 && CompX.Contains(d.Product) && d.Page == 0xFF02 && d.Usage == 2 && d.Feature >= 17, Air = d => d.Product == 0xFA7E || d.Product == 0xFA0F, Open = (b, d) => new RedragonCompX(b, d) },
        };
    }

    public class RedragonHoltek : MakerMouse
    {
        class Model { public string Name; public int Base = 0x60, Max = 12400; public bool Lod, Safe; }
        static readonly Dictionary<int, Model> Models = new Dictionary<int, Model>
        {
            { 0xFC7A, new Model { Name = "K1NG 1K", Base = 0x32, Lod = true, Safe = true } }, { 0xFC61, new Model { Name = "Predator M612", Base = 0x32, Max = 8000 } }, { 0xFC5E, new Model { Name = "M901 Perdition" } },
            { 0xFC4D, new Model { Name = "M908 Impact", Safe = true } }, { 0xFC5F, new Model { Name = "M808 Storm", Max = 6200, Safe = true } },
        };
        public static bool Knows(int product) { return Models.ContainsKey(product); }
        // sensor code for 200, 300 ... 6200 DPI; the second range doubles it
        static readonly byte[] Codes = { 4, 6, 9, 11, 13, 15, 18, 20, 22, 24, 27, 29, 31, 33, 36, 38, 40, 43, 45, 47, 49, 52, 54, 56, 58, 61, 63, 65, 67, 70, 72, 74, 77, 79, 81, 83, 86, 88, 90, 92, 95, 97, 99, 102, 104, 106, 108, 111, 113, 115, 117, 120, 122, 124, 127, 129, 131, 133, 135, 138, 140 };
        // the M612 counts evenly from code 14 and shows these rounded values; from the 94th on it uses the second range
        static readonly int[] M612 = { 500, 570, 600, 640, 680, 700, 760, 800, 830, 870, 900, 950, 980, 1000, 1060, 1100, 1140, 1170, 1200, 1250, 1300, 1330, 1360, 1400, 1440, 1480, 1500, 1550, 1600, 1630, 1670, 1700, 1740, 1780, 1800, 1860, 1900, 1930, 1970, 2000, 2050, 2090, 2100, 2160, 2200, 2240, 2280, 2300, 2350, 2400, 2430, 2470, 2500, 2540, 2580, 2600, 2660, 2700, 2730, 2770, 2800, 2850, 2880, 2900, 2960, 3000, 3040, 3070, 3100, 3150, 3200, 3230, 3260, 3300, 3340, 3380, 3400, 3450, 3500, 3530, 3570, 3600, 3640, 3680, 3700, 3760, 3800, 3830, 3870, 3900, 3950, 3990, 4000, 4100, 4180, 4250, 4330, 4400, 4480, 4560, 4630, 4700, 4780, 4860, 4940, 5000, 5100, 5160, 5240, 5300, 5400, 5470, 5540, 5600, 5700, 5770, 5850, 5900, 6000, 6080, 6150, 6230, 6300, 6380, 6460, 6530, 6600, 6680, 6760, 6840, 6900, 7000, 7060, 7140, 7200, 7300, 7370, 7440, 7500, 7600, 7670, 7750, 7800, 7900, 7980, 8000 };
        static readonly int[] Stages = { 0x42, 0x102, 0x1B2, 0x262, 0x312 }; const int Second = 93;

        readonly Model model; int rateAt, slotAt; byte rateNext, lodNext; byte[] slot;
        public RedragonHoltek(IBus bus, Device d) : base(bus, d, false) { model = Models[d.Product]; }
        protected override string Name { get { return "Redragon " + model.Name; } } protected override string Url { get { return RedragonMakers.Url; } }

        bool Fine { get { return dev.Product == 0xFC61; } }
        IEnumerable<int> Dpis() { return Fine ? M612 : Steps(200, 6200, 100).Concat(Steps(6400, 12400, 200)).Where(v => v <= model.Max); }
        int Decode(byte code, byte range)
        {
            if (range > 1) throw new Refused(); if (Fine) { int p = range == 0 ? code - 14 : code + 39; if (p < 0 || p >= M612.Length || (p >= Second) != (range == 1)) throw new Refused(); return M612[p]; }
            int i = Array.IndexOf(Codes, code); if (i < 0) throw new Refused(); return (i + 2) * 100 << range;
        }
        byte[] Encode(int dpi)
        {
            if (Fine) { int p = Array.IndexOf(M612, dpi); return p < Second ? new[] { (byte)(14 + p), (byte)0 } : new[] { (byte)(p - 39), (byte)1 }; }
            return dpi <= 6200 ? new[] { Codes[dpi / 100 - 2], (byte)0 } : new[] { Codes[dpi / 200 - 2], (byte)1 };
        }

        /// <summary>F2 asks, F3 writes, F1 02 makes one area take effect, F5 opens and closes a series of changes.</summary>
        void Send(params byte[] c)
        {
            int at = c.Length > 3 ? c[1] | c[2] << 8 : 0; bool ok = c[0] == 0xF2 || c[0] == 0xF5 && c[1] < 2 || c[0] == 0xF1 && c[1] == 2 || c[0] == 0xF3 && (at == 0x2A && model.Lod && c[3] == 2 || at == rateAt && c[3] == 2 || at == slotAt && c[3] == 5); if (!ok) throw new Exception("Command not allowed");
            var q = new byte[dev.Feature]; q[0] = 2; c.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(30);
        }
        byte[] Get(int at, int n)
        {
            Send(0xF2, (byte)at, (byte)(at >> 8), (byte)n); var r = new byte[dev.Feature]; r[0] = 2; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음");
            if (r[1] != 8 || r[2] != (byte)at || r[3] != model.Base + (at >> 8) || r[4] != n || r[6] != 0xFA || r[7] != 0xFA) throw new Refused(); return r.Skip(8).Take(n).ToArray();
        }
        void Put(int at, params byte[] v)
        {
            Send(0xF5, 0); // left open, the mouse hangs until it is plugged in again
            try { Send(new byte[] { 0xF3, (byte)at, (byte)(at >> 8), (byte)v.Length, 0, 0, 0 }.Concat(v).ToArray()); foreach (byte area in new byte[] { 4, 1, 2, 8, 16 }) Send(0xF1, 2, area); }
            finally { Send(0xF5, 1); }
        }
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); int profile = Get(0x2C, 1)[0]; if (profile > 4) throw new Refused(); int stage = Get(Stages[profile], 1)[0]; if (stage > 4) throw new Refused();
            slotAt = Stages[profile] + 2 + 6 * stage; slot = Get(slotAt, 5); X = Decode(slot[1], slot[2]); Y = Decode(slot[3], slot[4]); p.DPI = X;
            rateAt = 0x32 + 2 * profile; var z = Get(rateAt, 2); if (!new byte[] { 1, 2, 4, 8 }.Contains(z[0])) throw new Refused(); p.Polling = 1000 / z[0]; rateNext = z[1];
            bool lod = false; if (model.Lod) { var h = Get(0x2A, 2); lod = h[0] < 3; if (lod) p.LOD = h[0]; lodNext = h[1]; }
            Describe("redragon-" + dev.Product.ToString("x4"), model.Safe, Dpis(), new[] { 125, 250, 500, 1000 }, p.Polling, lod ? new[] { "Low", "Medium", "High" } : null); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var c = Encode(w.DPI); Put(slotAt, slot[0], c[0], c[1], c[0], c[1]); } if (w.Polling != now.Polling) Put(rateAt, (byte)(1000 / w.Polling), rateNext); if (Info.Lods != null && w.LOD != now.LOD) Put(0x2A, (byte)w.LOD, lodNext);
        }
    }

    /// <summary>M690 PRO and M910-KS. A command on report 5 chooses what report 8 answers. The mouse and its receiver each keep their own settings.</summary>
    public class RedragonBlocks : MakerMouse
    {
        const int Settings = 154, Buttons = 88; bool m910; byte[] block; static readonly string[] Ids = { "2945", "2876" };
        public RedragonBlocks(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return m910 ? "Redragon M910-KS" : "Redragon M690 PRO"; } } protected override string Url { get { return RedragonMakers.Url; } }
        bool Wireless { get { return dev.Product == 0x002F; } } byte Bank { get { return (byte)(Wireless ? 0x21 : 0x11); } }
        int[] Dpis { get { return new[] { 250, 500, m910 ? 750 : 800, 1000, 1200, 1500, 1750, 2000, 2250, 2400, 2750, 3000, m910 ? 3250 : 3200, 3500, 3750, 4000, 4500, 5000, 5500, 6000, 6500, 7000, 7500, 8000 }; } }

        void Ask(byte command) { if (command != 1 && command != 0x80 && command != 0x90 && command != Bank && command != Bank + 1) throw new Exception("Command not allowed"); var q = new byte[520]; q[0] = 5; q[1] = command; if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(60); }
        /// <summary>Report 5 holds 8 bytes, and the mouse refuses to be asked for more.</summary>
        byte[] Short(byte command) { for (int i = 0; i < 3; i++) { Ask(command); var r = new byte[8]; r[0] = 5; if (pipe.GetFeature(r) && r[0] == 5 && r[1] == command) return r; } throw new Exception("마우스 응답 없음"); }
        byte[] Block(byte command, int n)
        {
            bool heard = false; for (int i = 0; i < 3; i++) { Ask(command); var r = new byte[520]; r[0] = 8; if (!pipe.GetFeature(r)) continue; heard = true; if (r[0] == 8 && r[1] == command && (n != Settings || r[152] == 0xA5)) return r.Take(n).ToArray(); }
            if (heard) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        protected override MouseProfile Values()
        {
            var p = new MouseProfile(); block = Block(Bank, Settings); if (block[9] != 0x13) throw new Refused(); // other makers use the same receiver
            var id = Short(1); int m = Array.IndexOf(Ids, new string(id.Skip(2).Take(4).Select(x => (char)x).ToArray())); if (m < 0) throw new Refused(); m910 = m == 1;
            if (Wireless && Short(0x80)[2] != 1) throw new Exception("마우스 응답 없음"); // the receiver answers for a sleeping mouse, but changes would be lost
            int stage = (block[0x0B] >> 4) - 1, rate = block[0x0A] & 15; if (stage < 0 || stage > 4 || rate < 1 || rate > 4) throw new Refused(); int i = block[0x0D + 2 * stage] - 1; if (i < 0 || i >= Dpis.Length) throw new Refused();
            p.DPI = X = Y = Dpis[i]; p.Polling = 125 << rate - 1; Describe("redragon-" + (m910 ? "m910" : "m690"), !m910, Dpis, new[] { 125, 250, 500, 1000 }, p.Polling); return p;
        }
        /// <summary>Through the receiver the level itself. On the cable only 1 for charging, which leaves the level unknown, or 2 for full.</summary>
        public override Power Battery() { var r = Short(0x90); if ((r[2] & 1) == 1 != Wireless) return null; return Wireless ? Power.Of(r[3]) : r[3] == 2 ? Power.Of(100, false) : null; }
        void Put(byte[] v, bool settings) { var q = new byte[520]; v.CopyTo(q, 0); q[3] = (byte)(v.Length - 8); if (!settings) q[v.Length] = 0xA5; if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(200); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var v = (byte[])block.Clone(); v[0x0A] = (byte)(v[0x0A] & 0xF0 | Array.IndexOf(new[] { 125, 250, 500, 1000 }, w.Polling) + 1); v[0x0D + 2 * ((v[0x0B] >> 4) - 1)] = (byte)(Array.IndexOf(Dpis, w.DPI) + 1);
            var keys = Block((byte)(Bank + 1), Buttons); Put(v, true); Put(keys, false); // the mouse expects both, so the buttons go back as they were read
            if (!Block((byte)(Bank + 1), Buttons).Where((x, i) => i != 3).SequenceEqual(keys.Where((x, i) => i != 3))) throw new Exception("설정 적용 확인 실패");
        }
    }

    /// <summary>M719RGB-PRO and AQIRYS Polaris. Every message and every stored record adds up to 55 (hex).</summary>
    public class RedragonCompX : MakerMouse
    {
        static readonly byte[] M719 = { 0x04, 0x06, 0x08, 0x0B, 0x0D, 0x0F, 0x12, 0x14, 0x16, 0x19, 0x1B, 0x1D, 0x20, 0x22, 0x24, 0x27, 0x29, 0x2B, 0x2E, 0x30, 0x32, 0x34, 0x37, 0x39, 0x3B, 0x3E, 0x40, 0x42, 0x45, 0x47, 0x49, 0x4C, 0x4E, 0x50, 0x53, 0x55, 0x57, 0x5A, 0x5C, 0x5E, 0x61, 0x63, 0x65, 0x68, 0x6A, 0x6C, 0x6F, 0x71, 0x73 }; // 200, 300 ... 5000 DPI
        static readonly int[] PolarisDpi = Steps(100, 3000, 100).Concat(new[] { 3200, 3600, 4000, 4800, 5000, 5500, 6000, 6400, 6600, 7000, 7200, 7300, 7400, 7500, 8000, 8500, 9000, 9600, 10000, 11000, 12000, 13000, 14000, 15000, 16000 }).ToArray();
        static readonly byte[] PolarisCode = { 0x00, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x10, 0x11, 0x12, 0x13, 0x14, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x1D, 0x1E, 0x1F, 0x20, 0x21, 0x23, 0x26, 0x2A, 0x2F, 0x39, 0x3B, 0x41, 0x47, 0x4C, 0x4F, 0x53, 0x56, 0x57, 0x58, 0x59, 0x5F, 0x65, 0x6B, 0x73, 0x77, 0x83, 0x8F, 0x9B, 0xA7, 0xB3, 0xBD };

        readonly IPipe ear; readonly int size; int patience = 900; bool greeted, told; int slotAt;
        public RedragonCompX(IBus bus, Device d) : base(bus, d, d.Input == 17)
        {
            if (d.Input == 17) { ear = pipe; size = 17; return; } // both on one interface
            try
            {
                var l = bus.List().Where(x => x.Vendor == d.Vendor && x.Product == d.Product && x.Page == 0xFF01 && x.Usage == 1 && x.Input == 17).ToList(); if (l.Count > 1) l = l.Where(x => Unit(x) == Unit(d)).ToList();
                if (l.Count != 1) throw new Exception("마우스 응답 없음"); size = l[0].Input; ear = bus.Open(l[0], true);
            }
            catch { pipe.Dispose(); throw; }
        }
        static string Unit(Device d) { var m = Regex.Match(d.Path, @"^(.*?)(&col\w\w)?#([^&#]+&[^&#]+)", RegexOptions.IgnoreCase); return (m.Groups[1].Value + m.Groups[3].Value).ToLowerInvariant(); }
        public override void Dispose() { try { if (told) Send(2, 0, 1, 0); } catch { } if (ear != null && ear != pipe) ear.Dispose(); base.Dispose(); }
        bool Polaris { get { return dev.Product < 0xFA7E; } } bool Wireless { get { return dev.Product == 0xFA7E || dev.Product == 0xFA0F; } }
        protected override string Name { get { return Polaris ? "AQIRYS Polaris" : "Redragon M719RGB-PRO"; } } protected override string Url { get { return Polaris ? "https://aqirys.com/" : RedragonMakers.Url; } }

        /// <summary>q[0] is the report number, then command, status, address (high byte first), length and data.</summary>
        void Send(byte command, int at, int n, params byte[] v)
        {
            bool ok = command >= 1 && command <= 4 || command == 8 || command == 7 && (at == 0 || at == 0x0A && Polaris || at == slotAt && at >= 0x0C); if (!ok) throw new Exception("Command not allowed"); // 9 would restore the factory settings
            var q = new byte[dev.Feature]; q[0] = 8; q[1] = command; q[3] = (byte)(at >> 8); q[4] = (byte)at; q[5] = (byte)n; v.CopyTo(q, 6); q[16] = Rest(q.Take(16)); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음");
        }
        static byte Rest(IEnumerable<byte> b) { return (byte)(0x55 - b.Sum(x => x)); }
        byte[] Ask(byte command, int at, int n, params byte[] v)
        {
            Send(command, at, n, v); var until = DateTime.UtcNow.AddMilliseconds(patience);
            for (int i = 0; i < 400; i++) { int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; byte[] r; try { r = ear.Read(size, left); } catch { break; } if (r[0] == 9 && r[1] == command && Rest(r.Take(16)) == r[16] && (command < 7 || (r[3] << 8 | r[4]) == at)) return r; }
            throw new Exception("마우스 응답 없음");
        }
        byte[] Get(int at, int n) { var r = Ask(8, at, n); if (r[2] != 0 || r[5] < n) throw new Refused(); return r.Skip(6).Take(n).ToArray(); }
        void Put(int at, params byte[] v)
        {
            v = v.Concat(new[] { Rest(v) }).ToArray(); for (int i = 1; i <= 4; i++) { byte state = Ask(7, at, v.Length, v)[2]; Settle.For(15 * i); if (state == 0) return; if (state != 1) throw new Refused(); } // 1: busy
            throw new Exception("마우스 응답 없음");
        }
        void Greet()
        {
            if (Wireless) { var s = Ask(3, 0, 0); if (s[2] != 0 || s[6] == 0 && (s[5] == 0 || s[5] == 1)) throw new Exception("마우스 응답 없음"); } if (greeted) return;
            byte[] r; try { r = Ask(1, 0, 4, 0x17, 0x2A, 0x3D, 0x50); } catch { greeted = true; return; } // some receivers skip this
            byte first = (byte)((Polaris ? 7 : 5) + 0x17 + 0x2A), last = unchecked((byte)(0x17 + 4 * 0x50)), third = unchecked((byte)(0x50 + 3 * 0x3D)); if (r[2] != 0 || r[6] != first || r[7] != 0x3D + 2 * 0x2A || r[8] != third || r[9] != last) throw new Refused();
            Send(2, 0, 1, 1); told = greeted = true; // says that a program is listening; taken back in Dispose
        }
        /// <summary>Steps of 10 %. The top bit or the next byte says charging; on the cable a 0 there means nothing.</summary>
        public override Power Battery()
        {
            patience = 450; try { var r = Ask(4, 0, 0); if (r[2] != 0) return null; bool? on = r[7] == 1 || r[6] > 0x7F ? true : r[7] == 0 && Wireless ? false : (bool?)null; return Power.Of((r[6] & 0x7F) * 10, on); } finally { patience = 900; }
        }
        int Decode(byte code, byte high)
        {
            if (Polaris) { int k = Array.IndexOf(PolarisCode, code); if (k < 0 || high != 0) throw new Refused(); return PolarisDpi[k]; }
            int i = Array.IndexOf(M719, code); if (i < 0 || high > 1) throw new Refused(); return (i + 2) * 100 << high;
        }
        protected override MouseProfile Values()
        {
            Greet(); var p = new MouseProfile(); var h = Get(0, 6); for (int i = 0; i < 6; i += 2) if ((byte)(h[i] + h[i + 1]) != 0x55) throw new Refused();
            if (!new byte[] { 1, 2, 4, 8 }.Contains(h[0]) || h[2] < 1 || h[2] > (Polaris ? 7 : 5) || h[4] >= h[2]) throw new Refused(); p.Polling = 1000 / h[0]; slotAt = 0x0C + 4 * h[4];
            var s = Get(slotAt, 4); if (Rest(s) != 0) throw new Refused(); X = Decode(s[0], s[2]); Y = Decode(s[1], s[2]); p.DPI = X;
            bool lod = false; if (Polaris) { var l = Get(0x0A, 2); lod = (byte)(l[0] + l[1]) == 0x55 && (l[0] == 1 || l[0] == 2); if (lod) p.LOD = l[0] - 1; }
            Describe((Polaris ? "aqirys-" : "redragon-") + dev.Product.ToString("x4"), false, Polaris ? PolarisDpi : Steps(200, 5000, 100).Concat(Steps(5200, 10000, 200)), new[] { 125, 250, 500, 1000 }, p.Polling, lod ? new[] { "1 mm", "2 mm" } : null); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { byte high = (byte)(!Polaris && w.DPI > 5000 ? 1 : 0), c = Polaris ? PolarisCode[Array.IndexOf(PolarisDpi, w.DPI)] : M719[(w.DPI >> high) / 100 - 2]; Put(slotAt, c, c, high); }
            if (w.Polling != now.Polling) Put(0, (byte)(1000 / w.Polling)); if (Info.Lods != null && w.LOD != now.LOD) Put(0x0A, (byte)(w.LOD + 1));
        }
    }

    /// <summary>Simulated Redragon mice. Memory holds the settings; Log holds what was sent, report number first.</summary>
    public class SimRedragon : IFake, IBus
    {
        public int Pid, Cell, Plug; public bool On = true, Deaf, Linked = true; public byte[] Memory = new byte[0x600]; public string Id = "2945"; public List<string> Log = new List<string>(); public bool Open5;
        public SimRedragon(int pid)
        {
            Pid = pid; Cell = pid == 0x2F ? 99 : pid == 0x2E ? 1 : 8; if (Kind == 0) { new byte[] { 1, 0, 1, 0 }.CopyTo(Memory, 0x2A); for (int i = 0; i < 5; i++) Memory[0x32 + 2 * i] = 1; Memory[0x102] = 2; for (int i = 0; i < 5; i++) new byte[] { 1, (byte)(18 + i * 9), 0, (byte)(18 + i * 9), 0 }.CopyTo(Memory, 0x104 + 6 * i); } // second profile, third stage
            else if (Kind == 1) { for (int i = 0; i < 154; i++) Memory[i] = (byte)i; for (int i = 0; i < 88; i++) Memory[0x200 + i] = (byte)(200 - i); Memory[0] = Memory[0x200] = 8; Memory[1] = (byte)(pid == 0x2F ? 0x21 : 0x11); Memory[0x201] = (byte)(Memory[1] + 1); Memory[9] = 0x13; Memory[10] = 0x44; Memory[11] = 0x25; Memory[152] = 0xA5; for (int i = 0; i < 5; i++) Memory[13 + 2 * i] = (byte)(i + 2); }
            else { new byte[] { 1, 0x54, 3, 0x52, 1, 0x54, 0, 0x55, 0, 0x55, 2, 0x53 }.CopyTo(Memory, 0); foreach (int i in new[] { 0, 1, 2, 3, 4 }) { byte c = new byte[] { 0x12, 0x24, 0x37, 0x49, 0x6F }[i]; if (pid < 0xFA7E) c = 0x12; new byte[] { c, c, 0, (byte)(0x55 - 2 * c) }.CopyTo(Memory, 12 + 4 * i); } }
        }
        int Kind { get { return Pid > 0xFC00 ? 0 : Pid < 0x100 ? 1 : 2; } }
        public Device Device { get { return Kind == 0 ? new Device { Path = "sim-redragon", Name = "Redragon", Vendor = 0x04D9, Product = Pid, Page = 0xFFA0, Usage = 1, Feature = 16 } : Kind == 1 ? new Device { Path = "sim-redragon", Name = "Redragon", Vendor = 0x258A, Product = Pid, Page = 0xFF00, Usage = 1, Feature = 520 } : new Device { Path = @"\\?\hid#vid_25a7&mi_01&col05#8&1a&0&0004#x", Name = "2.4G Receiver", Vendor = 0x25A7, Product = Pid, Page = 0xFF02, Usage = 2, Feature = 17 }; } }
        public Device Ear { get { return new Device { Path = @"\\?\hid#vid_25a7&mi_01&col04#8&1a&0&0003#x", Name = "2.4G Receiver", Vendor = 0x25A7, Product = Pid, Page = 0xFF01, Usage = 1, Input = 17 }; } }
        // the CompX mice answer on a second interface, so for them this is also the bus
        public List<Device> List() { return new List<Device> { Ear, Device }; } public IPipe Open(Device d, bool overlapped) { return new P { s = this, ear = d.Page == 0xFF01 }; }
        public IPipe Open() { return new P { s = this }; } readonly Queue<byte[]> answers = new Queue<byte[]>();
        class P : IPipe
        {
            public SimRedragon s; public bool ear; byte[] last = new byte[520]; public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output report"); }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (!ear || s.answers.Count == 0) throw new Exception("HID timeout"); return s.answers.Dequeue(); }
            public bool GetFeature(byte[] b) { if (!s.On || s.Kind == 2 || s.Kind == 1 && (last[0] != b[0] || b[0] == 5 && b.Length != 8)) return false; Array.Copy(last, b, b.Length); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 0, Math.Min(17, m.Length))); if (!s.On) return false; var a = s.Memory; if (m.Length != s.Device.Feature) return false;
                if (s.Kind == 0)
                {
                    int at = m[2] | m[3] << 8; if (m[0] != 2) return false; if (m[1] == 0xF5) s.Open5 = m[2] == 0; else if (m[1] == 0xF3) { if (!s.Open5 || m[4] > 8) return false; if (!s.Deaf) Array.Copy(m, 8, a, at, m[4]); }
                    else if (m[1] == 0xF2) { last = new byte[16]; new byte[] { 2, 8, m[2], (byte)((s.Pid == 0xFC7A || s.Pid == 0xFC61 ? 0x32 : 0x60) + m[3]), m[4], 0, 0xFA, 0xFA }.CopyTo(last, 0); Array.Copy(a, at, last, 8, m[4]); } else if (m[1] != 0xF1 || m[2] != 2) return false; return true;
                }
                if (s.Kind == 1)
                {
                    if (m[0] == 8) { bool keys = m[1] == a[0x201]; int n = keys ? 88 : 154; if (m[3] != n - 8 || keys && m[88] != 0xA5) return false; if (!s.Deaf) { Array.Copy(m, 0, a, keys ? 0x200 : 0, n); } return true; }
                    last = new byte[520]; if (m[1] == a[1]) Array.Copy(a, 0, last, 0, 154); else if (m[1] == a[0x201]) Array.Copy(a, 0x200, last, 0, 88); else { last[0] = 5; last[1] = m[1]; if (m[1] == 1) for (int i = 0; i < 4; i++) last[2 + i] = (byte)s.Id[i]; else if (m[1] == 0x80) { last[2] = (byte)(s.Linked ? 1 : 0); last[3] = 1; } else if (m[1] == 0x90) { last[2] = (byte)(s.Pid == 0x2F ? 0x11 : 0x10); last[3] = (byte)s.Cell; } else return false; } return true;
                }
                if (m[0] != 8 || (byte)m.Sum(x => x) != 0x55) return true; var r = (byte[])m.Clone(); r[0] = 9; int e = m[3] << 8 | m[4]; if (m[1] == 3) { r[5] = 1; r[6] = (byte)(s.Linked ? 1 : 0); } else if (!s.Linked || m[1] == 2) return true;
                else if (m[1] == 1) { r[6] = (byte)((s.Pid < 0xFA7E ? 7 : 5) + m[7] + m[6]); r[7] = (byte)(m[8] + 2 * m[7]); r[8] = (byte)(m[9] + 3 * m[8]); r[9] = (byte)(m[6] + 4 * m[9]); } else if (m[1] == 4) { r[5] = 2; r[6] = (byte)s.Cell; r[7] = (byte)s.Plug; } else if (m[1] == 8) Array.Copy(a, e, r, 6, m[5]); else if (m[1] == 7) { if (!s.Deaf) Array.Copy(m, 6, a, e, m[5]); } else return true;
                r[16] = 0; r[16] = (byte)(0x55 - r.Sum(x => x)); var note = new byte[17]; note[0] = 10; s.answers.Enqueue(note); s.answers.Enqueue(r); return true;
            }
        }
    }
}
