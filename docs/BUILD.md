# ビルドとテスト

PokeComG850 を、ソースからビルドして試し、配布物を作る手順です。使い方は [マニュアル](manual/README.md) にあります。

## コードの構成

```mermaid
%%{init: {"htmlLabels": false}}%%
flowchart TB
  A["src/avalonia
  Windows・Linux の画面（Avalonia）"] --> U["src/ui
  画面の部品（システムごとの部分を含む）"]
  C["src/cli
  pokecom-g850（コマンド・MCP）"] --> S
  U --> S["src/shared
  C# の共通部分"]
  S --> N["src/native
  Z80 と本体（C++）"]
```

| 場所 | 中身 |
|---|---|
| `src/native/` | Z80 と本体（C++）。C の呼び出しで使う共有ライブラリにする（Windows は `g850core.dll`、Linux は `libg850core.so`、macOS は `libg850core.dylib`） |
| `src/shared/` | コアの呼び出し（`Core.cs`）、キーの表、液晶の文字の読み取り、BASIC の読み書き、Intel HEX、フォルダ。全部のプログラムで使う |
| `src/ui/` | 本体の配置、表示シンボル、液晶の残像とリアル表示、キー入力、設定、コントローラーの割り当て。システムごとの部分（Windows と Linux のコントローラー、Windows の音声とファイルの窓、COM ポート）もここに置く |
| `src/avalonia/` | Windows・Linux の画面（Avalonia）。macOS 用の画面はまだ配っていない |
| `src/cli/` | `pokecom-g850`（コマンドラインと MCP サーバー） |
| `tests/` | コアの試験（`test_core.cpp` ほか） |
| `tools/` | コアのビルド・試験のスクリプト、配布物を作るスクリプト |
| `packaging/` | 配布物に入れる説明（`windows/`・`linux/`・`macos/` の README.txt）、.deb の定義（`linux/control`）、Linux のアプリの一覧の項目（`linux/pc-g850.desktop`） |
| `third_party/` | 配布物に入れる .NET・Avalonia のライセンス |

Windows の画面は、2026-12-12 まで WinForms で別に書いていました（`src/desktop`。今はなく、git の履歴にある）。コードのコメントにある `src/desktop/…` は、そこから移した元のファイルを指します。

システムによって違う所は、`OperatingSystem.IsWindows()`・`IsLinux()`・`IsMacOS()` で分け、Windows と Linux だけを前提にしない書き方にしています（macOS の画面を足すとき、音声とコントローラーは `src/ui/GamePad.cs`・`src/avalonia/Sound.cs` の分かれ目に足す）。

`src/avalonia` は `src/ui/GraphicLogo.cs` をそのまま使います。このファイルは GDI+ の `GraphicsPath` を使うので、`src/avalonia/LogoPath.cs` に、多角形を持つだけの同じ名前の型（`PokeCom` の中）を置いています。

### ファイルごとの中身

