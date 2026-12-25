using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>One way of talking to a maker's mice. Owns decides from the USB numbers and the interface shape alone; nothing is sent to anything it does not own.</summary>
    public class Maker
    {
        public Func<Device, bool> Owns, Air; public Func<IBus, Device, IMouse> Open;
        /// <summary>The settings sit on the pointer or keyboard interface, which Windows opens without read and write rights. Feature reports still work.</summary>
        public Func<Device, bool> Shared = d => false;
        public static List<Maker> All { get { return Found.List; } }
        // apart from Maker itself, so that a maker class can create its Makers before anyone has asked for the whole list
        static class Found
        {
            public static readonly List<Maker> List = new List<Maker>();
            static Found() { foreach (var t in typeof(Maker).Assembly.GetTypes().Where(t => t.Name.EndsWith("Makers")).OrderBy(t => t.Name, StringComparer.Ordinal)) List.AddRange((Maker[])t.GetField("List").GetValue(null)); } // every class in src\makers named SomethingMakers with a public List
        }
        public static Maker Of(Device d) { return All.FirstOrDefault(m => m.Owns(d)); }
    }

    /// <summary>
    /// Shared behaviour of the makers' mice: read first, refuse to write over anything unexpected, and read back after every change.
    /// A driver fills in Values and Write. Values throws when a reply does not make sense, so an unknown mouse is never shown with made-up numbers.
    /// </summary>
    public abstract class MakerMouse : IMouse, IPowered
    {
        /// <summary>The mouse answered, but not as this driver expects.</summary>
        public class Refused : Exception { public Refused() : base("마우스가 요청을 거부함") { } }
        protected readonly IPipe pipe; protected readonly Device dev; protected int X, Y; public MouseInfo Info { get; protected set; }
        protected MakerMouse(IBus bus, Device d, bool overlapped) { dev = d; pipe = bus.Open(d, overlapped); }
        public virtual void Dispose() { pipe.Dispose(); }

        protected abstract string Name { get; } protected abstract string Url { get; }
        /// <summary>Reads the current values, sets X, Y and Info.</summary>
        protected abstract MouseProfile Values();
        /// <summary>Sends only what differs. Reading back is done by the caller.</summary>
        protected abstract void Write(MouseProfile want, MouseProfile now);

        public virtual void Prepare() { Read(); }
        /// <summary>Reads the battery, or null when the mouse has none or its reply is not understood. Runs after Prepare and never changes anything.</summary>
        public virtual Power Battery() { return null; }
        /// <summary>Offers one more setting from Values. The names are in Options.cs; set runs after Write, only when that setting was changed.</summary>
        protected void Offer(string key, int value, int[] values, Action<int> set, string[] names = null) { extras.Offer(key, value, values, set, names); }
        readonly Extras extras = new Extras(); int most;
        /// <summary>A setting that answered before and is missing now was only missed, so the mouse is read once more.</summary>
        MouseProfile Look() { for (int i = 0; ; i++) { extras.Clear(); var p = extras.Put(Values(), Info); int n = Info.Extras.Length; if (n >= most || i > 0) { most = Math.Max(most, n); return p; } } }
        public MouseProfile Read() { try { return Look(); } catch (Refused) { throw new AtkSession.Unknown(Name, Url); } }
        bool Same(MouseProfile a, MouseProfile b) { return a.DPI == b.DPI && (Info.Rates.Length == 0 || a.Polling == b.Polling) && (Info.Lods == null || a.LOD == b.LOD) && (Info.Toggles.Length < 1 || a.Motion == b.Motion && a.Hyper == b.Hyper) && (Info.Toggles.Length < 3 || a.Snap == b.Snap) && a.SameMore(b); }
        public virtual void Apply(MouseProfile w, MouseProfile now)
        {
            if (Info.View) throw new Exception("Command not allowed"); if (!Info.Fits(w)) throw new Exception("프로필 값이 올바르지 않습니다.");
            w = Info.Fill(w, now); if (!Same(Look(), now)) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
            if (w.DPI != now.DPI && X != Y) throw new Exception("가로와 세로 DPI가 다르게 설정된 마우스입니다. DPI는 공식 프로그램에서 바꾸세요.");
            Write(w, now); extras.Send(w, now); if (!Same(Look(), w)) throw new Exception("설정 적용 확인 실패");
        }

        /// <summary>Describes the mouse. Only DPI steps, rates, heights and switches given here can be chosen. The current value is always kept as a choice.</summary>
        protected void Describe(string trust, bool safe, IEnumerable<int> dpis, int[] rates, int polling, string[] lods = null, string[] toggles = null, bool view = false, string sub = null)
        {
            var a = dpis.Union(new[] { X }).OrderBy(v => v).ToArray(); var r = polling == 0 ? new int[0] : rates.Union(new[] { polling }).OrderBy(v => v).ToArray(); var t = toggles ?? new string[0];
            Info = new MouseInfo { Kind = trust + " " + string.Join(",", r) + (lods == null ? "" : string.Join(",", lods)) + t.Length, Name = Name, Url = Url, Photo = false, Safe = safe, View = view, Trust = trust, Allowed = a, Min = a[0], Max = a.Last(), Rates = r, Presets = new[] { 400, 800, 1600, 3200 }.Where(v => a.Contains(v)).ToArray(), Lods = lods, Toggles = t, Sub = sub ?? (view ? "이 모델은 현재 값 보기만 됩니다. 센서 정보로 해석한 값이라 실제와 다를 수 있습니다." : "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다.") };
        }
        protected static IEnumerable<int> Steps(int min, int max, int step) { for (int v = min; v <= max; v += step) yield return v; }
        protected static readonly string[] Three = { "Motion Sync", "Ripple", "Angle Snap" };
        /// <summary>Reads input reports until one belongs to the request. Others, such as button notices, are skipped.</summary>
        protected byte[] Wait(int ms, Func<byte[], bool> mine)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            for (int i = 0; i < 400; i++) { int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; byte[] r; try { r = pipe.Read(dev.Input, left); } catch { break; } if (mine(r)) return r; }
            throw new Exception("마우스 응답 없음");
        }
    }

    /// <summary>A mouse that takes settings but cannot tell what it has now. Everything on screen is sent at once; the app shows what it sent last.</summary>
    public abstract class BlindMouse : MakerMouse
    {
        protected BlindMouse(IBus bus, Device d, bool overlapped) : base(bus, d, overlapped) { }
        /// <summary>Sends every value and tells the mouse to keep them.</summary>
        protected abstract void Send(MouseProfile all);
        protected override void Write(MouseProfile w, MouseProfile now) { Send(w); }
        public override void Apply(MouseProfile w, MouseProfile now) { if (Info.View) throw new Exception("Command not allowed"); if (!Info.Fits(w)) throw new Exception("프로필 값이 올바르지 않습니다."); Send(w); }
        /// <summary>Call from Values with the values to start from. They are not the real ones, and the app says so.</summary>
        protected MouseProfile Start(string trust, int dpi, IEnumerable<int> dpis, int[] rates) { X = Y = dpi; Describe(trust, false, dpis, rates, rates.Length == 0 ? 0 : rates.Last(), null, null, false, "현재 값을 읽을 수 없는 마우스입니다. 적용하면 화면의 값이 모두 전송됩니다."); Info.Readable = false; return new MouseProfile { DPI = dpi, Polling = rates.Length == 0 ? 0 : rates.Last() }; }
    }

    /// <summary>Gives a mouse time to settle. Tests set Pace to 0, since a simulator needs none.</summary>
    public static class Settle { public static void For(int ms) { System.Threading.Thread.Sleep(ms * MouseSession.Pace); } }

    /// <summary>A simulated mouse for tests and demos.</summary>
    public interface IFake { Device Device { get; } IPipe Open(); }
}
