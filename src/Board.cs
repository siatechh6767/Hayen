using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>How one magnetic key behaves. Every distance is in micrometres, whatever unit the keyboard uses.</summary>
    public struct Tune
    {
        public int Act, Rel, Down, Up, Top, Bottom; public bool Rapid;
        public bool Same(Tune o) { return Act == o.Act && Rel == o.Rel && Down == o.Down && Up == o.Up && Top == o.Top && Bottom == o.Bottom && Rapid == o.Rapid; }
    }
    /// <summary>Two keys that must not act together, and who wins.</summary>
    public class Pair
    {
        public int A, B, Mode, Slot = -1; public bool Same(Pair o) { return A == o.A && B == o.B && Mode == o.Mode; }
        public bool Uses(int k) { return A == k || B == k; }
    }
    /// <summary>Everything a magnetic keyboard stores about its switches. Keys are numbered row * 256 + column.</summary>
    public class MagState
    {
        public Tune[] Tunes = new Tune[0]; public int[] Ids = new int[0]; public List<Pair> Pairs = new List<Pair>();
        public MagState Copy() { return new MagState { Tunes = (Tune[])Tunes.Clone(), Ids = Ids, Pairs = Pairs.Select(p => new Pair { A = p.A, B = p.B, Mode = p.Mode, Slot = p.Slot }).ToList() }; }
        public bool SameTunes(MagState o) { return Tunes.Length == o.Tunes.Length && !Tunes.Where((t, i) => !t.Same(o.Tunes[i])).Any(); }
        public bool SamePairs(MagState o) { return Pairs.Count == o.Pairs.Count && Pairs.All(p => o.Pairs.Any(p.Same)); }
        public bool Same(MagState o) { return SameTunes(o) && SamePairs(o); }
        public int Find(int id) { return Array.IndexOf(Ids, id); }
    }

    /// <summary>A family of magnetic keyboards. Limits describe the connected model; Write sends only what changed and checks it.</summary>
    public abstract class Magnet
    {
        public int Step = 100, MinAct = 100, MaxAct = 3900, RtStep = 100, MinRt = 100, MaxRt = 3900, MaxDead, MaxPairs = 20;
        public bool HasRapid = true, HasRelease, HasTop, HasBottom, WholeBoard, OneRt, AlwaysRapid; // WholeBoard: rapid trigger is one switch for every key. OneRt: one sensitivity for pressing and releasing. AlwaysRapid: it has no off switch
        public bool Reads = true, ReadsPairs = true;           // false: the keyboard cannot report the value, so the last sent one is shown
        public string[] Modes = new string[0]; protected int[] Raw;            // SOCD choices and the numbers the keyboard uses for them
        protected int ModeOf(int raw) { return Array.IndexOf(Raw, raw); }
        public abstract MagState Read(IBus bus, Device d);
        public abstract void Write(IBus bus, Device d, MagState want, MagState now);

        public static int Id(BoardKey k) { return k.Row << 8 | k.Col; }
        static int Fit(int v, int lo, int hi, int step) { return Math.Max(lo, Math.Min(hi, (int)Math.Round(v / (double)step) * step)); }
        /// <summary>Brings a value into the range and grid this model accepts.</summary>
        public Tune Snap(Tune t)
        {
            t.Bottom = HasBottom ? Fit(t.Bottom, 0, MaxDead, Step) : 0; t.Top = HasTop ? Fit(t.Top, 0, MaxDead, Step) : 0;
            t.Act = Fit(t.Act, MinAct, MaxAct - t.Bottom, Step); t.Rel = HasRelease ? Fit(t.Rel, MinAct, t.Act, Step) : t.Act;
            if (AlwaysRapid) t.Rapid = true; if (!HasRapid) { t.Rapid = false; t.Down = t.Up = 0; return t; } int low = Math.Max(1, (MinRt + RtStep - 1) / RtStep) * RtStep; t.Down = Fit(t.Down, low, MaxRt, RtStep); t.Up = OneRt ? t.Down : Fit(t.Up, low, MaxRt, RtStep); return t;
        }
        /// <summary>True when a saved profile can be sent to this model unchanged.</summary>
        public bool Fits(MagState s, MagState now)
        {
            return s != null && s.Ids != null && s.Tunes != null && s.Pairs != null && s.Ids.SequenceEqual(now.Ids) && s.Tunes.Length == s.Ids.Length && s.Tunes.Where((t, i) => !Snap(t).Same(t) && !t.Same(now.Tunes[i])).Count() == 0
                && s.Pairs.Count <= MaxPairs && s.Pairs.All(p => p.Mode >= 0 && p.Mode < Modes.Length && p.A != p.B && s.Find(p.A) >= 0 && s.Find(p.B) >= 0) && s.Pairs.SelectMany(p => new[] { p.A, p.B }).Distinct().Count() == s.Pairs.Count * 2;
        }
        public const string Last = "마지막 입력 우선", Neutral = "둘 다 취소", First = "첫 번째 키 우선", Second = "두 번째 키 우선", Deeper = "깊이 누른 키 우선";
    }

    public struct Light
    {
        public int Effect, Bright, Speed, Hue, Sat; public bool Many; // Many: the effect picks its own colours
        public bool Same(Light o) { return Effect == o.Effect && Bright == o.Bright && Speed == o.Speed && Hue == o.Hue && Sat == o.Sat && Many == o.Many; }
    }
    /// <summary>One separately lit part of a keyboard.</summary>
    public abstract class Zone
    {
        public string Name = "백라이트"; public string[] Effects; public int[] Values; public int MaxBright = 255, MaxSpeed = 255; public bool HasEffect = true, HasSpeed = true, HasColour = true, HasMany;
        public abstract Light Read(IBus bus, Device d);
        public abstract void Write(IBus bus, Device d, Light want, Light now);
        public string EffectName(int v) { int i = Values == null ? -1 : Array.IndexOf(Values, v); return i < 0 ? L.F("효과 {0}", v) : Effects[i]; }
        public int StepEffect(int v, int by) { if (Values == null) return Math.Max(0, Math.Min(255, v + by)); int i = Array.IndexOf(Values, v); return Values[((i < 0 ? 0 : i + by) + Values.Length) % Values.Length]; }
    }

    /// <summary>What a connected keyboard offers besides its keymap. Null or empty parts are not shown.</summary>
    public class Board
    {
        public Magnet Mag; public MagState State; public List<Zone> Zones = new List<Zone>(); public List<Light> Lights = new List<Light>(); public int[] Rates = new int[0]; public int Rate; public Action<IBus, Device, int> SetRate; public bool Remap = true;
        /// <summary>How a keyboard with its own protocol stores its keys. Null: VIA or FGG, or no remapping.</summary>
        public KeyMap Keys;
        /// <summary>Url: the maker's own page. View: values are shown, but only that page can change them.</summary>
        public string Url; public bool View;
        /// <summary>Changes read back correctly, but nobody has confirmed that they survive unplugging.</summary>
        public bool Fleeting;
        public string Kind { get { return (Remap ? "k" : "") + (Mag == null ? "" : Mag.GetType().Name + Mag.MaxAct + Mag.HasRelease + Mag.MaxDead + Mag.MinAct + Mag.Step + Mag.HasRapid + Mag.OneRt + Mag.AlwaysRapid + (Mag.MaxPairs > 0) + string.Join("", Mag.Modes)) + View + Url + "|" + string.Join(",", Zones.Select(z => z.Name + z.HasEffect + z.HasColour + z.MaxBright)) + "|" + string.Join(",", Rates); } }

        /// <summary>Asks a keyboard what it can do. Only reading commands are sent, and a part that fails is left out.</summary>
        public static Board Of(IBus bus, Device d, Definition f, int via)
        {
            if (d.IsFgg) return Fgg.Board(bus, d, f); if (d.IsDeer) return Deer.Board(bus, d, f); if (d.IsHall) { var h = Hall.Of(d); var x = h.Board(bus, d, f); x.Remap = x.Keys != null && !x.View; x.Url = x.Url ?? h.Url; x.Fleeting |= !f.Safe; return x; }
            var b = new Board();
            foreach (var z in ViaZone.Find(bus, d, f, via)) try { var l = z.Read(bus, d); b.Zones.Add(z); b.Lights.Add(l); } catch { }
            if (Keychron.Vendors.Contains(d.Vendor)) b.Url = "https://launcher.keychron.com/"; if (b.Url != null) Keychron.Extend(b, bus, d, f);
            return b;
        }
    }

    /// <summary>Lighting over VIA: QMK's numbered channels (protocol 11 and later) or the older lighting values.</summary>
    public class ViaZone : Zone
    {
        int channel; bool old; // old: one flat list of ids instead of channel + id
        static readonly string[] Matrix = "꺼짐|단색|Alphas Mods|Gradient Up/Down|Gradient Left/Right|숨쉬기|Band Sat.|Band Val.|Pinwheel Sat.|Pinwheel Val.|Spiral Sat.|Spiral Val.|Cycle All|Cycle Left/Right|Cycle Up/Down|Rainbow Moving Chevron|Cycle Out/In|Cycle Out/In Dual|Cycle Pinwheel|Cycle Spiral|Dual Beacon|Rainbow Beacon|Rainbow Pinwheels|Raindrops|Jellybean Raindrops|Hue Breathing|Hue Pendulum|Hue Wave|Pixel Rain|Pixel Flow|Pixel Fractal|Typing Heatmap|Digital Rain|Solid Reactive Simple|Solid Reactive|Solid Reactive Wide|Solid Reactive Multi Wide|Solid Reactive Cross|Solid Reactive Multi Cross|Solid Reactive Nexus|Solid Reactive Multi Nexus|Splash|Multi Splash|Solid Splash|Solid Multi Splash".Split('|');
        static readonly string[] Under = "꺼짐|단색|Breathing 1|Breathing 2|Breathing 3|Breathing 4|Rainbow Mood 1|Rainbow Mood 2|Rainbow Mood 3|Rainbow Swirl 1|Rainbow Swirl 2|Rainbow Swirl 3|Rainbow Swirl 4|Rainbow Swirl 5|Rainbow Swirl 6|Snake 1|Snake 2|Snake 3|Snake 4|Snake 5|Snake 6|Knight 1|Knight 2|Knight 3|Christmas|Gradient 1|Gradient 2|Gradient 3|Gradient 4|Gradient 5|Gradient 6|Gradient 7|Gradient 8|Gradient 9|Gradient 10|RGB Test|Alternating|Twinkle 1|Twinkle 2|Twinkle 3|Twinkle 4|Twinkle 5|Twinkle 6".Split('|');
        static ViaZone Make(int channel, string[] effects, bool old = false)
        {
            var z = new ViaZone { channel = channel, old = old, Name = channel == 2 ? "언더글로" : "백라이트" }; if (channel == 1) z.HasSpeed = z.HasColour = false;
            if (effects != null) { z.Effects = effects; z.Values = Enumerable.Range(0, effects.Length).ToArray(); } return z;
        }
        static ViaZone Named(string s) { return s == "qmk_backlight" ? Make(1, new[] { "꺼짐", "숨쉬기" }) : s == "qmk_rgblight" ? Make(2, Under) : s == "qmk_rgb_matrix" ? Make(3, Matrix) : null; }

        public static List<Zone> Find(IBus bus, Device d, Definition f, int via)
        {
            var l = new List<Zone>();
            if (via < 11) { if (f.Lighting.Contains("backlight")) l.Add(Make(1, new[] { "꺼짐", "숨쉬기" }, true)); if (f.Lighting.Contains("rgblight")) l.Add(Make(2, Under, true)); return l; }
            foreach (var m in f.Menus) { var s = m as string; if (s == "qmk_backlight_rgblight") { l.Add(Named("qmk_backlight")); l.Add(Named("qmk_rgblight")); } else if (s != null) { var z = Named(s); if (z != null) l.Add(z); } else Walk(m, l); }
            if (l.Count == 0) foreach (int c in new[] { 3, 5, 2, 1 }) if (Answers(bus, d, c)) { var z = Make(c, c == 1 ? new[] { "꺼짐", "숨쉬기" } : null); if (c == 5) z.HasColour = false; l.Add(z); } // no menu published: ask the firmware itself
            return l;
        }
        /// <summary>Picks QMK's lighting controls out of a maker's own menu, with the effect names it lists.</summary>
        static void Walk(object o, List<Zone> l)
        {
            var m = o as Dictionary<string, object>; if (m == null) { if (o is IEnumerable && !(o is string)) foreach (var x in (IEnumerable)o) Walk(x, l); return; }
            object c; if (!m.TryGetValue("content", out c)) return; var a = c as object[]; var id = a != null && a.Length >= 3 ? a[0] as string : null;
            if (id == null || !(a[1] is int) || !(a[2] is int)) { Walk(c, l); return; }
            int ch = id.StartsWith("id_qmk_backlight") ? 1 : id.StartsWith("id_qmk_rgblight") ? 2 : id.StartsWith("id_qmk_rgb_matrix") ? 3 : id.StartsWith("id_qmk_led_matrix") ? 5 : 0; if (ch == 0 || (int)a[1] != ch) return;
            var z = l.OfType<ViaZone>().FirstOrDefault(x => x.channel == ch); if (z == null) { z = Make(ch, null); z.HasEffect = z.HasSpeed = z.HasColour = false; l.Add(z); }
            object opt; m.TryGetValue("options", out opt); var q = opt as object[];
            if ((int)a[2] == 2) { z.HasEffect = true; if (q != null && q.Length > 0) { z.Effects = q.Select(x => x is object[] ? ((object[])x)[0].ToString() : x.ToString()).ToArray(); z.Values = q.Select((x, i) => x is object[] ? Convert.ToInt32(((object[])x)[1]) : i).ToArray(); } }
            else if ((int)a[2] == 1) { if (q != null && q.Length == 2) z.MaxBright = Math.Max(1, Math.Min(255, Convert.ToInt32(q[1]))); } else if ((int)a[2] == 3) { z.HasSpeed = true; if (q != null && q.Length == 2) z.MaxSpeed = Math.Max(1, Math.Min(255, Convert.ToInt32(q[1]))); } else if ((int)a[2] == 4) z.HasColour = true;
        }
        /// <summary>Firmware without this channel answers "unhandled" or sends the question back unchanged.</summary>
        static bool Answers(IBus bus, Device d, int channel)
        {
            try { foreach (byte mark in new byte[] { 0xA5, 0x5A }) { var r = Via.Ask(bus, d, 8, (byte)channel, 1, mark, mark); if (r[1] != 8 || r[2] != channel || r[3] != 1 || r[4] == mark) return false; } return true; } catch { return false; }
        }
        byte Id(int n) { return (byte)(channel == 1 ? 8 + n : 0x7F + n); }
        byte[] Get(IBus bus, Device d, int n) { var r = old ? Via.Ask(bus, d, 8, Id(n)) : Via.Ask(bus, d, 8, (byte)channel, (byte)n); if (r[1] != 8 || r[2] != (old ? Id(n) : channel) || !old && r[3] != n) throw new Exception("키보드가 조명 요청을 거부함"); return old ? new[] { r[3], r[4] } : new[] { r[4], r[5] }; }
        void Set(IBus bus, Device d, int n, int a, int b = 0) { var r = old ? Via.Ask(bus, d, 7, Id(n), (byte)a, (byte)b) : Via.Ask(bus, d, 7, (byte)channel, (byte)n, (byte)a, (byte)b); if (r[1] != 7) throw new Exception("키보드가 조명 요청을 거부함"); }
        public override Light Read(IBus bus, Device d)
        {
            var l = new Light { Bright = Get(bus, d, 1)[0] }; if (HasEffect) l.Effect = Get(bus, d, 2)[0]; if (HasSpeed) l.Speed = Get(bus, d, 3)[0]; if (HasColour) { var c = Get(bus, d, 4); l.Hue = c[0]; l.Sat = c[1]; } return l;
        }
        public override void Write(IBus bus, Device d, Light w, Light now)
        {
            if (w.Same(now)) return; if (HasEffect && w.Effect != now.Effect) Set(bus, d, 2, w.Effect); if (w.Bright != now.Bright) Set(bus, d, 1, w.Bright); if (HasSpeed && w.Speed != now.Speed) Set(bus, d, 3, w.Speed); if (HasColour && (w.Hue != now.Hue || w.Sat != now.Sat)) Set(bus, d, 4, w.Hue, w.Sat);
            if (Via.Ask(bus, d, old ? new byte[] { 9 } : new byte[] { 9, (byte)channel })[1] != 9) throw new Exception("키보드가 조명 요청을 거부함"); // keep it after unplugging
        }
    }

    /// <summary>Keymap access, whichever language the keyboard speaks.</summary>
    /// <summary>
    /// Key assignments of a maker's own protocol. Codes are HID usages (4-255), 0 for nothing, 1 for "same as the layer below", Codes.Fn, and Codes.Other for every
    /// job Hayen does not name. Slot is the number the drawing uses. Set changes one key, keeps every other byte, saves, reads back and puts the old bytes back on failure.
    /// </summary>
    public abstract class KeyMap
    {
        public int Layers = 1;
        public abstract int[] Read(IBus bus, Device d, int layer, int cols); // one code per slot
        public virtual int Get(IBus bus, Device d, int layer, int slot) { return Read(bus, d, layer, slot + 1)[slot]; }
        protected abstract void Put(IBus bus, Device d, int layer, int slot, int code);
        public void Set(IBus bus, Device d, int layer, int slot, int code)
        {
            if (!Codes.Basic(code)) throw new Exception("이 키보드에는 지정할 수 없는 키입니다."); if (layer < 0 || layer >= Layers || slot < 0) throw new Exception("Invalid key"); if (!Codes.Basic(Get(bus, d, layer, slot))) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); // Fn, macros and the like stay as they are
            Put(bus, d, layer, slot, code); if (Get(bus, d, layer, slot) != code) throw new Exception("설정 적용 확인 실패");
        }
    }

    public static class Keys
    {
        public static int Get(Board x, IBus b, Device d, int l, int r, int c) { return x.Keys != null ? x.Keys.Get(b, d, l, c) : d.IsFgg ? Fgg.GetKey(b, d, l, c) : Via.Get(b, d, l, r, c); }
        public static void Set(Board x, IBus b, Device d, int l, int r, int c, int code) { if (x.Keys != null) x.Keys.Set(b, d, l, c, code); else if (d.IsFgg) Fgg.SetKey(b, d, l, c, code); else Via.Set(b, d, l, r, c, code); }
        public static byte[] Map(Board x, IBus b, Device d, int rows, int cols, int layers)
        {
            if (x.Keys == null) return d.IsFgg ? Fgg.Map(b, d, cols, layers) : Via.ReadMap(b, d, rows, cols, layers); var o = new byte[cols * layers * 2];
            for (int l = 0; l < layers; l++) { var m = x.Keys.Read(b, d, l, cols); if (m.Length < cols) throw new Exception("키보드 정보 응답 미확인"); for (int s = 0; s < cols; s++) { o[(l * cols + s) * 2] = (byte)(m[s] >> 8); o[(l * cols + s) * 2 + 1] = (byte)m[s]; } } return o;
        }
    }
}
