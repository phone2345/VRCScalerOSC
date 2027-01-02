# VRCScalerOSC_Android (PICO 4 스탠드얼론 버전)

헤드셋에서 직접 백그라운드로 실행되는 버전입니다. 상태 표시와 기본 설정을 위한 작은 창만 있습니다. 스케일링과 메뉴 파라미터는 공통 `VRCScalerOSC` 핵심 프로젝트를 사용하며,
플레이어가 VRChat에서 아바타 메뉴 파라미터(`/avatar/parameters/VRCScaleOSC/...` 또는 RSSAdj v2)로 조작합니다.

PICO 4(Android 10) 실제 기기에서 메뉴 스케일링과 제스처 확대 축소를 테스트했습니다.

## 설치

[Releases](https://github.com/phone2345/VRCScalerOSC/releases/latest)에서 `VRCScalerOSC-android-arm64.apk`를 다운로드합니다.
헤드셋에서 개발자 모드와 USB 디버깅을 켠 다음 USB로 컴퓨터에 연결합니다:

```sh
adb install -r VRCScalerOSC-android-arm64.apk
```

### APK 출처 확인

Releases의 APK는 모두 같은 키로 서명됩니다. 인증서의 SHA-256 지문은 다음과 같습니다:

```text
0ea9b4412a33dbf09f52c440ed289780640fe127986707c8837662832f4bf2d3
```

Android SDK build-tools의 `apksigner`로 확인할 수 있습니다. `certificate SHA-256 digest`가 위와 같아야 하며, 다르면 이 프로젝트에서 배포한 것이 아닙니다:

```sh
apksigner verify --print-certs VRCScalerOSC-android-arm64.apk
```

## 사용 방법

1. VRChat의 액션 메뉴에서 OSC를 켭니다(한 번만 설정하면 됩니다).
2. **VRC Scaler OSC를 먼저 실행하고** 작은 창에서 "백그라운드에서 실행"을 누릅니다. 헤드셋을 다시 시작한 후에는 한 번 더 실행해야 합니다.
3. 그런 다음 VRChat을 실행합니다. 아바타를 불러온 후 약 2초가 지나면 메뉴로 스케일링할 수 있습니다.

PICO 4에서는 VRChat을 종료해야 다른 앱을 실행할 수 있습니다. 먼저 VRC Scaler OSC 설정을 마친 다음 VRChat을 실행하세요.

VRChat은 아바타를 불러오거나 신장이 바뀔 때만 현재 신장을 보냅니다. VRChat을 먼저 실행했다면 아바타를 한 번 변경하거나,
VRChat에 내장된 신장 설정으로 신장을 한 번 변경해야 메뉴 명령이 작동합니다.

### 제스처 확대 축소

VRChat은 OSCQuery로 등록된 프로그램에만 컨트롤러 위치를 보냅니다. 이 앱은 자동으로 등록되며 Wi-Fi가 다시 연결된 후에도 다시 알리지만, 다음 설정도 필요합니다:

1. VRChat 설정에서 [OSC를 통한 머리와 손목 트래킹 데이터 전송]을 켭니다.
2. 메뉴 파라미터 `/Gesture/Mode`(1~9) 또는 마이크 버튼 두 번 누르기로 제스처를 선택합니다.
   - Android 버전은 VRChat 제스처로만 버튼을 판단하며 GripTriggerOSC를 지원하지 않습니다. ThumbsUp은 그립만 누른 것으로 처리되므로 트리거와 그립을 함께 쓰려면 Fist 제스처를 사용하세요.

위치를 받으면 작은 창에 "컨트롤러 위치 수신 중"이 표시됩니다.

작은 창에 "VRChat에서 데이터가 오지 않습니다"가 표시되면 VRChat을 완전히 종료한 후 다시 실행하세요. VRChat 실행 중에 OSC 프로그램이 강제 종료되거나 업데이트되면 VRChat이 다시 시작될 때까지 OSC 전송을 멈출 수 있습니다.

### 작은 창

앱 아이콘을 선택하면 열립니다. 이미 실행 중이면 중복 실행되지 않으며, 지난번 시작에 실패했다면 다시 시도합니다.

- VRChat 연결 여부, IP, 송신 port 및 수신 port를 표시합니다. 연결되지 않았거나 컨트롤러 위치를 받지 못하면 VRChat에서 켜야 할 설정을 안내합니다.
- **VRChat 종료 시 자동으로 종료**: 기본적으로 켜져 있으며 마지막 선택을 기억합니다. VRChat이 종료되고 약 5~10초 후 앱이 자동으로 종료됩니다.
- **연결 및 자동 종료 시 알림음 재생**: 기본적으로 켜져 있으며 마찬가지로 선택을 기억합니다. VRChat에 연결되면 올라가는 두 음이, 자동으로 종료되면 내려가는 두 음이 재생됩니다.
- **신장 하한, 신장 상한**: 스케일링할 때 신장이 이 범위를 벗어나지 않습니다. 하한은 0.01~1m, 상한은 1~10000m로 입력할 수 있습니다. "적용"을 누르면 바로 적용되고 설정 파일에 저장됩니다. 아바타 메뉴에서 상한이나 하한을 바꾸면 입력란도 바뀌지만 저장되지는 않습니다.
- **기본 신장으로 복원**: 아바타를 업로드했을 때의 신장으로 바로 돌아갑니다. 신장 상한과 하한은 그대로 적용됩니다. 아바타를 불러온 후 사용할 수 있습니다. PICO 4에서는 VRChat 실행 중에 창을 열 수 없으므로 메뉴 파라미터 `/BackAvatarDefaultHeight`를 사용하세요.
- **종료**: 즉시 종료합니다.
- **백그라운드에서 실행**: 창만 닫고 앱은 계속 실행됩니다.

자동 종료는 OSCQuery로 VRChat을 찾은 경우에만 작동합니다. 찾지 못했다면 직접 종료하세요.

## 개인정보

이 앱은 사용자의 데이터를 수집하지 않습니다. 자세한 내용은 개인정보 처리방침([English](../en-US/PRIVACY.md) | [繁體中文](../zh-TW/PRIVACY.md))을 참조하세요.

## 언어

작은 창은 헤드셋의 시스템 언어에 따라 자동으로 바뀌며, 해당하는 언어 파일이 없으면 영어를 사용합니다. PICO와 Quest가 지원하는 언어를 포함합니다:
영어, 중국어 번체, 중국어 간체, 일본어, 한국어, 독일어, 프랑스어, 스페인어, 이탈리아어, 포르투갈어(브라질, 포르투갈), 러시아어, 폴란드어,
네덜란드어, 스웨덴어, 덴마크어, 노르웨이어, 핀란드어, 체코어, 루마니아어, 그리스어, 튀르키예어, 태국어, 말레이어.

언어를 수정하거나 추가하려면 `Resources/values-<언어 코드>/strings.xml`을 편집하세요. 빠진 텍스트에는 `Resources/values/strings.xml`의 영어가 사용됩니다.

## 설정 파일

처음 실행하면 설정 파일이 생성되며 형식은 컴퓨터 버전과 같습니다. 수정한 후에는 앱을 종료하고 다시 실행하세요:

`Android/data/com.phone2345.vrcscalerosc/files/VRCScalerOSC.Setting.txt`

설정 파일의 숫자는 운영 체제의 언어나 지역과 관계없이 항상 마침표(`.`)를 소수점으로 사용합니다(예: `0.01`). 쉼표(`,`)는 사용하지 마세요.

수신 port의 기본값은 0입니다. 다른 OSC 프로그램과의 충돌을 피하기 위해 시작할 때마다 9010~9100에서 사용하지 않는 port를 무작위로 선택하고,
OSCQuery로 VRChat에 알립니다. 따라서 `UsingOSCQuery`를 끄지 마세요.
VRChat이 계속 연결되지 않으면 `OSC_ReceivePort`를 9001(VRChat의 기본 전송 위치)로 변경하세요. 그러면 OSCQuery 없이도 메뉴 스케일링을 사용할 수 있습니다.

## 실행 상태 확인

```sh
adb logcat -s VRCScalerOSC
```

## 빌드

.NET 10 SDK와 Android 워크로드(`dotnet workload install android`)가 필요합니다:

```sh
dotnet build VRCScalerOSC_Android/VRCScalerOSC_Android.csproj -c Release
```

직접 빌드하면 해당 컴퓨터의 디버그 키로 서명되므로 배포용 키가 필요하지 않습니다. 서로 다른 키로 서명된 버전은 덮어써서 설치할 수 없으므로 이전 버전을 먼저 제거해야 합니다.

## 배포

`v*.*.*` 태그를 푸시하면 GitHub Actions가 APK를 빌드하고 서명하여 Releases 초안에 추가합니다. 확인한 뒤 직접 게시합니다. 태그는 프로젝트 파일의
`ApplicationDisplayVersion`과 같아야 하며, 헤드셋이 업데이트로 인식하도록 배포할 때마다 `ApplicationVersion`도 올려야 합니다.

서명에는 repository secrets(Settings → Secrets and variables → Actions)를 사용하며, 설정되어 있지 않으면 배포가 중지됩니다:

| Secret | 내용 |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | 키 파일(PKCS12, alias는 `vrcscalerosc`)의 Base64 텍스트 |
| `ANDROID_KEYSTORE_PASSWORD` | 키 파일의 비밀번호 |

서명 후 인증서 지문을 비교하며, `release.yml`의 `CERTIFICATE_SHA256`과 다르면 배포가 중지됩니다.

포크에서 직접 배포하려면 자신의 키를 사용하고 `ApplicationId`와 `CERTIFICATE_SHA256`을 변경하세요. 키 파일과 비밀번호를 Git에 커밋하지 마세요.
