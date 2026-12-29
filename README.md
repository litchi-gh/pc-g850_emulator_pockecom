# PC-G850 シリーズ エミュレータ（PokeComG850）

[English](README_en.md) · [マニュアル](docs/manual/README.md)

シャープのポケットコンピュータ **PC-G850 シリーズ**（PC-G850・G850S・G850V・G850VS）を、実機の ROM のまま PC で動かすエミュレータです。Windows と Ubuntu ではウィンドウで、コマンドラインや AI のツール（MCP）からも使えます。CPU（Z80）から液晶・キー・11 ピン通信までを再現しているので、BASIC も C もアセンブラも、ROM に入っている実機の処理がそのまま動きます。
PC-E200 系（PC-E200・E220・G802）、PC-G813、PC-G815 の ROM も動きます。画面の作りは [PC-E500 エミュレータ](https://github.com/litchi-gh/pc-e500_emulator_pockecom) に合わせています。

![メインウィンドウ（PC-G850V）](app/manual/images/main-g850v.png)

## 対応機種

| 機種 | ROM | CPU（Z80）のクロック | 液晶 |
|---|---|---|---|
| PC-G850・G850S・G850V・G850VS | 288KB〜352KB（18〜22 頁） | 8MHz | 144×48 ドットと表示シンボル 17 個 |
| PC-E200・E220・G802・G813 | 80KB・128KB・256KB（5・8・16 頁） | 4MHz | 字の升にすき間のある 24 桁 × 4 行 |
| PC-G815 | 256KB（16 頁） | 4MHz | すき間のない 144×32 ドット |

**ROM は含まれていません。** お手持ちの実機から吸い出して、データフォルダの `rom` に置いてください（下の「[ROM](#rom)」）。

## 動作環境

| システム | 使えるもの | 説明 |
|---|---|---|
| Windows 10 / 11（x64） | ウィンドウのあるエミュレータ、コマンドライン、MCP | [1章](docs/manual/01_WINDOWS.md) |
| Ubuntu 24.04 以降（x86-64） | ウィンドウのあるエミュレータ、コマンドライン、MCP | [1章（Linux）](docs/manual/01_LINUX.md) |
| macOS 15 以降（14 でも動く見込み）、Apple シリコンか Intel | コマンドライン、MCP（Mac の実機ではまだ確かめていない） | [1章（macOS）](docs/manual/01_MACOS.md) |

Windows 版の詳細です。

| 項目 | 内容 |
|---|---|
| OS | **Windows 10 / 11（64ビット版、x64）**。.NET のランタイムを同梱しているので、別に入れるものはありません |
| CPU | x64 の CPU。ここ10年ほどの PC なら足ります |
| メモリ | アプリが使うのは 100MB 程度です |
| ディスク | 約 190MB（ROM・状態などのデータは別） |
| 画面 | 1280×800 以上を推奨します（ウィンドウの大きさは変えられます） |
| 音 | ブザーを鳴らすときはサウンドデバイスが要ります（なくても動きます） |

- Core i5-1235U での実測では、エミュレーションの処理は 1 コアで実機の約 40 倍の速さで進みます。等速で動かしているときのアプリの CPU 使用量は、1 コアの 7% ほど（画面の描画を含む）、メモリは約 100MB でした。
- 動作を確かめたのは Windows 11（x64）です。Windows 10 と ARM 版の Windows は確かめていません。

## 見どころ

### 実機そっくりの本体

キーの配置・形・印字、液晶の表示シンボルは、実機の写真で測った位置に合わせています。外観は ROM ごとに選べて、PC-G850 系の 4 種類のほか、E200 系・G813・G815 の ROM では PC-E200・E220・G801〜G830・G815 の外観になります。キーはマウスでも PC のキーボードでも押せます。

| | |
|---|---|
| ![PC-E220 の外観](app/manual/images/body-e220.png) | ![PC-G815 の外観](app/manual/images/body-g815.png) |
| PC-E220 の外観 | PC-G815 の外観 |

### 液晶のリアル表示とコントラスト

ドットの間をあける実機らしい表示と、コントラスト（0〜100）を選べます。消えている表示シンボルも、実機と同じくコントラストに合わせて薄く・濃くなります。

![リアル表示の液晶](app/manual/images/lcd-real.png)

### 液晶の残像（なめらかな動きか、実機に近い見え方か）

「見やすい残像（フレーム補完）」を選ぶと、1 ドットずつ動くもの（ゲームの自機など）を、前の位置から次の位置へなめらかに滑らせて描きます。ゲームが 1 秒に数回しか画面を書き換えなくても、動きがカクカクしません。

「実機に近い残像」を選ぶと、実機の液晶を撮って測った遅い反応と濃さで描きます。残像や点滅の灰色を前提に作られたプログラムが、実機と同じように見えます（[6章](docs/manual/06_SETTINGS.md#実機に近い残像)）。

### ゲームパッドで遊ぶ

Xbox 系（XInput）や、PlayStation・Switch・USB の汎用パッド（DirectInput 系）のボタンに、本体のキーを割り当てられます。パッドの絵で押したボタンが光るので、割り当てを確かめながら決められます。割り当てはプリセットとしていくつも持てます。

![コントローラー](app/manual/images/controller.png)

### 本体だけ・画面だけのウィンドウ

本体のキーのない所をダブルクリックすると、「通常 → 本体だけ → 画面だけ」と表示が切り替わります。操作は右クリックのメニューからできます。

| 本体だけ | 画面だけ | 右クリックのメニュー |
|---|---|---|
| ![本体だけの表示](app/manual/images/window-body.png) | ![画面だけの表示](app/manual/images/window-screen.png) | ![右クリックのメニュー](app/manual/images/context-menu.png) |

### プログラムの読み込みと実行

PC で書いたプログラムを、ツールバーかドラッグ＆ドロップで本体に読み込めます。BASIC は RAM へ直接入り、機械語（BIN・Intel HEX）は RAM に書き込み、本体の C・アセンブラのソースは TEXT に入ります。「読み込んだら実行する」なら、BASIC は RUN、機械語は CALL、C はコンパイルして実行、アセンブラはアセンブルまで進めます。機械語の CALL する番地が分からないときは、Z80 の命令をたどって中身から推定します。

### 11 ピン通信（SIO）と機械語の領域

11 ピンに PC をつなぎ、TEXT の Sio、モニタの R・W、`OPEN "COM:"` でやり取りできます。PC の COM ポートを通して、実機とやり取りすることもできます（実機で確かめました）。機械語の領域のウィンドウでは、RAM の並びを帯で見ながら、`USER` で確保する大きさを決められます。

| | |
|---|---|
| ![11 ピン通信のウィンドウ](app/manual/images/sio.png) | ![機械語の領域のウィンドウ](app/manual/images/machine-code.png) |
| 11 ピン通信（SIO） | 機械語の領域 |

### 画面の文字のコピーとプログラムの貼り付け

液晶の文字を読み取ってコピーできます。クリップボードのテキストはキー入力として送れるので、PC で書いたプログラムを貼り付けて入力できます。

![文字入出力](app/manual/images/text-transfer.png)

### デバッガ

Z80 のレジスタ・フラグ・スタックと、64KB のメモリを見ながら、RAM をその場で書き換えられます。RAM のメモリマップは、機械語の領域・ファイル・TEXT・BASIC・空き・変数・ワークを色分けして見せます。BIN・Intel HEX の読み書きができ、メモリの表示には 8 バイトごとのチェックサムが付きます。

![デバッグウィンドウ](app/manual/images/debugger.png)

### コマンドラインと AI からの操作（MCP）

`pokecom-g850` は、ウィンドウなしでエミュレータを動かすコマンドです。BASIC を実行して液晶を受け取れるので、プログラムの自動テストにも使えます。`pokecom-g850 mcp` は MCP サーバーで、Claude Code などの AI のツールが、プログラムを書いて実際に動かせます（下の「[コマンドラインと MCP](#コマンドラインと-mcp)」）。

```console
> app\pokecom-g850.exe exec "PRINT 12*34"
PRINT 12*34
                    408.
>
```

### そのほか

- 保存：RAM と状態を ROM ごとに 5 秒ごと・電源 OFF・終了時に保存し、次の起動で続きから動きます。いつでも状態を保存・復元できます。
- RESET 穴・オールリセット：ROM の「MEMORY CLEAR O.K.?」が出ます。N でメモリを残せます。
- 速度：0.5〜4 倍で動かせます。ブザーの音も鳴ります。
- 表示言語・テーマ：日本語と英語、ライトとダーク。
- Linux（Ubuntu）版：Windows 版と同じ画面のエミュレータとコマンドラインを、端末に 1 行貼り付けるだけで入れられます（下の「はじめかた」）。
- 更新：画面のあるエミュレータは、新しいバージョンが出るとツールバーで知らせます。インストーラーや `install.sh` で入れたものは、そのお知らせから更新できます。zip 版、`.deb`、コマンドラインは手で更新します（[Windows](docs/manual/01_WINDOWS.md#更新する)・[Linux](docs/manual/01_LINUX.md#更新とアンインストール)・[macOS](docs/manual/01_MACOS.md#更新する)）。

まだないもの：11 ピンの UART（`COM1:`）。

<details>
<summary>機能の一覧</summary>

- 本体：Z80（G850 系は 8MHz、ほかは 4MHz。G850 系は実機の PC-G850VS の音を録音して測った値（約 8.03MHz）から決めた。g800 は 9MHz で数えている）、ROM の頁の切り替え、RAM 32KB、キー、タイマー、ブザー
- 液晶：G850 系は 144×48 ドットと表示シンボル 17 個。E200 系と G813 は字の升にすき間のある 24 桁 × 4 行、G815 はすき間のない 144×32 ドット
- 本体の絵：実機の写真で測ったキー配置。外観は ROM ごとに選ぶ（下の「外観」）
- 液晶の表示：リアル表示（ドットの間をあける）、コントラスト、残像（見やすい残像（フレーム補完）か、実機を撮って測った実機に近い残像）、点滅の灰色
- 保存：RAM と状態を ROM ごとに 5 秒ごと・電源 OFF・終了時に保存し、次の起動で続きから動く。ステータス保存・読込
- RESET 穴・オールリセット（ROM の「MEMORY CLEAR O.K.?」が出る。N でメモリを残せる）
- 文字入出力：液晶の文字の読み取り（24 桁 × 6 行。E200 系・G813・G815 は 4 行）、クリップボードからのキー入力
- プログラム読込（ツールバーかドラッグ＆ドロップ）：BASIC（どの行も行番号つきのテキスト）は RAM へ直接入れる（RUN か PRO モードで。今のプログラムと置き換わる）。機械語は、BIN は番地を聞いて、Intel HEX（.ihx、.hex）はファイルの番地へ RAM に書く。本体の C・アセンブラのソース（.c、.asm）は TEXT に入れる。ほかのテキスト（.bas、.txt）はキー入力として送る。WAV（.wav）はカセットのテープとして入れる。.g850 は機械語の領域と BASIC を戻す（下の「.g850」）。ほかの種類のファイルとテキストでない中身は読み込まない。ウィンドウに落とした状態（.g850state）は読み込み、ROM（.rom）は開く
- 機械語の領域：機械語が機械語の領域（0100h から、モニタの `USER` で確保する所）の外にかかるときは、先に確保するかを聞く。「はい」なら `MON`・`USER` を打って領域を確保してから書き込む（ファイルと BASIC のプログラムは ROM が上へずらす）
- 機械語の領域のウィンドウ（右クリックのメニュー、ステータスバー）：今の RAM の並びと、大きさを変えたあとの並びを帯で見せ、`USER` を打ち込んで大きさを決める
- 読み込んだら実行する：ファイルを選ぶウィンドウのチェックで、BASIC は RUN、機械語は CALL を打ち、本体の C はコンパイルして実行、アセンブラのソースはアセンブルする（種類ごとに「設定」で選べる）。CALL の番地は、Intel HEX の開始番地、BASIC のプログラムにその範囲への `CALL &H…` が 1 つあればそれ、なければ中身から推定した番地（Z80 の命令をたどって選ぶ。実行する前に聞く）
- BASIC保存：RAM の BASIC のプログラムを、行番号つきのテキスト（UTF-8）で保存する。プログラム読込で読み直すと、RAM の中身が同じになる
- .g850：ステータス保存でファイルの種類を .g850 にすると、機械語の領域と BASIC のプログラムだけを保存する。ステータス読込・プログラム読込・ドロップで読み込むと、領域を広げて両方を戻す（ブラウザ版のエミュレータでも読める）
- デバッグ：Z80 のレジスタ・フラグ・スタック、RAM のメモリマップ（機械語の領域・ファイル・TEXT・BASIC・空き・変数・ワーク）、64KB のメモリの表示と書き換え（RAM のみ）、BIN・Intel HEX の読み書き（書出しの範囲は長さか終了アドレス）
- カセット：`BSAVE`・`BSAVE M` の音を WAV に保存し、プログラム読込で入れた WAV を `BLOAD`・`BLOAD M` で読む（PC-E200 系・PC-G813・PC-G815 は `CSAVE`・`CLOAD`）
- 録画：本体の絵と音を MP4（1280×720、毎秒 60 コマ）に録る（Linux では ffmpeg を使う）
- 11 ピン通信（SIO）：11 ピンに PC をつなぎ、TEXT の Sio の Save・Load、モニタの R・W、`OPEN "COM:"` の `PRINT #`・`INPUT #` でやり取りする。PC の COM ポートにつなぎ、実機とやり取りすることもできる（PC-E200 系・PC-G813・PC-G815 の ROM でも）
- プリンタ CE-126P：`LPRINT`・`LLIST` を 24 桁の紙に印字する。紙はテキストか PNG で保存でき、USB のサーマルプリンタや PC のプリンタにも送れる（[docs/manual/16_CE-126P.md](docs/manual/16_CE-126P.md)）
- コントローラー（ゲームパッド）、速度 0.5〜4 倍、本体だけ・画面だけのウィンドウ、日本語・英語、ライト・ダーク

- コマンドライン・MCP：`app\pokecom-g850.exe` で、画面なしの本体を動かす（下の「コマンドラインと MCP」）

- Linux（Ubuntu）版：Windows 版と同じ画面のエミュレータとコマンドライン。`install.sh` でリリースから入れる（画面とコマンドラインは WSL の Ubuntu で確かめた。[docs/manual/01_LINUX.md](docs/manual/01_LINUX.md)）
- macOS 版：コマンドラインの `pokecom-g850`（GitHub の Mac で作って起動を確かめた。Mac の実機ではまだ確かめていない。[docs/manual/01_MACOS.md](docs/manual/01_MACOS.md)）

- 更新：画面のあるエミュレータは、新しいバージョンが出るとツールバーで知らせる。インストーラーや `install.sh` で入れたものは、そのお知らせから更新できる。zip 版、`.deb`、コマンドラインは手で更新する（[Windows](docs/manual/01_WINDOWS.md#更新する)・[Linux](docs/manual/01_LINUX.md#更新とアンインストール)・[macOS](docs/manual/01_MACOS.md#更新する)）

</details>

## はじめかた（Windows）

Ubuntu は [1章（Linux）](docs/manual/01_LINUX.md#入れかた)、Mac は [1章（macOS）](docs/manual/01_MACOS.md#入れかた)を見てください。どちらも端末に1行貼り付けるだけで、取ってくる所から入れ終わりまで進みます。

Ubuntu：

```sh
wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

Mac（コマンドラインの `pokecom-g850`）：

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

ここからは Windows の手順です。

1. [リリース](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases)から、インストーラー（`-setup.exe`）か zip を入手します。Windows x64 用で、.NET などを別に入れる必要はありません。リリースの本文に各ファイルの SHA-256 を載せています。ダウンロードしたファイルが本物かは、PowerShell の `Get-FileHash <ファイル名>` で出る値と比べて確かめられます。署名をしていないので、Windows 11 の「スマート アプリ コントロール」がオンだと起動しません。オフにしてから使ってください（[手順](docs/manual/01_WINDOWS.md#スマート-アプリ-コントロールがオンのとき)）。
2. 実機から吸い出した ROM を、データフォルダの `rom` に置きます。右クリックのメニューの「データフォルダを開く」で開けます（インストーラーで入れたときは `%LocalAppData%\PockeComG850\rom`、zip のときは `PC-G850.exe` の横の `rom`）。
3. 起動して、`MEMORY CLEAR O.K.?` に Y で答えれば使えます。

ソースからビルドするときは、下の「ビルド」を見てください。

## 外観

外観は「設定」の「本体の外観」で、開いている ROM が動かす液晶の作りに合うものから選びます。

| ROM | 選べる外観 |
|---|---|
| PC-G850 系 | PC-G850・PC-G850S・PC-G850V・PC-G850VS（色と型番が変わる） |
| PC-E200・E220・G802・G813（字の升にすき間のある液晶） | PC-E200・PC-E220・PC-G801・PC-G802・PC-G803・PC-G805・PC-G811・PC-G813・PC-G820(S)・PC-G830(S) |
| PC-G815（すき間のない液晶） | PC-G815 |

選んだ外観は ROM ごとに覚えます。初めて開く ROM は、型番の分かるもの（G813・G815・G802・E220）はその外観になり、ほかは同じ液晶の作りで最後に選んだ外観になります。
PC-G801・G803・G805・G811・G820・G830 は ROM がないため、写真から描いた外観です（G801・G811 は PC-G802 と、G803・G805・G820・G830 は PC-G813 と同じ形の本体）。

## ROM

**ROM は含まれていません。** お手持ちの実機から吸い出して、データフォルダの `rom`（zip とビルドでは `PC-G850.exe` の横、インストーラーでは `%LocalAppData%\PockeComG850\rom`）に置いてください。
起動時は「ROMを開く」で最後に開いた ROM を開きます。その ROM がなければ、`app\rom` の `.rom` か `.bin` のうち、`PC-G850VS.ROM`、`PC-G850V.ROM`、`PC-G850S.ROM`、`PC-G850.ROM` の順（新しい機種から）で最初にあるもの、なければ名前の文字コードの順で最初のものを開きます（コマンドラインと VS Code 拡張も同じ順）。
形式は 16KB の頁を順に並べたもの（PC-G850 は 18 頁、PC-G850S は 19 頁、PC-G850V・G850VS は 22 頁、PC-E200 は 5 頁、PC-E220 は 8 頁、PC-G802・G813・G815 は 16 頁）です。
先頭に g800 の 64 バイトの RAM 初期値（base.bin）が付いていてもかまいません。G850 系では読み飛ばし、RAM の先頭は ROM の起動処理が作ります。E200 系・G813・G815 では、g800 と同じく起動のたびに RAM の先頭へ写します（付いていなければ g800 と同じ値を写します）。
g800 の頁ごとのファイル（`rom00.txt`、`rom01.txt`、… や `.ihx`・`.bin`）は、`rom` フォルダに置けば起動時に1つにつなぎます（[2章](docs/manual/02_ROM.md#頁ごとに分かれた-romg800-の形)）。
PC-E500 シリーズの ROM を開いたときは、このエミュレータ用でないことを知らせます。

## PC のキー

| PC | 本体 |
|---|---|
| 英数字・記号 | そのキー（記号は SHIFT 付きで送る） |
| Enter・BackSpace・Insert・Tab・矢印 | ↵・BS・INS・TAB・カーソル |
| Delete | DEL（SHIFT+INS。PC-E220 は CONST の位置のキー） |
| Esc | ON（BREAK） |
| F1 / F2 | BASIC / TEXT |
| F3・Home | CLS |
| F4 | 2ndF |
| F5 / F6 / F7 | ANS / CONST / MDF |
| F8 / F9 | カナ / CAPS |
| Ctrl+C / Ctrl+V / Ctrl+D | 文字入出力 / 貼り付け / デバッグ |

画面の SHIFT をクリックすると、次のキーまで押したままになります。
E200 系・G813・G815 では、PC のキーは G850 と同じ位置のキーに当たります（例：E220 では F1 が CAL、F2 が BASIC）。

## コマンドラインと MCP

`app\pokecom-g850.exe` は、エミュレータを画面なしで動かすコマンドです。BASIC の 1 行を実行する、プログラムを走らせて画面を受け取る、キーを押して液晶を読む、といったことが端末やスクリプトからできます。`pokecom-g850 mcp` は MCP サーバーで、Claude Code などの AI のツールから同じ操作ができます。

```console
> app\pokecom-g850.exe exec "PRINT 12*34"
PRINT 12*34
                    408.
>
```

- 本体は毎回まっさらな状態から始まり、画面のあるエミュレータの RAM・設定・自動保存には触れません。`--state` で状態を引き継げます。
- PC の速さいっぱいで動きます。「秒」はエミュレータの中の時間です。
- ROM は `--rom`、環境変数 `POKECOM_G850_ROM`、`rom` フォルダ（いまいるフォルダ、`pokecom-g850.exe` のあるフォルダなど）の順に探します。
- コマンドの一覧は `pokecom-g850 help`、1 つの説明は `pokecom-g850 help run` で出ます。終了コードは 0 正常、1 エラー、2 使い方の誤り、3 時間内に終わらなかった、4 BASIC のエラーです。
- 使い方は PC-E500 エミュレータの `pokecom-e500` にそろえています。G850 にないもの（CE-140F、RAM カード）のコマンドはありません。11 ピン通信の `sio-send`・`sio-received` は G850 だけのコマンドです。

## ビルド

Visual Studio の C++ x64 ビルドツールと .NET 10 SDK を使います。

```powershell
./build.ps1   # bin\g850core.dll を作り、app\PC-G850.exe と app\pokecom-g850.exe を出す
./test.ps1    # コアの試験（app\rom の ROM で起動して 1+2 を計算する）、コマンドラインの試験、ウィンドウの試験（--smoke-test）、CALL する番地の推定のベンチ
```

Linux・macOS 版のビルドと、配布物（zip・tar.gz・.deb）の作りかたは [docs/BUILD.md](docs/BUILD.md) にあります。

確認用に、ウィンドウの絵を撮るモードがあります（設定や RAM は保存しません）。出力先のフォルダがなければ作ります。エラーはダイアログを出さず、標準エラーに書いて終了コード 1 で終わります。

```powershell
app\PC-G850.exe --shot app\rom\PC-G850.ROM out.png tap:Y run:1 tap:CLS "type:PRINT 1+2\n" text
```

手順は run:秒、tap:キー、type:文字、press:キー、model:外観、real、save:ファイル、load:ファイル、reset、resetpin（RESET 穴）、view:表示、afterimage（afterimage:real で実機に近い残像）、flush、program:ファイル（プログラム読込。BIN は program:ファイル@番地）、programrun:ファイル（読み込んで実行）、export:ファイル（BASIC保存）、ram:ファイル（RAM を書き出す）、sound:秒、text（液晶の文字を出す）です。

## ドキュメント

| ファイル | 内容 |
|---|---|
| [docs/manual/README.md](docs/manual/README.md) | マニュアルの目次（Windows・Linux・macOS、使い方、コマンドライン、MCP、困ったとき、11 ピン通信） |
| [app/manual/index.html](app/manual/index.html) | 画像付きの取扱説明書（ツールバーの「使い方」で開きます） |
| [docs/BUILD.md](docs/BUILD.md) | ビルド、テスト、配布物の作りかた、コードの構成 |
| [docs/CHANGELOG.md](docs/CHANGELOG.md) | 変更履歴 |

## ライセンス

詳細な由来は [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) にまとめています。SHARP、PC-G850 などの名称は各権利者の商標です。本プロジェクトはシャープ株式会社とは無関係です。
