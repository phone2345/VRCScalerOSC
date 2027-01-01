# VRCScalerOSC

![VRC Scaler OSC](Docs/image/appView.png)

## Introduction

VRC Scaler OSC is a utility application for changing avatar height in VRChat by sending OSC packets to VRChat, allowing avatars to function without installing any plugins (gimmicks). In theory, it can modify the height of all avatars.

### Key Features

* Modify avatar height within allowed ranges with options for immediate change or smooth transitions. Height values can be input in meters, multiples, percentage increases/decreases, and feet/inches will automatically convert to meters.
* Support gesture-based height adjustment, including the classic "scale the world" mode with options to select different gesture combinations or disable.
* Optionally use the actual controller button states reported by [GripTriggerOSC](https://github.com/phone2345/GripTriggerOSC/releases/latest) (a separate SteamVR application) for gesture scaling. See section 2.5 of the documentation.
* Available in Chinese, English, Japanese, and Korean interfaces, with versions for Windows 64-bit, Linux 64-bit, and standalone headsets (PICO, Quest).
* Allows control through specific avatar parameters, enabling potential development of avatar menu control plugins.
* Compatible with avatars using the [Jackal Scaling System](https://spacejackal.gumroad.com/l/JackalScaler) by Space Jackal (sold separately). See section 2.10 of the documentation.

## Documentation

Available in multiple languages:

- [English (English)](Docs/en-US/README.md)
- [簡體中文 (Simplified Chinese)](Docs/zh-CN/README.md)
- [繁體中文 (Traditional Chinese)](Docs/zh-TW/README.md)
- [日本語 (Japanese)](Docs/ja-JP/README.md)
- [한국어 (Korean)](Docs/ko-KR/README.md)

## Download

[Latest Release](https://github.com/phone2345/VRCScalerOSC/releases/latest)

### Windows Installer
* **Windows Desktop Installer**: `VRCScalerOSC-windows-desktop-x64.msi` (Includes installation setup wizard and desktop shortcut with EULA)

### Application Packages (Including Dependencies)
* **Windows Desktop App**: `VRCScalerOSC-windows-desktop-x64.zip`
* **Windows Console App**: `VRCScalerOSC-windows-console-x64.zip`
* **Linux Desktop App**: `VRCScalerOSC-linux-desktop-x64.tar.gz` (Includes install script)
* **Linux Console App**: `VRCScalerOSC-linux-console-x64.tar.gz`

### Standalone VR Headsets (PICO, Quest)
* **Android App**: `VRCScalerOSC-android-arm64.apk` (Installed with adb or a file manager)
  * Signing certificate SHA-256: `0ea9b4412a33dbf09f52c440ed289780640fe127986707c8837662832f4bf2d3`
  * Installation and usage: [English](Docs/en-US/README_Android.md) | [簡體中文](Docs/zh-CN/README_Android.md) | [繁體中文](Docs/zh-TW/README_Android.md) | [日本語](Docs/ja-JP/README_Android.md) | [한국어](Docs/ko-KR/README_Android.md)

### Single Standalone Executables
* **Windows Desktop Executable**: `VRCScalerOSC-windows-desktop-x64.exe`
* **Windows Console Executable**: `VRCScalerOSC-windows-console-x64.exe`
* **Linux Desktop Executable**: `VRCScalerOSC-linux-desktop-x64`
* **Linux Console Executable**: `VRCScalerOSC-linux-console-x64`


## License

This project is licensed under the MIT License. See `LICENSE` for details.

This is an unofficial tool. It is not affiliated with, sponsored by or endorsed by VRChat Inc. VRChat is a trademark of VRChat Inc.
