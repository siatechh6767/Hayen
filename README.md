# Hayen

**[한국어](#한국어)** · **[English](#english)**

키보드와 마우스를 한곳에서 설정하는 Windows 앱입니다. 설치 없이 exe 하나로 실행됩니다.<br>
A Windows app for setting up keyboards and mice in one place. One exe, nothing to install.

![홈 화면 / Home](docs/home.png)

![홈 화면 (라이트) / Home, light mode](docs/home-light.png)

![테마 / Themes](docs/themes.png)

![래피드 트리거 / Rapid trigger](docs/rapid.png)

![마우스 고급 설정 / Advanced mouse settings](docs/mouse-advanced.png)

![조명 / Lighting](docs/lighting.png)

## 한국어

앱에서 한국어, English, 日本語, 简体中文, Español, Deutsch, Français, Português를 쓸 수 있습니다.

> **비공식 프로그램입니다.** CIDOO, Ninjutso, Logitech, Attack Shark, ATK, VXE, Razer, LAMZU, SteelSeries, Pulsar, Wooting, Wallhack, Akko, AULA, MCHOSE, VIA 등 어떤 회사와도 관련이 없으며, 제품 이름은 호환 기기를 설명하기 위해서만 사용합니다.
>
> **베타 버전입니다.** 기기 설정을 바꾸는 프로그램이니, 중요한 설정은 공식 프로그램에서 먼저 백업하세요.

### 다운로드

[Releases](../../releases)에서 `Hayen.exe`를 받아 실행하세요. Windows 10과 11에서 동작하도록 만들었습니다(테스트는 Windows 11에서만 했습니다).

설정의 "정보" 탭에서 "업데이트 확인"을 누르면 새 버전이 있는지 보고, 바로 받아 설치한 뒤 앱을 다시 시작합니다(0.26부터). 이 저장소의 릴리스에서만 받고, GitHub이 알려 주는 SHA-256과 버전이 맞을 때만 바꿉니다. 직접 받은 `Hayen.exe`를 쓰던 파일에 덮어써도 됩니다. 설정과 프로필은 그대로 남습니다.

서명하지 않은 프로그램이라 Windows가 "PC를 보호했습니다"라고 경고할 수 있습니다. 걱정되면 소스를 확인하고 [직접 빌드](#직접-빌드)해서 쓸 수 있습니다.

### 지원 기기

| 기기 | 할 수 있는 것 | 실물 확인 |
|---|---|---|
| CIDOO QK61 V2 | 키 변경, 조명, 키맵 저장·복원 | 읽기(조명 포함), 키 변경, 되돌리기, 백라이트 밝기 변경 |
| CIDOO QK61 (구형) | 키 변경, 조명, 키맵 저장·복원 | 아직 |
| Ninjutso Ten Air | DPI, 폴링레이트, LOD, Motion Sync, HyperClick, 센서 성능 모드, 슬램 클릭 방지, 절전 시간 | 읽기, 배터리, 설정 변경 (사용자 확인). 0.27에서 추가한 세 항목은 읽기만 |
| Logitech G304 | DPI, 폴링레이트 | 읽기, DPI 변경 |
| 그 외 HID++ 2.0 Logitech 마우스 | DPI, 폴링레이트, LOD (모델에 따라 다름) | 아직 |
| VIA 공식 목록의 키보드 | 키 변경, 조명, 키맵 저장·복원 | 아직 |
| 제조사의 VIA용 JSON이 있는 키보드 | 키 변경, 조명, 키맵 저장·복원 | 아직 |
| MAD 60 V2 등 FGG HUB 방식 마그네틱 키보드 | 키 변경, 입력 지점, 래피드 트리거, 데드존, SOCD, 조명, 폴링레이트 | 아직 (가상 장치로만 테스트) |
| Keychron HE (펌웨어가 지원하는 모델) | 키 변경, 입력 지점, 래피드 트리거, SOCD, 조명, 폴링레이트 | 아직 (가상 장치로만 테스트) |
| DrunkDeer A75·G75·G65·G60 계열 일부 | 입력 지점, 래피드 트리거, SOCD(마지막 입력 우선) | 아직 (가상 장치로만 테스트) |
| Wallhack, Wooting, SteelSeries Apex Pro, MCHOSE, AULA, Akko, MonsGeek, Attack Shark, ATK, Redragon 등의 마그네틱 키보드: [전체 목록](docs/KEYBOARDS.md) | 입력 지점, 래피드 트리거, SOCD, 데드존, 조명, 폴링레이트, 일부 모델은 키 변경 (모델에 따라 다름) | 아직 (가상 장치로만 테스트) |
| Attack Shark X3 | DPI, 폴링레이트, LOD, 센서 옵션 | 아직 |
| ATK·VXE 마우스 (확인된 모델): MAD R+, A9 Ultimate, A9 Ultra Max 2.0, A9 Plus 3.0, VXE R1 Pro, R1 NK, R1 SE+ HyperCore | DPI, 폴링레이트(수신기에 따라 최대 8000 Hz), LOD, Motion Sync, Ripple, Angle Snap | 아직 (가상 장치로만 테스트) |
| 그 밖의 구형 통신 방식 ATK·VXE 마우스: A9, F1, X1, Z1, U2, Y9 계열, VXE R1, V3, X3 등 | 위와 같음 ("변경 허용"을 누른 뒤) | 아직 (가상 장치로만 테스트) |
| 신형 통신 방식의 ATK·VXE 마우스 64종 | 현재 값 보기만 (변경은 공식 사이트) | 아직 (가상 장치로만 테스트) |
| Razer 마우스 124종 (연결 방식별 번호 기준): Viper V2 Pro, V3 Pro, V3 HyperSpeed, DeathAdder V2, V3, V3 Pro, V4 Pro, Basilisk V3, Viper V4 Pro, Basilisk V4 Pro, Naga V2 Pro, Cobra Pro, Viper, Viper Mini, Cobra 등 | DPI, 폴링레이트(지원 모델은 최대 8000 Hz) | 아직 (가상 장치로만 테스트) |
| LAMZU Atlantis 계열, Scyrox V8·V6·V8S, VGN Dragonfly F2 Master+, Ninjutso Sora 4K, Attack Shark V8, EWEADN Z7, Hator Quasar 3 Ultra 8K, ARDOR GAMING Ulta | DPI, 폴링레이트, LOD(Attack Shark V8과 EWEADN Z7 제외), Motion Sync, Ripple, Angle Snap | 아직 (가상 장치로만 테스트) |
| SteelSeries, Pulsar, G-Wolves, Endgame Gear, Glorious, HyperX, Corsair, ASUS ROG, Keychron 마우스 등 50여 개 브랜드: [전체 목록](docs/MICE.md) | DPI, 폴링레이트 등 (모델에 따라 다름) | Beast X, Fenrir만 DPI 변경과 저장 (사용자 확인), 나머지는 아직 |

설정을 바꿀 수 없는 제품(Razer 키보드, Venom 60 HE, Glorious GMMK 3 HE, DURGOD K100 등)은 인식만 하고 "공식 설정 열기" 버튼을 보여 줍니다.

### 알아두세요

- **테마 (0.36):** 설정의 "테마" 탭에서 어두운 테마 10개와 밝은 테마 3개 중에 고릅니다. 다크와 라이트에 쓸 테마를 따로 기억하므로, 화면 모드를 "시스템"으로 두면 Windows 설정에 맞춰 바뀝니다. 마우스 그림의 휠과 사이드 버튼, 키보드 그림의 Esc와 Enter도 테마 색으로 바뀝니다(실제 기기의 색이나 조명은 바뀌지 않습니다).
- **기기 그림 (0.36):** 키보드는 읽어 온 배열대로 그리고, 배열을 읽을 수 없으면 이름으로 크기를 짐작합니다. 마우스는 모델 이름을 보고 일반, 벌집 타공, 뼈대형 타공(WLmouse), 핑거팁, 인체공학 모양 중에서 고릅니다. 실제 제품 사진이 아니라 구분을 돕는 그림이며, 모양을 확인하지 못한 모델은 일반 모양으로 나옵니다.
- **연결과 해제 (0.38):** "내 장비" 화면에서 기기를 꽂으면 윤곽선이 그려진 뒤 색이 채워지고, 뽑으면 거꾸로 사라집니다. 무선 마우스가 응답하지 않으면 그림이 흐려지고, 깨어나면 다시 밝아집니다. 절전인지, 꺼졌는지, 멀리 있는지는 구분할 수 없으며, 알아채는 데 20초쯤 걸릴 수 있습니다.
- **백그라운드 실행 (0.28):** 설정의 "일반" 탭에서 "백그라운드에서 계속 실행"을 켜면 창을 닫아도 작업 표시줄 오른쪽 아이콘으로 남습니다. 아이콘을 누르면 창이 열리고, 마우스 오른쪽 버튼으로 종료합니다. 배터리를 알려 주는 마우스는 아이콘에 잔량도 나옵니다. 창이 없을 때는 장치를 30초마다만 확인합니다.
- **Windows 시작 시 자동 실행 (0.28):** 켜면 로그인할 때 창 없이 아이콘으로 시작합니다. 현재 사용자의 Windows 시작 프로그램 목록에 Hayen 한 줄만 추가하고, 끄면 지웁니다. 두 기능 모두 처음에는 꺼져 있습니다. `Hayen.exe`를 지우기 전에는 이 기능을 먼저 꺼 주세요.
- **고급 설정 (0.27):** 마우스 화면의 "고급"에서 센서 성능 모드, 슬램 클릭 방지, 디바운스, 절전 시간, 센서 각도 등을 바꿉니다. 마우스가 알려 준 항목만 나오며, 실물에서 읽기를 확인한 것은 Ninjutso Ten Air뿐입니다. [모델별 목록](docs/MICE.md#고급-설정--advanced-settings)
- **클릭 입력 지점:** Logitech Superstrike, Finalmouse Starlight X, RAWM Leviathan V4 GT, G-Wolves HTS Plus Pro, Keychron HE 일부처럼 조절할 수 있는 마우스에만 나옵니다. 가상 장치로만 테스트했습니다.
- **움직이는 설명:** LOD, 슬램 클릭 같은 항목에 마우스를 올리면 왼쪽에 어떤 기능인지 보여 주는 짧은 그림이 재생됩니다.
- **배터리 잔량:** 무선 마우스의 잔량이 내 장비 카드와 마우스 화면에 나오고 약 20초마다 갱신됩니다. 충전 중에는 초록색으로 바뀝니다(충전 여부를 알려 주는 모델만). 실물로 확인한 것은 Ninjutso Ten Air뿐입니다. 전압이나 5~10% 단위로만 알려 주는 모델은 공식 프로그램과 숫자가 조금 다를 수 있습니다. 읽는 방법이 확실하지 않으면 표시하지 않습니다. [모델 목록](docs/MICE.md#배터리--battery)
- **Logitech:** 내장 프로필은 바꾸지 않고 임시로만 적용합니다. 마우스를 다시 연결하면 원래 설정으로 돌아갑니다. G HUB는 필요 없으며, 켜져 있으면 값을 다시 바꿀 수 있습니다.
- **Attack Shark X3:** 현재 설정을 읽을 수 없는 마우스입니다. 처음 적용하면 DPI 단계, 색상, 센서 옵션이 모두 바뀌고 자동으로 복구할 수 없습니다. 같은 수신기를 쓰는 다른 모델에는 적용하지 마세요.
- **ATK·VXE 마우스:** 공개 프로젝트 [atk-control](https://github.com/NasirA1991/atk-control)의 통신 자료로 만들었습니다. "확인된 모델"은 그 프로젝트의 사용자들이 확인했다는 뜻이고, Hayen으로는 실물에서 아직 확인하지 못했습니다. 모델은 마우스가 직접 알려 주는 번호로 구분하므로, 같은 이름이라도 센서가 다르면 실험 단계로 나올 수 있습니다. "변경 허용"이 나오는 모델 대부분은 이름과 센서 정보만 알려져 있어 표시된 값이 실제와 다를 수 있으니 먼저 비교해 보세요. 보기 전용 모델에는 값을 쓰지 않으며, 첫 화면의 버튼으로 ATK HUB를 열 수 있습니다. 적용할 때 저장을 위해 다른 프로필로 잠깐 바뀌었다가 돌아올 수 있습니다. ATK HUB는 먼저 닫아 주세요.
- **Razer 마우스:** Razer Synapse를 완전히 종료하고 사용하세요. 유선 Viper, Viper Mini, Cobra는 0.41에서 추가했고 DPI와 폴링레이트를 바꿉니다(가상 장치로만 테스트, "변경 허용" 필요). 0.39에서 추가한 Viper V4 Pro와 Basilisk V4 Pro는 가상 장치로만 테스트했으므로 "변경 허용"을 눌러야 바꿀 수 있고, 지금 쓰는 DPI 단계만 바꿉니다. 0.40부터 LOD, 센서 각도, 동적 감도, 배터리 부족 기준, 수신기 표시등(Viper V4 Pro)도 바꿀 수 있습니다. 버튼 변경과 Motion Sync는 지원하지 않습니다.
- **0.21에서 추가한 브랜드:** 공개된 통신 자료로 만들었습니다. WLMouse Beast X와 G-Wolves Fenrir는 사용자가 실제 마우스에서 DPI 변경과 저장을 확인했고, 나머지는 아직 가상 장치로만 테스트했습니다. 쓰기 전에 공식 프로그램에서 설정을 백업하고, 공식 프로그램은 닫아 주세요.
- **SteelSeries 마우스:** 현재 값을 읽을 수 없어서 적용됐는지 앱이 확인할 수 없습니다. 많은 모델은 적용하면 저장된 DPI 단계가 1개로 바뀌고 자동으로 복구할 수 없습니다.
- **Corsair 마우스:** 바꾼 DPI는 마우스 전원을 끄면 원래 값으로 돌아갑니다.
- **"변경 허용"이 나오는 마우스:** 다른 공개 프로젝트에서도 변경이 확인되지 않은 모델입니다. 화면의 이름, DPI, 폴링레이트가 실제와 같은지 확인한 뒤 허용하세요.
- **새 VIA 키보드:** 화면의 배열이 실제와 같은지 확인하고 "변경 허용"을 누르기 전까지는 보기 전용입니다.
- **마그네틱 키보드:** 공개된 통신 자료로 만들었고 실물로는 아직 확인하지 못했습니다. 쓰기 전에 공식 프로그램에서 설정을 백업하세요. DrunkDeer는 대부분 현재 값을 읽을 수 없어서, 처음 적용하면 모든 키의 값이 화면의 값으로 바뀝니다.
- **0.22에서 추가한 마그네틱 키보드:** Hayen으로는 실물에서 확인하지 못했습니다. 다른 공개 프로젝트가 실물에서 변경을 확인한 모델만 바로 바꿀 수 있고, 나머지는 "변경 허용"을 눌러야 합니다. 적용 뒤 "전원을 뺀 뒤에도 남는지는 확인되지 않았습니다"라고 나오면 키보드를 뽑았다 꽂아서 직접 확인해 주세요. 키 변경은 0.25부터 [일부 모델](docs/KEYBOARDS.md)에서 됩니다. 나머지는 "공식 설정 열기" 버튼을 이용하세요.
- **Wallhack K-001A:** K-001과 같은 USB 번호를 쓸 때만 인식됩니다. 이름은 K-001로 나옵니다.
- **AULA HERO:** 참고한 자료마다 거리 단위가 달라서 화면의 mm 값이 실제와 다를 수 있습니다. 작은 변경부터 시험해 보세요.
- **SOCD:** 일부 게임은 SOCD나 비슷한 기능을 금지합니다. 게임 규정을 먼저 확인하세요.
- **폴링레이트:** 키보드가 지원할 때만 키보드 화면 왼쪽 위에 나타납니다.

### 개인 정보

- 광고, 분석, 로그 전송이 없습니다.
- 처음 보는 VIA 키보드를 연결했을 때만 `usevia.app`에 접속해 제품 ID에 맞는 배열을 받습니다. VIA 목록에 없는 Keychron 키보드는 `launcher.keychron.com`에서 받습니다. 설정 "장치" 탭의 "키보드 정보 온라인 확인"에서 끌 수 있습니다.
- "업데이트 확인" 버튼을 누를 때만 GitHub에 접속해 새 버전을 확인하고, 설치에 동의하면 받습니다.
- 설정과 프로필은 `%LOCALAPPDATA%\Hayen`에만 저장됩니다. 지우려면 exe와 이 폴더를 삭제하세요.

### 직접 빌드

Windows에 기본으로 들어 있는 컴파일러를 쓰므로 따로 설치할 것이 없습니다.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

`-Test`는 가상 장치로 테스트합니다. 연결된 실제 기기는 목록만 읽고 명령은 보내지 않습니다. 기기 없이 화면만 보려면 exe를 `--demo`와 함께 실행하세요.

### 문제 신고

[Issues](../../issues)에 기기 이름과 앱의 "설정 → 정보 → 연결 진단 → 진단 정보 복사" 내용을 남겨 주세요.

### 라이선스

[MIT](LICENSE). 참고한 프로젝트는 [THIRD-PARTY.txt](THIRD-PARTY.txt)에 있습니다.

---

## English

The app is available in Korean, English, Japanese, Simplified Chinese, Spanish, German, French and Portuguese.

> **Unofficial.** Not affiliated with CIDOO, Ninjutso, Logitech, Attack Shark, ATK, VXE, Razer, LAMZU, SteelSeries, Pulsar, Wooting, Wallhack, Akko, AULA, MCHOSE, VIA or any other company. Product names only describe compatibility.
>
> **Beta.** This app changes settings stored in your devices. Back up anything important with the official software first.

### Download

Get `Hayen.exe` from [Releases](../../releases). It is built for Windows 10 and 11, and has been tested on Windows 11 only.

To update, press "Check for Updates" under Settings → About: Hayen downloads the new version, installs it and restarts (since 0.26). It takes files only from the releases of this repository, and only if the SHA-256 stated by GitHub and the version match. You can also replace your `Hayen.exe` by hand. Settings and profiles are kept.

The exe is not signed, so Windows may show "Windows protected your PC". You can read the source and [build it yourself](#build).

### Devices

| Device | Settings | Checked on real hardware |
|---|---|---|
| CIDOO QK61 V2 | Keys, lighting, keymap backup and restore | Reading (lighting too), key change, undo, backlight brightness |
| CIDOO QK61 (first version) | Keys, lighting, keymap backup and restore | Not yet |
| Ninjutso Ten Air | DPI, polling rate, lift-off, Motion Sync, HyperClick, sensor mode, slam click filter, sleep time | Reading, battery, changing settings (confirmed by a user). The three settings added in 0.27: reading only |
| Logitech G304 | DPI, polling rate | Reading, DPI |
| Other Logitech HID++ 2.0 mice | DPI, polling rate, lift-off, depending on model | Not yet |
| Keyboards in VIA's public list | Keys, lighting, keymap backup and restore | Not yet |
| Keyboards with a maker's VIA JSON | Keys, lighting, keymap backup and restore | Not yet |
| Magnetic keyboards using FGG HUB, such as MAD 60 V2 | Keys, actuation, rapid trigger, dead zone, SOCD, lighting, polling rate | Not yet (simulated only) |
| Keychron HE, where the firmware allows it | Keys, actuation, rapid trigger, SOCD, lighting, polling rate | Not yet (simulated only) |
| Some DrunkDeer A75, G75, G65 and G60 models | Actuation, rapid trigger, SOCD (last input wins) | Not yet (simulated only) |
| Magnetic keyboards from Wallhack, Wooting, SteelSeries (Apex Pro), MCHOSE, AULA, Akko, MonsGeek, Attack Shark, ATK, Redragon and more: [full list](docs/KEYBOARDS.md) | Actuation, rapid trigger, SOCD, dead zones, lighting, polling rate, and keys on some, depending on model | Not yet (simulated only) |
| Attack Shark X3 | DPI, polling rate, lift-off, sensor options | Not yet |
| ATK and VXE mice, confirmed models: MAD R+, A9 Ultimate, A9 Ultra Max 2.0, A9 Plus 3.0, VXE R1 Pro, R1 NK, R1 SE+ HyperCore | DPI, polling rate (up to 8000 Hz, depending on the receiver), lift-off, Motion Sync, Ripple, Angle Snap | Not yet (simulated only) |
| Other ATK and VXE mice with the older protocol: the A9, F1, X1, Z1, U2 and Y9 families, VXE R1, V3, X3 and more | Same, after you press "Allow Changes" | Not yet (simulated only) |
| 64 ATK and VXE variants with the newer protocol | View current values only (change them on the official site) | Not yet (simulated only) |
| 124 Razer mice, counted by connection id: Viper V2 Pro, V3 Pro, V3 HyperSpeed, DeathAdder V2, V3, V3 Pro, V4 Pro, Basilisk V3, Viper V4 Pro, Basilisk V4 Pro, Naga V2 Pro, Cobra Pro, Viper, Viper Mini, Cobra and more | DPI, polling rate (up to 8000 Hz where supported) | Not yet (simulated only) |
| LAMZU Atlantis family, Scyrox V8, V6 and V8S, VGN Dragonfly F2 Master+, Ninjutso Sora 4K, Attack Shark V8, EWEADN Z7, Hator Quasar 3 Ultra 8K, ARDOR GAMING Ulta | DPI, polling rate, lift-off (not on Attack Shark V8 and EWEADN Z7), Motion Sync, Ripple, Angle Snap | Not yet (simulated only) |
| Mice from about 50 more brands, including SteelSeries, Pulsar, G-Wolves, Endgame Gear, Glorious, HyperX, Corsair, ASUS ROG and Keychron: [full list](docs/MICE.md) | DPI, polling rate and more, depending on model | DPI change and saving on Beast X and Fenrir only (reported by a user); the rest not yet |

Products Hayen cannot change, such as Razer keyboards, Venom 60 HE, Glorious GMMK 3 HE and DURGOD K100, are recognised and get a button to their official settings page.

### Good to know

- **Themes (0.36):** Settings → Theme has ten dark and three light themes. One is remembered for dark mode and one for light mode, so with the mode set to System they follow Windows. In the pictures, the mouse wheel and side buttons and the Esc and Enter keys take the theme colour; the real devices and their lighting are not changed.
- **Device pictures (0.36):** a keyboard is drawn with the layout read from it, or with a usual one guessed from its name. A mouse is drawn solid, honeycomb, open-frame (WLmouse), fingertip or ergonomic, going by its model name. These are drawings to tell devices apart, not product photos, and a model whose build is not known gets the usual shape.
- **Connecting and disconnecting (0.38):** on My Devices, a device you plug in is drawn as a line and then filled with colour, and unplugging runs the same way back. When a wireless mouse does not answer, its picture turns faint, and it brightens again when the mouse wakes. Hayen cannot tell asleep from off or out of reach, and may take about 20 seconds to notice.
- **Running in the background (0.28):** with "Keep Running in Background" on under Settings → General, closing the window leaves an icon at the right of the taskbar. Click it to open the window, right-click to quit. For a mouse that reports its battery, the icon shows the level. Without a window, devices are only checked every 30 seconds.
- **Start with Windows (0.28):** Hayen starts as an icon, without a window, when you sign in. This adds one Hayen entry to the current user's Windows startup list, and turning it off removes it. Both are off at first. Turn this off before you delete `Hayen.exe`.
- **Advanced settings (0.27):** "Advanced" on the mouse page has sensor mode, slam click filter, debounce, sleep time, sensor angle and more. Only what the mouse reports is shown; reading has been checked on a real Ninjutso Ten Air only. [By model](docs/MICE.md#고급-설정--advanced-settings)
- **Click actuation** appears only on mice where it can be set, such as Logitech Superstrike, Finalmouse Starlight X, RAWM Leviathan V4 GT and G-Wolves HTS Plus Pro and some Keychron HE mice. Simulated only.
- **Moving explanations:** point at a setting such as lift-off or slam click and a short drawing on the left shows what it does.
- **Battery level:** wireless mice show it on their card and on the mouse page, refreshed about every 20 seconds, and turns green while charging if the model reports it. Only the Ninjutso Ten Air has been checked on real hardware. Models that report a voltage or steps of 5 to 10 % may differ a little from the official software. Nothing is shown where the reading is not well understood. [Models](docs/MICE.md#배터리--battery)
- **Logitech:** changes are temporary and never written to the onboard profiles. Reconnect the mouse to return to them. G HUB is not needed, and may change values back while it runs.
- **Attack Shark X3:** this mouse cannot report its settings. The first Apply replaces all DPI stages, colours and sensor options and cannot be undone automatically. Do not use it on other models that share the receiver.
- **ATK and VXE mice** are supported from the notes of the public project [atk-control](https://github.com/NasirA1991/atk-control). "Confirmed" means confirmed by that project's users; Hayen itself has not been checked on a real one. The model comes from the number the mouse reports, so a mouse with the same name but another sensor may show as experimental. For most models that ask for "Allow Changes" just the name and sensor are known, so compare the values shown first. Hayen never writes to view-only models; the button on the first screen opens ATK HUB for them. While saving, the mouse may switch to another profile and back. Close ATK HUB first.
- **Razer mice:** quit Razer Synapse completely first. The wired Viper, Viper Mini and Cobra, added in 0.41, have DPI and polling rate (simulated only; press "Allow Changes" first). Viper V4 Pro and Basilisk V4 Pro, added in 0.39, were tested on simulated devices only, so press "Allow Changes" first; only the DPI stage in use is changed. Since 0.40 lift-off, sensor angle, dynamic sensitivity, the low battery level and the receiver lights (Viper V4 Pro) can be set too. Buttons and Motion Sync are not supported.
- **Brands added in 0.21** are based on published protocol notes. A user confirmed changing and keeping DPI on a real WLMouse Beast X and G-Wolves Fenrir; the rest are simulated only. Back up your settings with the official software first, then close it.
- **SteelSeries mice** cannot report their settings, so the app cannot tell whether a change took effect. On many models Apply reduces the stored DPI stages to one, which cannot be undone automatically.
- **Corsair mice** return to their old DPI when switched off.
- **Mice that ask you to "Allow Changes"** are models whose changes no public project has confirmed. Check that the name, DPI and polling rate on screen match first.
- **New VIA keyboards** are view only until you confirm that the layout on screen matches yours.
- **Magnetic keyboards** are supported from published protocol notes and have not been checked on real hardware. Back up your settings with the official software first. Most DrunkDeer models cannot report their settings, so the first Apply replaces the values of every key.
- **Magnetic keyboards added in 0.22** have not been checked on real hardware with Hayen. Only models whose changes another public project confirmed can be changed right away; the rest ask you to "Allow Changes". If the app says a change is not confirmed to survive unplugging, please unplug the keyboard and check. Since 0.25 [some of them](docs/KEYBOARDS.md) can remap keys too; for the rest use the official page button.
- **Wallhack K-001A** is recognised only if it uses the K-001's USB number, and is then shown as K-001.
- **AULA HERO:** the sources disagree about the distance unit, so the mm values shown may be wrong. Try small changes first.
- **SOCD:** some games ban SOCD and similar features. Check the rules first.
- **Polling rate** appears at the top left of the keyboard page only if the keyboard supports it.

### Privacy

- No ads, analytics or log uploads.
- The app contacts `usevia.app` only when an unknown VIA keyboard is connected, to get the layout for its product ID. For Keychron keyboards missing from VIA's list it asks `launcher.keychron.com`. Turn this off with "Look Up Keyboards Online" under Settings → Devices.
- The app contacts GitHub only when you press "Check for Updates", and downloads the new version only if you agree.
- Settings and profiles stay in `%LOCALAPPDATA%\Hayen`. To remove the app, delete the exe and that folder.

### Build

Uses the compiler that ships with Windows; nothing to install.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

`-Test` uses simulated devices. Real devices are only listed, never sent commands. Run the exe with `--demo` to look around without any device.

### Problems

Open an [issue](../../issues) with the device name and the text from Settings → About → Diagnostics → Copy Diagnostics.

### License

[MIT](LICENSE). Projects that documented the protocols are listed in [THIRD-PARTY.txt](THIRD-PARTY.txt).
