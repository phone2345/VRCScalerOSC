# VRCScalerOSC_Android（PICO 4 一體機版）

直接在頭盔上背景執行的版本，只有一個顯示狀態與基本設定的小視窗。縮放與選單參數使用共用的 `VRCScalerOSC` 核心專案，
由玩家在 VRChat 中透過 avatar 選單參數（`/avatar/parameters/VRCScaleOSC/...`，或 RSSAdj v2）操作。

已在 PICO 4（Android 10）實機上測試選單縮放與手勢縮放。

## 安裝

從 [Releases](https://github.com/phone2345/VRCScalerOSC/releases/latest) 下載 `VRCScalerOSC-android-arm64.apk`。
頭盔開啟開發者模式與 USB 偵錯後，以 USB 連接電腦：

```sh
adb install -r VRCScalerOSC-android-arm64.apk
```

### 確認 APK 來源

Releases 的 APK 都以同一把金鑰簽署，憑證的 SHA-256 指紋為：

```text
0ea9b4412a33dbf09f52c440ed289780640fe127986707c8837662832f4bf2d3
```

用 Android SDK build-tools 的 `apksigner` 查看，`certificate SHA-256 digest` 應與上面相同；不同就不是由本專案發佈的：

```sh
apksigner verify --print-certs VRCScalerOSC-android-arm64.apk
```

## 使用

1. 在 VRChat 的動作選單中開啟 OSC（只需設定一次）。
2. **先開啟 VRC Scaler OSC**，在小視窗按「在背景執行」。頭盔重新開機後需要再開啟一次。
3. 再開啟 VRChat，載入角色約 2 秒後即可用選單縮放。

PICO 4 必須先關閉 VRChat 才能開啟其他程式，因此請先完成 VRC Scaler OSC 的設定，再開啟 VRChat。

VRChat 只在載入角色或身高改變時送出目前身高。若先開了 VRChat，請重新換一次角色，
或用 VRChat 內建的身高設定改變一次身高，選單指令才會生效。

### 手勢縮放

VRChat 只會把控制器座標送給透過 OSCQuery 登記的程式。本程式會自動登記，並在 Wi-Fi 重新連線後再次公布，但還需要：

1. 在 VRChat 設定中開啟「允許透過OSC發送頭部與腕部的VR追蹤數據」。
2. 用選單參數 `/Gesture/Mode`（1 ~ 9）或雙擊麥克風鍵選擇手勢。
   - Android 版只能以 VRChat 手勢判斷按鍵，不支援 GripTriggerOSC。ThumbsUp 手勢只視為按下抓握鍵，要同時按下扳機鍵與抓握鍵請用 Fist 手勢。

收到座標後，小視窗會顯示「已收到控制器座標」。

若小視窗顯示「收不到 VRChat 的資料」，請完全關閉 VRChat 後重新開啟。OSC 程式在 VRChat 執行中被強制結束或更新後，VRChat 可能停止送出 OSC，直到重新啟動。

### 小視窗

點程式圖示就會開啟，程式已在執行時也不會重複執行；若上次啟動失敗則會重試。

- 顯示是否已與 VRChat 連線、IP、發送 port 與接收 port。還沒連線，或沒有收到控制器座標時，會提示需要在 VRChat 開啟的設定。
- **VRChat 關閉時自動關閉**：預設開啟，會記住上次的選擇。VRChat 結束約 5 ~ 10 秒後，程式會自行關閉。
- **連線與自動關閉時播放提示音**：預設開啟，同樣會記住。與 VRChat 建立連線時是兩聲上升的音，自動關閉時是兩聲下降的音。
- **身高下限、身高上限**：縮放時身高不會超出這個範圍。下限可輸入 0.01 ~ 1 公尺，上限可輸入 1 ~ 10000 公尺，按「套用」後立即生效，並存入設定檔。從 avatar 選單更改上下限時，欄位會跟著更新，但不會存檔。
- **回到預設身高**：立即回到 avatar 上傳時的身高，仍受身高上下限限制。載入角色後才能使用。PICO 4 在 VRChat 執行中無法開啟小視窗，請改用選單參數 `/BackAvatarDefaultHeight`。
- **關閉程式**：立即結束。
- **在背景執行**：只關閉視窗，程式繼續執行。

自動關閉需要透過 OSCQuery 找到 VRChat；若沒有找到，請手動關閉。

## 隱私權

本程式不會蒐集您的資料，詳見[隱私權政策](PRIVACY.md)。

## 語言

小視窗依頭盔的系統語言自動切換，沒有對應的語系檔時使用英文。包含 PICO 與 Quest 支援的語言：
英文、繁體中文、簡體中文、日文、韓文、德文、法文、西班牙文、義大利文、葡萄牙文（巴西、葡萄牙）、俄文、波蘭文、
荷蘭文、瑞典文、丹麥文、挪威文、芬蘭文、捷克文、羅馬尼亞文、希臘文、土耳其文、泰文、馬來文。

要修改或新增語言，請編輯 `Resources/values-<語言代碼>/strings.xml`；缺少的文字會使用 `Resources/values/strings.xml` 的英文。

## 設定檔

第一次執行後會產生設定檔，格式與電腦版相同，修改後需停止並重新開啟程式：

`Android/data/com.phone2345.vrcscalerosc/files/VRCScalerOSC.Setting.txt`

設定檔中的數值不論作業系統的語言或地區，一律以句號（`.`）作為小數點，例如 `0.01`。請勿使用逗號（`,`）。

接收 port 預設為 0，每次啟動會從 9010 ~ 9100 隨機選一個未使用的 port，避免與其他 OSC 程式衝突，
再透過 OSCQuery 告知 VRChat。因此請不要關閉 `UsingOSCQuery`。
若 VRChat 一直沒有連線，可把 `OSC_ReceivePort` 改為 9001（VRChat 預設的送出位置），選單縮放便不需要 OSCQuery。

## 查看執行狀態

```sh
adb logcat -s VRCScalerOSC
```

## 建置

需要 .NET 10 SDK 與 Android 工作負載（`dotnet workload install android`）：

```sh
dotnet build VRCScalerOSC_Android/VRCScalerOSC_Android.csproj -c Release
```

自行建置時會以本機的偵錯金鑰簽署，不需要發佈用的金鑰。用不同金鑰簽署的版本無法互相覆蓋安裝，需要先移除舊版。

## 發佈

推送 `v*.*.*` 標籤後，GitHub Actions 會建置、簽署 APK 並放到 Releases 的草稿，確認後再手動發佈。標籤必須與專案檔的
`ApplicationDisplayVersion` 相同，每次發佈也要提高 `ApplicationVersion`，頭盔才會視為更新。

簽署使用 repository secrets（Settings → Secrets and variables → Actions），缺少時會停止發佈：

| Secret | 內容 |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | 金鑰檔（PKCS12，alias 為 `vrcscalerosc`）的 Base64 文字 |
| `ANDROID_KEYSTORE_PASSWORD` | 金鑰檔的密碼 |

簽署後會比對憑證指紋，與 `release.yml` 的 `CERTIFICATE_SHA256` 不同時會停止發佈。

Fork 後自行發佈時，請使用自己的金鑰，並更改 `ApplicationId` 與 `CERTIFICATE_SHA256`。金鑰檔與密碼不可提交到 Git。