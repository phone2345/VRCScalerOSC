# VRCScalerOSC_Android（PICO 4 一体机版）

直接在头显上后台运行的版本，只有一个显示状态与基本设置的小窗口。缩放与菜单参数使用共用的 `VRCScalerOSC` 核心项目，
由玩家在 VRChat 中通过 avatar 菜单参数（`/avatar/parameters/VRCScaleOSC/...`，或 RSSAdj v2）操作。

已在 PICO 4（Android 10）实机上测试菜单缩放与手势缩放。

## 安装

从 [Releases](https://github.com/phone2345/VRCScalerOSC/releases/latest) 下载 `VRCScalerOSC-android-arm64.apk`。
头显开启开发者模式与 USB 调试后，以 USB 连接电脑：

```sh
adb install -r VRCScalerOSC-android-arm64.apk
```

### 确认 APK 来源

Releases 的 APK 都以同一把密钥签名，证书的 SHA-256 指纹为：

```text
0ea9b4412a33dbf09f52c440ed289780640fe127986707c8837662832f4bf2d3
```

用 Android SDK build-tools 的 `apksigner` 查看，`certificate SHA-256 digest` 应与上面相同；不同就不是由本项目发布的：

```sh
apksigner verify --print-certs VRCScalerOSC-android-arm64.apk
```

## 使用

1. 在 VRChat 的动作菜单中开启 OSC（只需设置一次）。
2. **先打开 VRC Scaler OSC**，在小窗口按“在后台运行”。头显重新启动后需要再打开一次。
3. 再打开 VRChat，加载角色约 2 秒后即可用菜单缩放。

PICO 4 必须先关闭 VRChat 才能打开其他程序，因此请先完成 VRC Scaler OSC 的设置，再打开 VRChat。

VRChat 只在加载角色或身高改变时发送当前身高。若先打开了 VRChat，请重新换一次角色，
或用 VRChat 内置的身高设置改变一次身高，菜单指令才会生效。

### 手势缩放

VRChat 只会把控制器坐标发送给通过 OSCQuery 登记的程序。本程序会自动登记，并在 Wi-Fi 重新连接后再次公布，但还需要：

1. 在 VRChat 设置中开启“通过OSC共享头显和手柄信息”。
2. 用菜单参数 `/Gesture/Mode`（1 ~ 9）或双击麦克风键选择手势。
   - Android 版只能以 VRChat 手势判断按键，不支持 GripTriggerOSC。ThumbsUp 手势只视为按下抓握键，要同时按下扳机键与抓握键请用 Fist 手势。

收到坐标后，小窗口会显示“已收到控制器坐标”。

若小窗口显示“收不到 VRChat 的数据”，请完全关闭 VRChat 后重新打开。OSC 程序在 VRChat 运行中被强制结束或更新后，VRChat 可能停止发送 OSC，直到重新启动。

### 小窗口

点程序图标就会打开，程序已在运行时也不会重复运行；若上次启动失败则会重试。

- 显示是否已与 VRChat 连接、IP、发送 port 与接收 port。还没连接，或没有收到控制器坐标时，会提示需要在 VRChat 开启的设置。
- **VRChat 关闭时自动关闭**：默认开启，会记住上次的选择。VRChat 结束约 5 ~ 10 秒后，程序会自行关闭。
- **连接与自动关闭时播放提示音**：默认开启，同样会记住。与 VRChat 建立连接时是两声上升的音，自动关闭时是两声下降的音。
- **身高下限、身高上限**：缩放时身高不会超出这个范围。下限可输入 0.01 ~ 1 米，上限可输入 1 ~ 10000 米，按“应用”后立即生效，并存入设置文件。从 avatar 菜单更改上下限时，输入框会跟着更新，但不会保存。
- **回到预设身高**：立即回到 avatar 上传时的身高，仍受身高上下限限制。加载角色后才能使用。PICO 4 在 VRChat 运行中无法打开小窗口，请改用菜单参数 `/BackAvatarDefaultHeight`。
- **关闭程序**：立即结束。
- **在后台运行**：只关闭窗口，程序继续运行。

自动关闭需要通过 OSCQuery 找到 VRChat；若没有找到，请手动关闭。

## 隐私

本程序不会收集您的数据，详见隐私政策（[English](../en-US/PRIVACY.md) | [繁體中文](../zh-TW/PRIVACY.md)）。

## 语言

小窗口依头显的系统语言自动切换，没有对应的语言文件时使用英文。包含 PICO 与 Quest 支持的语言：
英文、繁体中文、简体中文、日文、韩文、德文、法文、西班牙文、意大利文、葡萄牙文（巴西、葡萄牙）、俄文、波兰文、
荷兰文、瑞典文、丹麦文、挪威文、芬兰文、捷克文、罗马尼亚文、希腊文、土耳其文、泰文、马来文。

要修改或新增语言，请编辑 `Resources/values-<语言代码>/strings.xml`；缺少的文字会使用 `Resources/values/strings.xml` 的英文。

## 配置文件

第一次运行后会生成配置文件，格式与电脑版相同，修改后需停止并重新打开程序：

`Android/data/com.phone2345.vrcscalerosc/files/VRCScalerOSC.Setting.txt`

设定档中的数值不论操作系统的语言或地区，一律以句点（`.`）作为小数点，例如 `0.01`。请勿使用逗号（`,`）。

接收 port 默认为 0，每次启动会从 9010 ~ 9100 随机选一个未使用的 port，避免与其他 OSC 程序冲突，
再通过 OSCQuery 告知 VRChat。因此请不要关闭 `UsingOSCQuery`。
若 VRChat 一直没有连接，可把 `OSC_ReceivePort` 改为 9001（VRChat 默认的发送位置），菜单缩放便不需要 OSCQuery。

## 查看运行状态

```sh
adb logcat -s VRCScalerOSC
```

## 构建

需要 .NET 10 SDK 与 Android 工作负载（`dotnet workload install android`）：

```sh
dotnet build VRCScalerOSC_Android/VRCScalerOSC_Android.csproj -c Release
```

自行构建时会以本机的调试密钥签名，不需要发布用的密钥。用不同密钥签名的版本无法互相覆盖安装，需要先卸载旧版。

## 发布

推送 `v*.*.*` 标签后，GitHub Actions 会构建、签名 APK 并放到 Releases 的草稿，确认后再手动发布。标签必须与项目文件的
`ApplicationDisplayVersion` 相同，每次发布也要提高 `ApplicationVersion`，头显才会视为更新。

签名使用 repository secrets（Settings → Secrets and variables → Actions），缺少时会停止发布：

| Secret | 内容 |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | 密钥文件（PKCS12，alias 为 `vrcscalerosc`）的 Base64 文字 |
| `ANDROID_KEYSTORE_PASSWORD` | 密钥文件的密码 |

签名后会比对证书指纹，与 `release.yml` 的 `CERTIFICATE_SHA256` 不同时会停止发布。

Fork 后自行发布时，请使用自己的密钥，并更改 `ApplicationId` 与 `CERTIFICATE_SHA256`。密钥文件与密码不可提交到 Git。
