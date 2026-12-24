# Hayen

키보드와 마우스를 한곳에서 설정하는 Windows 앱입니다. 설치 없이 exe 하나로 실행됩니다. 한국어, English, 日本語, 简体中文, Español, Deutsch, Français, Português를 지원합니다.

[English](README.en.md)

![홈 화면](docs/home.png)

![래피드 트리거](docs/rapid.png)

![조명](docs/lighting.png)

> **비공식 프로그램입니다.** CIDOO, Ninjutso, Logitech, Attack Shark, ATK, VXE, Razer, LAMZU, SteelSeries, Pulsar, Wooting, Wallhack, Akko, AULA, MCHOSE, VIA 등 어떤 회사와도 관련이 없으며, 제품 이름은 호환 기기를 설명하기 위해서만 사용합니다.
>
> **베타 버전입니다.** 기기 설정을 바꾸는 프로그램이니, 중요한 설정은 공식 프로그램에서 먼저 백업하세요.

## 다운로드

[Releases](../../releases)에서 `Hayen.exe`를 받아 실행하세요. Windows 10과 11에서 동작하도록 만들었습니다(테스트는 Windows 11에서만 했습니다).

새 버전은 받은 `Hayen.exe`를 쓰던 파일 위에 덮어쓰면 됩니다. 설정에 "업데이트 확인" 버튼이 있으면 새 버전이 나왔는지 앱에서 확인할 수 있습니다. 설정과 프로필은 그대로 남습니다.

