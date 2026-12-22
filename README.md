# 🚀 マイクラサーバー専用 シェルランチャー ドキュメント

このシェルランチャーは、自己満足で作成した用途不明のソフトウェアです。  
ソースコードは公開しています。使用は**自己責任**でお願いします。

---

## 目次
1. [ドキュメント・情報](#ドキュメント情報)
2. [注意事項](#注意事項)
3. [改変・導入について](#改変導入について)
4. [サポート対象OS](#サポート対象os)
   - [Windows Server](#windows-server)
   - [Windows Embedded / IoT](#windows-embedded--iot)
   - [Windows Enterprise LTSC](#windows-enterprise-ltsc)
5. [サポート対象外OS](#サポート対象外os)
6. [OSに組み込む場合の注意](#osに組み込む場合の注意)
7. [著作権・ライセンス](#著作権ライセンス)

---

## 📄 ドキュメント情報

PDF版はこちらから閲覧できます：  
[📄 View on Google Drive](https://drive.google.com/file/d/19cAzcT2R6E5SQnot3yOcxvUkj5k8s2uq/view?usp=sharing)

---

## ⚠️ 注意事項

- 無理な設定は避けてください。  
- 不適切な設定により、システムが不安定になる場合があります。

---

## 🛠 改変・導入について

- 改変は**自分のPCまたはサーバーでのみ**行ってください。
- マイクラサーバー管理は**内蔵**しています（MC Server Soft等の外部アプリは不要）。「サーバー管理」画面の設定でサーバーjarを選択してください。設定は実行ファイルと同じフォルダの `settings.json` に保存されます
- OSに組み込む場合は、安定した環境で作業してください。  
- 対応OSはすべて**Windows依存**です。  
- Windows Serverは**Standardエディションのみ公式サポート**。  
  DatacenterやEnterpriseは動作する場合がありますがサポート外です。

### セットアップ（インストーラー）の作成と導入

`setup.exe` の生成は**Windows上での作業**です（リポジトリの整備だけでは生成されません）。

**前提（ビルドするPC）**

- Windows（x64）
- .NET 8 SDK
- Inno Setup 6（`setup.exe` 生成に必要。未導入の場合は `winget install JRSoftware.InnoSetup`、または https://jrsoftware.org/isdl.php から入手）

**手順**

```powershell
powershell -ExecutionPolicy Bypass -File .\build_setup.ps1
# バージョンを指定する場合: .\build_setup.ps1 -Version 1.9.1
```

- `WinFormsApp1` を自己完結（win-x64・単一ファイル）で `publish\win-x64\` に発行し、Inno Setup があれば `Installer\ShellLauncher.iss` をコンパイルして `dist\ShellLauncher-Setup-<バージョン>.exe` を生成します。
- 自己完結版のため、導入先PCに .NET ランタイムは不要です。ただしマイクラサーバー用の **Java とサーバーjarは含まれません**（各自入手し、「サーバー管理」画面でjarを選択してください）。
- Inno Setup が無い場合は発行のみ行われ、案内が表示されます。その場合は `publish\win-x64\` の中身をそのまま `C:\Windows\ShellLauncher\` へコピーしても導入できます。

**導入時の注意**

- 既定のインストール先は `C:\Windows\ShellLauncher` で、管理者権限が必要です。シェル登録パスがこの場所を前提としているため、インストール先は変更しないでください。実行ファイル名は `WinFormsApp1.exe` のままです。
- 初期値の `settings.json`（`Installer\settings.json`）が同梱されます。既に `settings.json` がある場合は上書きされず、アンインストール時も残るため、設定は再インストール後も引き継がれます。完全に消す場合は手動で削除してください。
- スタートメニューにショートカットを作成します（デスクトップショートカットは任意選択）。

**従来のMSIインストーラー（`Installer\Installer.vdproj`）**

- Visual Studio と「Microsoft Visual Studio Installer Projects」拡張機能で Release ビルドすると `Installer\Release\setup.exe` と `.msi` が生成されます。こちらはフレームワーク依存版で、ブートストラッパが .NET デスクトップ ランタイム 8 (x64) を前提条件として導入します。`settings.json` 初期値とデスクトップ／スタートメニューのショートカットを含みます。
- Inno Setup 版とMSI版は別製品として扱われるため、**併用インストールはせず**、切り替える場合は先に片方をアンインストールしてください（`settings.json` は残ります）。

---

## ✅ サポート対象OS

### Windows Server
- Windows Server 2008 R2  
- Windows Server 2012 R2  
- Windows Server 2019  
- Windows Server 2022  
- Windows Server 2025  

※Standardエディション必須。DatacenterやEnterpriseは非サポート。

### Windows Embedded / IoT
- Windows Embedded Standard 7  
- Windows 10 IoT Enterprise  
- Windows 11 IoT Enterprise  
- Windows 10 IoT Enterprise LTSC 2021  
- Windows 11 IoT Enterprise LTSC 2024  

**制限**  
- 本番環境での使用禁止  
- 最大15人想定  
- サーバー機能以外の使用禁止

### Windows Enterprise LTSC
- Windows 10 Enterprise LTSC 2021  
- Windows 11 Enterprise LTSC 2024  

**制限**  
- 本番環境での使用禁止  
- 最大15人想定  
- サーバー機能以外の使用禁止

---

## ❌ サポート対象外OS

- Windows 10 Home / Pro  
- Windows 10 Enterprise 2016 LTSB以前  
- Windows Server 2003 R2以前  

これらは不具合やカーネル不一致の可能性があります。

---

## 💻 OSに組み込む場合の注意

- `install.wim`などに組み込む場合は、ライセンスを必ず確認してください：  
  - Minecraftサーバーjar（各自入手）  
  - Microsoft Windows  
  - 本ソフトウェアのライセンス条項  
- 現在のリリースはすべて**ベータ版**です。

---

## 📄 著作権・ライセンス

**製作者:** ゆっくりFred  
**All rights reserved.**  

改良・配布する場合は、**事前に製作者に連絡**してください。

---

# 🚀 Minecraft Server Shell Launcher Documentation

This Shell Launcher was originally created for personal satisfaction.  
The source code is **publicly available**. Use at your **own risk**.

---

## 📄 Documentation & Information

PDF version:  
[📄 View on Google Drive](https://drive.google.com/file/d/19cAzcT2R6E5SQnot3yOcxvUkj5k8s2uq/view?usp=sharing)

---

## ⚠️ Important Notice

- Do not apply unreasonable settings.  
- Improper settings may cause **system instability**.

---

## 🛠 Modification & Deployment

- Modify only on your **own computer or server**.  
- Integrate into OS only on **stable environments**.  
- Minecraft server management is **built in** (no external apps such as MC Server Soft, 7-Zip or Firefox required). Select the server jar in the server management settings; settings are stored in `settings.json` next to the executable.
- Requires **Windows Server OS**.  
- Only **Standard Edition** supported; Datacenter or Enterprise may work but are not officially supported.

---

## ✅ Supported OS Editions

### Windows Server
- Windows Server 2008 R2  
- Windows Server 2012 R2  
- Windows Server 2019  
- Windows Server 2022  
- Windows Server 2025  

### Windows Embedded / IoT
- Windows Embedded Standard 7  
- Windows 10 IoT Enterprise  
- Windows 11 IoT Enterprise  
- Windows 10 IoT Enterprise LTSC 2021  
- Windows 11 IoT Enterprise LTSC 2024  

**Restrictions:**  
- Not for production use  
- Up to 15 players  
- Limited to server functions only

### Windows Enterprise LTSC
- Windows 10 Enterprise LTSC 2021  
- Windows 11 Enterprise LTSC 2024  

**Restrictions:**  
- Not for production use  
- Up to 15 players  
- Limited to server functions only

---

## ❌ Unsupported Editions

- Windows 10 Home / Pro  
- Windows 10 Enterprise 2016 LTSB or earlier  
- Windows Server 2003 R2 or older  

May cause **unexpected errors** or **kernel mismatches**.

---

## 💻 Notes for OS Integration

- When integrating into `install.wim`, read all licenses:  
  - Minecraftサーバーjar（各自入手）  
  - Microsoft Windows  
  - This Software License Agreement  
- All releases are **beta versions**.

---

## 📄 Copyright & License

**Author:** ゆっくりFred  
**All rights reserved.**  

Contact the author before modifying or redistributing.


## 動作プロファイル（マイナーチェンジモデル）

`settings.json` の `Profile` で切り替えます。ブランチごとに既定値が違います。

- `minecraft`（main）: 現行のMinecraftサーバー向けシェル。
- `anything`（Anythingブランチ）: 汎用ランチャー。サーバー管理ボタンを隠し、`GenericApps`（Name/Path/Arguments）の任意アプリを並べます。
- `signage`（Digital-Signageブランチ）: デジタルサイネージ。管理ボタン類を出さず全画面スライドショー（`SignageContentDirectory`、空なら実行ファイル横の `signage` フォルダ）、時計・テロップ（`SignageTickerText`）表示。画像の差し替えは再読込で反映。管理画面へは右下「管理」またはEscからPIN（`AdminPin`、既定0000）で戻ります。


> このブランチは **Anything (generic launcher)** モデルです。既定プロファイルは `anything` です。
