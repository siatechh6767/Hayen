using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>One extra setting of a mouse, such as its sleep time. Drivers offer only what the mouse itself answered; the mouse page lists them under "advanced".</summary>
    public class Extra
    {
        public string Key; public int[] Values; public string[] Names; internal Action<int> Set;
        public bool Switch { get { return Names == null && Values.Length == 2 && Values[0] == 0 && Values[1] == 1 && Of(Key).Unit == ""; } }
        public string Show(int v)
        {
            int i = Array.IndexOf(Values, v); if (Names != null) return i < 0 ? "-" : L.T(Names[i]); string u = Of(Key).Unit;
            if (u == "s") return v == 0 ? L.T("끄기") : v % 60 == 0 ? L.F("{0}분", v / 60) : v > 60 ? L.F("{0}분 {1}초", v / 60, v % 60) : L.F("{0}초", v);
            if (u == "mm") return (v / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " mm"; return v + u;
        }

        /// <summary>Title and explanation. Unit: "s" seconds, "mm" hundredths of a millimetre, anything else is written behind the number.</summary>
        public class Label { public string Group, Title, Hint, Unit; }
        const string Sensor = "센서", Click = "클릭", Point = "클릭 입력 지점", Rest = "전원", Height = "Lift-off distance", Lamp = "수신기 표시등";
        static Label N(string g, string t, string h, string u = "") { return new Label { Group = g, Title = t, Hint = h, Unit = u }; }
        const string Fast = "반응 속도를 우선합니다. 배터리를 더 씁니다.", How = "스위치 신호를 읽는 방식입니다.", Depth = "작을수록 살짝만 눌러도 클릭됩니다.", Again = "작을수록 조금만 떼었다 눌러도 다시 클릭됩니다.", Lift = "버튼을 이만큼 떼면 클릭이 끝납니다.", Buzz = "클릭할 때 느껴지는 진동의 세기입니다.", Shows = "수신기의 작은 불빛이 무엇을 알려 줄지 고릅니다.", OnOff = "끝까지 떼지 않아도 다시 클릭할 수 있게 합니다.";
        /// <summary>Every setting a driver may offer, in the order of the page.</summary>
        public static readonly Dictionary<string, Label> All = new Dictionary<string, Label>
        {
            { "mode", N(Sensor, "센서 성능 모드", "센서가 움직임을 읽는 속도입니다. 높을수록 반응이 빠르고 배터리를 더 씁니다.") },
            { "engine", N(Sensor, "광학 엔진", "센서가 바닥을 읽는 방식입니다.") },
            { "perf", N(Sensor, "최고 성능 유지", "센서가 절전 상태로 내려가지 않게 합니다. 배터리를 더 씁니다.") },
            { "comp", N(Sensor, "경쟁 모드", Fast) }, { "turbo", N(Sensor, "터보 모드", Fast) }, { "hyper", N(Sensor, "하이퍼 모드", Fast) },
            { "range", N(Sensor, "장거리 모드", "수신기와 멀 때 연결을 안정적으로 유지합니다. 배터리를 더 씁니다.") },
            { "glass", N(Sensor, "유리 모드", "유리 위에서도 움직임을 읽게 합니다.") },
            { "angle", N(Sensor, "센서 각도", "마우스를 잡는 각도에 맞춰 움직임의 방향을 돌립니다.", "°") },
            { "accel", N(Sensor, "동적 감도", "마우스를 빠르게 움직일수록 감도가 올라갑니다.") },
            { "motion", N(Sensor, "Motion Sync", "센서와 컴퓨터가 읽는 시점을 맞춥니다.") }, { "ripple", N(Sensor, "Ripple", "높은 DPI에서 움직임의 떨림을 줄입니다.") }, { "snap", N(Sensor, "Angle Snap", "직선에 가까운 움직임을 곧게 펴 줍니다.") }, { "jitter", N(Sensor, "흔들림 필터", "가만히 있을 때 생기는 작은 떨림을 없앱니다.") },
            { "liftup", N(Height, "드는 높이", "마우스를 이만큼 들면 움직임을 읽지 않습니다.") }, { "liftdn", N(Height, "내려놓는 높이", "내려놓을 때 이만큼 가까워지면 다시 읽습니다. 드는 높이보다 항상 낮습니다.") },
            { "slam", N(Click, "슬램 클릭 방지", "마우스를 세게 내려놓을 때 잘못 눌리는 것을 막습니다.") },
            { "debounce", N(Click, "클릭 디바운스", "한 번 눌렀는데 두 번 눌리는 것을 막는 시간입니다. 짧을수록 빠릅니다.", " ms") },
            { "release", N(Click, "떼기 디바운스", "버튼을 뗄 때 잘못된 신호를 거르는 시간입니다. 짧을수록 빠릅니다.", " ms") },
            { "switch", N(Click, "스위치 방식", How) }, { "clickL", N(Click, "왼쪽 클릭 방식", How) }, { "clickR", N(Click, "오른쪽 클릭 방식", How) },
            { "actL", N(Point, "왼쪽 입력 지점", Depth) }, { "actR", N(Point, "오른쪽 입력 지점", Depth) },
            { "actmmL", N(Point, "왼쪽 입력 지점", Depth, "mm") }, { "actmmR", N(Point, "오른쪽 입력 지점", Depth, "mm") },
            { "rapidL", N(Point, "왼쪽 래피드 트리거 사용", OnOff) }, { "rapidR", N(Point, "오른쪽 래피드 트리거 사용", OnOff) },
            { "rtL", N(Point, "왼쪽 래피드 트리거", Again) }, { "rtR", N(Point, "오른쪽 래피드 트리거", Again) },
            { "rtumL", N(Point, "왼쪽 래피드 트리거", Again, " µm") }, { "rtumR", N(Point, "오른쪽 래피드 트리거", Again, " µm") },
            { "relL", N(Point, "왼쪽 떼기 지점", Lift, " µm") }, { "relR", N(Point, "오른쪽 떼기 지점", Lift, " µm") },
            { "hapL", N(Point, "왼쪽 클릭 진동", Buzz) }, { "hapR", N(Point, "오른쪽 클릭 진동", Buzz) },
            { "sleep", N(Rest, "절전 시간", "움직이지 않을 때 절전에 들어가기까지의 시간입니다.", "s") },
            { "deep", N(Rest, "깊은 절전 시간", "더 오래 쉬면 전원을 거의 끄기까지의 시간입니다.", "s") },
            { "low", N(Rest, "배터리 부족 기준", "배터리가 이만큼 남으면 마우스가 전력을 아끼기 시작합니다.", "%") },
            { "led1", N(Lamp, "첫 번째 표시등", Shows) }, { "led2", N(Lamp, "두 번째 표시등", Shows) }, { "led3", N(Lamp, "세 번째 표시등", Shows) },
        };
        /// <summary>Landing must stay below lifting: moving one takes the other along.</summary>
        public static MouseProfile Tidy(MouseProfile p, string key)
        {
            if (key != "liftup" && key != "liftdn") return p; int up = p.Ask("liftup", 26), down = p.Ask("liftdn", 1); return down < up ? p : key == "liftup" ? p.With("liftdn", up - 1) : p.With("liftup", down + 1);
        }
        public static Label Of(string key) { return All[key]; }
        public static readonly string[] Three = { "Low", "Medium", "High" };
        public static int[] Range(int from, int to, int step = 1) { return Enumerable.Range(0, (to - from) / step + 1).Select(i => from + i * step).ToArray(); }
        public static int[] Minutes(params int[] m) { return m.Select(x => x * 60).ToArray(); }
        public static readonly int[] OffOn = { 0, 1 };
    }

    /// <summary>Collects the extra settings while a mouse is read and sends the changed ones, one at a time.</summary>
    public class Extras
    {
        readonly List<Extra> list = new List<Extra>(); Dictionary<string, int> now = new Dictionary<string, int>();
        public void Clear() { list.Clear(); now = new Dictionary<string, int>(); }
        /// <summary>Offers a setting. A current value that is not among the known ones means it is not understood, so it stays out of sight.</summary>
        public void Offer(string key, int value, int[] values, Action<int> set, string[] names = null)
        {
            if (names != null && names.Length != values.Length) throw new ArgumentException(key); if (!values.Contains(value) || now.ContainsKey(key)) return;
            Extra.Of(key); list.Add(new Extra { Key = key, Values = values, Names = names, Set = set }); now[key] = value;
        }
        /// <summary>Puts what was offered into the values and the description of the mouse.</summary>
        public MouseProfile Put(MouseProfile p, MouseInfo i)
        {
            var order = Extra.All.Keys.ToList(); i.Extras = list.OrderBy(e => order.IndexOf(e.Key)).ToArray(); if (list.Count > 0) { i.Kind += " +" + string.Join(",", i.Extras.Select(e => e.Key + e.Values.Length + "/" + e.Values[0] + "/" + e.Values.Last())); p.More = now; } return p;
        }
        /// <summary>Drivers that share one block between settings keep that block up to date themselves, since each call sends on its own.</summary>
        public void Send(MouseProfile want, MouseProfile was) { foreach (var e in list.ToArray()) { int v; if (e.Set != null && want.More != null && want.More.TryGetValue(e.Key, out v) && v != was.Ask(e.Key, v) && e.Values.Contains(v)) e.Set(v); } }
    }
}
