using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Keychron's mice, by the number they show on a cable. Their receivers are left out: keyboards use the same ones.</summary>
    public static class KeychronMice
    {
        /// <summary>Codes and Levels name lift-off heights in tenths of a millimetre; a firmware uses one or the other.</summary>
        public class Model { public string Name; public int Min, Max, Top; public Dictionary<int, int> Codes = new Dictionary<int, int>(), Levels = new Dictionary<int, int>(); public bool Plain; }
        // name : lowest DPI - highest DPI : rate : A or B lift-off heights, N no sensor options at all
        const string list = "d033:M3:100-26000:1:B|d035:M1:100-26000:1:B|d036:M3 Mini:100-26000:1:B|d03b:M2:100-26000:1:B|d03d:M2 Mini:100-26000:1:B|d03f:M6:100-26000:1:B|d043:M4:100-26000:1:B|d044:M7:100-26000:1:B|d048:M5 8K:50-30000:8:A|d049:M6 8K:50-30000:8:A|d04a:M3 KM:50-26000:1:B|d04c:M3 Combo:50-12000:1:N|d04d:M2 Mini Combo:50-26000:1:B|d04e:M3 Combo:50-12000:1:N|d04f:M3 Mini:50-12000:1:N"
            + "|d050:M3 8K:50-30000:8:A|d051:M3 Mini 8K:50-30000:8:A|d052:M2 8K:50-30000:8:A|d053:M4 8K:50-30000:8:A|d054:M1 8K:50-30000:8:A|d055:M2 Mini 8K:50-30000:8:A|d056:M7 8K:50-30000:8:A|d058:BM22:100-2400:1:N|d059:M1:100-26000:1:B|d060:M6:100-26000:1:A|d061:BM24:100-2400:1:N|d062:BM25:100-2400:1:N|d063:BM26:100-2400:1:N|d064:M6:50-12000:1:N|d067:M6 SE:50-12000:1:N|d068:M5:50-12000:1:N|d069:M7:50-12000:1:N|d06b:LM7:50-26000:8:B|d06c:LM7 Ultra:50-30000:8:A|d06d:G4:50-30000:8:A|d06e:G3:50-30000:8:A|d06f:G5:50-30000:8:A"
            + "|d070:BM27:100-2400:1:N|d073:M5 SE:100-2400:1:N|d074:G3 HE:50-30000:8:A|d075:M8:50-30000:8:A|d076:M3 V2:50-26000:8:B|d079:BM28:100-2400:1:N|d080:G4 HE:50-30000:8:A|d082:BM28 8K:50-6000:8:N|d083:G3 HE:50-40000:8:C|d084:T1 HE:100-2400:1:N|d085:JamesDonkey RSR7 Ultra+:50-30000:8:A|d086:G6 HE 8K:50-40000:8:D|d087:G5 HE:50-40000:8:A|d08a:M6 HE 8K:50-30000:8:A|d08c:G10 HE:50-30000:8:A|d091:M8 HE:50-30000:8:A|d092:G9 HE 8K:50-30000:8:A|d09d:G6 HE 8K:50-40000:8:D|d0a2:G6 HE 8K:50-40000:8:D|d0a3:G3 HE:50-40000:8:D";
        public static readonly Dictionary<int, Model> Main = Load();
        static Dictionary<int, Model> Load()
        {
            var t = new Dictionary<int, Model>();
            foreach (var x in list.Split('|'))
            {
                var p = x.Split(':'); var r = p[2].Split('-'); var m = new Model { Name = p[1].StartsWith("James") ? p[1] : "Keychron " + p[1], Min = int.Parse(r[0]), Max = int.Parse(r[1]), Top = int.Parse(p[3]) * 1000, Plain = p[4] == "N" }; char k = p[4][0];
                if (k != 'N' && k != 'D') { m.Codes[1] = 10; m.Codes[2] = 20; if (k != 'B') m.Codes[3] = 7; } m.Levels = m.Codes; if (k == 'C') m.Levels = new Dictionary<int, int> { { 2, 9 }, { 3, 12 }, { 4, 14 }, { 5, 16 } }; if (k == 'D') m.Levels = Enumerable.Range(1, 11).ToDictionary(i => i, i => i + 6); t[Convert.ToInt32(p[0], 16)] = m;
            }
            return t;
        }
        /// <summary>The 4K mice and the two Air models speak another protocol.</summary>
        public static readonly Dictionary<int, string> Wired = new Dictionary<int, string> { { 0xD040, "M4 4K" }, { 0xD046, "M6 4K" }, { 0xD03C, "M3 4K" }, { 0xD037, "M3 Mini 4K" }, { 0xD041, "M3 Mini 4K" }, { 0xD045, "M2 4K" }, { 0xD077, "G3 Air" }, { 0x2801, "LM7 Air" } };
        public static bool IsAir(int id) { return id == 0xD077 || id == 0x2801; }
        public static bool IsNew(Device d) { return d.Page == 0xFFC1 && d.Usage == 1 && d.Input == 64 && d.Output == 64; }
        static bool IsOld(Device d) { return d.Page == 0x8C && d.Usage == 1 && d.Feature == 65 && (d.FeatureIds.Length == 0 || d.FeatureIds.Contains(0x51)); }
        public static bool HasMain(Device d) { return d.Vendor == 0x3434 && Main.ContainsKey(d.Product) && (IsNew(d) || IsOld(d)); }
        public static bool HasWired(Device d) { return d.Vendor == 0x3434 && Wired.ContainsKey(d.Product) && d.Page == 0xFF0A && d.Usage == 1 && d.Input == 65 && d.Output == 65; }
    }

    public static class KeychronMouseMakers
    {
        public const string Url = "https://launcher.keychron.com/";
        public static readonly Maker[] List =
        {
            new Maker { Owns = KeychronMice.HasMain, Air = d => false, Open = (b, d) => new KeychronMouse(b, d) },
            new Maker { Owns = KeychronMice.HasWired, Air = d => false, Open = (b, d) => new KeychronWired(b, d) },
            // the Nape Pro trackball has a VIA interface like the keyboards, but its pointer settings are what this page is for
            new Maker { Owns = d => d.Vendor == 0x3434 && d.Product == 0x0440 && d.IsVia, Air = d => false, Open = (b, d) => new KeychronNape(b, d) },
        };
    }

    /// <summary>Most of them. Newer firmware takes reports B3 (63 bytes) and B5 (20 bytes) and answers on B4 and B6; older firmware takes the same commands in feature report 51.</summary>
    public class KeychronMouse : MakerMouse
    {
        readonly KeychronMice.Model model; readonly bool old; int version, mode, stage, set; byte[] v, s, xy, sets, he; int[] flags; int[] heights = new int[0];
        public KeychronMouse(IBus bus, Device d) : base(bus, d, KeychronMice.IsNew(d)) { old = !KeychronMice.IsNew(d); model = KeychronMice.Main[d.Product]; }
        protected override string Name { get { return model.Name; } } protected override string Url { get { return KeychronMouseMakers.Url; } }
        static readonly int[] Hz = { 125, 500, 1000, 2000, 4000, 8000 };
        /// <summary>A change is answered by its own number, or by E4, a result (0 is good) and its number.</summary>
        byte[] Ask(bool big, params byte[] c)
        {
            bool read = (old ? new[] { 6, 7 } : big ? new[] { 6, 0x49, 0x65 } : new[] { 2, 0x4B }).Contains(c[0]), write = (old ? new[] { 0x40, 0x42, 0x43 } : big ? new[] { 0x48, 0x55 } : new[] { 0x40, 0x41, 0x42, 0x43, 0x4A, 0x0A }).Contains(c[0]); if (!read && !write) throw new Exception("Command not allowed");
            if (old)
            {
                var f = new byte[dev.Feature]; f[0] = 0x51; c.CopyTo(f, 1); if (!pipe.SetFeature(f)) throw new Exception("마우스 응답 없음");
                for (int i = 0; i < 6; i++) { Settle.For(i == 0 ? 10 : 50); var a = new byte[dev.Feature]; a[0] = 0x51; if (pipe.GetFeature(a) && (a[1] == c[0] || write)) return a.Skip(1).ToArray(); } // what a change is answered with is not known; reading back decides
                throw new Exception("마우스 응답 없음");
            }
            var q = new byte[dev.Output]; q[0] = (byte)(big ? 0xB3 : 0xB5); c.CopyTo(q, 1); pipe.Write(q); var r = Wait(c[0] == 0x65 ? 200 : 1200, x => x[0] == (big ? 0xB4 : 0xB6) && (x[1] == c[0] || write && x[1] == 0xE4 && x[3] == c[0])); if (r[1] == 0xE4 && r[2] != 0) throw new Refused(); return r.Skip(1).ToArray();
        }
        static int Word(byte[] a, int at) { return a[at] | a[at + 1] << 8; }
        static void Put(byte[] a, int at, int v) { a[at] = (byte)v; a[at + 1] = (byte)(v >> 8); }
        bool Has(int flag, int bit) { return (flags[flag] & bit) != 0; }
        bool Far { get { return Has(3, 0x10); } }
        int Height { get { return Far ? s[61] & 15 : s[15] & 3; } }
        /// <summary>Status: profile, then stage (low half) and rate step (high half) for cable, 2.4 GHz and Bluetooth, five DPI values from 5, lift-off and switches at 15, stages in use at 16; newer firmware adds limits from 40 and the rate steps from 43.</summary>
        protected override MouseProfile Values()
        {
            v = old ? Ask(false, 6) : Ask(false, 2, 0); version = Word(v, 1); mode = v[9] & 7; if (mode > 2) throw new Refused(); s = old ? Ask(false, 7) : Ask(true, 6); flags = old ? new int[4] : version >= 6 ? new int[] { v[11], v[12], v[13], v[15] } : new int[] { s[26], s[53], s[60], 0 };
            int link = 2 + mode, n = s[16] == 0 ? 5 : s[16], min = model.Min, max = model.Max, step = 50; if (Has(0, 8)) { if (Word(s, 40) > min) max = Word(s, 40); if (s[42] >= 10 && min % s[42] == 0) step = s[42]; }
            xy = Has(2, 1) ? Ask(true, 0x49) : null; if (xy != null) n = xy[4] == 0 ? 5 : xy[4]; stage = (xy == null ? s[link] : xy[1 + mode]) & 15; if (n > 5 || stage >= n) throw new Refused(); X = Word(xy ?? s, 5 + stage * 2); Y = xy == null || !Split ? X : Word(xy, 21 + stage * 2); if (X < min || X > max || Y < min || Y > max) throw new Refused();
            var p = new MouseProfile { DPI = X }; sets = Has(2, 2) ? Ask(false, 0x4B) : null; set = mode == 1 ? 1 : 0; int gear = sets == null ? s[link] >> 4 : sets[1 + set], held = sets == null ? (old ? 3 : s[49]) : sets[3 + set]; var gears = Gears(); if (held == 0) held = 6; if (held > 6 || gear >= held || gears[gear] >= Hz.Length) throw new Refused(); p.Polling = Hz[gears[gear]];
            var rates = gears.Take(held).Where(g => g < Hz.Length && Hz[g] <= model.Top).Select(g => Hz[g]).ToArray(); bool still = old || mode == 2; // old firmware does not tell its steps, and those for Bluetooth cannot be set
            var known = Far ? model.Levels.OrderBy(k => k.Key).Take(s[61] >> 4 == 0 ? 99 : s[61] >> 4).ToList() : model.Codes.ToList(); known = known.OrderBy(k => k.Value).ToList(); heights = known.Select(k => k.Key).ToArray(); int h = Array.IndexOf(heights, Height); bool high = h >= 0 && heights.Length < 6 && heights.Length > 1; if (high) p.LOD = h;
            if (!model.Plain) { p.Motion = (s[15] & 16) != 0; p.Hyper = (s[15] & 4) != 0; p.Snap = (s[15] & 8) != 0; } bool safe = dev.Product == 0xD060 && !old && !Has(0, 8) && !Has(2, 3) && !Far && s[2] == s[3] && s[2] == s[4]; // confirmed on this mouse, with exactly the bytes that are sent in this state
            Describe("keychron-" + dev.Product.ToString("x4") + (old ? "-old" : ""), safe, Steps(min, max, step), still ? new int[0] : rates, p.Polling, high ? known.Select(k => (k.Value / 10.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " mm").ToArray() : null, model.Plain ? null : Three, false, still ? "이 모델의 폴링레이트는 보기만 됩니다. 나머지 값은 바꿀 수 있습니다." : null); More(safe); return p;
        }
        public static readonly int[] Rests = Extra.Minutes(1, 3, 5, 10, 15, 30, 60, 120, 240); public static readonly string[] Speeds = { "Standard", "20K FPS" };
        /// <summary>Old firmware has no sleep command. On the confirmed mouse only what was confirmed there is offered.</summary>
        void More(bool safe)
        {
            Offer("debounce", s[17], Extra.Range(0, 20), n => Ask(false, 0x43, (byte)n)); he = null; if (old) return; Offer("sleep", s[18] * 60, Rests, n => Ask(false, 0x0A, 1, (byte)(n / 60))); if (safe) return;
            if (!model.Plain && Has(0, 0x80)) Offer("mode", s[52] & 1, Extra.OffOn, n => { s[52] = (byte)(s[52] & ~1 | n); Options(); }, Speeds);
            if (!model.Plain && Has(1, 4)) Offer("angle", (sbyte)s[55], Extra.Range(-90, 90), n => { var q = new byte[20]; q[0] = 0x42; q[9] = 2; q[10] = (byte)n; Ask(false, q); }); // the zeros leave the other options alone
            if (!Has(1, 0x68)) return; byte[] a; try { a = Ask(true, 0x65); } catch { return; } if (a[1] != 2 || a[2] + a[24] != 2 || a[2] == 1) return; he = a;
            foreach (string c in Sides)
            {
                int at = Side(c), act = Word(he, at + 5), rt = Word(he, at + 13), kind = he[at + 12]; if ((kind & 15) != 2 || kind > 0x1F || act < 10 || act > 60 || act % 5 != 0 || rt < 5 || act + rt > 65 || rt % 5 != 0) continue; // only while the magnetic switch is in use
                Offer("act" + c, act / 5 - 1, Extra.Range(1, 11), null); Offer("rapid" + c, kind >> 4, Extra.OffOn, null); Offer("rt" + c, rt / 5, Extra.Range(1, 11), null);
            }
        }
        static readonly string[] Sides = { "L", "R" };
        /// <summary>The reply holds 22 bytes per button: number (0 left, 2 right), travel for the click at 5 and for its end at 7, how deep it is now at 10, kind of switch and rapid trigger at 12, rapid trigger distances at 13 and 15.</summary>
        int Side(string c) { return he[2] == (c == "L" ? 0 : 2) ? 2 : 24; }
        /// <summary>All of it goes out in one message, as click point and rapid trigger depend on each other: together they may not exceed the way of the button.</summary>
        void Buttons(MouseProfile w, MouseProfile now)
        {
            if (he == null) return; bool any = false;
            foreach (string c in Sides)
            {
                int act = w.Ask("act" + c, 0), rapid = w.Ask("rapid" + c, 0), rt = w.Ask("rt" + c, 0); if (act == 0 || act == now.Ask("act" + c, 0) && rapid == now.Ask("rapid" + c, 0) && rt == now.Ask("rt" + c, 0)) continue;
                int at = Side(c), way = act * 5 + 5; if (act != now.Ask("act" + c, 0)) { Put(he, at + 5, way); Put(he, at + 7, Math.Max(5, way - 10)); } he[at + 12] = (byte)(he[at + 12] & 15 | rapid << 4); Put(he, at + 13, rt * 5); Put(he, at + 15, rt * 5); any = true;
            }
            if (!any) return; var q = new byte[63]; q[0] = 0x55; q[1] = 2; Array.Copy(he, Side("L"), q, 2, 17); Array.Copy(he, Side("R"), q, 24, 17); Ask(true, q);
        }
        /// <summary>All sensor options travel together, so the ones that were not changed go back as they were read.</summary>
        void Options() { var o = new byte[20]; byte h = (byte)Height; o[0] = 0x42; o[1] = Far ? (byte)0 : h; o[2] = On((s[15] & 4) != 0); o[3] = On((s[15] & 8) != 0); o[4] = On((s[15] & 16) != 0); o[6] = (byte)((s[15] & 0x40) != 0 ? 2 : 1); if (!old) { o[8] = (byte)((s[52] & 1) != 0 ? 2 : 1); if (Far) o[11] = h; } Ask(false, o); }
        /// <summary>Both replies were read with the settings. Older firmware tells it with the version (1 charging, 2 full), newer in the status, where the top bit is for charging.</summary>
        public override Power Battery() { return old ? Power.Of(v[10], (v[11] & 3) < 3 ? (v[11] & 3) == 1 : (bool?)null) : Power.Of(s[19] & 0x7F, (s[19] & 0x80) != 0); }
        /// <summary>Since protocol 6 the marks for separate axes share one byte.</summary>
        bool Split { get { return version >= 6 ? (xy[37] >> stage & 1) != 0 : xy[37 + stage] != 0; } }
        byte[] Gears() { return old ? new byte[] { 0, 1, 2 } : sets == null ? s.Skip(43).Take(6).ToArray() : sets.Skip(5 + set * 6).Take(6).ToArray(); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            foreach (string c in Sides) if (w.Ask("act" + c, 0) * 5 + 5 + w.Ask("rt" + c, 0) * 5 > 65) throw new Exception("프로필 값이 올바르지 않습니다.");
            if (w.DPI != now.DPI)
            {
                if (xy == null) { var q = new byte[20]; q[0] = 0x40; for (int i = 0; i < 3; i++) q[1 + i] = (byte)(s[2 + i] & 15); Array.Copy(s, 5, q, 4, 10); Put(q, 4 + stage * 2, w.DPI); q[14] = s[16] == 0 ? (byte)5 : s[16]; Ask(false, q); }
                else { var q = new byte[63]; Array.Copy(xy, 1, q, 1, version >= 6 ? 37 : 44); q[0] = 0x48; if (version >= 6) for (int i = 1; i < 4; i++) q[i] &= 15; if (q[4] == 0) q[4] = 5; Put(q, 5 + stage * 2, w.DPI); Put(q, 21 + stage * 2, w.DPI); Ask(true, q); }
            }
            if (w.Polling != now.Polling) // only moves to a step that already holds the rate
            {
                int g = Array.IndexOf(Gears(), (byte)Array.IndexOf(Hz, w.Polling)); if (old || mode == 2 || g < 0) throw new Exception("Command not allowed"); var q = new byte[20];
                if (sets == null) { q[0] = 0x41; q[1] = (byte)(set == 0 ? g : s[2] >> 4); q[2] = (byte)(set == 1 ? g : s[3] >> 4); Array.Copy(s, 43, q, 3, 6); q[9] = s[49] == 0 ? (byte)6 : s[49]; } else { Array.Copy(sets, 1, q, 1, 16); q[0] = 0x4A; q[1 + set] = (byte)g; for (int i = 3; i < 5; i++) if (q[i] == 0) q[i] = 6; }
                Ask(false, q); Settle.For(200);
            }
            Buttons(w, now); if (model.Plain || !(Info.Lods != null && w.LOD != now.LOD) && w.Motion == now.Motion && w.Hyper == now.Hyper && w.Snap == now.Snap) return;
            if (Info.Lods != null) { if (Far) s[61] = (byte)(s[61] & 0xF0 | heights[w.LOD]); else s[15] = (byte)(s[15] & ~3 | heights[w.LOD]); } s[15] = (byte)(s[15] & ~0x1C | (w.Hyper ? 4 : 0) | (w.Snap ? 8 : 0) | (w.Motion ? 16 : 0)); Options();
        }
        static byte On(bool b) { return (byte)(b ? 1 : 2); }
    }

    /// <summary>The 4K mice and, with other blocks, the G3 Air and LM7 Air. A whole block is read, changed and written back, then saved.</summary>
    public class KeychronWired : MakerMouse
    {
        readonly bool air; byte[] main, system; bool two; public KeychronWired(IBus bus, Device d) : base(bus, d, true) { air = KeychronMice.IsAir(d.Product); }
        protected override string Name { get { return "Keychron " + KeychronMice.Wired[dev.Product]; } } protected override string Url { get { return KeychronMouseMakers.Url; } }
        /// <summary>64 bytes: a command spread over 0, 2 and 3, data from 4, and a last byte that makes the sum A1. The answer repeats bytes 0 and 3. The low half of byte 2 and up counts the data.</summary>
        byte[] Ask(int a, int b, int c, byte[] block = null, int ms = 1500)
        {
            int id = a << 16 | b << 8 | c; bool read = id == 0x008100 || id == 0x018101 || id == 0x048101 || id == 0x048303, write = id == 0x0A8101 || block != null && (air ? id == 0x04BC02 || id == 0x049804 || id == 0x04A004 : id == 0x04B502); if (!read && !write) throw new Exception("Command not allowed");
            var q = new byte[65]; if (block != null) Array.Copy(block, 4, q, 5, b & 0x7F); q[1] = (byte)a; q[3] = (byte)b; q[4] = (byte)c; q[64] = (byte)(0xA1 - q.Take(64).Sum(v => v)); pipe.Write(q); return Wait(ms, x => (x[1] & 0xBF) == a && (x[4] == c || a == 0x0A) && (a != 1 || x[3] != 0x8E && x[3] != 0x98 && x[3] != 0x99)).Skip(1).ToArray();
        }
        static readonly int[] Hz = { 125, 500, 1000, 2000, 4000, 8000 }; int stage;
        int Table { get { return air ? 15 : 8; } }
        static int Used(int mask) { int n = 0; while (n < 8 && mask == (mask | 1 << n)) n++; return mask == (1 << n) - 1 ? n : 0; } // 1, 3, 7, 15 ... and nothing else
        int Word(int at) { return main[at] | main[at + 1] << 8; }
        int[] Gears() { return system.Skip(21).Take(Used(system[20])).Select(v => v == 0 ? 0 : v - 1).ToArray(); }
        protected override MouseProfile Values()
        {
            if (air) { var f = Ask(0, 0x81, 0); two = f[9] > 1 || f[9] == 1 && f[8] >= 0x60; } main = Ask(4, 0x81, 1); system = air ? Ask(4, 0x83, 3) : null; int n = Used(main[air ? 14 : 6]); stage = main[air ? 13 : 7]; if (n < 1 || n > 5 || stage >= n) throw new Refused(); // since 1.6 the system block is longer
            var p = new MouseProfile(); int max = air ? 30000 : 26000, at = Table + stage * 4; X = Word(at); Y = Word(at + 2); if (X < 100 || X > max || Y < 100 || Y > max) throw new Refused(); p.DPI = X; int lod; int[] rates;
            if (air) { var g = Gears(); if (g.Length < 1 || g.Length > 6 || system[8] >= g.Length || g[system[8]] >= Hz.Length || main[4] > 1 || main[5] > 1 || main[6] > 1) throw new Refused(); p.Polling = Hz[g[system[8]]]; rates = g.Where(v => v < Hz.Length).Select(v => Hz[v]).ToArray(); lod = main[11]; p.Snap = main[4] == 1; p.Hyper = main[5] == 1; p.Motion = main[6] == 1; }
            else { if (main[5] > 5) throw new Refused(); p.Polling = Hz[Math.Max(0, main[5] - 1)]; rates = Hz.Take(5).ToArray(); lod = main[43] - 1; p.Snap = (main[4] & 1) != 0; p.Hyper = (main[4] & 0x10) != 0; p.Motion = (main[4] & 0x20) != 0; }
            var names = air ? new[] { "0.7 mm", "1 mm", "2 mm" } : new[] { "1 mm", "2 mm" }; bool high = lod >= 0 && lod < names.Length; if (high) p.LOD = lod; Describe("keychron-" + dev.Product.ToString("x4"), false, Steps(100, max, 50), rates, p.Polling, high ? names : null, Three);
            if (!air) { Offer("debounce", main[54], Extra.Range(0, 20), v => { main[54] = (byte)v; Keep(true); }); return p; }
            Offer("mode", main[8], Extra.OffOn, v => { main[8] = (byte)v; Keep(true); }, KeychronMouse.Speeds); Offer("angle", (sbyte)main[12], Extra.Range(-90, 90), v => { main[12] = (byte)v; Keep(true); }); Offer("debounce", system[9], Extra.Range(0, 20), v => { system[9] = (byte)v; Keep(false); });
            Offer("sleep", system[4] | system[5] << 8, KeychronMouse.Rests, v => { system[4] = system[6] = (byte)v; system[5] = system[7] = (byte)(v >> 8); Keep(false); }); return p; // the second time is for Bluetooth and always the same
        }
        /// <summary>Writes one of the two blocks as it is now and saves it.</summary>
        void Keep(bool first) { if (!first) Ask(4, two ? 0xA0 : 0x98, 4, system); else if (air) Ask(4, 0xBC, 2, main); else Ask(4, 0xB5, 2, main); Ask(0x0A, 0x81, 1); }
        /// <summary>State 1 is charging, 2 full. 3 is charging on the 4K mice and nothing on the Air ones. Status notices, which look much the same, are skipped above.</summary>
        public override Power Battery() { var r = Ask(1, 0x81, 1, null, 500); int at = air ? 10 : 5, n = r[at]; return Power.Of(r[at + 1], n > 3 ? (bool?)null : n == 1 || n == 3 && !air); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])main.Clone(); if (w.DPI != now.DPI) { int at = Table + stage * 4; b[at] = b[at + 2] = (byte)w.DPI; b[at + 1] = b[at + 3] = (byte)(w.DPI >> 8); } if (Info.Lods != null) b[air ? 11 : 43] = (byte)(w.LOD + (air ? 0 : 1)); int rate = Array.IndexOf(Hz, w.Polling);
            if (air) { b[4] = One(w.Snap); b[5] = One(w.Hyper); b[6] = One(w.Motion); } else { b[4] = (byte)(b[4] & ~0x31 | One(w.Snap) | One(w.Hyper) << 4 | One(w.Motion) << 5); if (w.Polling != now.Polling) b[5] = (byte)(rate == 0 ? 0 : rate + 1); }
            if (!b.SequenceEqual(main)) { main = b; Keep(true); }
            if (air && w.Polling != now.Polling) { int g = Array.IndexOf(Gears(), rate); if (g < 0) throw new Exception("Command not allowed"); system[8] = (byte)g; Keep(false); } // only moves to a step that already holds the rate
            if (w.Polling != now.Polling) Settle.For(200);
        }
        static byte One(bool v) { return (byte)(v ? 1 : 0); }
    }

    /// <summary>Nape Pro trackball on its cable: group A7, then a command. Buttons and layers belong to VIA and are not touched.</summary>
    public class KeychronNape : MakerMouse
    {
        byte stage; public KeychronNape(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "Keychron Nape Pro"; } } protected override string Url { get { return KeychronMouseMakers.Url; } }
        static readonly int[] Hz = { 8000, 4000, 2000, 1000, 500, 250, 125 };
        void Send(params byte[] c) { if (!new byte[] { 11, 12, 13, 14, 33, 34, 35, 36, 49 }.Contains(c[0])) throw new Exception("Command not allowed"); var q = new byte[33]; q[1] = 0xA7; c.CopyTo(q, 2); pipe.Write(q); }
        byte[] Ask(params byte[] c) { Send(c); return Wait(1200, x => x[1] == 0xA7 && x[2] == c[0]).Skip(1).ToArray(); }
        protected override MouseProfile Values()
        {
            stage = Ask(33)[2]; if (stage > 4) throw new Refused(); var d = Ask(36, stage); X = Y = d[2] | d[3] << 8; if (X < 50 || X > 4000) throw new Refused(); var p = new MouseProfile { DPI = X }; var r = Ask(13); bool rated = r[5] != 0 && r[6] < Hz.Length; if (rated) p.Polling = Hz[r[6]]; // firmware without this command answers with zeros
            Describe("keychron-0440", false, Steps(50, 4000, 50), rated ? Hz.Where((v, i) => (r[5] >> i & 1) != 0).ToArray() : new int[0], p.Polling);
            int rest = -1; try { Send(11); var t = Wait(200, x => x[1] == 0xA7 && x[2] == 11); rest = t[6] | t[7] << 8; } catch { }
            Offer("sleep", rest, new[] { 60, 120, 300, 600, 1800, 3600, 7200, 18000, 43200 }, n => { if (Ask(12, 0, 0, (byte)n, (byte)(n >> 8))[2] != 0) throw new Refused(); }); return p;
        }
        /// <summary>State 1 is charging, 2 full.</summary>
        public override Power Battery() { Send(49); var r = Wait(500, x => x[1] == 0xA7 && x[2] == 49); return Power.Of(r[3], r[4] > 2 ? (bool?)null : r[4] == 1); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { Send(35, stage, (byte)w.DPI, (byte)(w.DPI >> 8)); Settle.For(30); Send(34, stage); Settle.For(30); } // neither is answered; choosing the stage again makes it take effect
            if (w.Polling != now.Polling) { byte i = (byte)Array.IndexOf(Hz, w.Polling); Send(14, i, i); Settle.For(200); }
        }
    }

    /// <summary>A simulated mouse of the main family. S is its status report, XY and Sets the tables of firmware that keeps axes and rates apart.</summary>
    public class SimKeychronMouse : IFake
    {
        public int Pid = 0xD060, Version = 5, Mode, Cell = 73, Plug; public bool Old, On = true, Deaf, Reject; public byte[] S = Fresh(), Flags = new byte[4], XY, Sets, He; public List<string> Log = new List<string>();
        static byte[] Fresh() { var s = new byte[63]; s[0] = 6; s[2] = s[3] = s[4] = 0x21; var d = new[] { 400, 800, 1600, 3200, 6400 }; for (int i = 0; i < 5; i++) { s[5 + i * 2] = (byte)d[i]; s[6 + i * 2] = (byte)(d[i] >> 8); } s[15] = 0x51; s[16] = 4; s[17] = 8; s[18] = 10; s[19] = 0x80 | 73; for (int i = 0; i < 3; i++) s[43 + i] = (byte)i; s[49] = 3; s[50] = 1; s[52] = 1; return s; }
        /// <summary>Right button first, to see that the order does not matter. The last bytes of each are measured, not set.</summary>
        public void Magnetic() { Version = 6; Flags[1] = 0x20; He = new byte[63]; He[0] = 0x65; He[1] = 2; new byte[] { 2, 7, 7, 7, 7, 30, 0, 20, 0, 1, 12, 0, 0x02, 10, 0, 10, 0, 9, 9, 9, 9, 9 }.CopyTo(He, 2); new byte[] { 0, 6, 6, 6, 6, 20, 0, 10, 0, 1, 3, 0, 0x12, 15, 0, 15, 0, 8, 8, 8, 8, 8 }.CopyTo(He, 24); }
        public void Apart() { Version = 6; Flags[2] = 3; XY = new byte[63]; XY[0] = 0x49; XY[1] = 1; XY[2] = 2; XY[3] = 3; XY[4] = 5; Array.Copy(S, 5, XY, 5, 10); Array.Copy(S, 5, XY, 21, 10); XY[37] = 0; Sets = new byte[] { 0x4B, 2, 3, 3, 6, 0, 1, 2, 0, 0, 0, 1, 2, 3, 4, 5, 0, 0, 0, 0 }; }
        public Device Device { get { var d = new Device { Path = "sim-kcm", Name = "Keychron Mouse", Vendor = 0x3434, Product = Pid, Usage = 1 }; if (Old) { d.Page = 0x8C; d.Feature = 65; d.FeatureIds = new[] { 0x51, 0x52 }; } else { d.Page = 0xFFC1; d.Input = d.Output = 64; } return d; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimKeychronMouse s; readonly Queue<byte[]> q = new Queue<byte[]>(); byte[] last = new byte[64]; public void Dispose() { } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public bool GetFeature(byte[] b) { if (!s.On || !s.Old || b[0] != 0x51) return false; last.CopyTo(b, 1); return true; } public bool SetFeature(byte[] b) { if (!s.On || !s.Old || b[0] != 0x51 || b.Length != 65) return false; last = Do(b.Skip(1).ToArray(), false); return true; }
            public void Write(byte[] m) { if (s.Old || m.Length != 64) return; bool big = m[0] == 0xB3; if (!big && m[0] != 0xB5) return; var a = Do(m.Skip(1).ToArray(), big); if (!s.On) return; q.Enqueue(new byte[64]); q.Enqueue(new[] { (byte)(big ? 0xB4 : 0xB6) }.Concat(a).ToArray()); }
            byte[] Do(byte[] m, bool big)
            {
                s.Log.Add((big ? "B:" : "") + BitConverter.ToString(m, 0, 20)); var r = new byte[63]; int c = m[0]; if (s.Old) { if (c == 7) { Array.Copy(s.S, r, 18); r[0] = 7; return r; } if (c == 6) c = 2; }
                if (c == 2) { r[0] = m[0]; r[1] = (byte)s.Version; r[5] = (byte)s.Pid; r[6] = (byte)(s.Pid >> 8); r[7] = 0x12; r[8] = 1; r[9] = (byte)s.Mode; if (s.Old) { r[10] = (byte)s.Cell; r[11] = (byte)s.Plug; return r; } r[11] = s.Flags[0]; r[12] = s.Flags[1]; r[13] = s.Flags[2]; r[15] = s.Flags[3]; return r; }
                if (big && c == 6) return (byte[])s.S.Clone(); if (big && c == 0x49 && s.XY != null) return (byte[])s.XY.Clone(); if (big && c == 0x65 && s.He != null) return (byte[])s.He.Clone(); if (c == 0x4B && s.Sets != null) { s.Sets.CopyTo(r, 0); return r; } r[0] = 0xE4; r[2] = m[0]; if (s.Reject) r[1] = 1; if (s.Deaf || s.Reject) return r;
                if (c == 0x40) { for (int i = 0; i < 3; i++) s.S[2 + i] = (byte)(s.S[2 + i] & 0xF0 | m[1 + i]); Array.Copy(m, 4, s.S, 5, 10); s.S[16] = m[14]; } else if (c == 0x41) { for (int i = 0; i < 2; i++) s.S[2 + i] = (byte)(s.S[2 + i] & 15 | m[1 + i] << 4); Array.Copy(m, 3, s.S, 43, 6); s.S[49] = m[9]; }
                else if (c == 0x43) s.S[17] = m[1]; else if (c == 0x0A && !s.Old && m[1] == 1) s.S[18] = m[2]; else if (c == 0x42 && m[9] == 2 && !s.Old) s.S[55] = m[10]; else if (big && c == 0x55 && s.He != null) { for (int i = 2; i < 25; i += 22) Array.Copy(m, i, s.He, m[i] == s.He[2] ? 2 : 24, 17); }
                else if (c == 0x42) { int f = s.S[15] & 0xA0 | m[1]; if (m[2] == 1) f |= 4; if (m[3] == 1) f |= 8; if (m[4] == 1) f |= 16; if (m[6] == 2) f |= 0x40; s.S[15] = (byte)f; if (!s.Old) { s.S[52] = (byte)(m[8] - 1); s.S[61] = (byte)(s.S[61] & 0xF0 | m[11]); } } else if (big && c == 0x48) { Array.Copy(m, 1, s.XY, 1, 44); } else if (c == 0x4A) Array.Copy(m, 1, s.Sets, 1, 16); else r[1] = 2; return r;
            }
        }
    }

    /// <summary>A simulated 4K or Air mouse.</summary>
    public class SimKeychronWired : IFake
    {
        public int Pid = 0xD040, Firmware = 0x0150, Cell = 58, Plug = 1; public bool On = true, Deaf; public byte[] Main, System = new byte[64]; public List<string> Log = new List<string>();
        public SimKeychronWired(int pid = 0xD040)
        {
            Pid = pid; Main = new byte[64]; bool a = KeychronMice.IsAir(pid); int t = a ? 15 : 8; for (int i = 4; i < 63; i++) { Main[i] = (byte)(i * 5); System[i] = (byte)(i * 3); } var d = new[] { 400, 800, 1600, 3200, 6400 }; for (int i = 0; i < 5; i++) { Main[t + i * 4] = Main[t + 2 + i * 4] = (byte)d[i]; Main[t + 1 + i * 4] = Main[t + 3 + i * 4] = (byte)(d[i] >> 8); }
            if (a) { Main[4] = 0; Main[5] = 1; Main[6] = 0; Main[11] = 1; Main[13] = 1; Main[14] = 15; System[8] = 1; System[20] = 7; new byte[] { 2, 3, 6, 0, 0, 0 }.CopyTo(System, 21); } else { Main[4] = 0xA0; Main[5] = 3; Main[6] = 15; Main[7] = 1; Main[43] = 1; }
        }
        public Device Device { get { return new Device { Path = "sim-kcw", Name = "Keychron", Vendor = 0x3434, Product = Pid, Page = 0xFF0A, Usage = 1, Input = 65, Output = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimKeychronWired s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1)); int sum = 0; for (int i = 0; i < 65; i++) sum += m[i]; if (!s.On || m.Length != 65 || m[0] != 0 || (sum & 255) != 0xA1) return; int id = m[1] << 16 | m[3] << 8 | m[4], n = m[3] & 0x7F; var r = new byte[65]; r[1] = m[1]; r[3] = m[3]; r[4] = m[4]; bool a = KeychronMice.IsAir(s.Pid);
                if (id == 0x048101) Array.Copy(s.Main, 4, r, 5, 59); else if (id == 0x048303 && a) Array.Copy(s.System, 4, r, 5, 59); else if (id == 0x018101) { var note = (byte[])r.Clone(); note[3] = 0x98; note[7] = note[12] = 5; q.Enqueue(note); r[a ? 11 : 6] = (byte)s.Plug; r[a ? 12 : 7] = (byte)s.Cell; } else if (id == 0x008100) { r[9] = (byte)s.Firmware; r[10] = (byte)(s.Firmware >> 8); } else if (id == (a ? 0x04BC02 : 0x04B502)) { if (!s.Deaf) Array.Copy(m, 5, s.Main, 4, n); } else if (a && id == (s.Firmware >= 0x160 ? 0x04A004 : 0x049804)) { if (!s.Deaf) Array.Copy(m, 5, s.System, 4, n); } else if (id != 0x0A8101) return;
                q.Enqueue(new byte[] { 0, 9 }.Concat(new byte[63]).ToArray()); q.Enqueue(r);
            }
        }
    }

    /// <summary>A simulated Nape Pro. Some answers come twice, as from firmware that does confirm.</summary>
    public class SimKeychronNape : IFake
    {
        public int[] Dpi = { 400, 800, 1200, 1600, 3200 }; public byte Stage = 1, Rate = 3, Mask = 0x78, Cell = 91, Plug = 2; public int Rest = 600; public bool On = true, Deaf; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-nape", Name = "Nape Pro", Vendor = 0x3434, Product = 0x0440, Page = 0xFF60, Usage = 0x61, Input = 33, Output = 33 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimKeychronNape s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 6)); if (!s.On || m.Length != 33 || m[1] != 0xA7) return; var r = (byte[])m.Clone(); int c = m[2];
                if (c == 33) r[3] = s.Stage; else if (c == 49) { r[3] = s.Cell; r[4] = s.Plug; } else if (c == 36) { r[3] = (byte)s.Dpi[m[3]]; r[4] = (byte)(s.Dpi[m[3]] >> 8); } else if (c == 11) { r[6] = (byte)s.Rest; r[7] = (byte)(s.Rest >> 8); } else if (c == 13) { if (s.Mask != 0) { r[6] = s.Mask; r[7] = s.Rate; } } else { if (s.Deaf) return; if (c == 35) s.Dpi[m[3]] = m[4] | m[5] << 8; else if (c == 34) s.Stage = m[3]; else if (c == 12) { s.Rest = m[5] | m[6] << 8; q.Enqueue(r); } else if (c == 14) { s.Rate = m[3]; q.Enqueue(r); } return; } q.Enqueue(r);
            }
        }
    }
}
