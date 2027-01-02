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
        const string List = "0078 f1lc 1600 Viper|008A f1lc 850 Viper Mini|00A3 f1lc 850 Cobra|00A5 11lc! 3000 Viper V2 Pro|00A6 11hw! 3000 Viper V2 Pro|00C0 11lc! 3500 Viper V3 Pro|00C1 18hw! 3500 Viper V3 Pro|006E 31lc 640 DeathAdder Essential|0071 31lc 640 DeathAdder Essential White Edition|0098 31lc 640 DeathAdder Essential (2021)|0015 f1lc 820 Naga|001F f1lc 820 Naga Epic|0020 f1lc 180 Abyssus 1800|0024 f1lc 820 Mamba 2012|0025 f1lw 820 Mamba 2012|002E f1lc 820 Naga 2012|002F f1lc 820 Imperator 2012|0032 f1lc 820 Ouroboros 2012|0034 f1lc 820 Taipan|0036 f1lc 820 Naga Hex (Red)|0037 f1lc 640 DeathAdder 2013|0038 f1lc 180 DeathAdder 1800|0039 f1lw 820 Orochi 2013|003E f1lc 1600 Naga Epic Chroma|003F f1lw 1600 Naga Epic Chroma|0040 f1lc 820 Naga 2014|0041 f1lc 1600 Naga Hex|0042 f1lc 180 Abyssus 2014|0043 f1lc 1600 DeathAdder Chroma|0044 f1lc 1600 Mamba|0045 f1lw 1600 Mamba|0046 f1lc 1600 Mamba Tournament Edition|0048 f1lc 820 Orochi|004C f1lc! 1600 Diamondback Chroma|004F f1lc 200 DeathAdder 2000|005F f1lc 200 DeathAdder 2000 (Alt)|0050 31lc 1600 Naga Hex V2|0053 f1lc 1600 Naga Chroma|0054 f1lc 350 DeathAdder 3500|0059 31lc 1600 Lancehead|005A 31lw 1600 Lancehead|005B f1lc 500 Abyssus V2|005C 31lc 1600 DeathAdder Elite|005E f1lc 200 Abyssus 2000|0060 31lc 1600 Lancehead Tournament Edition|0064 31lc 1600 Basilisk|0065 31lc 640 Basilisk Essential|0067 f1lc 1600 Naga Trinity|006A f1lc 720 Abyssus Elite (D.Va Edition)|006B f1lc 720 Abyssus Essential|006C 11lc 1600 Mamba Elite|0084 31lc 2000 DeathAdder V2|0085 11lc 2000 Basilisk V2|008C 31lc 850 DeathAdder V2 Mini|008D 11lc 2000 Naga Left-Handed Edition 2020|0091 f8hc 2000 Viper 8KHz|00A1 11lc 850 DeathAdder V2 Lite|00B2 18hc 3000 DeathAdder V3|00B3 18hw 3000 HyperPolling Wireless Dongle|0096 11lc 1800 Naga X|0099 11lc 2600 Basilisk V3|00CB 11lc 3500 Basilisk V3 35K|0062 11lw 720 Atheris|0094 11lw 1800 Orochi V2|00E0 11lw 1800 Orochi V2 (2026)|007A 31lc 2000 Viper Ultimate|007B 31hw 2000 Viper Ultimate|007C 31lc 2000 DeathAdder V2 Pro|007D 31lw 2000 DeathAdder V2 Pro|009E 11lc 3000 Viper Mini Signature Edition|009F 18hw 3000 Viper Mini Signature Edition|00B8 11lw! 3000 Viper V3 HyperSpeed|00DE 11lc 3500 Viper V3 Pro SE|00DF 11lw 3500 Viper V3 Pro SE|00A4 11hw 3000 Mouse Dock Pro|006F 31lw 1600 Lancehead Wireless|0070 31lc 1600 Lancehead Wireless|0072 31lw 1600 Mamba Wireless|0073 31lc 1600 Mamba Wireless|0077 11lw 1600 Pro Click|0080 11lc 1600 Pro Click|0083 f1lw 1600 Basilisk X HyperSpeed|0086 11lc 2000 Basilisk Ultimate|0088 11lw 2000 Basilisk Ultimate|008F 11lc 2000 Naga Pro|0090 11lw 2000 Naga Pro|009A 11lw 1200 Pro Click Mini|009C 11lw 1400 DeathAdder V2 X HyperSpeed|00A7 11lc! 3000 Naga V2 Pro|00A8 11hw! 3000 Naga V2 Pro|00E7 11lc 5000 Naga V3 Pro|00E8 11hw 5000 Naga V3 Pro|00AA 11lc 3000 Basilisk V3 Pro|00AB 11lw 3000 Basilisk V3 Pro|00AF 11lc 3000 Cobra Pro|00B0 11hw 3000 Cobra Pro|00DA 11lc 2600 Cobra HyperSpeed|00DB 11hw 2600 Cobra HyperSpeed|00B4 11lw! 3000 Naga V2 HyperSpeed|00B6 11lc! 3000 DeathAdder V3 Pro|00B7 11lw! 3000 DeathAdder V3 Pro|00B9 11lw 1800 Basilisk V3 X HyperSpeed|00BE 18hc 4500 DeathAdder V4 Pro|00BF 18hw 4500 DeathAdder V4 Pro|00EF 18hc 4500 DeathAdder V4 Pro Carbon Fiber Edition|00F0 18hw 4500 DeathAdder V4 Pro Carbon Fiber Edition|00C2 11lc 3000 DeathAdder V3 Pro|00C3 11hw 3000 DeathAdder V3 Pro|00C4 11lc 3000 DeathAdder V3 HyperSpeed|00C5 11lw 3000 DeathAdder V3 HyperSpeed|00C7 11lc 2000 Pro Click V2 Vertical Edition|00C8 11lw 2000 Pro Click V2 Vertical Edition|00CC 11lc 3500 Basilisk V3 Pro 35K|00CD 11lw 3500 Basilisk V3 Pro 35K|00D0 11lc 2000 Pro Click V2|00D1 11lw 2000 Pro Click V2|00D3 11lc 1800 Basilisk Mobile|00D4 11lw 1800 Basilisk Mobile|00D6 11lc 3500 Basilisk V3 Pro 35K Phantom Green|00D7 11lw 3500 Basilisk V3 Pro 35K Phantom Green|00E5 18hc 5000 Viper V4 Pro|00E6 18hw 5000 Viper V4 Pro|00E2 18hc 5000 Basilisk V4 Pro|00E3 18hw 5000 Basilisk V4 Pro";
        static readonly Dictionary<int, Model> Models = List.Split('|').Select(s => s.Split(new[] { ' ' }, 4)).ToDictionary(p => int.Parse(p[0], NumberStyles.HexNumber), p => new Model { Id = (byte)(p[1][0] == 'f' ? 0xFF : p[1][0] == '3' ? 0x3F : 0x1F), Fast = p[1][1] == '8', High = p[1][2] == 'h', Air = p[1][3] == 'w', Safe = p[1].EndsWith("!"), Max = int.Parse(p[2]) * 10, Name = p[3] });
        /// <summary>The V4 pair listens on its fourth interface instead of the pointer, and keeps its DPI in a table of stages.</summary>
        public static bool Staged(int product) { return product >= 0xE2 && product <= 0xE6 && product != 0xE4; } static bool Basilisk(int product) { return product == 0xE2 || product == 0xE3; }
        public static bool Fits(Device d)
        {
            if (d.Vendor != 0x1532 || d.Feature != 91 || !Knows(d.Product)) return false; if (!Staged(d.Product)) return d.Page == 1 && d.Usage == 2;
            return (d.Page == 1 || d.Page == 0x0C) && d.Path.IndexOf("mi_03", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        public static bool Knows(int product) { return Models.ContainsKey(product); } public static int Count { get { return Models.Count; } }
        public static bool Wireless(Device d) { Model m; return Models.TryGetValue(d.Product, out m) && m.Air; }

        readonly IPipe pipe; readonly Model model; readonly int product; readonly byte store, seen; int x, y; public MouseInfo Info { get; private set; }
        public RazerSession(IBus bus, Device d) { if (d == null || !d.IsRazer) throw new Exception("연결된 마우스 모델 미확인"); model = Models[d.Product]; product = d.Product; store = (byte)(product == 0x84 ? 0 : 1); seen = new[] { 0x78, 0x8A, 0xA3 }.Contains(product) ? (byte)0 : store; /* these three are read from the live value and written to the stored one */ pipe = bus.Open(d, false); }
        public void Dispose() { pipe.Dispose(); }

        static byte Check(byte[] b) { byte c = 0; for (int i = 3; i < 89; i++) c ^= b[i]; return c; }
        class Refused : Exception { public Refused() : base("마우스가 요청을 거부함") { } }
        /// <summary>b[0] is the report number; then status, answer id, size at 6, class at 7, command at 8, values from 9, check at 89.</summary>
        byte[] Send(byte id, byte group, byte command, byte size, params byte[] values)
        {
            bool read = command >= 0x80; if (!read && !(group == 4 && command == 5 && size == 7 && !Staged(product) || group == 4 && command == 6 && size == Table && Staged(product) || Staged(product) && (group == 0x0B && (command == 0x0B && size == 4 || command == 5 && size == 10 || command == 0x14 && size == 3 || (command == 0x10 || command == 0x11) && size == 2) || group == 7 && command == 1 && size == 1) || product == 0xE6 && group == 7 && command == 0x15 && size == 3 || group == 0 && command == 5 && size == 1 || group == 0 && command == 0x40 && size == 2 || group == 7 && command == 3 && size == 2)) throw new Exception("Command not allowed");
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
        // ---- what only the V4 pair is asked ----
        const byte Sensor = 4; const int Apart = 3; readonly HashSet<int> told = new HashSet<int>(); static readonly string[] Heights = { "Low", "Medium", "High", "따로 조절" }, Curves = { "끄기", "Classic", "Natural", "Jump" }, Lights = { "끄기", "배터리", "연결 상태", "폴링레이트", "DPI" };
        /// <summary>A question the mouse may not know. Until it has answered once it is asked briefly, and null means no answer.</summary>
        byte[] Maybe(byte group, byte command, byte size, params byte[] values)
        {
            int key = group << 8 | command; quick = !told.Contains(key); try { var r = Ask(group, command, size, values); told.Add(key); return r; } catch { return null; } finally { quick = false; }
        }
        /// <summary>Lift-off: one of three heights, or 3 when lifting and landing have their own; -1 when it is off or not understood.</summary>
        int Lift()
        {
            var on = Maybe(0x0B, 0x83, 3, 0, Sensor); if (on == null || on[2] != 1) return -1; var r = Maybe(0x0B, 0x8B, 4, 0, Sensor); if (r == null) return -1; return r[2] == 1 && r[3] < 3 ? r[3] : r[2] == 4 ? Apart : -1;
        }
        void PutLift(int v)
        {
            if (v < Apart) { Ask(0x0B, 0x0B, 4, 0, Sensor, 1, (byte)v); return; } var r = Ask(0x0B, 0x85, 10, 0, Sensor); int up = r[3] + 1, down = r[4] + 1; if (!Pair(up, down)) { up = 3; down = 2; }
            Ask(0x0B, 0x0B, 4, 0, Sensor, 4, (byte)(Basilisk(product) ? 1 : 0)); PutPair(up, down);
        }
        static bool Pair(int up, int down) { return up >= 2 && up <= 26 && down >= 1 && down < up; }
        /// <summary>The answer has one byte more in front of the two heights than the change has, so it is never sent back as read.</summary>
        void PutPair(int up, int down) { Ask(0x0B, 5, 10, 0, Sensor, (byte)(up - 1), (byte)(down - 1)); }
        MouseProfile want; bool paired;
        void Rich(int lift)
        {
            byte shelf = Shelf();
            if (lift == Apart)
            {
                var r = Maybe(0x0B, 0x85, 10, 0, Sensor); Action<int> put = v => { if (want.LOD != Apart || paired) return; paired = true; PutPair(want.Ask("liftup", 0), want.Ask("liftdn", 0)); };
                if (r != null && Pair(r[3] + 1, r[4] + 1)) { extras.Offer("liftup", r[3] + 1, Extra.Range(2, 26), put); extras.Offer("liftdn", r[4] + 1, Extra.Range(1, 25), put); }
            }
            var a = Maybe(0x0B, 0x94, 3, shelf); if (a != null) extras.Offer("angle", a[1] == 0 ? 0 : (sbyte)a[2], Extra.Range(-44, 44), v => Ask(0x0B, 0x14, 3, shelf, (byte)(v == 0 ? 0 : 1), (byte)v));
            var s = Maybe(0x0B, 0x90, 2, shelf); var m = s == null ? null : Maybe(0x0B, 0x91, 2, shelf); // a curve of the owner's own (3) is left alone
            if (m != null) extras.Offer("accel", s[1] == 0 ? 0 : m[1] + 1, new[] { 0, 1, 2, 3 }, v => { Ask(0x0B, 0x10, 2, shelf, (byte)(v == 0 ? 0 : 1)); if (v > 0) Ask(0x0B, 0x11, 2, shelf, (byte)(v - 1)); }, Curves);
            var b = Maybe(7, 0x81, 1); if (b != null) { int n = (int)Math.Round(b[0] * 100 / 255.0); var steps = Extra.Range(5, 100, 5); if (n > 5) steps = steps.Union(new[] { n }).OrderBy(v => v).ToArray(); extras.Offer("low", n, steps, v => Ask(7, 1, 1, (byte)((v * 255 + 50) / 100))); }
            if (product != 0xE6) return; var l = Maybe(7, 0x95, 3); if (l != null && l.Take(3).All(x => x < 5)) for (int i = 0; i < 3; i++) { int at = i; extras.Offer("led" + (i + 1), l[i], new[] { 0, 1, 2, 3, 4 }, v => { var q = Ask(7, 0x95, 3).Take(3).ToArray(); q[at] = (byte)v; Ask(7, 0x15, 3, q); }, Lights); }
        }
        public void Prepare() { try { ReadDpi(); } catch (Refused) { throw new AtkSession.Unknown("Razer " + model.Name, "https://www.razer.com/synapse-4"); } }
        const byte Table = 38; // storage, stage in use, how many; then number, X, Y and two spare bytes for each of up to five
        /// <summary>Where the DPI table in use is kept. The Basilisk has one for each of its five profiles.</summary>
        byte Shelf() { if (!Basilisk(product)) return 1; byte p = Ask(5, 0x84, 1)[0]; if (p < 1 || p > 5) throw new Refused(); return p; }
        byte[] Stages(byte shelf) { var t = Ask(4, 0x86, Table, shelf).Take(Table).ToArray(); if (t.Length < Table || t[2] < 1 || t[2] > 5 || t[1] < 1 || t[1] > t[2]) throw new Refused(); return t; }
        /// <summary>Changes the stage in use and hands every other byte of the table back as it was read.</summary>
        void PutStage(int dpi)
        {
            byte shelf = Shelf(); var t = Stages(shelf); if (!Basilisk(product)) { var live = Stages(0); if (live[2] != t[2]) throw new Exception("설정 적용 확인 실패"); t[1] = live[1]; }
            t[0] = shelf; int at = 3 + (t[1] - 1) * 7; t[at + 1] = t[at + 3] = (byte)(dpi >> 8); t[at + 2] = t[at + 4] = (byte)dpi; Ask(4, 6, Table, t);
        }
        void ReadDpi() { var r = Staged(product) ? null : Ask(4, 0x85, 7, seen); if (r == null) { var t = Stages(Basilisk(product) ? Shelf() : (byte)0); r = t.Skip(3 + (t[1] - 1) * 7).Take(5).ToArray(); } x = r[1] << 8 | r[2]; y = r[3] << 8 | r[4]; if (x < 100 || x > model.Max || y < 100 || y > model.Max) throw new Refused(); }
        int ReadRate() { int n = model.High ? Ask(0, 0xC0, 2, 0)[1] : Ask(0, 0x85, 1)[0], top = model.High ? 8000 : 1000; return n == 0 || top % n != 0 ? 0 : top / n; }
        public MouseProfile Read()
        {
            try
            {
                extras.Clear(); ReadDpi(); int hz = ReadRate(); var rates = model.Fast ? new[] { 125, 500, 1000, 2000, 4000, 8000 } : new[] { 125, 500, 1000 }; if (hz == 0) throw new Refused(); rates = rates.Union(new[] { hz }).OrderBy(v => v).ToArray();
                var l = new List<int>(); for (int v = 100; v <= model.Max; v += 50) l.Add(v); var dpis = l.Union(new[] { x }).OrderBy(v => v).ToArray();
                Info = new MouseInfo { Kind = "razer " + product + "," + string.Join(",", rates), Name = "Razer " + model.Name, Url = "https://www.razer.com/synapse-4", Photo = false, Safe = model.Safe, Trust = "razer-" + product.ToString("x4"), Allowed = dpis, Min = dpis[0], Max = dpis.Last(), Rates = rates, Presets = new[] { 400, 800, 1600, 3200 }.Where(v => v <= model.Max).ToArray(), Lods = null, Toggles = new string[0], Sub = "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다." };
                int lift = Staged(product) ? Lift() : -1; if (lift >= 0) { Info.Lods = Heights; if (lift == Apart) Info.Sub = "들 때와 내려놓을 때의 높이는 고급 탭에서 바꿉니다."; } if (Staged(product)) Rich(lift); int rest = Rest(); var naps = Extra.Minutes(Extra.Range(1, 15)); if (rest >= 60 && rest <= 900) naps = naps.Union(new[] { rest }).OrderBy(v => v).ToArray(); // any second in between is allowed
                extras.Offer("sleep", rest, naps, v => Ask(7, 3, 2, (byte)(v >> 8), (byte)v)); return extras.Put(new MouseProfile { DPI = x, Polling = hz, LOD = Math.Max(0, lift) }, Info);
            }
            catch (Refused) { throw new AtkSession.Unknown("Razer " + model.Name, "https://www.razer.com/synapse-4"); }
        }
        public void Apply(MouseProfile w, MouseProfile now)
        {
            if (!Info.Fits(w)) throw new Exception("프로필 값이 올바르지 않습니다."); w = Info.Fill(w, now); want = w; paired = false; if (Info.Lods != null && w.LOD == Apart && w.More != null && w.More.ContainsKey("liftup") && !Pair(w.Ask("liftup", 0), w.Ask("liftdn", 0))) throw new Exception("내려놓는 높이는 드는 높이보다 낮아야 합니다.");
            if (w.DPI != now.DPI)
            {
                if (x != y) throw new Exception("가로와 세로 DPI가 다르게 설정된 마우스입니다. DPI는 공식 프로그램에서 바꾸세요."); byte h = (byte)(w.DPI >> 8), l = (byte)w.DPI;
                if (Staged(product)) PutStage(w.DPI); else Ask(4, 5, 7, store, h, l, h, l, 0, 0); ReadDpi(); if (x != w.DPI || y != w.DPI) throw new Exception("설정 적용 확인 실패");
            }
            if (w.Polling != now.Polling)
            {
                if (!model.High) Ask(0, 5, 1, (byte)(1000 / w.Polling));
                else { byte n = (byte)(8000 / w.Polling); Ask(0, 0x40, 2, 0, n); if (product == 0xC1 || product == 0xB2 || Staged(product)) Send(0x1F, 0, 0x40, 2, 1, n); else if (product == 0xB3) Send(0xFF, 0, 0x40, 2, 1, n); } // these keep the rate only after a second message
                Settle.For(200); if (ReadRate() != w.Polling) throw new Exception("설정 적용 확인 실패"); // the wireless link restarts for a moment
            }
            if (Info.Lods != null && w.LOD != now.LOD) { PutLift(w.LOD); if (Lift() != w.LOD) throw new Exception("설정 적용 확인 실패"); }
            extras.Send(w, now);
        }
    }

    /// <summary>Simulated Razer mouse. Answers only to its own id, is busy at first, and shows the previous reply until the new one is ready.</summary>
    public class SimRazer : IPipe
    {
        public class State
        {
            public int Pid = 0xC1, X = 800, Y = 800, Rate = 1000, Pending, Cell = 209, Plug, Rest = 300; public byte Id = 0x1F; public bool On = true, Blocked, Refuse, Deaf; public int Slot = 1, Smart = 1, LiftMode = 1, LiftAt = 1, Up = 9, Down = 6, Turned, Turn = 5, Curving, Curve, Low = 51; public byte[] Leds = { 1, 2, 3 }; public bool Plain; public byte[][] Shelves; // DPI tables of the V4 pair, one for each profile
            public int StageX(int shelf, int stage) { int at = 3 + (stage - 1) * 7; return Shelves[shelf][at + 1] << 8 | Shelves[shelf][at + 2]; }
            public static State V4(int pid) { var s = new State { Pid = pid, Shelves = new byte[6][] }; for (int p = 1; p < 6; p++) { var t = new byte[38]; t[0] = (byte)p; t[1] = 2; t[2] = 3; for (int i = 0; i < 3; i++) { int v = 400 << i, at = 3 + i * 7; t[at] = (byte)i; t[at + 1] = t[at + 3] = (byte)(v >> 8); t[at + 2] = t[at + 4] = (byte)v; t[at + 5] = 0x77; } s.Shelves[p] = t; } return s; }
            bool Cat { get { return Shelves != null; } } public List<string> Log = new List<string>();
            public Device Device { get { return new Device { Path = Cat ? "sim-razer&mi_03" : "sim-razer", Name = "Razer Mouse", Vendor = 0x1532, Product = Pid, Page = Cat ? 0x0C : 1, Usage = Cat ? 1 : 2, Input = 9, Feature = 91 }; } }
        }
        readonly State s; byte[] last = new byte[91], next; int wait; public SimRazer(State s) { this.s = s; } public void Dispose() { } public void Write(byte[] r) { throw new Exception("not used"); } public byte[] Read(int n) { throw new Exception("not used"); } public byte[] Read(int n, int ms) { throw new Exception("not used"); }
        static byte Sum(byte[] b) { byte c = 0; for (int i = 3; i < 89; i++) c ^= b[i]; return c; }
        public bool SetFeature(byte[] q)
        {
            if (s.Blocked) return false; s.Log.Add(BitConverter.ToString(q, 2, 16)); if (q.Length != 91 || q[0] != 0 || q[89] != Sum(q) || q[2] != s.Id && !(q[7] == 0 && q[8] == 0x40)) return true; // a wrong id gets no answer at all
            var r = (byte[])q.Clone(); r[1] = 2; int g = q[7], c = q[8]; bool old = s.Pid != 0xC1 && s.Pid != 0xB2 && s.Pid != 0xB3 && s.Shelves == null; bool cat = s.Shelves != null, basil = s.Pid == 0xE2 || s.Pid == 0xE3;
            if (!s.On) r[1] = 4; else if (s.Refuse) r[1] = 5;
            else if (g == 7 && c == 0x80) r[10] = (byte)s.Cell; else if (g == 7 && c == 0x84 && s.Plug >= 0) r[10] = (byte)s.Plug;
            else if (g == 7 && c == 0x83 && s.Rest >= 0) { r[9] = (byte)(s.Rest >> 8); r[10] = (byte)s.Rest; } else if (g == 7 && c == 3 && s.Rest >= 0) { if (!s.Deaf) s.Rest = q[9] << 8 | q[10]; }
            else if (cat && basil && g == 5 && c == 0x84) r[9] = (byte)s.Slot;
            else if (cat && g == 4 && c == 0x86 && q[6] == 38 && (q[9] > 0 || !basil) && q[9] < 6) { byte k = q[9]; Array.Copy(s.Shelves[k == 0 ? s.Slot : k], 0, r, 9, 38); r[9] = k; }
            else if (cat && g == 4 && c == 6 && q[6] == 38 && q[9] > 0 && q[9] < 6) { if (!s.Deaf) Array.Copy(q, 9, s.Shelves[q[9]], 0, 38); }
            else if (cat && g == 4) r[1] = 5;
            else if (cat && g == 0x0B && (s.Plain || (c & 0x7F) != 0x14 && (c & 0x7F) != 0x10 && (c & 0x7F) != 0x11 && (q[9] != 0 || q[10] != 4))) r[1] = 5;
            else if (cat && s.Deaf && (g == 0x0B || g == 7) && c < 0x80) { }
            else if (cat && g == 0x0B && c == 0x83) r[11] = (byte)s.Smart; else if (cat && g == 0x0B && c == 0x8B) { r[11] = (byte)s.LiftMode; r[12] = (byte)s.LiftAt; } else if (cat && g == 0x0B && c == 0x85) { r[11] = 9; r[12] = (byte)s.Up; r[13] = (byte)s.Down; }
            else if (cat && g == 0x0B && c == 0x0B) { s.LiftMode = q[11]; s.LiftAt = q[12]; } else if (cat && g == 0x0B && c == 5) { if (s.LiftMode != 4) r[1] = 3; else { s.Up = q[11]; s.Down = q[12]; } }
            else if (cat && g == 0x0B && c == 0x94) { r[10] = (byte)s.Turned; r[11] = (byte)s.Turn; } else if (cat && g == 0x0B && c == 0x14) { s.Turned = q[10]; s.Turn = (sbyte)q[11]; }
            else if (cat && g == 0x0B && c == 0x90) r[10] = (byte)s.Curving; else if (cat && g == 0x0B && c == 0x10) s.Curving = q[10]; else if (cat && g == 0x0B && c == 0x91) r[10] = (byte)s.Curve; else if (cat && g == 0x0B && c == 0x11) s.Curve = q[10];
            else if (cat && !s.Plain && g == 7 && c == 0x81) r[9] = (byte)s.Low; else if (cat && g == 7 && c == 1) s.Low = q[9]; else if (cat && !s.Plain && g == 7 && c == 0x95) s.Leds.CopyTo(r, 9); else if (cat && g == 7 && c == 0x15) Array.Copy(q, 9, s.Leds, 0, 3);
            else if (g == 4 && c == 0x85) { r[10] = (byte)(s.X >> 8); r[11] = (byte)s.X; r[12] = (byte)(s.Y >> 8); r[13] = (byte)s.Y; } else if (g == 4 && c == 5) { if (!s.Deaf) { s.X = q[10] << 8 | q[11]; s.Y = q[12] << 8 | q[13]; } }
            else if (g == 0 && c == 0x85 && old) r[9] = (byte)(1000 / s.Rate); else if (g == 0 && c == 5 && old) s.Rate = 1000 / q[9]; else if (g == 0 && c == 0xC0 && !old) r[10] = (byte)(8000 / s.Rate); else if (g == 0 && c == 0x40 && !old) { if (q[9] == 0) s.Pending = 8000 / q[10]; else if (s.Pending == 8000 / q[10]) s.Rate = s.Pending; } else r[1] = 5;
            r[89] = Sum(r); next = r; wait = 2; return true;
        }
        public bool GetFeature(byte[] b) { if (s.Blocked) return false; if (next != null && --wait <= 0) { last = next; next = null; } last.CopyTo(b, 0); return true; }
    }
}