서명하지 않은 프로그램이라 Windows가 "PC를 보호했습니다"라고 경고할 수 있습니다. 걱정되면 소스를 확인하고 [직접 빌드](#직접-빌드)해서 쓸 수 있습니다.

## 지원 기기

| 기기 | 할 수 있는 것 | 실물 확인 |
|---|---|---|
| CIDOO QK61 V2 | 키 변경, 조명, 키맵 저장·복원 | 읽기(조명 포함), 키 변경, 되돌리기, 백라이트 밝기 변경 |
| CIDOO QK61 (구형) | 키 변경, 조명, 키맵 저장·복원 | 아직 |
| Ninjutso Ten Air | DPI, 폴링레이트, LOD, Motion Sync, HyperClick | 읽기, 배터리, 설정 변경 (사용자 확인) |
| Logitech G304 | DPI, 폴링레이트 | 읽기, DPI 변경 |
| 그 외 HID++ 2.0 Logitech 마우스 | DPI, 폴링레이트, LOD (모델에 따라 다름) | 아직 |
| VIA 공식 목록의 키보드 | 키 변경, 조명, 키맵 저장·복원 | 아직 |
| 제조사의 VIA용 JSON이 있는 키보드 | 키 변경, 조명, 키맵 저장·복원 | 아직 |
| MAD 60 V2 등 FGG HUB 방식 마그네틱 키보드 | 키 변경, 입력 지점, 래피드 트리거, 데드존, SOCD, 조명, 폴링레이트 | 아직 (가상 장치로만 테스트) |
| Keychron HE (펌웨어가 지원하는 모델) | 키 변경, 입력 지점, 래피드 트리거, SOCD, 조명, 폴링레이트 | 아직 (가상 장치로만 테스트) |
| DrunkDeer A75·G75·G65·G60 계열 일부 | 입력 지점, 래피드 트리거, SOCD(마지막 입력 우선) | 아직 (가상 장치로만 테스트) |
| Wallhack, Wooting, SteelSeries Apex Pro, MCHOSE, AULA, Akko, MonsGeek, Attack Shark, ATK, Redragon 등의 마그네틱 키보드: [전체 목록](docs/KEYBOARDS.md) | 입력 지점, 래피드 트리거, SOCD, 데드존, 조명, 폴링레이트 (모델에 따라 다름) | 아직 (가상 장치로만 테스트) |
| Attack Shark X3 | DPI, 폴링레이트, LOD, 센서 옵션 | 아직 |
| ATK·VXE 마우스 (확인된 모델): MAD R+, A9 Ultimate, A9 Ultra Max 2.0, A9 Plus 3.0, VXE R1 Pro, R1 NK, R1 SE+ HyperCore | DPI, 폴링레이트(수신기에 따라 최대 8000 Hz), LOD, Motion Sync, Ripple, Angle Snap | 아직 (가상 장치로만 테스트) |
| 그 밖의 구형 통신 방식 ATK·VXE 마우스: A9, F1, X1, Z1, U2, Y9 계열, VXE R1, V3, X3 등 | 위와 같음 ("변경 허용"을 누른 뒤) | 아직 (가상 장치로만 테스트) |
| 신형 통신 방식의 ATK·VXE 마우스 64종 | 현재 값 보기만 (변경은 공식 사이트) | 아직 (가상 장치로만 테스트) |
| Razer 마우스 117종 (연결 방식별 번호 기준): Viper V2 Pro, V3 Pro, V3 HyperSpeed, DeathAdder V2, V3, V3 Pro, V4 Pro, Basilisk V3, Naga V2 Pro, Cobra Pro 등 | DPI, 폴링레이트(지원 모델은 최대 8000 Hz) | 아직 (가상 장치로만 테스트) |
| LAMZU Atlantis 계열, Scyrox V8·V6·V8S, VGN Dragonfly F2 Master+ | DPI, 폴링레이트, LOD, Motion Sync, Ripple, Angle Snap | 아직 (가상 장치로만 테스트) |
| SteelSeries, Pulsar, G-Wolves, Endgame Gear, Glorious, HyperX, Corsair, ASUS ROG, Keychron 마우스 등 50여 개 브랜드: [전체 목록](docs/MICE.md) | DPI, 폴링레이트 등 (모델에 따라 다름) | Beast X, Fenrir만 DPI 변경과 저장 (사용자 확인), 나머지는 아직 |

설정을 바꿀 수 없는 제품(Razer 키보드, Venom 60 HE, Glorious GMMK 3 HE, DURGOD K100 등)은 인식만 하고 "공식 설정 열기" 버튼을 보여 줍니다.

## 알아두세요

- **배터리 잔량:** 무선 마우스의 잔량이 내 장비 카드와 마우스 화면에 나오고 1분마다 갱신됩니다. 실물로 확인한 것은 Ninjutso Ten Air뿐입니다. 전압이나 5~10% 단위로만 알려 주는 모델은 공식 프로그램과 숫자가 조금 다를 수 있습니다. 읽는 방법이 확실하지 않으면 표시하지 않습니다. [모델 목록](docs/MICE.md#배터리--battery)
- **Logitech:** 내장 프로필은 바꾸지 않고 임시로만 적용합니다. 마우스를 다시 연결하면 원래 설정으로 돌아갑니다. G HUB는 필요 없으며, 켜져 있으면 값을 다시 바꿀 수 있습니다.
- **Attack Shark X3:** 현재 설정을 읽을 수 없는 마우스입니다. 처음 적용하면 DPI 단계, 색상, 센서 옵션이 모두 바뀌고 자동으로 복구할 수 없습니다. 같은 수신기를 쓰는 다른 모델에는 적용하지 마세요.
- **ATK·VXE 마우스:** 공개 프로젝트 [atk-control](https://github.com/NasirA1991/atk-control)의 통신 자료로 만들었습니다. "확인된 모델"은 그 프로젝트의 사용자들이 확인했다는 뜻이고, Hayen으로는 실물에서 아직 확인하지 못했습니다. 모델은 마우스가 직접 알려 주는 번호로 구분하므로, 같은 이름이라도 센서가 다르면 실험 단계로 나올 수 있습니다. "변경 허용"이 나오는 모델 대부분은 이름과 센서 정보만 알려져 있어 표시된 값이 실제와 다를 수 있으니 먼저 비교해 보세요. 보기 전용 모델에는 값을 쓰지 않으며, 첫 화면의 버튼으로 ATK HUB를 열 수 있습니다. 적용할 때 저장을 위해 다른 프로필로 잠깐 바뀌었다가 돌아올 수 있습니다. ATK HUB는 먼저 닫아 주세요.
- **Razer 마우스:** Razer Synapse를 완전히 종료하고 사용하세요. Viper Mini, Viper V4 Pro, Cobra, Basilisk V4 Pro는 방식이 달라 아직 지원하지 않습니다.
- **0.21에서 추가한 브랜드:** 공개된 통신 자료로 만들었습니다. WLMouse Beast X와 G-Wolves Fenrir는 사용자가 실제 마우스에서 DPI 변경과 저장을 확인했고, 나머지는 아직 가상 장치로만 테스트했습니다. 쓰기 전에 공식 프로그램에서 설정을 백업하고, 공식 프로그램은 닫아 주세요.
- **SteelSeries 마우스:** 현재 값을 읽을 수 없어서 적용됐는지 앱이 확인할 수 없습니다. 많은 모델은 적용하면 저장된 DPI 단계가 1개로 바뀌고 자동으로 복구할 수 없습니다.
- **Corsair 마우스:** 바꾼 DPI는 마우스 전원을 끄면 원래 값으로 돌아갑니다.
- **"변경 허용"이 나오는 마우스:** 다른 공개 프로젝트에서도 변경이 확인되지 않은 모델입니다. 화면의 이름, DPI, 폴링레이트가 실제와 같은지 확인한 뒤 허용하세요.
- **새 VIA 키보드:** 화면의 배열이 실제와 같은지 확인하고 "변경 허용"을 누르기 전까지는 보기 전용입니다.
- **마그네틱 키보드:** 공개된 통신 자료로 만들었고 실물로는 아직 확인하지 못했습니다. 쓰기 전에 공식 프로그램에서 설정을 백업하세요. DrunkDeer는 대부분 현재 값을 읽을 수 없어서, 처음 적용하면 모든 키의 값이 화면의 값으로 바뀝니다.
- **0.22에서 추가한 마그네틱 키보드:** Hayen으로는 실물에서 확인하지 못했습니다. 다른 공개 프로젝트가 실물에서 변경을 확인한 모델만 바로 바꿀 수 있고, 나머지는 "변경 허용"을 눌러야 합니다. 적용 뒤 "전원을 뺀 뒤에도 남는지는 확인되지 않았습니다"라고 나오면 키보드를 뽑았다 꽂아서 직접 확인해 주세요. 키 변경은 지원하지 않으니 "공식 설정 열기" 버튼을 이용하세요.
- **Wallhack K-001A:** K-001과 같은 USB 번호를 쓸 때만 인식됩니다. 이름은 K-001로 나옵니다.
- **AULA HERO:** 참고한 자료마다 거리 단위가 달라서 화면의 mm 값이 실제와 다를 수 있습니다. 작은 변경부터 시험해 보세요.
- **SOCD:** 일부 게임은 SOCD나 비슷한 기능을 금지합니다. 게임 규정을 먼저 확인하세요.
- **폴링레이트:** 키보드가 지원할 때만 키보드 화면 왼쪽 위에 나타납니다.

## 개인 정보

- 광고, 분석, 로그 전송이 없습니다.
- 처음 보는 VIA 키보드를 연결했을 때만 `usevia.app`에 접속해 제품 ID에 맞는 배열을 받습니다. VIA 목록에 없는 Keychron 키보드는 `launcher.keychron.com`에서 받습니다. 설정의 "키보드 정보 온라인 확인"에서 끌 수 있습니다.
- "업데이트 확인" 버튼을 누를 때만 GitHub에 접속해 새 버전을 확인합니다.
- 설정과 프로필은 `%LOCALAPPDATA%\Hayen`에만 저장됩니다. 지우려면 exe와 이 폴더를 삭제하세요.

## 직접 빌드

Windows에 기본으로 들어 있는 컴파일러를 쓰므로 따로 설치할 것이 없습니다.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

`-Test`는 가상 장치로 테스트합니다. 연결된 실제 기기는 목록만 읽고 명령은 보내지 않습니다. 기기 없이 화면만 보려면 exe를 `--demo`와 함께 실행하세요.

## 문제 신고

[Issues](../../issues)에 기기 이름과 앱의 "설정 → 연결 진단 → 진단 정보 복사" 내용을 남겨 주세요.

## 라이선스

[MIT](LICENSE). 참고한 프로젝트는 [THIRD-PARTY.txt](THIRD-PARTY.txt)에 있습니다.