- `src/native/`：Z80 と本体（C++）。PC-G850・E200 系・G815 の液晶とポート、11 ピンの SIO の相手（sio.h）、カセット（cassette.h）とプリンタ CE-126P（ce126p.h）。この 2 つは PC-E500 エミュレータから写したもの。`api.cpp` が DLL の公開 API（g850_*。pc-g850_tools の g850dbg が使うデバッグ用の g850_debug_* も）
- `src/shared/`：DLL の呼び出し（Core.cs）、キーの表、液晶の文字の読み取り、BASIC の直接読込と書出（BasicImage.cs）、Intel HEX（IntelHex.cs）、CALL する番地の推定（EntryFinder.cs）、RAM の並び（RamLayout.cs）、機械語の領域（MachineCodeArea.cs）、BIN の読み書き（BinaryTransfer.cs）、SIO の文字（SioText.cs）、CE-126P の紙（PrinterPaper.cs）、フォルダ
- `src/ui/`：本体の配置（PocketLayout.cs）、表示シンボル（LcdGlass.cs）、液晶の残像・リアル表示、キー入力、設定、プログラム読込（ProgramLoader.cs）、メモリマップの色（RamColours.cs）、コントローラー（GamePad.cs と、システムごとの WindowsPad.cs・LinuxPad.cs）、Windows の音声（AudioOutput.cs）と「読み込んだら実行する」のチェック付きのファイルの窓（FileDialogs.cs）、11 ピンの COM ポート（SioComBridge.cs）、CE-126P の印字を PC のプリンタへ送るもの（PrintOut.cs と、システムごとの PrintOutput.cs・LinuxPrint.cs）、ケースの文字の絵（Assets）
- `src/avalonia/`：Windows・Linux の画面（Avalonia）。Windows の exe のアイコン（app.ico）とマニフェスト（app.manifest）
- `installer/`：Windows のインストーラー（Inno Setup）。`package.ps1` が配布物の zip と一緒に作る
- `src/cli/`：コマンドラインと MCP サーバー（`pokecom-g850`）。PC-E500 エミュレータの `src/cli` から写したもの
- `tests/test_core.cpp`：コアの試験
- `tests/test_e200.cpp`：E200 系・G813・G815 のコアの試験（環境変数 KIND で系統を選ぶ。`tools/build-test-e200.cmd` で作る）
- `tests/probe_basic.cpp`：BASIC のプログラムが RAM にどう入るかを調べる試験（`tools/build-probe-basic.cmd` で作る）
- `tests/entry_bench/`：CALL する番地の推定のベンチ（`programs/` の Z80 のプログラムを g850asm でアセンブルして測る。`dotnet run --project tests/entry_bench -c Release`）
- `src/avalonia/SmokeTest.cs`：ウィンドウの試験（`--smoke-test`）とマニュアルの画像（`--manual-shots`）。`src/avalonia/Shot.cs`：確認用の撮影モード（`--shot`）
- `tools/TraceLogo/`：写真から白い印刷のロゴを取り出し、書体で文字を描く（`src/ui/Assets` の絵を作る）

## Windows

Visual Studio の C++ x64 ビルドツールと .NET 10 SDK を使います。`Emulator` フォルダで PowerShell から実行します。

```powershell
./build.ps1     # bin\g850core.dll を作り、app\PC-G850.exe と app\pokecom-g850.exe を出す
./test.ps1      # コアの試験、コマンドラインの試験、ウィンドウの試験（--smoke-test）、CALL する番地の推定のベンチ（app\rom の ROM を使う）
./package.ps1   # 配布物の zip とインストーラーを dist\ に作る
```

