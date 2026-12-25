using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Razer mice: one 90-byte feature report each way, on the pointer interface itself. Only DPI, polling rate and sleep time are touched.
    /// Nothing in the exchange says what a model can do, so a table does. A mouse that does not answer as the table says is left alone.
    /// </summary>
    public class RazerSession : IMouse, IPowered
    {
        class Model { public byte Id; public bool Fast, High, Air, Safe; public int Max; public string Name; }
        // product number, answer id (f = FF, 3 = 3F, 1 = 1F), 8 = up to 8000 Hz, h = newer rate command, w = receiver, ! = confirmed by owners, highest DPI / 10, name
        const string List = "00A5 11lc! 3000 Viper V2 Pro|00A6 11hw! 3000 Viper V2 Pro|00C0 11lc! 3500 Viper V3 Pro|00C1 18hw! 3500 Viper V3 Pro|006E 31lc 640 DeathAdder Essential|0071 31lc 640 DeathAdder Essential White Edition|0098 31lc 640 DeathAdder Essential (2021)|0015 f1lc 820 Naga|001F f1lc 820 Naga Epic|0020 f1lc 180 Abyssus 1800|0024 f1lc 820 Mamba 2012|0025 f1lw 820 Mamba 2012|002E f1lc 820 Naga 2012|002F f1lc 820 Imperator 2012|0032 f1lc 820 Ouroboros 2012|0034 f1lc 820 Taipan|0036 f1lc 820 Naga Hex (Red)|0037 f1lc 640 DeathAdder 2013|0038 f1lc 180 DeathAdder 1800|0039 f1lw 820 Orochi 2013|003E f1lc 1600 Naga Epic Chroma|003F f1lw 1600 Naga Epic Chroma|0040 f1lc 820 Naga 2014|0041 f1lc 1600 Naga Hex|0042 f1lc 180 Abyssus 2014|0043 f1lc 1600 DeathAdder Chroma|0044 f1lc 1600 Mamba|0045 f1lw 1600 Mamba|0046 f1lc 1600 Mamba Tournament Edition|0048 f1lc 820 Orochi|004C f1lc! 1600 Diamondback Chroma|004F f1lc 200 DeathAdder 2000|005F f1lc 200 DeathAdder 2000 (Alt)|0050 31lc 1600 Naga Hex V2|0053 f1lc 1600 Naga Chroma|0054 f1lc 350 DeathAdder 3500|0059 31lc 1600 Lancehead|005A 31lw 1600 Lancehead|005B f1lc 500 Abyssus V2|005C 31lc 1600 DeathAdder Elite|005E f1lc 200 Abyssus 2000|0060 31lc 1600 Lancehead Tournament Edition|0064 31lc 1600 Basilisk|0065 31lc 640 Basilisk Essential|0067 f1lc 1600 Naga Trinity|006A f1lc 720 Abyssus Elite (D.Va Edition)|006B f1lc 720 Abyssus Essential|006C 11lc 1600 Mamba Elite|0084 31lc 2000 DeathAdder V2|0085 11lc 2000 Basilisk V2|008C 31lc 850 DeathAdder V2 Mini|008D 11lc 2000 Naga Left-Handed Edition 2020|0091 f8hc 2000 Viper 8KHz|00A1 11lc 850 DeathAdder V2 Lite|00B2 18hc 3000 DeathAdder V3|00B3 18hw 3000 HyperPolling Wireless Dongle|0096 11lc 1800 Naga X|0099 11lc 2600 Basilisk V3|00CB 11lc 3500 Basilisk V3 35K|0062 11lw 720 Atheris|0094 11lw 1800 Orochi V2|00E0 11lw 1800 Orochi V2 (2026)|007A 31lc 2000 Viper Ultimate|007B 31hw 2000 Viper Ultimate|007C 31lc 2000 DeathAdder V2 Pro|007D 31lw 2000 DeathAdder V2 Pro|009E 11lc 3000 Viper Mini Signature Edition|009F 18hw 3000 Viper Mini Signature Edition|00B8 11lw! 3000 Viper V3 HyperSpeed|00DE 11lc 3500 Viper V3 Pro SE|00DF 11lw 3500 Viper V3 Pro SE|00A4 11hw 3000 Mouse Dock Pro|006F 31lw 1600 Lancehead Wireless|0070 31lc 1600 Lancehead Wireless|0072 31lw 1600 Mamba Wireless|0073 31lc 1600 Mamba Wireless|0077 11lw 1600 Pro Click|0080 11lc 1600 Pro Click|0083 f1lw 1600 Basilisk X HyperSpeed|0086 11lc 2000 Basilisk Ultimate|0088 11lw 2000 Basilisk Ultimate|008F 11lc 2000 Naga Pro|0090 11lw 2000 Naga Pro|009A 11lw 1200 Pro Click Mini|009C 11lw 1400 DeathAdder V2 X HyperSpeed|00A7 11lc! 3000 Naga V2 Pro|00A8 11hw! 3000 Naga V2 Pro|00E7 11lc 5000 Naga V3 Pro|00E8 11hw 5000 Naga V3 Pro|00AA 11lc 3000 Basilisk V3 Pro|00AB 11lw 3000 Basilisk V3 Pro|00AF 11lc 3000 Cobra Pro|00B0 11hw 3000 Cobra Pro|00DA 11lc 2600 Cobra HyperSpeed|00DB 11hw 2600 Cobra HyperSpeed|00B4 11lw! 3000 Naga V2 HyperSpeed|00B6 11lc! 3000 DeathAdder V3 Pro|00B7 11lw! 3000 DeathAdder V3 Pro|00B9 11lw 1800 Basilisk V3 X HyperSpeed|00BE 18hc 4500 DeathAdder V4 Pro|00BF 18hw 4500 DeathAdder V4 Pro|00EF 18hc 4500 DeathAdder V4 Pro Carbon Fiber Edition|00F0 18hw 4500 DeathAdder V4 Pro Carbon Fiber Edition|00C2 11lc 3000 DeathAdder V3 Pro|00C3 11hw 3000 DeathAdder V3 Pro|00C4 11lc 3000 DeathAdder V3 HyperSpeed|00C5 11lw 3000 DeathAdder V3 HyperSpeed|00C7 11lc 2000 Pro Click V2 Vertical Edition|00C8 11lw 2000 Pro Click V2 Vertical Edition|00CC 11lc 3500 Basilisk V3 Pro 35K|00CD 11lw 3500 Basilisk V3 Pro 35K|00D0 11lc 2000 Pro Click V2|00D1 11lw 2000 Pro Click V2|00D3 11lc 1800 Basilisk Mobile|00D4 11lw 1800 Basilisk Mobile|00D6 11lc 3500 Basilisk V3 Pro 35K Phantom Green|00D7 11lw 3500 Basilisk V3 Pro 35K Phantom Green";
        static readonly Dictionary<int, Model> Models = List.Split('|').Select(s => s.Split(new[] { ' ' }, 4)).ToDictionary(p => int.Parse(p[0], NumberStyles.HexNumber), p => new Model { Id = (byte)(p[1][0] == 'f' ? 0xFF : p[1][0] == '3' ? 0x3F : 0x1F), Fast = p[1][1] == '8', High = p[1][2] == 'h', Air = p[1][3] == 'w', Safe = p[1].EndsWith("!"), Max = int.Parse(p[2]) * 10, Name = p[3] });
        public static bool Knows(int product) { return Models.ContainsKey(product); } public static int Count { get { return Models.Count; } }
        public static bool Wireless(Device d) { Model m; return Models.TryGetValue(d.Product, out m) && m.Air; }

        readonly IPipe pipe; readonly Model model; readonly int product; readonly byte store; int x, y; public MouseInfo Info { get; private set; }
        public RazerSession(IBus bus, Device d) { if (d == null || !d.IsRazer) throw new Exception("연결된 마우스 모델 미확인"); model = Models[d.Product]; product = d.Product; store = (byte)(product == 0x84 ? 0 : 1); pipe = bus.Open(d, false); }
        public void Dispose() { pipe.Dispose(); }

        static byte Check(byte[] b) { byte c = 0; for (int i = 3; i < 89; i++) c ^= b[i]; return c; }
        class Refused : Exception { public Refused() : base("마우스가 요청을 거부함") { } }
        /// <summary>b[0] is the report number; then status, answer id, size at 6, class at 7, command at 8, values from 9, check at 89.</summary>
        byte[] Send(byte id, byte group, byte command, byte size, params byte[] values)
        {
            bool read = command >= 0x80; if (!read && !(group == 4 && command == 5 && size == 7 || group == 0 && command == 5 && size == 1 || group == 0 && command == 0x40 && size == 2 || group == 7 && command == 3 && size == 2)) throw new Exception("Command not allowed");
            var q = new byte[91]; q[2] = id; q[6] = size; q[7] = group; q[8] = command; values.CopyTo(q, 9); q[89] = Check(q);
            for (int n = 0; n < (read && !quick ? 3 : 1); n++) // a change is sent once; reading back tells whether it took
            {
                if (!pipe.SetFeature(q)) throw new Exception("Razer 마우스와 통신할 수 없습니다. Razer Synapse를 종료한 뒤 다시 시도하세요.");
                for (int i = 0; i < (quick ? 4 : 8); i++)
                {
                    Settle.For(i < 2 ? 20 : 60); var r = new byte[91]; if (!pipe.GetFeature(r) || r[89] != Check(r) || r[7] != group || r[8] != command || r[1] < 2) continue; // busy, garbled, or the answer to something else
                    if (r[1] == 2) return r.Skip(9).Take(Math.Max(size, r[6])).ToArray(); if (r[1] == 4) break; throw new Refused(); // 4: the receiver got nothing from the mouse
                }
            }
            throw new Exception("마우스 응답 없음");
        }
        bool quick, rests; readonly Extras extras = new Extras();
        // wired halves of old wireless mice: no cell inside, so no sleep time either
        static readonly int[] NoCell = { 0x24, 0x3E, 0x44, 0x59 };
        bool Cell { get { return !NoCell.Contains(product) && Models.Values.Any(m => m.Air && m.Name == model.Name); } }
        /// <summary>Seconds, high byte first. Asked once and briefly unless the mouse has answered before; 0 when it does not tell.</summary>
        int Rest() { if (!Cell) return 0; quick = !rests; try { var r = Ask(7, 0x83, 2); rests = true; return r[0] << 8 | r[1]; } catch { return 0; } finally { quick = false; } }
        byte[] Ask(byte group, byte command, byte size, params byte[] values) { return Send(model.Id, group, command, size, values); }

        /// <summary>Only wireless models are asked, on their cable too. Some of them refuse the question about charging.</summary>
        public Power Battery()
        {
            if (!Models.Values.Any(m => m.Air && m.Name == model.Name)) return null; int n = Ask(7, 0x80, 2)[1]; bool? on = null; try { byte c = Ask(7, 0x84, 2)[1]; if (c < 2) on = c == 1; } catch { } return Power.Of((int)Math.Round(n * 100 / 255.0), on);
        }
        public void Prepare() { try { ReadDpi(); } catch (Refused) { throw new AtkSession.Unknown("Razer " + model.Name, "https://www.razer.com/synapse-4"); } }
        void ReadDpi() { var r = Ask(4, 0x85, 7, store); x = r[1] << 8 | r[2]; y = r[3] << 8 | r[4]; if (x < 100 || x > model.Max || y < 100 || y > model.Max) throw new Refused(); }
        int ReadRate() { int n = model.High ? Ask(0, 0xC0, 2, 0)[1] : Ask(0, 0x85, 1)[0], top = model.High ? 8000 : 1000; return n == 0 || top % n != 0 ? 0 : top / n; }
        public MouseProfile Read()
        {
            try
            {
                extras.Clear(); ReadDpi(); int hz = ReadRate(); var rates = model.Fast ? new[] { 125, 500, 1000, 2000, 4000, 8000 } : new[] { 125, 500, 1000 }; if (hz == 0) throw new Refused(); rates = rates.Union(new[] { hz }).OrderBy(v => v).ToArray();
                var l = new List<int>(); for (int v = 100; v <= model.Max; v += 50) l.Add(v); var dpis = l.Union(new[] { x }).OrderBy(v => v).ToArray();
                Info = new MouseInfo { Kind = "razer " + product + "," + string.Join(",", rates), Name = "Razer " + model.Name, Url = "https://www.razer.com/synapse-4", Photo = false, Safe = model.Safe, Trust = "razer-" + product.ToString("x4"), Allowed = dpis, Min = dpis[0], Max = dpis.Last(), Rates = rates, Presets = new[] { 400, 800, 1600, 3200 }.Where(v => v <= model.Max).ToArray(), Lods = null, Toggles = new string[0], Sub = "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다." };
                int rest = Rest(); var naps = Extra.Minutes(Extra.Range(1, 15)); if (rest >= 60 && rest <= 900) naps = naps.Union(new[] { rest }).OrderBy(v => v).ToArray(); // any second in between is allowed
                extras.Offer("sleep", rest, naps, v => Ask(7, 3, 2, (byte)(v >> 8), (byte)v)); return extras.Put(new MouseProfile { DPI = x, Polling = hz }, Info);
            }
            catch (Refused) { throw new AtkSession.Unknown("Razer " + model.Name, "https://www.razer.com/synapse-4"); }
        }
        public void Apply(MouseProfile w, MouseProfile now)
        {
            if (!Info.Fits(w)) throw new Exception("프로필 값이 올바르지 않습니다."); w = Info.Fill(w, now);
            if (w.DPI != now.DPI)
            {
                if (x != y) throw new Exception("가로와 세로 DPI가 다르게 설정된 마우스입니다. DPI는 공식 프로그램에서 바꾸세요."); byte h = (byte)(w.DPI >> 8), l = (byte)w.DPI;
                Ask(4, 5, 7, store, h, l, h, l, 0, 0); ReadDpi(); if (x != w.DPI || y != w.DPI) throw new Exception("설정 적용 확인 실패");
            }
            if (w.Polling != now.Polling)
            {
                if (!model.High) Ask(0, 5, 1, (byte)(1000 / w.Polling));
                else { byte n = (byte)(8000 / w.Polling); Ask(0, 0x40, 2, 0, n); if (product == 0xC1 || product == 0xB2) Send(0x1F, 0, 0x40, 2, 1, n); else if (product == 0xB3) Send(0xFF, 0, 0x40, 2, 1, n); } // these keep the rate only after a second message
                Settle.For(200); if (ReadRate() != w.Polling) throw new Exception("설정 적용 확인 실패"); // the wireless link restarts for a moment
            }
            extras.Send(w, now);
        }
    }

    /// <summary>Simulated Razer mouse. Answers only to its own id, is busy at first, and shows the previous reply until the new one is ready.</summary>
    public class SimRazer : IPipe
    {
        public class State
        {
            public int Pid = 0xC1, X = 800, Y = 800, Rate = 1000, Pending, Cell = 209, Plug, Rest = 300; public byte Id = 0x1F; public bool On = true, Blocked, Refuse, Deaf; public List<string> Log = new List<string>();
            public Device Device { get { return new Device { Path = "sim-razer", Name = "Razer Mouse", Vendor = 0x1532, Product = Pid, Page = 1, Usage = 2, Input = 9, Feature = 91 }; } }
        }
        readonly State s; byte[] last = new byte[91], next; int wait; public SimRazer(State s) { this.s = s; } public void Dispose() { } public void Write(byte[] r) { throw new Exception("not used"); } public byte[] Read(int n) { throw new Exception("not used"); } public byte[] Read(int n, int ms) { throw new Exception("not used"); }
        static byte Sum(byte[] b) { byte c = 0; for (int i = 3; i < 89; i++) c ^= b[i]; return c; }
        public bool SetFeature(byte[] q)
        {
            if (s.Blocked) return false; s.Log.Add(BitConverter.ToString(q, 2, 16)); if (q.Length != 91 || q[0] != 0 || q[89] != Sum(q) || q[2] != s.Id && !(q[7] == 0 && q[8] == 0x40)) return true; // a wrong id gets no answer at all
            var r = (byte[])q.Clone(); r[1] = 2; int g = q[7], c = q[8]; bool old = s.Pid != 0xC1 && s.Pid != 0xB2 && s.Pid != 0xB3;
            if (!s.On) r[1] = 4; else if (s.Refuse) r[1] = 5;
            else if (g == 7 && c == 0x80) r[10] = (byte)s.Cell; else if (g == 7 && c == 0x84 && s.Plug >= 0) r[10] = (byte)s.Plug;
            else if (g == 7 && c == 0x83 && s.Rest >= 0) { r[9] = (byte)(s.Rest >> 8); r[10] = (byte)s.Rest; } else if (g == 7 && c == 3 && s.Rest >= 0) { if (!s.Deaf) s.Rest = q[9] << 8 | q[10]; }
            else if (g == 4 && c == 0x85) { r[10] = (byte)(s.X >> 8); r[11] = (byte)s.X; r[12] = (byte)(s.Y >> 8); r[13] = (byte)s.Y; } else if (g == 4 && c == 5) { if (!s.Deaf) { s.X = q[10] << 8 | q[11]; s.Y = q[12] << 8 | q[13]; } }
            else if (g == 0 && c == 0x85 && old) r[9] = (byte)(1000 / s.Rate); else if (g == 0 && c == 5 && old) s.Rate = 1000 / q[9]; else if (g == 0 && c == 0xC0 && !old) r[10] = (byte)(8000 / s.Rate); else if (g == 0 && c == 0x40 && !old) { if (q[9] == 0) s.Pending = 8000 / q[10]; else if (s.Pending == 8000 / q[10]) s.Rate = s.Pending; } else r[1] = 5;
            r[89] = Sum(r); next = r; wait = 2; return true;
        }
        public bool GetFeature(byte[] b) { if (s.Blocked) return false; if (next != null && --wait <= 0) { last = next; next = null; } last.CopyTo(b, 0); return true; }
    }
}
