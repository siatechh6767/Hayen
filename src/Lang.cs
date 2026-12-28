using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>A message kept in source form, so switching language also re-translates what is on screen.</summary>
    public class Msg
    {
        readonly string f; readonly object[] a; public Msg(string f, object[] a) { this.f = f; this.a = a; }
        public override string ToString() { return a.Length == 0 ? L.T(f) : string.Format(L.T(f), a.Select(x => x is string ? L.T((string)x) : x).ToArray()); }
        public static implicit operator Msg(string s) { return new Msg(s, new object[0]); }
        public static implicit operator string(Msg m) { return m.ToString(); }
    }
    /// <summary>Korean is the source language; every other language is looked up.</summary>
    public static class L
    {
        /// <summary>Languages in the order of the settings page. The first two live in this file, the others in assets/lang-*.txt.</summary>
        public static readonly string[] Ids = { "ko", "en", "ja", "zh", "es", "de", "fr", "pt" };
        public static readonly string[] Names = { "한국어", "English", "日本語", "简体中文", "Español", "Deutsch", "Français", "Português" };
        static readonly Dictionary<string, Dictionary<string, string>> tables = new Dictionary<string, Dictionary<string, string>>();
        static string now = "ko"; public static string Now { get { return now; } set { now = Array.IndexOf(Ids, value) < 0 ? "en" : value; } }
        public static string Name { get { return Names[Array.IndexOf(Ids, now)]; } }
        public static Dictionary<string, string> Table(string id)
        {
            Dictionary<string, string> t; if (id == "en") return En; if (tables.TryGetValue(id, out t)) return t; t = new Dictionary<string, string>();
            foreach (var s in Res.Text("lang-" + id + ".txt").Split('\n')) { int c = s.IndexOf('\t'); if (c > 0) t[s.Substring(0, c)] = s.Substring(c + 1).TrimEnd('\r'); } return tables[id] = t;
        }
        public static Msg M(string f, params object[] a) { return new Msg(f, a); }
        public static string F(string f, params object[] a) { return new Msg(f, a).ToString(); }
        public static string T(string s)
        {
            if (now == "ko" || string.IsNullOrEmpty(s)) return s; string e; var t = Table(now); if (t.TryGetValue(s, out e) || En.TryGetValue(s, out e)) return e;
            foreach (var p in new[] { "마우스 응답 없음", "설정 적용 확인 실패", "Logitech 마우스가 요청을 거부함" }) if (s.StartsWith(p + " (0x")) return T(p) + s.Substring(p.Length); // carries a command code
            return s;
        }
        public static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            {"내 장비","My Devices"},{"키보드","Keyboard"},{"마우스","Mouse"},{"연결 진단","Diagnostics"},{"설정","Settings"},{"데모 · 실제 장치 아님","Demo · not real devices"},
            {"다시 검색","Rescan"},{"최소화","Minimize"},{"최대화","Maximize"},{"닫기","Close"},
            {"USB 케이블 또는 2.4GHz 수신기를 연결하세요.","Connect a USB cable or 2.4 GHz receiver."},{"키 선택 → 현재 설정 읽기 → 기본 키 변경. 고급 키는 공식 VIA에서.","Pick a key → read it → change it. Use official VIA for advanced keys."},
            {"값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다.","Change values, then press Apply to update the mouse."},{"검색된 HID 인터페이스 · 읽기 전용","Detected HID interfaces · read-only"},{"화면과 동작을 원하는 대로 바꿔 보세요.","Make Hayen look and behave the way you like."},
            {"키보드 설정","Keyboard Settings"},{"마우스 설정","Mouse Settings"},{"장치 연결 대기 중","Waiting for device"},{"공식 펌웨어","Official Firmware"},{"연결 대기 중","Not connected"},
            {"레이어 {0}","Layer {0}"},{"이전 레이어","Previous layer"},{"다음 레이어","Next layer"},{"키를 선택하세요.","Select a key"},{"현재 값: 읽기 필요","Current: not read yet"},{"현재 값: {0} (0x{1:X4})","Current: {0} (0x{1:X4})"},
            {"이전 키","Previous key"},{"다음 키","Next key"},{"바꿀 키","New key"},{"바꿀 키 선택","Choose new key"},{"{0} 키","{0} key"},{"현재 키 읽기","Read Key"},{"장비에 적용","Apply"},{"직전 변경 복구","Undo Last"},{"프로필 저장","Save Profile"},{"프로필 복원","Restore Profile"},{"프로필 불러오기","Load Profile"},{"공식 VIA","Official VIA"},{"펌웨어","Firmware"},
            {"현재 값 다시 읽기","Read Again"},{"적용 대기","Pending"},{"DPI 50 내리기","Lower DPI by 50"},{"DPI 50 올리기","Raise DPI by 50"},{"폴링레이트","Polling Rate"},{"변경 사항 적용 대기","Changes not applied yet"},{"켜짐","On"},{"꺼짐","Off"},
            {"진단 정보 복사","Copy Diagnostics"},{"진단 정보 복사 완료","Diagnostics copied"},{"클립보드를 사용할 수 없습니다.","The clipboard is unavailable."},{"HID 인터페이스 없음","No HID interfaces"},{"장치와 통신 중","Talking to device"},{"취소","Cancel"},{"링크를 열 수 없습니다.","Could not open the link."},{"장치 작업이 끝난 뒤 닫을 수 있습니다.","You can close once the device finishes."},
            // settings
            {"언어","Language"},{"앱에 표시되는 언어","Language used in the app"},{"시스템","System"},{"화면 모드","Mode"},{"다크, 라이트 또는 Windows 설정 따르기","Dark, light, or follow Windows"},{"다크","Dark"},{"라이트","Light"},{"배경 흐림","Background Blur"},{"유리 뒤 배경을 얼마나 흐리게 할지","How soft the backdrop looks"},{"약하게","Low"},{"보통","Medium"},{"강하게","High"},
            {"애니메이션","Animation"},{"움직임이 불편하면 줄일 수 있습니다","Reduce it if motion bothers you"},{"부드럽게","Smooth"},{"줄이기","Reduced"},{"장치 자동 검색","Detect Devices Automatically"},{"끄면 다시 검색 버튼으로만 찾습니다","When off, only Rescan looks for devices"},{"프로필 폴더","Profile Folder"},{"저장한 키맵과 마우스 프로필 위치","Where keymaps and mouse profiles are saved"},{"폴더 열기","Open Folder"},{"설정 초기화","Reset Settings"},
            {"설정을 처음 상태로 되돌릴까요? 저장한 장치 프로필은 그대로 유지됩니다.","Return settings to their defaults? Saved device profiles are kept."},{"초기화","Reset"},{"설정을 초기화했습니다.","Settings reset"},{"설정을 저장할 수 없습니다.","Settings could not be saved."},{"폴더를 열 수 없습니다.","Could not open the folder."},
            {"키보드 정보 온라인 확인","Look Up Keyboards Online"},{"새 키보드의 제품 ID를 VIA(usevia.app)나 Keychron 서버로 보내 배열을 받습니다","Sends a new keyboard's product ID to usevia.app or Keychron to get its layout"},{"키보드 추가","Add Keyboard"},{"제조사가 제공하는 VIA용 JSON 파일을 고르거나 창에 끌어다 놓으세요","Choose the maker's VIA JSON file, or drop it on the window"},{"파일 선택","Choose File"},{"여기에 놓으면 키보드를 추가합니다","Drop here to add the keyboard"},
            {"공식 설정 열기","Open Official Settings"},{"감지됨 · 공식 웹에서 설정","Detected · set up on the official site"},{"VIA 열기","Open VIA"},{"변경 허용","Allow Changes"},{"허용","Allow"},{"보기 전용","View only"},{"지원","Supported"},{"공식 웹","Official site"},
            // core
            {"장치 감지 · 키보드 정보 없음","Detected · no layout available"},{"키보드 정보가 올바르지 않습니다.","The keyboard file is not valid."},{"VIA용 키보드 JSON 파일이 아닙니다.","This is not a VIA keyboard JSON file."},{"{0} 추가됨 · 연결하면 사용할 수 있습니다","{0} added · connect it to use it"},{"키 변경을 허용했습니다.","Key changes allowed"},{"화면의 배열과 키 이름이 실제 키보드와 같은가요? 다르면 허용하지 마세요. 허용하면 이 키보드의 키를 바꿀 수 있습니다.","Do the layout and key names on screen match your keyboard? If not, do not allow this. Once allowed, its keys can be changed."},
            {"없음","None"},{"투명","Transparent"},{"고급 키","Advanced key"},{"장치를 연결하면 자동으로 검색합니다.","Devices are found as you connect them."},{"검색 완료 · 키보드 {0} / 마우스 {1}","Scan done · keyboard {0} / mouse {1}"},{"연결됨","connected"},{"미연결","not connected"},{"마우스 연결 대기 중","Waiting for mouse"},{"마우스 연결 해제","Mouse disconnected"},
            {"장치 감지 · VIA 확인 필요","Detected · VIA not verified"},{"연결됨 · VIA {0} · {1} 레이어","Connected · VIA {0} · {1} layers"},{"연결됨 · 변경 대기","Connected · changes pending"},{"연결됨 · 설정 읽기 완료","Connected · settings read"},{"장치 감지 · 설정 읽기 실패","Detected · could not read settings"},
            {"선택: {0}","Selected: {0}"},{"현재 장비 설정 읽기 완료","Current key read from device"},{"고급 키코드는 공식 VIA에서만 변경하세요.","Change advanced keycodes in official VIA only."},{"키 변경","Change Key"},{"레이어 {0}의 {1} 키를 {2}(으)로 변경할까요?","Change {1} on layer {0} to {2}?"},{"변경","Change"},{"현재 값이 변경되었습니다. 다시 읽으세요.","The value has changed. Read it again."},{"백업을 저장하지 못해 변경하지 않았습니다.","Nothing changed: the backup could not be saved."},{"장비에서 변경 값 확인 완료","Change verified on device"},{"현재 값 불일치 · 복구 중단","Value mismatch · undo stopped"},{"직전 변경 복구 완료","Last change undone"},
            {"연결된 키보드의 전체 레이어 키맵 저장 완료","Keymap saved for every layer"},{"저장된 키보드 프로필 없음","No saved keyboard profile"},{"프로필이 현재 키보드와 일치하지 않습니다.","The profile does not match this keyboard."},{"기본 키 변경 없음 · 고급 키 {0}개 제외","No basic keys to change · {0} advanced skipped"},{"키보드 프로필 복원","Restore Keyboard Profile"},{"{0}개 기본 키를 복원합니다. 고급 키 {1}개는 제외됩니다. 계속할까요?","Restore {0} basic keys? {1} advanced keys will be skipped."},{"복원","Restore"},{"백업 저장 실패 · 복원 중단","Backup failed · restore stopped"},{"{0}개 복원 후 중단: {1}","Stopped after {0} keys: {1}"},{"기본 키 {0}개 복원 완료 · 고급 키 {1}개 제외","{0} basic keys restored · {1} advanced skipped"},
            {"변경 사항을 적용하면 실제 장비에 반영됩니다.","Press Apply to send changes to the device."},{"장치에서 확인한 설정","Settings match the device"},{"현재 하드웨어 설정 읽기 완료","Current settings read from device"},{"장치 응답 없음","Device not responding"},{"표시된 값을 실제 마우스에 적용할까요?","Apply these values to the mouse?"},{"적용","Apply"},{"장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.","The device has changed. Read its values again."},{"설정 확인 실패","Could not verify settings"},{"실제 값 확인 실패 · 재연결 필요","Could not verify values · reconnect"},{"일부 적용 실패 · 확인된 현재 값을 표시합니다: {0}","Partly applied · showing verified values: {0}"},{"일부 설정 값이 일치하지 않습니다.","Some settings do not match."},{"마우스 설정 적용 및 실제 저장 값 확인 완료","Mouse settings applied and verified"},
            {"장치에서 확인된 프로필 저장 완료","Mouse profile saved"},{"저장된 프로필 없음","No saved profile"},{"프로필 값이 올바르지 않습니다.","The profile contains invalid values."},{"프로필 불러오기 완료 · 적용 버튼으로 장치에 반영","Profile loaded · press Apply to send it"},
            {"연결됨 · 현재 값을 읽을 수 없는 모델","Connected · this model cannot be read"},{"연결됨 · 마지막으로 보낸 값 표시","Connected · showing last sent values"},{"X3로 전송 완료 · 실제 값은 앱에서 확인할 수 없습니다","Sent to X3 · the app cannot verify it"},{"프로필 저장 완료","Profile saved"},{"표시된 값을 X3로 보낼까요? 이 마우스는 적용 결과를 앱에서 확인할 수 없습니다.","Send these values to the X3? The app cannot verify the result on this mouse."},
            {"정말 X3인지 확인하세요. 같은 수신기를 쓰는 다른 모델일 수 있습니다. 이 마우스는 현재 설정을 읽을 수 없어서, 적용하면 DPI 단계·색상·센서 설정이 모두 새 값으로 바뀌고 이전 값으로 자동 복구할 수 없습니다.","Make sure this is an X3; other models may use the same receiver. Its current settings cannot be read, so applying replaces all DPI stages, colours and sensor options, and the old values cannot be restored automatically."},
            {"배터리","Battery"},
            {"내려놓는 높이는 드는 높이보다 낮아야 합니다.","The landing height must be below the lift height."},
            {"들 때와 내려놓을 때의 높이는 고급 탭에서 바꿉니다.","Change the lift and landing heights in the Advanced tab."},
            {"수신기의 작은 불빛이 무엇을 알려 줄지 고릅니다.","Choose what this small light on the receiver shows."},
            {"세 번째 표시등","Third Light"},
            {"두 번째 표시등","Second Light"},
            {"첫 번째 표시등","First Light"},
            {"수신기 표시등","Receiver Lights"},
            {"배터리가 이만큼 남으면 마우스가 전력을 아끼기 시작합니다.","The mouse starts saving power at this level."},
            {"배터리 부족 기준","Low Battery Level"},
            {"내려놓을 때 이만큼 가까워지면 다시 읽습니다. 드는 높이보다 항상 낮습니다.","Tracking starts again this close to the desk. Always below the lift height."},
            {"내려놓는 높이","Landing Height"},
            {"마우스를 이만큼 들면 움직임을 읽지 않습니다.","Tracking stops once the mouse is lifted this high."},
            {"드는 높이","Lift Height"},
            {"마우스를 빠르게 움직일수록 감도가 올라갑니다.","The faster you move the mouse, the higher the sensitivity."},
            {"동적 감도","Dynamic Sensitivity"},
            {"따로 조절","Separate"},
            {"연결 해제","Disconnected"},
            {"연결 중","Connecting"},
            {"화이트 앤 포레스트","White & Forest"},
            {"화이트 앤 네이비","White & Navy"},
            {"기본 라이트","Classic Light"},
            {"올리브","Olive"},
            {"브론즈","Bronze"},
            {"더스티 로즈","Dusty Rose"},
            {"딥 틸","Deep Teal"},
            {"딥 퍼플","Deep Purple"},
            {"와인","Wine"},
            {"포레스트","Forest"},
            {"네이비","Navy"},
            {"올 블랙","All Black"},
            {"기본 다크","Classic Dark"},
            {"밝은 테마","Light Themes"},
            {"어두운 테마","Dark Themes"},
            {"테마","Theme"},
            {"저장한 장치 프로필은 그대로 유지됩니다","Saved device profiles are kept"},
            {"처음 상태로","Start Over"},
            {"장치가 보이지 않을 때 인식된 연결을 확인합니다","Shows the detected connections when a device is missing"},
            {"문제 확인","Troubleshooting"},
            {"장치 프로필이 저장된 폴더를 엽니다","Opens the folder that holds your device profiles"},
            {"저장한 프로필","Saved Profiles"},
            {"새 버전이 있으면 받아서 설치합니다","Downloads and installs a new version if there is one"},
            {"정보","About"},
            {"장치","Devices"},
            {"일반","General"},
            {"화면","Appearance"},
            {"종료","Quit"},
            {"Hayen 열기","Open Hayen"},
            {"자동 실행을 바꾸지 못했습니다.","Could not change starting with Windows."},
            {"로그인하면 창을 띄우지 않고 아이콘으로 시작합니다","Starts as an icon when you sign in, without a window"},
            {"Windows 시작 시 자동 실행","Start with Windows"},
            {"창을 닫아도 꺼지지 않고 작업 표시줄 오른쪽 아이콘으로 남습니다","Closing the window leaves an icon at the right of the taskbar"},
            {"백그라운드에서 계속 실행","Keep Running in Background"},
            {"클릭이 컴퓨터에 더 빨리 전달되게 합니다.","Gets your clicks to the computer sooner."},
            {"손을 움직인 거리에 비해 포인터가 얼마나 멀리 가는지 정합니다.","How far the pointer goes for the same hand movement."},
            {"마우스가 1초에 움직임을 알리는 횟수입니다. 높을수록 배터리를 더 씁니다.","How often per second movement is reported. Higher uses more battery."},
            {"마우스를 들었을 때 센서가 멈추는 높이입니다. 낮을수록 빨리 멈춥니다.","How high you lift before tracking stops. Lower stops sooner."},
            {"더 오래 쉬면 전원을 거의 끄기까지의 시간입니다.","How long before the mouse almost turns itself off."},
            {"깊은 절전 시간","Deep Sleep Time"},
            {"움직이지 않을 때 절전에 들어가기까지의 시간입니다.","How long the mouse rests before it sleeps."},
            {"절전 시간","Sleep Time"},
            {"오른쪽 클릭 진동","Right Click Haptics"},
            {"왼쪽 클릭 진동","Left Click Haptics"},
            {"오른쪽 떼기 지점","Right Release Point"},
            {"왼쪽 떼기 지점","Left Release Point"},
            {"오른쪽 래피드 트리거","Right Rapid Trigger"},
            {"왼쪽 래피드 트리거","Left Rapid Trigger"},
            {"오른쪽 래피드 트리거 사용","Right Rapid Trigger On"},
            {"왼쪽 래피드 트리거 사용","Left Rapid Trigger On"},
            {"오른쪽 입력 지점","Right Actuation"},
            {"왼쪽 입력 지점","Left Actuation"},
            {"오른쪽 클릭 방식","Right Click Mode"},
            {"왼쪽 클릭 방식","Left Click Mode"},
            {"스위치 방식","Switch Mode"},
            {"버튼을 뗄 때 잘못된 신호를 거르는 시간입니다. 짧을수록 빠릅니다.","Time that filters false signals on release. Shorter is faster."},
            {"떼기 디바운스","Release Debounce"},
            {"한 번 눌렀는데 두 번 눌리는 것을 막는 시간입니다. 짧을수록 빠릅니다.","Time that keeps one press from counting twice. Shorter is faster."},
            {"클릭 디바운스","Click Debounce"},
            {"마우스를 세게 내려놓을 때 잘못 눌리는 것을 막습니다.","Prevents accidental clicks when you set the mouse down hard."},
            {"슬램 클릭 방지","Slam Click Filter"},
            {"가만히 있을 때 생기는 작은 떨림을 없앱니다.","Removes tiny movement while the mouse rests."},
            {"흔들림 필터","Jitter Filter"},
            {"직선에 가까운 움직임을 곧게 펴 줍니다.","Straightens nearly straight movement."},
            {"높은 DPI에서 움직임의 떨림을 줄입니다.","Reduces jitter at high DPI."},
            {"센서와 컴퓨터가 읽는 시점을 맞춥니다.","Lines up sensor reads with the computer's."},
            {"마우스를 잡는 각도에 맞춰 움직임의 방향을 돌립니다.","Rotates movement to match how you hold the mouse."},
            {"센서 각도","Sensor Angle"},
            {"유리 위에서도 움직임을 읽게 합니다.","Lets the sensor track on glass."},
            {"유리 모드","Glass Mode"},
            {"수신기와 멀 때 연결을 안정적으로 유지합니다. 배터리를 더 씁니다.","Keeps the link steady far from the receiver. Uses more battery."},
            {"장거리 모드","Long Range Mode"},
            {"하이퍼 모드","Hyper Mode"},
            {"터보 모드","Turbo Mode"},
            {"경쟁 모드","Competitive Mode"},
            {"센서가 절전 상태로 내려가지 않게 합니다. 배터리를 더 씁니다.","Keeps the sensor out of its power-saving states. Uses more battery."},
            {"최고 성능 유지","Highest Performance"},
            {"센서가 바닥을 읽는 방식입니다.","How the sensor reads the surface."},
            {"광학 엔진","Optical Engine"},
            {"센서가 움직임을 읽는 속도입니다. 높을수록 반응이 빠르고 배터리를 더 씁니다.","How fast the sensor reads movement. Higher modes respond faster and use more battery."},
            {"센서 성능 모드","Sensor Mode"},
            {"끝까지 떼지 않아도 다시 클릭할 수 있게 합니다.","Lets you click again without fully releasing."},
            {"클릭할 때 느껴지는 진동의 세기입니다.","How strong the click feels."},
            {"버튼을 이만큼 떼면 클릭이 끝납니다.","The click ends after lifting this far."},
            {"작을수록 조금만 떼었다 눌러도 다시 클릭됩니다.","Lower values click again after a smaller lift."},
            {"작을수록 살짝만 눌러도 클릭됩니다.","Lower values click with a lighter press."},
            {"스위치 신호를 읽는 방식입니다.","How the switch signal is read."},
            {"반응 속도를 우선합니다. 배터리를 더 씁니다.","Puts response speed first. Uses more battery."},
            {"전원","Power"},
            {"클릭 입력 지점","Click Actuation"},
            {"클릭","Clicks"},
            {"센서","Sensor"},
            {"{0}초","{0} s"},
            {"{0}분 {1}초","{0} min {1} s"},
            {"{0}분","{0} min"},
            {"끄기","Off"},
            {"고급","Advanced"},
            {"기본","Basic"},
            {"업데이트 파일을 확인할 수 없습니다.","The update file could not be verified."},
            {"자동으로 업데이트하지 못했습니다. 다운로드 페이지에서 직접 받을까요?","The automatic update did not work. Get it from the download page instead?"},
            {"업데이트하지 못했습니다: {0}","Could not update: {0}"},
            {"새 버전을 받는 중입니다.","Downloading the new version."},
            {"새 버전 {0}이 있습니다. 지금 버전은 {1}입니다. 받아서 설치하고 앱을 다시 시작할까요? 설정은 그대로 남습니다.","Version {0} is available. You have {1}. Download and install it, then restart the app? Your settings are kept."},
            {"{0}% · 충전 중","{0}% · Charging"},
            {"이 키보드에는 지정할 수 없는 키입니다.","This key cannot be assigned on this keyboard."},
            {"배터리 {0}% · 충전 중","Battery {0}% · charging"},
            {"배터리 {0}%","Battery {0}%"},
            {"새 버전을 확인하지 못했습니다: {0}","Could not check for a new version: {0}"},
            {"페이지 열기","Open Page"},
            {"새 버전 {0}이 있습니다.","Version {0} is available."},
            {"업데이트 정보를 확인할 수 없습니다.","The update could not be verified."},
            {"최신 버전을 사용하고 있습니다.","You have the latest version."},
            {"새 버전을 확인하는 중입니다.","Checking for a new version."},
            {"업데이트","Update"},
            {"업데이트 확인","Check for Updates"},
            {"효과는 키보드에 저장된 그대로 유지됩니다.","The effect stays as stored on the keyboard."},
            {"설정 변경을 허용했습니다.","Changes are now allowed."},
            {"이 모델은 실제 키보드로 확인된 적이 없습니다. 먼저 공식 프로그램에서 설정을 백업하세요. 화면의 배열과 값이 실제 키보드와 다르면 허용하지 마세요.","This model has never been confirmed on a real keyboard. Back up your settings in the official software first. Do not allow this if the layout or values shown differ from your keyboard."},
            {"적용 확인 완료 · 전원을 뺀 뒤에도 남는지는 확인되지 않았습니다","Applied and checked · not confirmed to survive unplugging"},
            {"감도","Sensitivity"},
            {"현재 값 보기","View current values"},
            {"바꾼 DPI는 마우스 전원을 끄면 원래 값으로 돌아갑니다.","The DPI you set lasts until the mouse is turned off."},
            {"마우스로 전송 완료 · 실제 값은 앱에서 확인할 수 없습니다","Sent to the mouse · the app cannot check the result"},
            {"이 마우스는 현재 설정을 읽을 수 없습니다. 화면에 표시된 값을 모두 보낼까요? 이전 값으로 자동 복구할 수 없고, 적용 결과도 앱에서 확인할 수 없습니다.","This mouse cannot report its current settings. Send everything shown on screen? The old values cannot be restored automatically, and the app cannot check the result."},
            {"현재 값을 읽을 수 없는 마우스입니다. 적용하면 화면의 값이 모두 전송됩니다.","This mouse cannot report its values. Apply sends everything shown here."},
            {"이 모델의 폴링레이트는 보기만 됩니다. 나머지 값은 바꿀 수 있습니다.","Polling rate is shown only on this model. Everything else can be changed."},
            {"Razer 마우스와 통신할 수 없습니다. Razer Synapse를 종료한 뒤 다시 시도하세요.","Could not talk to the Razer mouse. Close Razer Synapse and try again."},
            {"이 모델은 현재 값 보기만 됩니다. 센서 정보로 해석한 값이라 실제와 다를 수 있습니다.","View only. Values are decoded from the listed sensor and may be off."},
            {"마우스가 요청을 거부함","The mouse refused the request"},{"가로와 세로 DPI가 다르게 설정된 마우스입니다. DPI는 공식 프로그램에서 바꾸세요.","This mouse uses different horizontal and vertical DPI. Change DPI in the maker's app."},{"저장 확인 실패 · 마우스를 끄면 이전 값으로 돌아갈 수 있습니다","Saving could not be confirmed · the mouse may return to the old values when switched off"},{"아직 실험 단계인 모델입니다. 화면의 이름, DPI, 폴링레이트가 실제 마우스와 같은가요? 다르면 허용하지 마세요. 허용하면 이 마우스의 설정을 바꿀 수 있습니다.","Support for this model is experimental. Do the name, DPI and polling rate shown match your mouse? If not, do not allow changes. Once allowed, you can change this mouse's settings."},{"마우스 설정 변경을 허용했습니다.","Mouse changes are now allowed."},{"표시된 값을 마우스의 현재 프로필에 저장할까요? 지금 값은 먼저 파일로 백업합니다. 저장하는 동안 다른 프로필로 잠깐 바뀔 수 있습니다.","Save these values to the mouse's current profile? The present values are backed up to a file first. The mouse may switch to another profile for a moment while saving."},
            {"마우스 전환","Switch Mouse"},{"DPI 단계와 센서 설정이 함께 바뀝니다. 적용 결과는 앱에서 확인할 수 없습니다.","DPI stages and sensor options change together. The app cannot verify the result."},{"Attack Shark X3 인터페이스 미확인","Attack Shark X3 interface not verified"},
            {"내장 프로필은 바꾸지 않습니다. 마우스를 다시 연결하면 원래 설정으로 돌아갑니다.","Onboard profiles stay untouched. Reconnect the mouse to return to them."},{"표시된 값을 적용할까요? 내장 프로필은 그대로 두고 임시로 바꾸며, 그동안 내장 프로필의 버튼 설정은 쉬게 됩니다. G HUB가 켜져 있으면 값이 다시 바뀔 수 있으니 먼저 종료하세요.","Apply these values? The change is temporary: onboard profiles are kept, but their button settings pause meanwhile. Quit G HUB first, or it may change the values back."},{"적용 확인 완료 · 다시 연결하면 내장 프로필로 돌아갑니다","Applied and verified · reconnecting returns to the onboard profile"},{"내장 프로필로 되돌렸습니다.","Returned to the onboard profile"},{"내장 프로필 사용","Use Onboard Profile"},
            {"USB 키보드","USB Keyboard"},{"USB 마우스","USB Mouse"},{"연결됨 · Hayen에서 설정할 수 없는 모델","Connected · no settings available in Hayen"},{"검색 완료 · 연결된 장치 없음","Scan done · nothing connected"},{"검색 완료 · 장치 {0}개","Scan done · devices found: {0}"},{"{0} 연결됨","{0} connected"},{"{0} 연결 해제","{0} disconnected"},{"마우스 전원을 켜거나 움직여 주세요","Turn on or move the mouse"},{"연결됨 · {0} DPI","Connected · {0} DPI"},
            {"연결된 장치가 없습니다","No devices connected"},{"키보드나 마우스를 연결하면 여기에 자동으로 나타납니다.","Plug in a keyboard or mouse and it appears here."},{"지금 연결된 장치입니다. 새 장치는 연결하면 자동으로 나타납니다.","These are connected now. New devices appear when you plug them in."},{"설정 열기","Open Settings"},
            // device errors
            {"Logitech 인터페이스 미확인","Logitech interface not verified"},{"Logitech 마우스 응답 없음","Logitech mouse not responding"},{"Logitech 마우스가 요청을 거부함","Logitech mouse refused the request"},
            {"HID 목록을 읽을 수 없습니다.","Could not list HID devices."},{"Ten Air 인터페이스 미확인","Ten Air interface not verified"},{"지원되지 않는 HID report 크기","Unsupported HID report size"},{"HID feature write 실패","HID feature write failed"},{"마우스 응답 없음","Mouse not responding"},{"연결된 마우스 모델 미확인","Unknown mouse model"},{"마우스 무선 연결 미확인","Wireless mouse not found"},{"프로필 값 미확인","Unknown profile value"},{"DPI 단계 미확인","Unknown DPI stage"},{"DPI 값 미확인","Unknown DPI value"},{"폴링레이트 미확인","Unknown polling rate"},{"LOD 미확인","Unknown lift-off distance"},{"DPI 범위 오류","DPI out of range"},{"DPI 제어 보고서 미지원","DPI control not supported"},{"입력 복구 응답 실패 · USB 연결을 다시 연결하세요","Input did not resume · reconnect USB"},{"DPI 적용 확인 실패","DPI change not verified"},{"설정 적용 확인 실패","Setting not verified"},
            // keyboards: switches, lighting, polling
            {"마지막 입력 우선","Last input wins"},{"둘 다 취소","Neutral"},{"첫 번째 키 우선","First key wins"},{"두 번째 키 우선","Second key wins"},{"깊이 누른 키 우선","Deeper key wins"},{"백라이트","Backlight"},{"효과 {0}","Effect {0}"},{"단색","Solid"},{"숨쉬기","Breathing"},{"언더글로","Underglow"},{"키보드가 조명 요청을 거부함","The keyboard refused the lighting request"},{"연결됨 · 마그네틱 키보드","Connected · magnetic keyboard"},{"장치 감지 · 지원하지 않는 모델이거나 응답 없음","Detected · unsupported model or no response"},{"고급 키 공간이 가득 찼습니다.","There is no room for more advanced keys."},{"스위치 설정","Switch Settings"},{"이 키보드는 현재 설정을 읽을 수 없습니다. 적용하면 모든 키의 입력 지점, 래피드 트리거, SOCD가 화면의 값으로 바뀌고 이전 값으로 자동 복구할 수 없습니다.","This keyboard cannot report its current settings. Applying replaces actuation, rapid trigger and SOCD for every key with the values on screen, and the old values cannot be restored automatically."},{"표시된 값을 키보드에 적용할까요? 지금 값은 먼저 파일로 백업합니다.","Apply these values to the keyboard? The current values are backed up to a file first."},{"표시된 값을 키보드로 보낼까요? 이 키보드는 적용 결과를 앱에서 모두 확인할 수 없습니다.","Send these values to the keyboard? The app cannot verify every result on this keyboard."},{"장치 값이 바뀌어 새로 읽었습니다. 다시 확인하세요.","The device had changed, so its values were read again. Please check them."},{"전송 실패: {0}","Sending failed: {0}"},{"키보드로 전송 완료 · 일부 값은 앱에서 확인할 수 없습니다","Sent to the keyboard · the app cannot verify every value"},{"스위치 설정 적용 및 저장 값 확인 완료","Switch settings applied and verified"},{"조명 적용 및 저장 값 확인 완료","Lighting applied and verified"},{"키보드가 지원하는 가장 가까운 값으로 적용했습니다.","Applied the closest values the keyboard supports."},{"폴링 레이트","Polling rate"},{"{0} Hz로 바꿀까요? 키보드가 잠깐 다시 연결될 수 있습니다.","Change to {0} Hz? The keyboard may reconnect briefly."},{"폴링 레이트 {0} Hz 적용 확인 완료","Polling rate {0} Hz applied and verified"},{"키보드 응답 없음","Keyboard not responding"},{"연결된 키보드 모델 미확인","Unknown keyboard model"},{"키보드 정보 응답 미확인","The keyboard's information could not be verified"},{"키보드가 요청을 거부함","The keyboard refused the request"},{"다른 기능이 지정된 키는 바꾸지 않습니다.","Keys with another function assigned are not changed."},{"키보드가 잠근 키입니다.","This key is locked by the keyboard."},{"고급 키 정보가 맞지 않아 건드리지 않았습니다.","Nothing changed: the advanced key data is inconsistent."},{"파도","Wave"},{"구름","Cloud"},{"네온","Neon"},{"소용돌이","Vortex"},{"꽃","Flower"},{"비행","Flight"},{"비","Rain"},{"흐름","Flow"},{"색 섞기","Colour Mix"},{"물결","Waves"},{"레이저","Laser"},{"한 점","Single Dot"},{"퍼짐","Spread"},{"스캔","Scan"},{"전환","Transition"},{"사용자 지정","Custom"},{"키 설정","Keys"},{"조명","Lighting"},{"래피드 트리거","Rapid Trigger"},{"모두 선택","Select All"},{"선택 해제","Clear"},{"되돌리기","Revert"},{"앱에서 바꿀 수 있는 조명이 없습니다","No lighting to change here"},{"이 키보드는 조명 정보를 알려 주지 않습니다. 키보드의 Fn 단축키나 공식 프로그램을 이용하세요.","This keyboard does not report its lighting. Use its Fn shortcuts or the official app."},{"효과","Effect"},{"이전 효과","Previous effect"},{"다음 효과","Next effect"},{"효과 이름을 알려 주지 않는 키보드라서 번호로 표시합니다.","This keyboard does not name its effects, so they are shown by number."},{"밝기","Brightness"},{"속도","Speed"},{"색상","Hue"},{"진하기","Saturation"},{"여러 색 사용","Multicolour"},{"입력 지점","Actuation point"},{"해제 지점","Release point"},{"누를 때 감도","Press sensitivity"},{"뗄 때 감도","Release sensitivity"},{"위쪽 (떼는 끝)","Top (released end)"},{"아래쪽 (누르는 끝)","Bottom (pressed end)"},{"숫자가 작을수록 살짝만 눌러도 입력됩니다.","The smaller the number, the lighter the press that registers."},{"데드존","Dead zone"},{"누름 깊이","Key depth"},{"짝 추가","Add Pair"},{"반대 방향 키 두 개를 고르면 동시에 눌렀을 때 하나만 입력됩니다. 일부 게임은 SOCD 사용을 금지합니다.","Pick two opposite keys: pressed together, only one registers. Some games ban SOCD."},{"우선순위","Priority"},{"등록된 짝이 없습니다.","No pairs yet."},{"삭제","Delete"},{"바꿀 키를 선택하세요. 여러 개를 고를 수 있습니다.","Select the keys to change. You can pick several."},{"키 {0}개 선택됨","Keys selected: {0}"},{"짝으로 묶을 키 두 개를 차례로 누르세요.","Click the two keys to pair."},{"키보드에서 프로필이 바뀌었습니다. 다시 검색하세요.","The profile was switched on the keyboard. Scan again."},{"연결 상태","Connection"},{"대기 중","Asleep"},{"위쪽 칸에서 바꿀 항목을 고르세요.","Choose what to change with the tabs above."},{"배경","Background"},{"한 가지 색","Plain"},{"은은하게","Soft"},{"유리 뒤에 보이는 배경","What shows behind the glass"},
        };
    }
}