`package.ps1` は `build.ps1` を実行してから（`-SkipBuild` で省く）、次のものを `dist\` に作ります。

| ファイル | 中身 |
|---|---|
| `PC-G850-Emulator-<版>-win-x64.zip` | `PC-G850.exe`、`pokecom-g850.exe`、`g850core.dll`、Avalonia が使う `libSkiaSharp.dll`・`libHarfBuzzSharp.dll`・`av_libglesv2.dll`、ライセンス（`third_party` のもの）、`README.txt`、`manual`（`app\manual` があれば）、空の `rom` |
| `PC-G850-Emulator-<版>-win-x64-setup.exe` | インストーラー。中身は上の zip と同じ |
| `pokecom-g850-<版>-win-x64.zip` | コマンドラインだけ（`tools\package-pokecom-g850.ps1` だけでも作れる） |
| `PC-G850-Emulator-<版>-win-x64-SHA256.txt` | 上の 3 つの SHA-256（`sha256sum -c` で読める形）。リリースの本文にも貼る |

- 版は `src/avalonia/PcG850.Avalonia.csproj` の `<Version>` です。
- ROM、`app\state` の設定・RAM・状態は入れません。入っていれば止まります。
- インストーラーは、配布するファイルを集めたフォルダ（zip と同じ中身）から、[Inno Setup 6](https://jrsoftware.org/isinfo.php) で作ります。定義は `installer\PockeComG850.iss` です。`ISCC.exe` は Inno Setup を入れたときの場所から探します（`winget install JRSoftware.InnoSetup`）。別の場所なら `-Iscc <パス>` で渡します。見つからなければ止まります。
- インストーラーは、exe の横に目印のファイル `PockeComG850.installed` を置きます。エミュレータはこれでインストール版と分かり、データを `%LocalAppData%\PockeComG850` に置きます（`src/shared/AppFolders.cs`）。

### リリースする

1. `src/avalonia/PcG850.Avalonia.csproj` と `src/cli/PokeCom.Cli.csproj` の `<Version>` をそろえて上げます。`docs/CHANGELOG.md` と `docs/CHANGELOG_en.md` の「未リリース」の見出しを、版と日付（例「0.3.2（2026-12-24）」）に変えます。
2. `package.ps1`（Windows）と `tools/package-linux.sh`（Linux）で配布物を作ります。macOS の `pokecom-g850` は、GitHub の Actions の「macOS command line」（`.github/workflows/macos-cli.yml`）を手で動かして作り、できたもの（Artifacts）を取ってきます。
3. [GitHub のリポジトリ](https://github.com/litchi-gh/pc-g850_emulator_pockecom)で、タグ `v<版>`（例 `v0.1.0`）のリリースを作り、`dist` の `-setup.exe`、`-win-x64.zip`、`pokecom-g850-…-win-x64.zip`、`-SHA256.txt`、`-linux-x64.tar.gz`、`.deb`、macOS の `pokecom-g850-…-osx-arm64.tar.gz`・`-osx-x64.tar.gz` を付けます。`-SHA256.txt` は全部のファイルの SHA-256 を 1 つにまとめたものにし（Linux の更新もここから探すため）、同じ内容を「## SHA-256」の節としてリリースの本文に貼ります。

- エミュレータの新しいバージョンのお知らせは、GitHub の API の `releases/latest` を読みます。下書きとプレリリースは知らせません。タグは `v` と数だけ（`v0.1.0` など）にします。ほかの形のタグは読みません。
- お知らせから更新するとき、エミュレータは名前が `-win-x64-setup.exe`（Windows のインストーラー版）、`-linux-x64.tar.gz`（Linux の `install.sh` 版）で終わるファイルをリリースから取ります。SHA-256 は GitHub がファイルごとに示す値を使い、なければ名前が `-SHA256.txt` で終わるファイルから探します。どちらにもなければ更新しません。
- Linux の `install.sh` 版の更新は、そのタグの `install.sh`（`https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/<タグ>/install.sh`）で入れ直します。`install.sh` はリポジトリのいちばん上に置きます。

## Linux（Ubuntu）

g++ と .NET 10 SDK を使います。`Emulator` フォルダで実行します。

```sh
sh tools/build-native.sh                  # bin/libg850core.so
dotnet build src/cli -c Release           # pokecom-g850
sh tools/test-native.sh                   # コアの試験と、コマンドラインの試験
dotnet build src/avalonia -c Release      # 画面のあるもの（src/avalonia/bin/Release/net10.0/PC-G850）
sh tools/package-linux.sh                 # dist/ に tar.gz と .deb
```

- `tools/test-native.sh` は、引数の ROM か、`app/rom` の名前に `G850` を含む ROM で試します。ROM がなければ試験を飛ばします。`dotnet build src/cli -c Release` のあとなら、`pokecom-g850 exec 'PRINT 1+2'` の答えが `3.` になるかも確かめます。
- 開発中の `PC-G850` は、上のフォルダをたどって `app/rom` を探し、そこをデータのフォルダにします（Windows 版と同じ）。
- 画面のあるもので、Windows 版と同じ `--smoke-test` が使えます（同じプログラムなので、Windows だけの項目のほかは同じ試験）。結果は指定したフォルダの `smoke-result.txt` に書き、失敗があれば終了コード 1 です。ROM が描いたものを含むので、一時フォルダに書きます。`--manual-shots <ROM> <フォルダ> [ja|en] [Light|Dark]` は、マニュアル用の画像を撮ります。

  ```sh
  src/avalonia/bin/Release/net10.0/PC-G850 --smoke-test app/rom/PC-G850V.ROM /tmp/pcg850-smoke
  ```
- `tools/package-linux.sh` は、`dist/PC-G850-Emulator-<版>-linux-x64.tar.gz` と `dist/pc-g850-emulator_<版>_amd64.deb` を作ります。版は `src/avalonia/PcG850.Avalonia.csproj` の `<Version>` です。.deb の `libc6` の版は、入れるプログラムが求める版から決めます。

ここまでを、WSL の Ubuntu 26.04（x86-64）で実行して確かめました。

## macOS

macOS 用は、コマンドラインの `pokecom-g850` だけを作ります（PC-E500 エミュレータと同じ）。画面のあるもの（`src/avalonia`）は macOS でもビルドできる作りですが、音声とコントローラーの読み取り、`.app` の形にすることがまだなので、配っていません。Xcode のコマンドラインツールと .NET 10 SDK を使います。**Mac の実機ではまだ試していません。**

```sh
sh tools/package-macos.sh
CXX=clang++ sh tools/test-native.sh
```

`tools/package-macos.sh` は、Apple シリコン用と Intel 用の `dist/pokecom-g850-<版>-osx-arm64.tar.gz`・`-osx-x64.tar.gz` を作ります。中身は `pokecom-g850` とコア（`libg850core.dylib`）で、開発者の名前なしで署名（ad hoc）します。版は `src/cli/PokeCom.Cli.csproj` の `<Version>` です。

Mac がなくても、GitHub の Mac で作れます。Actions の「macOS command line」（`.github/workflows/macos-cli.yml`）を手で動かすか、`ci/` で始まるブランチにプッシュすると、Apple シリコンと Intel の Mac で上の 2 つを実行し、展開したものの署名と起動（ROM がないと終了コード 1 で知らせること、空の ROM イメージでコアが動くこと）を確かめて、tar.gz を Artifacts に置きます。

## install.sh（Linux・macOS）

ルートの `install.sh` は、配布物の `.tar.gz` を利用者のフォルダに入れます。`--emulator` を付けなければ、[リリース](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases)の最新のものを取ってきます。

```sh
sh install.sh --emulator dist/PC-G850-Emulator-0.3.2-linux-x64.tar.gz --rom 自分のROM
```

- 入れる先は `~/pockecom/Emulator-G850`（`POCKECOM_HOME` で `~/pockecom` を変えられる）、コマンドは `~/.local/bin` の `pc-g850` と `pokecom-g850`（macOS は `pokecom-g850` だけ）です。Linux ではアプリの一覧の項目も作ります。
- 取ってくるリリースは、`install.sh` の `RELEASES`（`litchi-gh/pc-g850_emulator_pockecom`）のものです。名前が `linux-x64.tar.gz`（macOS は `osx-arm64.tar.gz`・`osx-x64.tar.gz`、`--deb` なら `amd64.deb`）で終わるファイルを使います。
- エミュレータが自分を更新するときは、新しい `.tar.gz` を取って SHA-256 を確かめてから、`install.sh --emulator <取ったファイル>` を、環境変数 `POCKECOM_HOME`（今のフォルダの 1 つ上）と `G850_LANG`（表示の言語）を付けて実行します。今のフォルダの名前が `Emulator-G850` で、`pokecom-g850` があり、書き込めるときだけです。
- `HOME` を別のフォルダにすれば、自分の環境を変えずに試せます。

---

[マニュアル](manual/README.md)
