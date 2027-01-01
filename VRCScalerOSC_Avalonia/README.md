# VRCScalerOSC_Avalonia（Linux 桌面版）

以 [Avalonia](https://avaloniaui.net/) 製作的 Linux 視窗版，畫面配置與操作比照 `VRCScalerOSC_Windows`，
縮放、OSC 與多國語言直接使用共用的 `VRCScalerOSC` 核心專案。

## 執行

```sh
tar -xzf VRCScalerOSC-linux-desktop-x64.tar.gz
cd VRCScalerOSC-linux-desktop-x64
./VRCScalerOSC_Avalonia        # 直接執行
./install.sh                   # 或安裝到應用程式選單（不需 root，--uninstall 移除）
```

* 需要 x86_64、glibc 的桌面環境（X11，或有 XWayland 的 Wayland），不需另外安裝 .NET。
* 若中日韓文字顯示為方框，請安裝 CJK 字型，例如 Ubuntu/Debian：`sudo apt install fonts-noto-cjk`。
* 若無法啟動，請確認有 `libx11-6 libice6 libsm6 libfontconfig1`（一般桌面環境皆已內建）。

## 使用者設定檔

啟動時依序尋找 `VRCScalerOSC.Setting.txt`，格式與 Windows 版相同：

1. 目前工作目錄
2. 執行檔所在目錄
3. `~/.config/VRCScalerOSC/`

設定檔中的數值不論作業系統的語言或地區，一律以句號（`.`）作為小數點，例如 `0.01`。請勿使用逗號（`,`）。

## 編譯

```sh
dotnet publish VRCScalerOSC_Avalonia/VRCScalerOSC_Avalonia.csproj -c Release -r linux-x64 -o publish/linux-desktop
```
