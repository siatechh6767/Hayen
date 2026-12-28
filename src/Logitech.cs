using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>What the mouse page offers. Filled from the device itself where it can say so.</summary>
    public class MouseInfo
    {
        public string Kind = "ten", Name = "Ninjutso Ten Air", Url = "https://ninjutso.com/pages/download", Sub = "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다."; public bool Photo = true, Readable = true, Profiles, Safe = true, View; public string Trust; // Safe: no confirmation of the model needed before changes
       
        public int[] Rates = { 1000, 2000, 4000, 8000 }, Presets = { 400, 800, 1600, 3200 }, Allowed; public int Min = 50, Max = 30000; public string[] Lods = { "Low", "Medium", "High" }, Toggles = { "Motion Sync", "HyperClick" }; public Extra[] Extras = new Extra[0];
        public static MouseInfo Shark() { return new MouseInfo { Kind = "x3", Name = "Attack Shark X3", Url = "https://attackshark.com/", Sub = "DPI 단계와 센서 설정이 함께 바뀝니다. 적용 결과는 앱에서 확인할 수 없습니다.", Photo = false, Readable = false, Rates = SharkState.Rates, Presets = new[] { 800, 1600, 2400, 3200 }, Max = SharkState.MaxDpi, Lods = new[] { "1 mm", "2 mm" }, Toggles = new[] { "Motion Sync", "Ripple", "Angle Snap" } }; }
        public int Snap(int v) { v = Math.Max(Min, Math.Min(Max, v)); return Allowed == null ? v / 50 * 50 : Allowed.OrderBy(a => Math.Abs(a - v)).First(); }
        public int Step(int v, int dir) { if (Allowed == null) return Snap(v + 50 * dir); var c = dir > 0 ? Allowed.Where(a => a >= v + 50) : Allowed.Where(a => a <= v - 50).Reverse(); return c.Any() ? c.First() : dir > 0 ? Max : Min; }
        public bool Fits(MouseProfile p) { return Snap(p.DPI) == p.DPI && (Rates.Length == 0 || Rates.Contains(p.Polling)) && (Lods == null || p.LOD >= 0 && p.LOD < Lods.Length) && Extras.All(e => e.Values.Contains(p.Ask(e.Key, e.Values[0]))); }
        /// <summary>Keeps only the extra settings this mouse has. Missing or impossible ones are taken from the other profile.</summary>
        public MouseProfile Fill(MouseProfile p, MouseProfile other) { Dictionary<string, int> m = null; foreach (var e in Extras) { int v = p.Ask(e.Key, int.MinValue); if (!e.Values.Contains(v)) v = other.Ask(e.Key, e.Values[0]); if (m == null) m = new Dictionary<string, int>(); m[e.Key] = v; } p.More = m; return p; }
    }

    /// <summary>A mouse that reports its values, takes changes and keeps them itself.</summary>
    public interface IMouse : IDisposable { MouseInfo Info { get; } void Prepare(); MouseProfile Read(); void Apply(MouseProfile want, MouseProfile now); }

    /// <summary>
    /// Logitech HID++ 2.0. Everything is asked of the mouse: its name, DPI values, report rates and lift-off options.
    /// Changes go through host mode and are never written to the onboard profiles, so reconnecting restores them.
    /// </summary>
    public class LogiSession : IDisposable, IPowered
    {
        const byte Sw = 0x0A; readonly IPipe pipe; readonly Device dev; byte index; static readonly Dictionary<string, byte> known = new Dictionary<string, byte>();
        byte dpiF, rateF, boardF, hitsF, snapF, modeF, lodRaw; bool dpiX, rateX, hasY, hasLod, force; int lodFrom; string kind; readonly Extras extras = new Extras();
        public MouseInfo Info;
        public LogiSession(IBus bus, Device d) { if (d == null || !d.IsLogi) throw new Exception("Logitech 인터페이스 미확인"); dev = d; pipe = bus.Open(d, true); }
        public void Dispose() { pipe.Dispose(); }

        byte[] Raw(byte idx, byte feature, int fn, int ms, params byte[] args)
        {
            var q = new byte[20]; q[0] = 0x11; q[1] = idx; q[2] = feature; q[3] = (byte)(fn << 4 | Sw); Array.Copy(args, 0, q, 4, args.Length); pipe.Write(q);
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (true)
            {
                int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) throw new Exception("Logitech 마우스 응답 없음"); var r = pipe.Read(20, left);
                if (r[0] != 0x11 || r[1] != idx) continue; // movement notices and other programs' replies
                if (r[2] == feature && r[3] == q[3]) return r.Skip(4).ToArray();
                if ((r[2] == 0xFF || r[2] == 0x8F) && r[3] == feature && r[4] == q[3]) throw new Exception(string.Format("Logitech 마우스가 요청을 거부함 (0x{0:x2})", r[5]));
            }
        }
        byte[] Ask(byte feature, int fn, params byte[] args) { return Raw(index, feature, fn, 700, args); }
        byte Find(int id) { return Ask(0, 0, (byte)(id >> 8), (byte)id)[0]; }
        /// <summary>A feature the mouse can do without: 0 when it has none, -1 when it did not say.</summary>
        int Maybe(int id) { for (int i = 0; ; i++) try { return Find(id); } catch { if (i == 1) return -1; } } // asked twice: one lost answer must not hide a setting
        static int U16(byte[] b, int o) { return b[o] << 8 | b[o + 1]; }

        public void Prepare()
        {
            var order = new List<byte> { 0xFF, 1, 2, 3, 4, 5, 6 }; byte last; lock (known) if (known.TryGetValue(dev.Path, out last)) { order.Remove(last); order.Insert(0, last); }
            foreach (var i in order)
            {
                try { var p = Raw(i, 0, 1, 150, 0, 0, 0x5A); if (p[0] < 2 || p[2] != 0x5A) continue; } catch { continue; }
                index = i; byte nameF; string name = null;
                try
                {
                    nameF = Find(0x0005); if (nameF == 0 || Ask(nameF, 2)[0] != 3) continue; // 3 = mouse
                    if ((dpiF = Find(0x2202)) != 0) dpiX = true; else if ((dpiF = Find(0x2201)) != 0) dpiX = false; else continue;
                    if ((rateF = Find(0x8061)) != 0) rateX = true; else { rateX = false; rateF = Find(0x8060); }
                    boardF = Find(0x8100);
                    int n = Ask(nameF, 0)[0]; var s = new List<byte>(); while (s.Count < n && s.Count < 64) { var part = Ask(nameF, 1, (byte)s.Count); s.AddRange(part.Take(Math.Min(part.Length, n - s.Count))); } name = System.Text.Encoding.ASCII.GetString(s.ToArray()).Trim('\0', ' ');
                }
                catch { continue; }
                lock (known) known[dev.Path] = i; Describe(name); return;
            }
            throw new Exception("Logitech 마우스 응답 없음");
        }
        void Describe(string name)
        {
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+(Lightspeed\s+)?(Wireless\s+)?(Gaming\s+)?Mouse\s*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (dpiX) { var c = Ask(dpiF, 1, 0); hasY = (c[2] & 1) != 0; hasLod = (c[2] & 2) != 0; }
            // Lift-off heights count from 1 on mice with the newest two kinds of profile memory. The kind is only looked up, the memory itself is left alone.
            lodFrom = 0; if (hasLod && boardF != 0) try { int memory = Ask(boardF, 0)[1]; if (memory == 7 || memory == 8) lodFrom = 1; } catch { lodFrom = -1; }
            int hits = Maybe(0x1B0C), snap = Maybe(0x2230), mode = Maybe(0x8090); hitsF = (byte)Math.Max(0, hits); snapF = (byte)Math.Max(0, snap); modeF = (byte)Math.Max(0, mode);
            force = modeF != 0 && hits == 0 && (hasLod || IsG309()); // analog buttons have no optical switches, and on other mice these bits mean nothing
            var raw = new List<byte>(); for (byte page = 0; page < 32; page++) { var r = dpiX ? Ask(dpiF, 2, 0, 0, page) : Ask(dpiF, 1, 0, 0, page); raw.AddRange(r.Skip(dpiX ? 3 : 1)); if (raw.Count % 2 != 0) raw.RemoveAt(raw.Count - 1); if (U16(raw.ToArray(), raw.Count - 2) == 0) break; }
            var dpis = Values(raw.ToArray()); if (dpis.Length == 0) throw new Exception("DPI 값 미확인");
            var rates = new List<int>();
            if (rateF != 0)
            {
                if (rateX) { int f = Hertz(); for (int i = 0; i < 7; i++) if ((f >> i & 1) != 0) rates.Add(125 << i); }
                else { int f = Ask(rateF, 0)[0]; foreach (int ms in new[] { 8, 4, 2, 1 }) if ((f >> ms - 1 & 1) != 0) rates.Add(1000 / ms); }
            }
            kind = "logi " + name; Info = new MouseInfo { Kind = kind, Name = name.StartsWith("Logitech", StringComparison.OrdinalIgnoreCase) ? name : "Logitech " + name, Url = "https://www.logitechg.com/en-us/software/ghub", Photo = false, Profiles = boardF != 0, Allowed = dpis, Min = dpis[0], Max = dpis.Last(), Rates = rates.ToArray(), Presets = new[] { 400, 800, 1600, 3200 }.Where(dpis.Contains).ToArray(), Lods = hasLod ? new[] { "Low", "Medium", "High" } : null, Toggles = new string[0], Sub = boardF != 0 ? "내장 프로필은 바꾸지 않습니다. 마우스를 다시 연결하면 원래 설정으로 돌아갑니다." : "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다." };
        }
        byte link;
        /// <summary>The rates as bits. They differ between the cable (0) and the receiver (1), and so does the current one. Some firmware names the fast ones only in its general answer.</summary>
        int Hertz()
        {
            link = (byte)(index == 0xFF ? 0 : 1); if (link == 0) return U16(Ask(rateF, 1, 0), 0); int f = 0; try { f = U16(Ask(rateF, 1, 1), 0); } catch { } if (f > 15) return f;
            try { int all = U16(Ask(rateF, 0, 1), 0); if (all > 15 && all < 128) return all; } catch { } if (f == 0) { link = 0; f = U16(Ask(rateF, 1, 0), 0); } return f;
        }
        /// <summary>The one mouse with these switches but without lift-off heights, told by its model number.</summary>
        bool IsG309() { try { byte f = Find(0x0003); return f != 0 && Ask(f, 0).Skip(7).Take(6).SequenceEqual(new byte[] { 0xB0, 0x3C, 0x40, 0xB1, 0, 0 }); } catch { return false; } }
        /// <summary>A plain value, or 0xE000+step followed by the end of a range.</summary>
        public static int[] Values(byte[] b)
        {
            var l = new List<int>();
            for (int i = 0; i + 1 < b.Length; i += 2)
            {
                int v = U16(b, i); if (v == 0) break;
                if (v >> 13 == 7) { int step = v & 0x1FFF, end = i + 3 < b.Length ? U16(b, i + 2) : 0; if (l.Count == 0 || step == 0 || end <= l.Last() || end > 0xDFFF) return new int[0]; for (int x = l.Last() + step; x <= end; x += step) l.Add(x); i += 2; }
                else l.Add(v);
            }
            return l.Distinct().OrderBy(x => x).ToArray();
        }
        // rest voltage of the lithium cells in these mice, for the models that report nothing better
        static readonly int[] Volts = { 3500, 3579, 3646, 3671, 3717, 3751, 3778, 3811, 3859, 3922, 3989, 4067, 4186 }, Levels = { 0, 2, 5, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        public static int Level(int mv) { if (mv < 3000 || mv > 4500) return -1; if (mv >= 4186) return 100; int i = 1; if (mv <= 3500) return 1; while (Volts[i] < mv) i++; return Math.Max(1, (int)Math.Round(Levels[i - 1] + (Levels[i] - Levels[i - 1]) * (mv - Volts[i - 1]) / (double)(Volts[i] - Volts[i - 1]))); }
        /// <summary>Three generations of battery reports, best first. Each numbers its charging states in its own way.</summary>
        public Power Battery()
        {
            byte f = Find(0x1004), c; if (f != 0) { var r = Ask(f, 1); c = r[2]; return Power.Of(r[0], c > 3 ? (bool?)null : c == 1 || c == 2); }
            if ((f = Find(0x1000)) != 0) { var r = Ask(f, 0); c = r[2]; return Power.Of(r[0], c > 4 ? (bool?)null : c != 0 && c != 3); }
            if ((f = Find(0x1001)) != 0) { var r = Ask(f, 0); return Power.Of(Level(U16(r, 0)), (r[2] & 0x80) != 0 && (r[2] & 3) != 2); } return null;
        }
        public bool Onboard { get { return boardF != 0 && Ask(boardF, 2)[0] == 1; } }
        public MouseProfile Read()
        {
            var p = new MouseProfile(); var r = dpiX ? Ask(dpiF, 5, 0) : Ask(dpiF, 2, 0); p.DPI = U16(r, 1); if (p.DPI == 0) p.DPI = U16(r, 3); lodRaw = r[9]; int level = lodRaw - lodFrom; bool known = hasLod && lodFrom >= 0 && level >= 0 && level < 3; Info.Lods = known ? new[] { "Low", "Medium", "High" } : null; if (known) p.LOD = level;
            if (rateF != 0) p.Polling = rateX ? 125 << Ask(rateF, 2, link)[0] : 1000 / Math.Max((byte)1, Ask(rateF, 1)[0]);
            // the description is handed out before the first reading, so it is updated and not replaced
            Info.Kind = kind + (hasLod && !known ? " -lod" : ""); extras.Clear(); foreach (var look in new Action[] { Hits, Straight, Switches }) try { look(); } catch { } return extras.Put(p, Info);
        }
        /// <summary>Main buttons with an adjustable click depth (Superstrike). The mouse tells how far each value goes; all of them sit in the upper six bits, and bit 0 beside the rapid trigger turns it on.</summary>
        void Hits()
        {
            if (hitsF == 0) return; var c = Ask(hitsF, 0); int depth = c[2] >> 2, again = c[3] >> 2, buzz = c[4] >> 2; if (depth == 0 || again == 0) return;
            for (byte i = 0; i < Math.Min((byte)2, c[1]); i++)
            {
                byte b = i; string side = b == 0 ? "L" : "R"; var r = Ask(hitsF, 2, b); extras.Offer("act" + side, r[1] >> 2, Extra.Range(1, depth), v => Tune(b, 1, 0xFC, v << 2));
                extras.Offer("rapid" + side, r[2] & 1, Extra.OffOn, v => Tune(b, 2, 1, v)); extras.Offer("rt" + side, r[2] >> 2, Extra.Range(1, again), v => Tune(b, 2, 0xFC, v << 2)); if (buzz > 0) extras.Offer("hap" + side, r[3] >> 2, Extra.Range(0, buzz), v => Tune(b, 3, 0xFC, v << 2));
            }
        }
        /// <summary>Changes some bits of one value. The other values of the button go back as the mouse has them now. This is the working copy, which a restart replaces by the stored profile.</summary>
        void Tune(byte button, int at, int bits, int v) { var q = Ask(hitsF, 2, button).Take(4).ToArray(); q[0] = button; q[at] = (byte)(q[at] & ~bits | v); Ask(hitsF, 1, q); }
        void Straight() { if (snapF != 0) extras.Offer("snap", Ask(snapF, 0)[0], Extra.OffOn, v => Ask(snapF, 1, (byte)v)); }
        /// <summary>Bit 0 of the second status byte. The last byte of a change names the bits it is about.</summary>
        void Switches() { if (force) extras.Offer("switch", Ask(modeF, 0)[1] & 1, Extra.OffOn, v => Ask(modeF, 1, 0, (byte)(Ask(modeF, 0)[1] & ~1 | v), 0, 1), new[] { "Optical", "Hybrid" }); }
        public void Apply(MouseProfile w)
        {
            if (!Info.Fits(w)) throw new Exception("프로필 값이 올바르지 않습니다.");
            bool board = Onboard; if (board) Ask(boardF, 1, 2); // host mode: temporary settings
            try
            {
                byte h = (byte)(w.DPI >> 8), l = (byte)w.DPI; if (dpiX) Ask(dpiF, 6, 0, h, l, hasY ? h : (byte)0, hasY ? l : (byte)0, Info.Lods != null ? (byte)(w.LOD + lodFrom) : hasLod ? lodRaw : (byte)0); else Ask(dpiF, 3, 0, h, l);
                if (rateF != 0) { if (rateX) { byte k = 0; while (125 << k < w.Polling) k++; Ask(rateF, 3, k); } else Ask(rateF, 2, (byte)(1000 / w.Polling)); }
                if (Info.Extras.Length > 0) extras.Send(w, Read()); // compared with what the mouse has now, in case host mode brought other values
            }
            catch { if (board) try { Ask(boardF, 1, 1); } catch { } throw; }
        }
        public void UseOnboard() { if (boardF != 0) Ask(boardF, 1, 1); }
    }

    /// <summary>Simulated HID++ mouse behind a receiver.</summary>
    public class SimLogi : IPipe
    {
        public class State { public bool Extended = true, On = true; public int Gauge = 0x1004, Cell = 82, Plug; public int Dpi = 800, Rate = 1000, Lod = 1, Mode = 1, OnboardDpi = 800, OnboardRate = 1000; public List<string> Log = new List<string>();
            /// <summary>Hits: analog main buttons, Tune their three bytes each, Top the largest ones. Snap and Status: -1 without that feature.</summary>
            public bool Hits, Deaf; public byte[][] Tune = { new byte[] { 0x14, 0x08, 0x0C }, new byte[] { 0x16, 0x0B, 0x0D } }; public byte[] Top = { 40, 20, 20 }, Model = new byte[6]; public int Snap = -1, Status = -1, Memory; public string Name = "PRO X SUPERLIGHT 2 Lightspeed Wireless Gaming Mouse"; }
        readonly State s; readonly Queue<byte[]> q = new Queue<byte[]>(); public SimLogi(State s) { this.s = s; }
        public void Dispose() { } public bool SetFeature(byte[] r) { return false; } public bool GetFeature(byte[] r) { return false; }
        public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
        public void Write(byte[] m)
        {
            s.Log.Add(BitConverter.ToString(m, 1, 9)); if (m[1] != 1 || !s.On) return; q.Enqueue(new byte[] { 0x11, 1, 9, 0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }); // an unrelated notice first
            var r = (byte[])m.Clone(); for (int i = 4; i < 20; i++) r[i] = 0; int fn = m[3] >> 4; Action<byte[]> put = b => Array.Copy(b, 0, r, 4, b.Length);
            if (m[2] == 0) { if (fn == 1) put(new byte[] { 4, 2, m[6] }); else { int id = m[4] << 8 | m[5]; r[4] = (byte)(id == 5 ? 2 : id == (s.Extended ? 0x2202 : 0x2201) ? 3 : id == (s.Extended ? 0x8061 : 0x8060) ? 4 : id == 0x8100 ? 5 : id == s.Gauge ? 6 : id == 0x1B0C && s.Hits ? 7 : id == 0x2230 && s.Snap >= 0 ? 8 : id == 0x8090 && s.Status >= 0 ? 9 : id == 3 ? 10 : 0); } }
            else if (m[2] == 2) { var n = System.Text.Encoding.ASCII.GetBytes(s.Name); if (fn == 0) r[4] = (byte)n.Length; else if (fn == 1) put(n.Skip(m[4]).Take(16).ToArray()); else r[4] = 3; }
            else if (m[2] == 3)
            {
                if (s.Extended) { if (fn == 1) r[6] = 3; else if (fn == 2) put(new byte[] { 0, 0, 0, 0, 100, 0xE0, 50, 0x7D, 0 }); else if (fn == 5) put(new byte[] { 0, (byte)(s.Dpi >> 8), (byte)s.Dpi, 3, 32, (byte)(s.Dpi >> 8), (byte)s.Dpi, 3, 32, (byte)s.Lod }); else if (fn == 6) { s.Dpi = m[5] << 8 | m[6]; s.Lod = m[9]; } }
                else { if (fn == 1) put(new byte[] { 0, 0, 200, 0xE0, 50, 0x64, 0 }); else if (fn == 2) put(new byte[] { 0, (byte)(s.Dpi >> 8), (byte)s.Dpi }); else if (fn == 3) s.Dpi = m[5] << 8 | m[6]; }
            }
            else if (m[2] == 4)
            {
                bool set = fn == (s.Extended ? 3 : 2); if (set && s.Mode == 1) { q.Enqueue(new byte[] { 0x11, 1, 0xFF, m[2], m[3], 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }); return; } // refused in onboard mode
                if (s.Extended) { if (fn == 1) r[5] = m[4] == 1 ? (byte)0x7F : (byte)0x0F; else if (fn == 2) { int k = 0; while (125 << k < (m[4] == 1 ? s.Rate : 1000)) k++; r[4] = (byte)k; } else if (set) s.Rate = 125 << m[4]; } else { if (fn == 0) r[4] = 0x8B; else if (fn == 1) r[4] = (byte)(1000 / s.Rate); else if (set) s.Rate = 1000 / m[4]; }
            }
            else if (m[2] == 6) { if (s.Gauge == 0x1001) put(new byte[] { (byte)(s.Cell >> 8), (byte)s.Cell, (byte)s.Plug }); else if (fn == (s.Gauge == 0x1004 ? 1 : 0)) put(new byte[] { (byte)s.Cell, 8, (byte)s.Plug }); }
            else if (m[2] == 7) { if (fn == 0) put(new byte[] { 0, 2, s.Top[0], s.Top[1], s.Top[2] }); else if (fn == 2) put(new[] { m[4] }.Concat(s.Tune[m[4]]).ToArray()); else if (fn == 1 && !s.Deaf) s.Tune[m[4]] = m.Skip(5).Take(3).ToArray(); }
            else if (m[2] == 8) { if (fn == 0) r[4] = (byte)s.Snap; else if (fn == 1) s.Snap = m[4]; }
            else if (m[2] == 9) { if (fn == 0) r[5] = (byte)s.Status; else if (fn == 1) s.Status = s.Status & ~m[7] | m[5] & m[7]; }
            else if (m[2] == 10) { if (fn == 0) put(new byte[7].Concat(s.Model).ToArray()); }
            else if (m[2] == 5 && fn == 0) r[5] = (byte)s.Memory;
            else if (m[2] == 5) { if (fn == 1) { s.Mode = m[4]; if (s.Mode == 1) { s.Dpi = s.OnboardDpi; s.Rate = s.OnboardRate; } } else r[4] = (byte)s.Mode; }
            q.Enqueue(r);
        }
    }
}
