# VRCScalerOSC_Android (Standalone Version for PICO 4)

This version runs in the background directly on the headset. It only has a small window with the status and basic settings. Scaling and the menu parameters use the shared `VRCScalerOSC` core project,
and players control it in VRChat through avatar menu parameters (`/avatar/parameters/VRCScaleOSC/...`, or RSSAdj v2).

Menu scaling and gesture scaling have been tested on a real PICO 4 (Android 10).

## Installation

Download `VRCScalerOSC-android-arm64.apk` from [Releases](https://github.com/phone2345/VRCScalerOSC/releases/latest).
Enable developer mode and USB debugging on the headset, then connect it to the computer over USB:

```sh
adb install -r VRCScalerOSC-android-arm64.apk
```

### Checking the origin of the APK

Every APK in Releases is signed with the same key. The SHA-256 fingerprint of its certificate is:

```text
0ea9b4412a33dbf09f52c440ed289780640fe127986707c8837662832f4bf2d3
```

View it with `apksigner` from the Android SDK build-tools. The `certificate SHA-256 digest` must be the same as above; otherwise the APK was not released by this project:

```sh
apksigner verify --print-certs VRCScalerOSC-android-arm64.apk
```

## Usage

1. Enable OSC in VRChat's Action Menu (only needed once).
2. **Open VRC Scaler OSC first** and press "Run in background" in the small window. Open it again after the headset restarts.
3. Then open VRChat. The menu can be used for scaling about 2 seconds after your avatar has loaded.

PICO 4 requires VRChat to be closed before another app can be opened, so finish setting up VRC Scaler OSC before you open VRChat.

VRChat only sends the current height when an avatar loads or the height changes. If you opened VRChat first, change your avatar once,
or change your height once with VRChat's built-in height setting. The menu commands work after that.

### Gesture scaling

VRChat only sends the controller positions to programs registered through OSCQuery. This app registers itself automatically and announces itself again after Wi-Fi reconnects, but you also need to:

1. Enable [Allow Sending Head and Wrist VR Tracking OSC Data] in VRChat's settings.
2. Choose a gesture with the menu parameter `/Gesture/Mode` (1 to 9) or by double-tapping the microphone button.
   - The Android version detects buttons from VRChat gestures only and does not support GripTriggerOSC. ThumbsUp counts as the grip only; use the Fist gesture for trigger and grip together.

Once the positions arrive, the small window shows "receiving controller positions".

If the small window shows "VRChat sends no data", close VRChat completely and start it again. When an OSC program is forced to stop or updated while VRChat is running, VRChat may stop sending OSC until it is restarted.

### Small window

Open it by selecting the app icon. If the app is already running, it is not started twice; if the last start failed, it tries again.

- Shows whether VRChat is connected, the IP, the send port and the receive port. While it is not connected or receives no controller positions, it shows which VRChat setting to turn on.
- **Close automatically when VRChat is closed**: On by default, and your last choice is remembered. The app closes by itself about 5 to 10 seconds after VRChat ends.
- **Play a sound when connected and when closed automatically**: On by default, and also remembered. Two rising tones mean connected to VRChat, and two falling tones mean closed automatically.
- **Lower height limit, Upper height limit**: Scaling never goes beyond this range. The lower limit can be 0.01 to 1 m and the upper limit 1 to 10000 m. Press "Apply" to use them at once and save them in the settings file. When the avatar menu changes the limits, the fields follow, but the change is not saved.
- **Reset to default height**: Returns at once to the height your avatar was uploaded with, within the height limits. Available after your avatar has loaded. PICO 4 cannot open the window while VRChat is running, so use the menu parameter `/BackAvatarDefaultHeight` there.
- **Close**: Ends the app immediately.
- **Run in background**: Only closes the window. The app keeps running.

Automatic closing requires VRChat to be found through OSCQuery. If it was not found, close the app manually.

## Privacy

The app does not collect your data. See the [privacy policy](PRIVACY.md).

## Languages

The small window follows the system language of the headset and uses English when there is no matching language file. The languages supported by PICO and Quest are included:
English, Traditional Chinese, Simplified Chinese, Japanese, Korean, German, French, Spanish, Italian, Portuguese (Brazil, Portugal), Russian, Polish,
Dutch, Swedish, Danish, Norwegian, Finnish, Czech, Romanian, Greek, Turkish, Thai, and Malay.

To change or add a language, edit `Resources/values-<language code>/strings.xml`. Missing texts use the English ones in `Resources/values/strings.xml`.

## Settings file

A settings file is created on the first run. It has the same format as in the desktop versions. After changing it, stop the app and open it again:

`Android/data/com.phone2345.vrcscalerosc/files/VRCScalerOSC.Setting.txt`

Numbers in the settings file always use a period (`.`) as the decimal separator, for example `0.01`, regardless of the language or region of the operating system. Do not use a comma (`,`).

The receive port is 0 by default: on every start, an unused port between 9010 and 9100 is chosen at random to avoid conflicts with other OSC programs,
and VRChat is told about it through OSCQuery. Therefore, do not turn off `UsingOSCQuery`.
If VRChat never connects, set `OSC_ReceivePort` to 9001 (where VRChat sends by default). Menu scaling then works without OSCQuery.

## Viewing the running state

```sh
adb logcat -s VRCScalerOSC
```

## Building

The .NET 10 SDK and the Android workload (`dotnet workload install android`) are required:

```sh
dotnet build VRCScalerOSC_Android/VRCScalerOSC_Android.csproj -c Release
```

Your own builds are signed with the debug key of your computer and do not need the release key. Versions signed with different keys cannot be installed over each other; uninstall the old version first.

## Releasing

After a `v*.*.*` tag is pushed, GitHub Actions builds and signs the APK and adds it to a draft in Releases, which is then published by hand. The tag must match
`ApplicationDisplayVersion` in the project file. `ApplicationVersion` must also be raised for every release, otherwise the headset does not treat it as an update.

Signing uses repository secrets (Settings → Secrets and variables → Actions). The release stops if they are missing:

| Secret | Content |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | Base64 text of the key file (PKCS12, with the alias `vrcscalerosc`) |
| `ANDROID_KEYSTORE_PASSWORD` | Password of the key file |

The certificate fingerprint is checked after signing. The release stops if it differs from `CERTIFICATE_SHA256` in `release.yml`.

To release from a fork, use your own key and change `ApplicationId` and `CERTIFICATE_SHA256`. Never commit the key file or its password to Git.
