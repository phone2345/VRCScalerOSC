# VRCScalerOSC_Android（PICO 4 スタンドアロン版）

ヘッドセット上で直接バックグラウンド実行するバージョンです。状態を表示する小さなウィンドウだけがあり、スケーリングの設定画面はありません。スケーリングとメニュー パラメータには共通の `VRCScalerOSC` コア プロジェクトを使用し、
プレイヤーが VRChat 内でアバターのメニュー パラメータ（`/avatar/parameters/VRCScaleOSC/...`、または RSSAdj v2）を通じて操作します。

PICO 4（Android 10）の実機で、メニューによるスケーリングとジェスチャー スケーリングをテスト済みです。

## インストール

[Releases](https://github.com/phone2345/VRCScalerOSC/releases/latest) から `VRCScalerOSC-android-arm64.apk` をダウンロードします。
ヘッドセットの開発者モードと USB デバッグを有効にし、USB でパソコンに接続します：

```sh
adb install -r VRCScalerOSC-android-arm64.apk
```

### APK の配布元の確認

Releases の APK はすべて同じ鍵で署名されています。証明書の SHA-256 フィンガープリントは次のとおりです：

```text
0ea9b4412a33dbf09f52c440ed289780640fe127986707c8837662832f4bf2d3
```

Android SDK build-tools の `apksigner` で確認できます。`certificate SHA-256 digest` が上記と同じである必要があり、異なる場合は本プロジェクトが公開したものではありません：

```sh
apksigner verify --print-certs VRCScalerOSC-android-arm64.apk
```

## 使い方

1. VRChat のアクションメニューで OSC を有効にします（最初の 1 回だけ）。
2. **先に VRC Scaler OSC を起動し**、小さなウィンドウで「バックグラウンドで実行」を押します。ヘッドセットを再起動した後は、もう一度起動してください。
3. その後 VRChat を起動します。アバターの読み込みから約 2 秒後に、メニューでスケーリングできるようになります。

VRChat が現在の身長を送信するのは、アバターの読み込み時と身長の変更時だけです。先に VRChat を起動した場合は、アバターを一度変更するか、
VRChat 内蔵の身長設定で一度身長を変更してください。その後、メニューの操作が有効になります。

### ジェスチャー スケーリング

VRChat は、OSCQuery で登録されたプログラムにのみコントローラーの位置を送信します。本アプリは自動的に登録され、Wi-Fi の再接続後にも再度通知しますが、次の操作も必要です：

1. VRChat の設定で [OSC 経由で頭部と手首のトラッキングデータの送信を許可] を有効にします。
2. メニュー パラメータ `/Gesture/Mode`（1 ～ 9）、またはマイクボタンのダブルクリックでジェスチャーを選択します。
   - Android 版は VRChat のジェスチャーだけでボタンを判定し、GripTriggerOSC には対応していません。ThumbsUp はグリップのみとして扱われるため、トリガーとグリップを同時に使う場合は Fist を使用してください。

位置を受信すると、小さなウィンドウに「コントローラーの位置を受信中」と表示されます。

### 小さなウィンドウ

アプリのアイコンを選択すると開きます。すでに実行中の場合に二重に起動することはなく、前回の起動に失敗していた場合は再試行します。

- VRChat との接続状態、IP、送信 port、受信 port を表示します。
- **VRChat の終了時に自動的に終了する**：既定でオンになっており、前回の選択を記憶します。VRChat の終了から約 5 ～ 10 秒後に、アプリが自動的に終了します。
- **接続時と自動終了時に音を鳴らす**：既定でオンになっており、同じく選択を記憶します。VRChat への接続時は上昇する 2 音、自動終了時は下降する 2 音が鳴ります。
- **終了**：すぐに終了します。
- **バックグラウンドで実行**：ウィンドウだけを閉じ、アプリは実行を続けます。

自動終了には、OSCQuery で VRChat が見つかっている必要があります。見つからない場合は手動で終了してください。

## 言語

小さなウィンドウはヘッドセットのシステム言語に合わせて自動的に切り替わり、対応する言語ファイルがない場合は英語になります。PICO と Quest が対応する言語を含みます：
英語、繁体字中国語、簡体字中国語、日本語、韓国語、ドイツ語、フランス語、スペイン語、イタリア語、ポルトガル語（ブラジル、ポルトガル）、ロシア語、ポーランド語、
オランダ語、スウェーデン語、デンマーク語、ノルウェー語、フィンランド語、チェコ語、ルーマニア語、ギリシャ語、トルコ語、タイ語、マレー語。

言語を修正または追加するには、`Resources/values-<言語コード>/strings.xml` を編集してください。不足しているテキストには `Resources/values/strings.xml` の英語が使用されます。

## 設定ファイル

初回の実行後に設定ファイルが作成されます。形式はパソコン版と同じです。変更後は、アプリを終了してもう一度起動してください：

`Android/data/com.phone2345.vrcscalerosc/files/VRCScalerOSC.Setting.txt`

受信 port の既定値は 0 です。他の OSC プログラムとの競合を避けるため、起動のたびに 9010 ～ 9100 から未使用の port をランダムに選び、
OSCQuery で VRChat に通知します。そのため、`UsingOSCQuery` は無効にしないでください。
VRChat に接続できない場合は、`OSC_ReceivePort` を 9001（VRChat の既定の送信先）に変更すると、OSCQuery がなくてもメニューでスケーリングできます。

## 実行状態の確認

```sh
adb logcat -s VRCScalerOSC
```

## ビルド

.NET 10 SDK と Android ワークロード（`dotnet workload install android`）が必要です：

```sh
dotnet build VRCScalerOSC_Android/VRCScalerOSC_Android.csproj -c Release
```

自分でビルドした場合は、そのパソコンのデバッグ鍵で署名されるため、公開用の鍵は不要です。異なる鍵で署名されたバージョンは上書きインストールできないため、先に古いバージョンをアンインストールしてください。

## リリース

`v*.*.*` タグをプッシュすると、GitHub Actions が APK をビルドして署名し、Releases に追加します。タグはプロジェクト ファイルの
`ApplicationDisplayVersion` と一致している必要があります。また、ヘッドセットに更新として認識させるため、リリースのたびに `ApplicationVersion` も上げてください。

署名には repository secrets（Settings → Secrets and variables → Actions）を使用します。設定されていない場合、リリースは停止します：

| Secret | 内容 |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | 鍵ファイル（PKCS12、alias は `vrcscalerosc`）の Base64 テキスト |
| `ANDROID_KEYSTORE_PASSWORD` | 鍵ファイルのパスワード |

署名後に証明書のフィンガープリントを照合し、`release.yml` の `CERTIFICATE_SHA256` と異なる場合、リリースは停止します。

フォークからリリースする場合は、自分の鍵を使用し、`ApplicationId` と `CERTIFICATE_SHA256` を変更してください。鍵ファイルとパスワードを Git にコミットしないでください。
