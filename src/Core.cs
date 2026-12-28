using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Hayen
{
    public static class Codes
    {
        public static readonly SortedDictionary<int, string> Names = new SortedDictionary<int, string>();
        static Codes()
        {
            for (int i = 0; i < 26; i++) Names[4 + i] = ((char)(65 + i)).ToString();
            for (int i = 1; i <= 9; i++) Names[29 + i] = i.ToString(); Names[39] = "0";
            for (int i = 1; i <= 12; i++) Names[57 + i] = "F" + i;
            var t = "40:Enter|41:Esc|42:Backspace|43:Tab|44:Space|45:-|46:=|47:[|48:]|49:\\|51:;|52:'|53:Grave|54:,|55:.|56:/|57:Caps Lock|70:PrtSc|71:Scroll Lock|72:Pause|73:Insert|74:Home|75:PgUp|76:Delete|77:End|78:PgDn|79:Right|80:Left|81:Down|82:Up|83:Num Lock|84:Num /|85:Num *|86:Num -|87:Num +|88:Num Enter|89:Num 1|90:Num 2|91:Num 3|92:Num 4|93:Num 5|94:Num 6|95:Num 7|96:Num 8|97:Num 9|98:Num 0|99:Num .|101:Menu|224:Left Ctrl|225:Left Shift|226:Left Alt|227:Left Win|228:Right Ctrl|229:Right Shift|230:Right Alt|231:Right Win";
            foreach (var s in t.Split('|')) { int c = s.IndexOf(':'); Names[int.Parse(s.Substring(0, c))] = s.Substring(c + 1); }
        }
        public static string Name(int c) { string s; return Names.TryGetValue(c, out s) ? s : c == 0 ? "없음" : c == 1 ? "투명" : c == Fn ? "Fn" : "고급 키"; }
        public static string Short(int c) { string s; return Names.TryGetValue(c, out s) ? s.Replace("Left ", "").Replace("Right ", "").Replace(" Lock", "") : c == 0 ? "" : c == 1 ? "▽" : c == Fn ? "Fn" : "···"; }
        public const int Other = 0x8600, Fn = 0x8601; // the Fn key of magnetic keyboards
        public static bool Basic(int c) { return c >= 4 && c <= 255; }
        public static int Step(int c, int by) { var k = Names.Keys.ToList(); return k[(k.IndexOf(c) + by + k.Count) % k.Count]; }
    }

    // Same JSON field names as v0.3, so existing profiles keep working.
    public class KeyboardBackup { public int Vendor, Product, Rows, Cols, Layers; public string Keymap; }
    class Undo { public int Layer, Row, Col, Old, New; public string Path; }
    struct Edit { public int Layer, Row, Col, Code; }

    /// <summary>Device state. All USB work runs off the UI thread, one job at a time.</summary>
    public class Core
    {
        readonly IBus bus; public readonly Catalog Catalog; readonly HashSet<string> trusted = new HashSet<string>(); int ticks; string signature = "";
        readonly string dir;
        public event Action Changed; public Func<string, string, string, Task<bool>> Ask;
        public Msg Status = "장치를 연결하면 자동으로 검색합니다."; public bool Bad, Busy; public string Folder { get { return dir; } }
        public List<Device> Devices = new List<Device>();
        public Device Kb; public Definition Def; public int Layers = 1, Layer, Current = -1, Target = 4; public BoardKey Selected; public Msg KbStatus = "연결 대기 중"; Undo undo;
        public Device Ms; byte[] map; public MouseProfile Base, Draft; public bool HasMotion = true, HasHyper = true; public Msg MsStatus = "연결 대기 중";
        public bool Dirty { get { return Ms != null && (Unsent || !Draft.Same(Base)); } }
        /// <summary>A mouse that cannot be read and has not been sent anything yet: even the starting values are worth sending.</summary>
        public bool Unsent { get { return IsShark ? !SharkKnown : Ms != null && !Info.Readable && !Sent(Info); } }
        // Attack Shark X3: cannot be read, so Hayen remembers what it last sent (null until then)
        public bool IsShark { get { return Ms != null && Ms.IsShark; } } public bool SharkKnown { get { return shark != null; } } SharkState shark; public MouseInfo Info = new MouseInfo(); public bool IsLogi { get { return Ms != null && Ms.IsLogi; } } public bool IsAtk { get { return Ms != null && Ms.IsAtk; } } bool Keeps { get { return Ms != null && (Ms.Keeps); } } IMouse Session(Device d) { return d.IsRazer ? (IMouse)new RazerSession(bus, d) : d.IsAtk ? new AtkSession(bus, d) : Maker.Of(d).Open(bus, d); }
        public bool MsTrusted { get { return !Info.View && (Info.Safe || trusted.Contains(Info.Trust)); } }
        string SharkFile(string n) { return Path.Combine(dir, "attack-shark-x3" + n + ".json"); }
        SharkState SharkLoad(string n) { try { var s = new JavaScriptSerializer().Deserialize<SharkState>(File.ReadAllText(SharkFile(n))); return s != null && s.Valid ? s : null; } catch { return null; } }
        string TrustFile { get { return Path.Combine(dir, "trusted-keyboards.txt"); } }
        /// <summary>Editing is off for a keyboard Hayen has only a definition for, until its owner checks the layout.</summary>
        public bool Trusted { get { return !Board.View && (Def.Builtin || Def.Safe || trusted.Contains(Def.Id)); } }
        public string LabelOf(BoardKey k) { if (map == null) return k.Label ?? ""; int o = ((Layer * Def.Rows + k.Row) * Def.Cols + k.Col) * 2; int c = o + 1 < map.Length ? map[o] << 8 | map[o + 1] : 0; return k.Label != null && !Codes.Basic(c) && c != 0 && Layer == 0 ? k.Label : Codes.Short(c); }
        void Remember(int l, int r, int c, int v) { if (map == null) return; int o = ((l * Def.Rows + r) * Def.Cols + c) * 2; if (o + 1 < map.Length) { map[o] = (byte)(v >> 8); map[o + 1] = (byte)v; } }
        public bool CanUndo { get { return Kb != null && undo != null && undo.Path == Kb.Path; } }

        /// <summary>Copies the data saved under the app's former name, once. The old folder is left as it was.</summary>
        public static void BringOver(string old, string dir)
        {
            if (Directory.Exists(dir) || !Directory.Exists(old)) return;
            string part = dir + ".part";
            try
            {
                if (Directory.Exists(part)) Directory.Delete(part, true);
                Directory.CreateDirectory(part);
                foreach (var d in Directory.GetDirectories(old, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(part + d.Substring(old.Length));
                foreach (var f in Directory.GetFiles(old, "*", SearchOption.AllDirectories)) File.Copy(f, part + f.Substring(old.Length));
                Directory.Move(part, dir);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        public Core(IBus bus, string dir)
        {
            this.bus = bus; this.dir = dir; Directory.CreateDirectory(dir);
            Catalog = new Catalog(dir); Def = Catalog.Default; try { foreach (var s in File.ReadAllLines(TrustFile)) trusted.Add(s.Trim()); } catch { }
            Draft = Base = new MouseProfile { DPI = 800, Polling = 1000, LOD = 1 };
        }
        void Say(Msg s, bool bad = false) { Status = s; Bad = bad; }
        void Tell() { if (Changed != null) Changed(); }
        // work runs on a pool thread and returns the state change to apply on the UI thread
        readonly System.Threading.SemaphoreSlim gate = new System.Threading.SemaphoreSlim(1);
        async Task Job(Func<Action> work, bool quiet = false)
        {
            // Background polling gives way; a user action waits for it instead of being dropped.
            if (quiet ? gate.CurrentCount == 0 : Busy) return;
            if (!quiet) { Busy = true; Tell(); }
            await gate.WaitAsync();
            bool changed = !quiet;
            try { var apply = await Task.Run(work); if (apply != null) { apply(); changed = true; } }
            catch (Exception e) { if (!quiet) Say(e.Message, true); }
            finally { gate.Release(); if (!quiet) Busy = false; if (changed) Tell(); }
        }

        /// <summary>Everything connected right now, in the order it was plugged in.</summary>
        public List<Item> Items = new List<Item>(); string useMouse, useKeyboard; int hurry; bool greeted;
        static string Sign(List<Device> l) { return string.Join("|", l.Where(d => d.External).Select(d => d.Path).OrderBy(s => s, StringComparer.Ordinal)); }
        class Found { public Item Item; public Action Use; }

        public Task Scan() { return Job(() => { Catalog.Forget(); hurry = 6; return Look(bus.List(), true); }); }
        /// <summary>Asks every connected product what it is. The page in use stays on its device while that is still there.</summary>
        Action Look(List<Device> list, bool asked)
        {
            var found = new List<Found>();
            foreach (var g in list.Where(d => d.External).GroupBy(d => d.Id))
            {
                var own = Brand.Of(g.First()) != null && Brand.Of(g.First()).Own; Found hit = null;
                if (g.Any(d => d.AnyMouse)) hit = LookMouse(g.ToList()); else if (g.Any(d => d.IsKeyboard) && (!own || Catalog.Added(g.First()) || g.Any(d => d.IsHall))) hit = LookKeyboard(g.ToList());
                if (hit == null) { var o = Item.Other(g); if (o != null) hit = new Found { Item = o }; }
                if (hit != null) found.Add(hit);
            }
            string sig = Sign(list);
            return () =>
            {
                var before = Items; Devices = list; signature = sig;
                Items = found.Select(f => f.Item).OrderBy(x => { int n = before.FindIndex(y => y.Id == x.Id); return n < 0 ? 999 : n; }).ToList();
                Pick(found, false); Pick(found, true);
                var fresh = Items.Where(x => !before.Any(y => y.Id == x.Id && (y.Ready || !x.Ready))).ToList(); var gone = before.Where(x => !Items.Any(y => y.Id == x.Id)).ToList();
                if (asked || !greeted) Say(Items.Count == 0 ? (Msg)"검색 완료 · 연결된 장치 없음" : L.M("검색 완료 · 장치 {0}개", Items.Count)); else if (fresh.Count > 0) Say(L.M("{0} 연결됨", fresh[0].Name)); else if (gone.Count > 0) Say(L.M("{0} 연결 해제", gone[0].Name));
                greeted = true;
            };
        }
        void Pick(List<Found> found, bool keyboard)
        {
            var can = found.Where(f => f.Item.Keyboard == keyboard && f.Item.Ready).ToList(); string want = keyboard ? useKeyboard : useMouse; var now = keyboard ? Kb : Ms;
            var next = can.FirstOrDefault(x => x.Item.Key == want) ?? can.FirstOrDefault(x => now != null && x.Item.Id == now.Id) ?? can.FirstOrDefault();
            if (next != null) next.Use(); else if (keyboard) { Kb = null; KbStatus = "연결 대기 중"; Current = -1; } else { Ms = null; MsStatus = "연결 대기 중"; }
        }
        /// <summary>Makes a listed device the one its page controls.</summary>
        public Task Use(Item it)
        {
            if (!it.Ready) return Task.FromResult(0); if (it.Keyboard) useKeyboard = it.Key; else useMouse = it.Key;
            var now = it.Keyboard ? Kb : Ms; if (now != null && now.Id == it.Id) return Task.FromResult(0);
            return Job(() => { var g = bus.List().Where(d => d.Id == it.Id).ToList(); var f = g.Count == 0 ? null : it.Keyboard ? LookKeyboard(g) : LookMouse(g); if (f == null || !f.Item.Ready) return () => Say("장치 응답 없음", true); return f.Use; });
        }
        /// <summary>Every 1.7 s: notices plugging and unplugging, retries devices that were not ready, and checks on wireless mice.</summary>
        public Task Poll()
        {
            return Job(() =>
            {
                var list = bus.List(); ticks++; if (Sign(list) != signature) { hurry = 8; return Look(list, false); }
                bool waiting = Items.Any(x => !x.Ready && (x.Asleep || x.Dev.IsVia && x.Url == null)); if (waiting && hurry > 0) { hurry--; return Look(list, false); }
                if (ticks % 4 != 0) return null; if (waiting) return Look(list, false);
                var fresh = new List<Action>(); foreach (var x in Items) if (x.Ready && !x.Keyboard && !x.Dev.IsShark) { Power cell; if (!Awake(x.Dev, ticks % 12 == 0, out cell)) return Look(list, false); if (cell != null && !cell.Same(x.Power)) { var y = x; fresh.Add(() => y.Power = cell); } } // the battery is asked about every 20 s, so that a charger shows soon
                foreach (var x in Items) if (x.Ready && x.Dev.IsShark && (x.Power == null || ticks % 36 == 0)) { var cell = Shark.Listen(bus, Shark.Teller(list, x.Dev), 500); if (cell != null && !cell.Same(x.Power)) { var y = x; fresh.Add(() => y.Power = cell); } } // this one speaks when it likes
                return fresh.Count == 0 ? (Action)null : () => fresh.ForEach(f => f());
            }, true);
        }
        bool Awake(Device d, bool ask, out Power cell)
        {
            cell = null;
            try { if (d.IsLogi) using (var s = new LogiSession(bus, d)) { s.Prepare(); if (ask) cell = Power.Ask(s); } else if (d.Keeps) using (var s = Session(d)) { s.Prepare(); if (ask) cell = Power.Ask(s); } else if (ask || d.Product == 0xEB01) using (var s = new MouseSession(bus, d)) { s.Prepare(); if (ask) cell = Power.Ask(s); } return true; }
            catch { return !d.IsLogi && !d.Keeps && d.Product != 0xEB01; } // a Ten Air on its cable is never asleep
        }
        /// <summary>Battery of the mouse on the mouse page, or null when it has none or does not tell.</summary>
        public Power MsPower { get { var x = Ms == null ? null : Items.FirstOrDefault(i => !i.Keyboard && i.Id == Ms.Id); return x == null ? null : x.Power; } }
        void Charge(Device d, Power p) { var x = Items.FirstOrDefault(i => !i.Keyboard && i.Id == d.Id); if (x != null && p != null) x.Power = p; }

        Found LookKeyboard(List<Device> g)
        {
            var own = g.FirstOrDefault(x => x.IsFgg || x.IsDeer || x.IsHall); if (own != null) { var hit = LookMagnetic(g, own); var who = Brand.Of(g[0]); if (hit.Item.Ready || !g.Any(x => x.IsVia) || who != null && who.Own && !Catalog.Added(g[0])) return hit; }
            var via = g.Where(x => x.IsVia).ToList(); var o = Item.Other(g) ?? new Item { Id = g[0].Id, Name = g[0].Name, Keyboard = true, Dev = g[0] }; o.Keyboard = true; o.Dev = via.Count > 0 ? via[0] : g[0];
            if (via.Count != 1) { o.Status = "장치 감지 · VIA 확인 필요"; return new Found { Item = o }; }
            var d = Catalog.Find(via[0]); if (d == null) { o.Status = "장치 감지 · 키보드 정보 없음"; o.Url = o.Url ?? "https://usevia.app/"; return new Found { Item = o }; } // nothing is sent until the model is known
            o.Name = d.Name; o.Url = null; o.Def = d; o.Status = "장치 감지 · VIA 확인 필요";
            try
            {
                int v = Via.Version(bus, via[0]), n = v < 9 || v > 12 ? 0 : Via.Layers(bus, via[0]); if (n < 1 || n > 16) return new Found { Item = o };
                if (d.Choices.Count > 0) { uint bits = 0; try { bits = Via.Options(bus, via[0]); } catch { } d.Arrange(bits); }
                byte[] m = d.Builtin ? null : Via.ReadMap(bus, via[0], d.Rows, d.Cols, n); var extra = global::Hayen.Board.Of(bus, via[0], d, v); o.Ready = true; o.Status = L.M("연결됨 · VIA {0} · {1} 레이어", v, n);
                return new Found { Item = o, Use = () => Take(via[0], d, m, n, o.Status, extra) };
            }
            catch { return new Found { Item = o }; }
        }
        void Take(Device dev, Definition d, byte[] m, int n, Msg status, Board extra)
        {
            bool other = Kb == null || Kb.Path != dev.Path, keep = !other && (MagDirty && MagKnown || LightDirty) && Board.Kind == extra.Kind; Kb = dev; Def = d; map = m; Layers = n; Selected = other ? null : Def.Keys.FirstOrDefault(k => Selected != null && k.Row == Selected.Row && k.Col == Selected.Col); Layer = Math.Min(Layer, n - 1); KbStatus = status;
            if (other) { Selected = null; Current = -1; undo = null; Layer = 0; } if (!keep) Settle(extra, !other);
        }
        /// <summary>Magnetic keyboards with their own protocol describe themselves, so no layout file is needed.</summary>
        Found LookMagnetic(List<Device> g, Device dev)
        {
            var o = Item.Other(g) ?? new Item { Id = dev.Id, Name = dev.Name }; o.Keyboard = true; o.Dev = dev; var hall = Hall.Of(dev); string link = hall != null ? hall.Url : o.Url;
            try
            {
                var d = dev.IsFgg ? Fgg.Layout(bus, dev) : dev.IsDeer ? Deer.Layout(bus, dev) : hall.Layout(bus, dev); var extra = global::Hayen.Board.Of(bus, dev, d, 0); if (hall != null && extra.Mag == null && extra.Zones.Count == 0) throw new Hall.Elsewhere(d.Name, extra.Url); int n = extra.Keys != null ? extra.Keys.Layers : extra.Remap ? 2 : 1; byte[] m = null;
                if (extra.Remap) try { m = Keys.Map(extra, bus, dev, d.Rows, d.Cols, n); } catch { if (extra.Keys == null) throw; extra.Keys = null; extra.Remap = false; } if (!extra.Remap && hall != null) n = 1; // keys that cannot be read are not offered; the rest still works
                o.Name = d.Name; o.Def = d; o.View = extra.View && extra.Url != null; o.Url = o.View ? extra.Url : null; o.Ready = true; o.Status = "연결됨 · 마그네틱 키보드"; return new Found { Item = o, Use = () => Take(dev, d, m, n, o.Status, extra) };
            }
            catch (Hall.Elsewhere e) { o.Name = e.Name ?? o.Name; if (e.Url != "") o.Url = e.Url ?? link; o.Status = o.Url != null ? "감지됨 · 공식 웹에서 설정" : "장치 감지 · 지원하지 않는 모델이거나 응답 없음"; return new Found { Item = o }; }
            catch { o.Url = link; o.Status = "장치 감지 · 지원하지 않는 모델이거나 응답 없음"; return new Found { Item = o }; }
        }
        readonly Dictionary<int, string> named = new Dictionary<int, string>(); // a mouse that falls asleep behind its receiver keeps the name it gave
        Found LookMouse(List<Device> g)
        {
            var old = Ms; bool dirty = !Draft.Same(Base); var o = Item.Other(g) ?? new Item { Id = g[0].Id, Name = Brand.Of(g[0]) != null ? Brand.Of(g[0]).Name : g[0].Name }; o.Keyboard = false; o.Dev = g.First(x => x.AnyMouse); o.Asleep = true; o.Status = "마우스 전원을 켜거나 움직여 주세요"; string link = o.Url; o.Url = null;
            foreach (var dev in g.Where(x => x.AnyMouse))
            {
                var d = dev; bool keep = old != null && old.Path == d.Path && dirty;
                try
                {
                    MouseProfile v = new MouseProfile(); MouseInfo info; Power cell = null; bool hm = false, hh = false;
                    if (d.IsShark) { info = MouseInfo.Shark(); hm = hh = true; }
                    else if (d.IsLogi) using (var s = new LogiSession(bus, d)) { s.Prepare(); info = s.Info; v = s.Read(); cell = Power.Ask(s); }
                    else if (d.Keeps) using (var s = Session(d)) { s.Prepare(); v = s.Read(); info = s.Info; v = Recall(info, v); hm = hh = info.Toggles.Length > 0; cell = Power.Ask(s); }
                    else using (var s = new MouseSession(bus, d)) { s.Prepare(); v = s.Values(); info = s.Info; hm = s.HasMotion; hh = s.HasHyper; cell = Power.Ask(s); }
                    o.Dev = d; o.Ready = true; o.Asleep = false; o.Power = cell ?? (d.IsShark ? Items.Where(i => i.Id == d.Id).Select(i => i.Power).FirstOrDefault() : null); o.View = info.View && info.Url != null; o.Name = named[o.Id] = info.Name; o.Url = info.Url; o.Status = d.IsShark || !info.Readable ? (Msg)"연결됨 · 현재 값을 읽을 수 없는 모델" : L.M("연결됨 · {0} DPI", v.DPI.ToString("N0"));
                    return new Found { Item = o, Use = () =>
                    {
                        bool same = old != null && old.Path == d.Path; Ms = d; Info = info; HasMotion = hm; HasHyper = hh;
                        if (d.IsShark) { if (!same) { shark = SharkLoad("-last"); Base = Draft = (shark ?? new SharkState()).View(); } MsStatus = shark == null ? "연결됨 · 현재 값을 읽을 수 없는 모델" : "연결됨 · 마지막으로 보낸 값 표시"; return; }
                        if (keep) { MsStatus = "연결됨 · 변경 대기"; return; } Base = Draft = v; MsStatus = info.Readable ? "연결됨 · 설정 읽기 완료" : Sent(info) ? "연결됨 · 마지막으로 보낸 값 표시" : "연결됨 · 현재 값을 읽을 수 없는 모델";
                    } };
                }
                catch (AtkSession.Unknown u) { o.Dev = d; o.Asleep = false; o.Url = link ?? u.Url; if (u.Name != null) o.Name = u.Name; o.Status = o.Url == null ? "연결됨 · Hayen에서 설정할 수 없는 모델" : "감지됨 · 공식 웹에서 설정"; return new Found { Item = o }; }
                catch { }
            }
            // a Logitech interface that no mouse answers on may be a keyboard or headset receiver: offer the maker's page as well
            if (o.Dev.IsLogi || o.Dev.Keeps) o.Url = link; if (o.Dev.Keeps && !o.Dev.Air) { o.Status = "감지됨 · 공식 웹에서 설정"; o.Asleep = hurry > 0; } // on a cable nothing sleeps: this is some other product of theirs, so stop asking after a few tries
            string knew; if (o.Asleep && named.TryGetValue(o.Id, out knew)) o.Name = knew;
            return new Found { Item = o };
        }

        // ---- keyboard ----
        public void Pick(BoardKey k) { Selected = k; Current = -1; Say(L.M("선택: {0}", LabelOf(k))); Tell(); }
        public void SetLayer(int l) { if (l < 0 || l >= Layers || l == Layer) return; Layer = l; Current = -1; Tell(); }
        public void SetTarget(int c) { Target = c; Tell(); }
        public Task ReadKey()
        {
            var bd = Board; var d = Kb; var k = Selected; int l = Layer; if (d == null || k == null) return Task.FromResult(0);
            return Job(() =>
            {
                int v = Keys.Get(bd, bus, d, l, k.Row, k.Col);
                return () => { if (Selected != k || Layer != l) return; Current = v; if (Codes.Basic(v)) Say("현재 장비 설정 읽기 완료"); else Say(bd.Keys != null ? "다른 기능이 지정된 키는 바꾸지 않습니다." : "고급 키코드는 공식 VIA에서만 변경하세요."); };
            });
        }
        public async Task WriteKey()
        {
            var bd = Board; var d = Kb; var k = Selected; int l = Layer, was = Current, to = Target; if (d == null || k == null || !Trusted || !Codes.Basic(was)) return; string label = LabelOf(k);
            if (!await Ask("키 변경", L.F("레이어 {0}의 {1} 키를 {2}(으)로 변경할까요?", l, label, Codes.Name(to)), "변경")) return;
            await Job(() =>
            {
                int now; try { now = Keys.Get(bd, bus, d, l, k.Row, k.Col); } catch { now = -1; }
                if (now != was) return () => { Current = -1; Say("현재 값이 변경되었습니다. 다시 읽으세요.", true); };
                try { File.WriteAllText(Path.Combine(dir, "last-key-backup.txt"), string.Format("layer={0} row={1} col={2} old={3} new={4}", l, k.Row, k.Col, was, to)); }
                catch { return () => Say("백업을 저장하지 못해 변경하지 않았습니다.", true); }
                var u = new Undo { Layer = l, Row = k.Row, Col = k.Col, Old = was, New = to, Path = d.Path };
                try { Keys.Set(bd, bus, d, l, k.Row, k.Col, to); } catch (Exception e) { int left; try { left = Keys.Get(bd, bus, d, l, k.Row, k.Col); } catch { left = -1; } return () => { if (left != was) undo = u; Current = -1; Say(e.Message, true); }; } // nothing changed: the earlier undo step still holds
                return () => { undo = u; Remember(l, k.Row, k.Col, to); if (Selected == k && Layer == l) Current = to; Say("장비에서 변경 값 확인 완료"); };
            });
        }
        public async Task Trust()
        {
            if (Kb == null || Trusted || Board.View) return; string id = Def.Id;
            if (!await Ask("변경 허용", Kb.IsHall ? "이 모델은 실제 키보드로 확인된 적이 없습니다. 먼저 공식 프로그램에서 설정을 백업하세요. 화면의 배열과 값이 실제 키보드와 다르면 허용하지 마세요." : "화면의 배열과 키 이름이 실제 키보드와 같은가요? 다르면 허용하지 마세요. 허용하면 이 키보드의 키를 바꿀 수 있습니다.", "허용")) return;
            trusted.Add(id); try { File.WriteAllLines(TrustFile, trusted); } catch { } Say(Kb != null && Kb.IsHall ? "설정 변경을 허용했습니다." : "키 변경을 허용했습니다."); Tell();
        }
        public async Task AddKeyboard(string file)
        {
            string name = null; await Job(() => { var d = Catalog.Add(file); name = d.Name; return null; }); if (name == null) return;
            await Scan(); if (Kb == null || Def.Name != name) { Say(L.M("{0} 추가됨 · 연결하면 사용할 수 있습니다", name)); Tell(); }
        }
        public Task UndoKey()
        {
            var bd = Board; var d = Kb; var u = undo; if (!CanUndo) return Task.FromResult(0);
            return Job(() =>
            {
                int now; try { now = Keys.Get(bd, bus, d, u.Layer, u.Row, u.Col); } catch { now = -1; }
                if (now != u.New) return () => Say("현재 값 불일치 · 복구 중단", true);
                Keys.Set(bd, bus, d, u.Layer, u.Row, u.Col, u.Old);
                return () => { undo = null; Remember(u.Layer, u.Row, u.Col, u.Old); Current = -1; Say("직전 변경 복구 완료"); };
            });
        }
        string BackupPath(Device d) { return Path.Combine(dir, string.Format("keyboard-{0:x4}-{1:x4}{2}.json", d.Vendor, d.Product, d.IsHall && Def.Model != "" ? "-" + Def.Model : "")); }
        KeyboardBackup Dump(Device d, Definition f, int n) { return new KeyboardBackup { Vendor = d.Vendor, Product = d.Product, Rows = f.Rows, Cols = f.Cols, Layers = n, Keymap = Convert.ToBase64String(Keys.Map(Board, bus, d, f.Rows, f.Cols, n)) }; }
        static string Json(object o) { return new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Serialize(o); }
        public Task SaveKeyboard()
        {
            var d = Kb; var f = Def; int n = Layers; if (d == null) return Task.FromResult(0);
            return Job(() => { File.WriteAllText(BackupPath(d), Json(Dump(d, f, n))); return () => Say("연결된 키보드의 전체 레이어 키맵 저장 완료"); });
        }
        public async Task RestoreKeyboard()
        {
            var bd = Board; var d = Kb; var f = Def; int n = Layers; if (d == null || !Trusted) return; List<Edit> edits = null; KeyboardBackup live = null; int skipped = 0;
            await Job(() =>
            {
                string t; try { t = File.ReadAllText(BackupPath(d)); } catch { return () => Say("저장된 키보드 프로필 없음", true); }
                KeyboardBackup b = null; byte[] want = null; try { b = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Deserialize<KeyboardBackup>(t); want = Convert.FromBase64String(b.Keymap); } catch { }
                if (want == null || b.Vendor != d.Vendor || b.Product != d.Product || b.Rows != f.Rows || b.Cols != f.Cols || b.Layers != n || want.Length != f.Rows * f.Cols * n * 2) return () => Say("프로필이 현재 키보드와 일치하지 않습니다.", true);
                live = Dump(d, f, n); var now = Convert.FromBase64String(live.Keymap); var list = new List<Edit>();
                for (int l = 0; l < n; l++) foreach (var k in f.Keys)
                    {
                        int o = ((l * f.Rows + k.Row) * f.Cols + k.Col) * 2, w = want[o] << 8 | want[o + 1], c = now[o] << 8 | now[o + 1]; if (w == c) continue;
                        if (Codes.Basic(w) && Codes.Basic(c)) list.Add(new Edit { Layer = l, Row = k.Row, Col = k.Col, Code = w }); else skipped++;
                    }
                if (list.Count == 0) return () => Say(L.M("기본 키 변경 없음 · 고급 키 {0}개 제외", skipped));
                edits = list; return null;
            });
            if (edits == null) return;
            if (!await Ask("키보드 프로필 복원", L.F("{0}개 기본 키를 복원합니다. 고급 키 {1}개는 제외됩니다. 계속할까요?", edits.Count, skipped), "복원")) return;
            await Job(() =>
            {
                try { File.WriteAllText(Path.Combine(dir, "keyboard-before-restore.json"), Json(live)); } catch { return () => Say("백업 저장 실패 · 복원 중단", true); }
                for (int i = 0; i < edits.Count; i++)
                {
                    int done = i; var e = edits[i];
                    try { Keys.Set(bd, bus, d, e.Layer, e.Row, e.Col, e.Code); } catch (Exception x) { return () => { Current = -1; Say(L.M("{0}개 복원 후 중단: {1}", done, x.Message), true); }; }
                }
                return () => { foreach (var e in edits) Remember(e.Layer, e.Row, e.Col, e.Code); Current = -1; undo = null; Say(L.M("기본 키 {0}개 복원 완료 · 고급 키 {1}개 제외", edits.Count, skipped)); };
            });
        }

        // ---- switches, lighting, polling ----
        public Board Board = new Board(); public MagState MagBase = new MagState(), MagDraft = new MagState(); public bool MagKnown = true; public List<Light> LightDraft = new List<Light>(); public int ZoneAt;
        public HashSet<int> Marked = new HashSet<int>(); // keys the switch page edits, or the two keys of a new SOCD pair
        public Magnet Mag { get { return Kb == null ? null : Board.Mag; } }
        public bool MagDirty { get { return Mag != null && (!MagKnown || !MagDraft.Same(MagBase)); } }
        public bool LightDirty { get { return Kb != null && LightDraft.Where((l, i) => !l.Same(Board.Lights[i])).Any(); } }
        string MagFile(string n) { return Path.Combine(dir, "switches-" + Def.Id + n + ".json"); }
        MagState MagLoad(string n) { try { var s = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Deserialize<MagState>(File.ReadAllText(MagFile(n))); return s; } catch { return null; } }
        void Settle(Board b, bool keep)
        {
            Board = b; ZoneAt = Math.Min(ZoneAt, Math.Max(0, b.Zones.Count - 1)); LightDraft = b.Lights.ToList(); if (!keep) Marked.Clear(); if (b.Mag == null) { MagBase = MagDraft = new MagState(); MagKnown = true; return; }
            MagKnown = b.Mag.Reads; if (!b.Mag.Reads || !b.Mag.ReadsPairs) { var last = MagLoad("-last"); if (b.Mag.Fits(last, b.State)) { bool rapid = b.State.Tunes[0].Rapid; if (b.Mag.Reads) b.State.Pairs = last.Pairs; else { last.Ids = b.State.Ids; if (b.Mag.WholeBoard) for (int i = 0; i < last.Tunes.Length; i++) last.Tunes[i].Rapid = rapid; b.State = last; MagKnown = true; } } }
            MagBase = b.State; MagDraft = MagBase.Copy();
        }
        public void Mark(BoardKey k, bool pair) { int id = Magnet.Id(k); if (!Marked.Remove(id)) { if (pair && Marked.Count >= 2) Marked.Clear(); Marked.Add(id); } Tell(); }
        public void MarkAll(IEnumerable<int> ids) { Marked = new HashSet<int>(ids.Where(i => MagBase.Find(i) >= 0)); Tell(); }
        /// <summary>The key whose values the switch page shows: the first marked one, or the first key when all are meant.</summary>
        public Tune Shown { get { if (Mag == null) return new Tune(); int i = Marked.Count == 0 ? 0 : MagDraft.Find(MagDraft.Ids.First(x => Marked.Contains(x))); return MagDraft.Tunes[i]; } }
        public void EditTune(Func<Tune, Tune> f)
        {
            if (Mag == null || Marked.Count == 0) return; bool rapid = Mag.Snap(f(Shown)).Rapid;
            for (int i = 0; i < MagDraft.Tunes.Length; i++) if (Marked.Contains(MagDraft.Ids[i])) MagDraft.Tunes[i] = Mag.Snap(f(MagDraft.Tunes[i])); if (Mag.WholeBoard) for (int i = 0; i < MagDraft.Tunes.Length; i++) MagDraft.Tunes[i].Rapid = rapid; Pending();
        }
        void Pending() { Say(MagDirty ? "변경 사항을 적용하면 실제 장비에 반영됩니다." : "장치에서 확인한 설정"); Tell(); }
        public void AddPair(int mode) { if (Mag == null || Marked.Count != 2) return; var m = Marked.ToArray(); AddPair(m[0], m[1], mode); }
        public void AddPair(int a, int b, int mode)
        {
            if (Mag == null || a == b || MagDraft.Find(a) < 0 || MagDraft.Find(b) < 0) return; MagDraft.Pairs.RemoveAll(p => p.Uses(a) || p.Uses(b)); if (MagDraft.Pairs.Count >= Mag.MaxPairs) { Note("고급 키 공간이 가득 찼습니다.", true); return; }
            MagDraft.Pairs.Add(new Pair { A = a, B = b, Mode = mode }); Marked.Clear(); Pending();
        }
        public void DropPair(Pair p) { MagDraft.Pairs.Remove(p); Pending(); }
        public void ResetSwitches() { if (Mag == null) return; MagDraft = MagBase.Copy(); Pending(); }
        public string KeyName(int id) { var k = Def.Keys.FirstOrDefault(x => Magnet.Id(x) == id); return k == null ? "?" : k.Label != null ? k.Label : LabelOf(k); }
        public async Task ApplySwitches()
        {
            var d = Kb; var m = Mag; if (d == null || m == null || !MagDirty || !Trusted) return; var want = MagDraft.Copy(); var seen = MagBase; bool known = MagKnown;
            if (!await Ask("스위치 설정", !known ? "이 키보드는 현재 설정을 읽을 수 없습니다. 적용하면 모든 키의 입력 지점, 래피드 트리거, SOCD가 화면의 값으로 바뀌고 이전 값으로 자동 복구할 수 없습니다." : m.Reads ? "표시된 값을 키보드에 적용할까요? 지금 값은 먼저 파일로 백업합니다." : "표시된 값을 키보드로 보낼까요? 이 키보드는 적용 결과를 앱에서 모두 확인할 수 없습니다.", "적용")) return;
            await Job(() =>
            {
                if (m.Reads) { var now = m.Read(bus, d); if (!m.ReadsPairs) now.Pairs = seen.Pairs; if (!now.Same(seen)) return () => { Fresh(now); Say("장치 값이 바뀌어 새로 읽었습니다. 다시 확인하세요.", true); }; }
                if (known) try { File.WriteAllText(MagFile("-before"), Json(seen)); } catch { return () => Say("백업을 저장하지 못해 변경하지 않았습니다.", true); }
                Exception fail = null; try { m.Write(bus, d, want, known ? seen : null); } catch (Exception e) { fail = e; }
                if (!m.Reads || !m.ReadsPairs) { if (fail == null) try { File.WriteAllText(MagFile("-last"), Json(want)); } catch { } }
                if (!m.Reads) return () => { if (fail != null) { Say(L.M("전송 실패: {0}", fail.Message), true); return; } MagBase = want; MagDraft = want.Copy(); MagKnown = true; Say("키보드로 전송 완료 · 일부 값은 앱에서 확인할 수 없습니다"); };
                MagState after; try { after = m.Read(bus, d); if (!m.ReadsPairs) after.Pairs = fail == null ? want.Pairs : seen.Pairs; } catch { return () => { signature = ""; Say("실제 값 확인 실패 · 재연결 필요", true); }; }
                return () => { Fresh(after); if (fail != null) Say(L.M("일부 적용 실패 · 확인된 현재 값을 표시합니다: {0}", fail.Message), true); else if (!after.Same(want)) Say("일부 설정 값이 일치하지 않습니다.", true); else Say(Board.Fleeting ? "적용 확인 완료 · 전원을 뺀 뒤에도 남는지는 확인되지 않았습니다" : "스위치 설정 적용 및 저장 값 확인 완료"); };
            });
        }
        void Fresh(MagState s) { MagBase = s; MagDraft = s.Copy(); MagKnown = true; }
        public void SaveSwitches() { if (Mag == null || MagDirty) return; try { File.WriteAllText(MagFile(""), Json(MagBase)); Say("프로필 저장 완료"); } catch (Exception e) { Say(e.Message, true); } Tell(); }
        public void LoadSwitches()
        {
            if (Mag == null) return; var s = MagLoad(""); if (s == null) Say("저장된 프로필 없음", true); else if (!Mag.Fits(s, MagBase)) Say("프로필이 현재 키보드와 일치하지 않습니다.", true); else { foreach (var p in s.Pairs) { var b = MagBase.Pairs.Find(p.Same); p.Slot = b == null ? -1 : b.Slot; } s.Ids = MagBase.Ids; MagDraft = s; Say("프로필 불러오기 완료 · 적용 버튼으로 장치에 반영"); } Tell();
        }
        public void EditLight(Func<Light, Light> f) { if (Kb == null || LightDraft.Count == 0) return; LightDraft[ZoneAt] = f(LightDraft[ZoneAt]); Say(LightDirty ? "변경 사항을 적용하면 실제 장비에 반영됩니다." : "장치에서 확인한 설정"); Tell(); }
        public void PickZone(int i) { ZoneAt = i; Tell(); }
        public Task ApplyLight()
        {
            var d = Kb; var b = Board; var want = LightDraft.ToList(); if (d == null || !LightDirty || !Trusted) return Task.FromResult(0);
            return Job(() =>
            {
                Exception fail = null; var got = b.Lights.ToList(); for (int i = 0; i < want.Count && fail == null; i++) try { if (!want[i].Same(got[i])) { b.Zones[i].Write(bus, d, want[i], got[i]); got[i] = b.Zones[i].Read(bus, d); } } catch (Exception e) { fail = e; }
                return () => { b.Lights = got; if (Board != b) return; if (fail != null) { Say(fail.Message, true); return; } bool same = got.Where((l, i) => !l.Same(want[i])).Count() == 0; LightDraft = got.ToList(); if (same) Say(b.Fleeting ? "적용 확인 완료 · 전원을 뺀 뒤에도 남는지는 확인되지 않았습니다" : "조명 적용 및 저장 값 확인 완료"); else Say("키보드가 지원하는 가장 가까운 값으로 적용했습니다."); };
            });
        }
        public async Task SetRate(int hz)
        {
            var d = Kb; var b = Board; if (d == null || b.SetRate == null || hz == b.Rate || !Trusted) return; if (!await Ask("폴링 레이트", L.F("{0} Hz로 바꿀까요? 키보드가 잠깐 다시 연결될 수 있습니다.", hz.ToString("N0")), "변경")) return;
            await Job(() => { b.SetRate(bus, d, hz); return () => { b.Rate = hz; Say(L.M("폴링 레이트 {0} Hz 적용 확인 완료", hz.ToString("N0"))); }; });
        }

        // ---- mouse ----
        public void Edit(MouseProfile p) { if (Ms == null) return; p.DPI = Info.Snap(p.DPI); Draft = Info.Fill(p, Draft); Say(Dirty ? "변경 사항을 적용하면 실제 장비에 반영됩니다." : "장치에서 확인한 설정"); Tell(); }
        public Task ReadMouse()
        {
            var d = Ms; if (d == null || IsShark) return Task.FromResult(0); bool logi = IsLogi;
            return Job(() =>
            {
                if (logi) try { using (var s = new LogiSession(bus, d)) { s.Prepare(); var v = s.Read(); var c = Power.Ask(s); return () => { Base = Draft = v; Charge(d, c); Say("현재 하드웨어 설정 읽기 완료"); }; } }
                    catch (Exception e) { return () => { Ms = null; MsStatus = "장치 응답 없음"; Say(e.Message, true); }; }
                if (d.Keeps) try { using (var s = Session(d)) { s.Prepare(); var v = s.Read(); var i = s.Info; v = Recall(i, v); var c = Power.Ask(s); return () => { Base = Draft = v; Charge(d, c); Info = i; HasMotion = HasHyper = i.Toggles.Length > 0; Say("현재 하드웨어 설정 읽기 완료"); }; } }
                    catch (Exception e) { return () => { Ms = null; MsStatus = "장치 응답 없음"; Say(e.Message, true); }; }
                try { using (var s = new MouseSession(bus, d)) { s.Prepare(); var v = s.Values(); var i = s.Info; var c = Power.Ask(s); return () => { Base = Draft = v; Info = i; Charge(d, c); HasMotion = s.HasMotion; HasHyper = s.HasHyper; Say("현재 하드웨어 설정 읽기 완료"); }; } }
                catch (Exception e) { return () => { Ms = null; MsStatus = "장치 응답 없음"; Say(e.Message, true); }; }
            });
        }
        public async Task ApplyMouse()
        {
            if (IsShark) { await ApplyShark(); return; } if (IsLogi) { await ApplyLogi(); return; } if (Keeps) { await ApplyAtk(); return; }
            if (Ms == null || !Dirty) return; var d = Ms; var want = Draft; var seen = Base;
            if (!await Ask("마우스 설정", "표시된 값을 실제 마우스에 적용할까요?", "적용")) return;
            await Job(() =>
            {
                using (var s = new MouseSession(bus, d))
                {
                    s.Prepare(); var now = s.Values();
                    if (!now.Same(seen)) return () => Say("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.", true);
                    Exception fail = null; try { s.Apply(want, now); } catch (Exception e) { fail = e; }
                    MouseProfile after; try { after = s.Values(); } catch { return () => { Ms = null; MsStatus = "설정 확인 실패"; Say("실제 값 확인 실패 · 재연결 필요", true); }; }
                    return () =>
                    {
                        Base = Draft = after; MsStatus = "연결됨 · 설정 읽기 완료";
                        if (fail != null) Say(L.M("일부 적용 실패 · 확인된 현재 값을 표시합니다: {0}", fail.Message), true);
                        else if (!after.Same(want)) Say("일부 설정 값이 일치하지 않습니다.", true);
                        else Say("마우스 설정 적용 및 실제 저장 값 확인 완료");
                    };
                }
            });
        }
        async Task ApplyLogi()
        {
            if (!Dirty) return; var d = Ms; var want = Draft; var seen = Base; bool temp = Info.Profiles;
            if (!await Ask(Info.Name, temp ? "표시된 값을 적용할까요? 내장 프로필은 그대로 두고 임시로 바꾸며, 그동안 내장 프로필의 버튼 설정은 쉬게 됩니다. G HUB가 켜져 있으면 값이 다시 바뀔 수 있으니 먼저 종료하세요." : "표시된 값을 실제 마우스에 적용할까요?", "적용")) return;
            await Job(() =>
            {
                using (var s = new LogiSession(bus, d))
                {
                    s.Prepare(); if (!s.Read().Same(seen)) return () => Say("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.", true);
                    Exception fail = null; try { s.Apply(want); } catch (Exception e) { fail = e; }
                    MouseProfile now; try { now = s.Read(); } catch { return () => { Ms = null; MsStatus = "설정 확인 실패"; Say("실제 값 확인 실패 · 재연결 필요", true); }; }
                    return () => { Base = Draft = now; if (fail != null) Say(L.M("일부 적용 실패 · 확인된 현재 값을 표시합니다: {0}", fail.Message), true); else if (!now.Same(want)) Say("일부 설정 값이 일치하지 않습니다.", true); else Say(temp ? "적용 확인 완료 · 다시 연결하면 내장 프로필로 돌아갑니다" : "마우스 설정 적용 및 실제 저장 값 확인 완료"); };
                }
            });
        }
        public async Task TrustMouse()
        {
            if (Ms == null || MsTrusted || Info.View) return; string id = Info.Trust;
            if (!await Ask("변경 허용", "아직 실험 단계인 모델입니다. 화면의 이름, DPI, 폴링레이트가 실제 마우스와 같은가요? 다르면 허용하지 마세요. 허용하면 이 마우스의 설정을 바꿀 수 있습니다.", "허용")) return;
            trusted.Add(id); try { File.WriteAllLines(TrustFile, trusted); } catch { } Say("마우스 설정 변경을 허용했습니다."); Tell();
        }
        // mice that cannot be read: what was sent last stands in for the current values
        string LastFile(MouseInfo i) { return Path.Combine(dir, i.Trust + "-last.json"); } bool Sent(MouseInfo i) { return File.Exists(LastFile(i)); }
        MouseProfile Recall(MouseInfo i, MouseProfile v) { if (!i.Readable) try { var p = new JavaScriptSerializer().Deserialize<MouseProfile>(File.ReadAllText(LastFile(i))); p = i.Fill(p, v); if (i.Fits(p)) return p; } catch { } return v; }
        async Task ApplyBlind()
        {
            var d = Ms; var want = Draft; var now = Base; var info = Info; if (!await Ask(Info.Name, "이 마우스는 현재 설정을 읽을 수 없습니다. 화면에 표시된 값을 모두 보낼까요? 이전 값으로 자동 복구할 수 없고, 적용 결과도 앱에서 확인할 수 없습니다.", "적용")) return;
            await Job(() =>
            {
                using (var s = Session(d)) { s.Prepare(); s.Read(); if (s.Info.Kind != info.Kind) return () => Say("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.", true); s.Apply(want, now); } try { File.WriteAllText(LastFile(info), Json(want)); } catch { }
                return () => { Base = Draft = want; MsStatus = "연결됨 · 마지막으로 보낸 값 표시"; Say("마우스로 전송 완료 · 실제 값은 앱에서 확인할 수 없습니다"); };
            });
        }
        async Task ApplyAtk()
        {
            if (!Dirty || !MsTrusted) return; if (!Info.Readable) { await ApplyBlind(); return; } var d = Ms; var want = Draft; var seen = Base; var info = Info; string file = MouseFile;
            if (!await Ask(Info.Name, !Ms.IsAtk ? "표시된 값을 실제 마우스에 적용할까요?" : "표시된 값을 마우스의 현재 프로필에 저장할까요? 지금 값은 먼저 파일로 백업합니다. 저장하는 동안 다른 프로필로 잠깐 바뀔 수 있습니다.", "적용")) return;
            await Job(() =>
            {
                using (var s = Session(d))
                {
                    s.Prepare(); var now = s.Read(); if (!now.Same(seen) || s.Info.Kind != info.Kind) return () => Say("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.", true);
                    try { File.WriteAllText(file.Replace(".json", "-before.json"), Json(now)); } catch { return () => Say("백업을 저장하지 못해 변경하지 않았습니다.", true); }
                    Exception fail = null; try { s.Apply(want, now); } catch (Exception e) { fail = e; }
                    MouseProfile after; try { after = s.Read(); } catch { return () => { Ms = null; MsStatus = "설정 확인 실패"; Say("실제 값 확인 실패 · 재연결 필요", true); }; }
                    var i2 = s.Info; return () => { Info = i2; Base = Draft = after; MsStatus = "연결됨 · 설정 읽기 완료"; if (fail != null) Say(L.M("일부 적용 실패 · 확인된 현재 값을 표시합니다: {0}", fail.Message), true); else if (!after.Same(want) && !(want.LOD != seen.LOD && i2.Kind != info.Kind && after.Same(i2.Fill(want, after)))) Say("일부 설정 값이 일치하지 않습니다.", true); else Say("마우스 설정 적용 및 실제 저장 값 확인 완료"); }; // another lift-off mode comes with other settings
                }
            });
        }
        /// <summary>Hands control back to the profile stored in a Logitech mouse.</summary>
        public Task UseOnboard()
        {
            var d = Ms; if (!IsLogi) return Task.FromResult(0);
            return Job(() => { using (var s = new LogiSession(bus, d)) { s.Prepare(); s.UseOnboard(); var v = s.Read(); return () => { Base = Draft = v; Say("내장 프로필로 되돌렸습니다."); }; } });
        }
        string MouseFile { get { return Path.Combine(dir, Keeps ? Info.Trust + ".json" : IsLogi ? "logitech-" + new string(Info.Name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()) + ".json" : "ten-air-native.json"); } }
        async Task ApplyShark()
        {
            if (!Dirty) return; var d = Ms; var last = shark; var want = (last ?? new SharkState()).With(Draft);
            if (!await Ask("Attack Shark X3", last == null ? "정말 X3인지 확인하세요. 같은 수신기를 쓰는 다른 모델일 수 있습니다. 이 마우스는 현재 설정을 읽을 수 없어서, 적용하면 DPI 단계·색상·센서 설정이 모두 새 값으로 바뀌고 이전 값으로 자동 복구할 수 없습니다." : "표시된 값을 X3로 보낼까요? 이 마우스는 적용 결과를 앱에서 확인할 수 없습니다.", "적용")) return;
            await Job(() =>
            {
                Shark.Send(bus, d, want, last); try { File.WriteAllText(SharkFile("-last"), Json(want)); } catch { }
                return () => { shark = want; Base = Draft = want.View(); MsStatus = "연결됨 · 마지막으로 보낸 값 표시"; Say("X3로 전송 완료 · 실제 값은 앱에서 확인할 수 없습니다"); };
            });
        }
        public void SaveMouse()
        {
            if (IsShark) { if (Dirty) return; try { File.WriteAllText(SharkFile(""), Json(shark)); Say("프로필 저장 완료"); } catch (Exception e) { Say(e.Message, true); } Tell(); return; }
            if (Ms == null || Dirty) return;
            try { File.WriteAllText(MouseFile, Json(Base)); Say("장치에서 확인된 프로필 저장 완료"); } catch (Exception e) { Say(e.Message, true); }
            Tell();
        }
        public void LoadMouse()
        {
            if (IsShark) { var x = SharkLoad(""); if (x == null) Say("저장된 프로필 없음", true); else { Draft = x.View(); Say("프로필 불러오기 완료 · 적용 버튼으로 장치에 반영"); } Tell(); return; }
            if (Ms == null) return; string t = null; try { t = File.ReadAllText(MouseFile); } catch { }
            if (t == null) { Say("저장된 프로필 없음", true); Tell(); return; }
            var p = new MouseProfile(); bool ok = false;
            try { p = Info.Fill(new JavaScriptSerializer().Deserialize<MouseProfile>(t), Base); ok = Info.Fits(p) && p.DPI % 50 == 0 || (IsLogi || Keeps) && Info.Fits(p); } catch { }
            if (!ok) Say("프로필 값이 올바르지 않습니다.", true);
            else { if (!HasMotion) p.Motion = Base.Motion; if (!HasHyper) p.Hyper = Base.Hyper; if (Keeps) { if (Info.Lods == null) p.LOD = Base.LOD; if (Info.Toggles.Length == 0) p.Snap = Base.Snap; } Draft = p; Say("프로필 불러오기 완료 · 적용 버튼으로 장치에 반영"); }
            Tell();
        }
        public void Note(Msg s, bool bad = false) { Say(s, bad); Tell(); }
    }
}
