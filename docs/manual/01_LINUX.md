# 1. Linux（Ubuntu）で使う

Linux では、Windows 版と同じ画面・同じ操作のエミュレータ（`PC-G850`）と、コマンドライン・MCP サーバー（`pokecom-g850`、[11章](11_CLI.md)）が動きます。ROM の扱い、データのフォルダ、保存するファイルの形式も Windows 版と同じです。

この章の内容は、WSL の Ubuntu 26.04（x86-64、画面は WSLg）で確かめました。Ubuntu をじかに入れた PC では、まだ確かめていません。

## 動作環境

| 項目 | 内容 |
|---|---|
| OS | Ubuntu 24.04 以降（x86-64）。それより古いもの（22.04 など）では、エミュレータの中核が要る glibc がなく、ROM を開けません。確かめたのは WSL の Ubuntu 26.04 |
| .NET | 配布物に入っているので、入れなくてかまいません |
| ライブラリ | X11 の `libICE.so.6` と `libSM.so.6` が要ります。WSL の Ubuntu 26.04 には入っておらず、ないと `PC-G850` は起動しません。`sudo apt install libice6 libsm6` で入れます（`pokecom-g850` には要りません） |
| フォント | 日本語の表示に、日本語のフォント（Noto Sans CJK JP か IPA ゴシック）を使います。ないと、日本語が「□」になります |
| 録画 | ツールバーの「録画」は ffmpeg を使います。`sudo apt install ffmpeg` で入れます（[5章](05_WINDOW.md#録画)。ほかの機能には要りません） |

## 配布物

[リリース](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases)に、次の 2 つがあります。どちらにも ROM は入っていません。

| ファイル | 中身 |
|---|---|
| `PC-G850-Emulator-<版>-linux-x64.tar.gz` | `PC-G850`、`pokecom-g850`、コアと画面のライブラリ、ライセンス、`README.txt`、`manual`、空の `rom` |
| `pc-g850-emulator_<版>_amd64.deb` | 同じものを `/opt/pc-g850` に入れる .deb。作るところまでは確かめましたが、`apt` で入れて動かすところは、まだ確かめていません |

ソースから作ることもできます。g++ と .NET 10 SDK を使います（[ビルドとテスト](../BUILD.md)）。`dist/` に同じ 2 つができます。

```sh
cd Emulator
sh tools/package-linux.sh
```

## 入れかた

端末を開いて、次の1行を貼り付けます。いちばん新しいバージョンを GitHub から取って、入れ終わりまで進みます。管理者の権限は要りません。新しくするときも同じ行をもう一度実行します（ROM・設定・RAM・状態はそのまま残ります）。

```sh
wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

`wget -qO- アドレス` が、インストール用のスクリプト `install.sh` を GitHub から取り、`| sh` がそれを実行します。オプションは `| sh -s --` の後ろに書きます。自分の ROM（例 `~/PC-G850V.ROM`）も一緒に `rom` フォルダにコピーするなら、次のようにします。

```sh
wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh -s -- --rom ~/PC-G850V.ROM
```

| オプション | 内容 |
|---|---|
| `--rom ファイル` | 自分の ROM を `rom` フォルダにコピーする |
| `--deb` | `.deb` で入れる（管理者のパスワードを聞かれる。足りないライブラリも一緒に入る） |
| `--emulator ファイル` | 取ってくる代わりに、手元の `.tar.gz`（`--deb` なら `.deb`）を使う |

自分で作った配布物は、`--emulator` で渡します。

```sh
sh install.sh --emulator dist/PC-G850-Emulator-0.3.2-linux-x64.tar.gz --rom ~/PC-G850V.ROM
```

| 入るもの | 場所 |
|---|---|
| プログラム、ROM、設定・RAM・状態 | `~/pockecom/Emulator-G850`（`POCKECOM_HOME=フォルダ` で `~/pockecom` を変えられる） |
| 端末のコマンド `pc-g850`・`pokecom-g850` | `~/.local/bin` |
| アプリの一覧の「PC-G850 Emulator」 | `~/.local/share/applications/pc-g850.desktop` |

- `~/.local/bin` が PATH になければ、`~/.bashrc` に 1 行足します。新しい端末を開くと、`pc-g850` と `pokecom-g850` が打てます。
- 足りないライブラリがあれば、終わりに名前を出します。
- もう一度実行すると、プログラムだけを新しくします。ROM・設定・RAM・状態は残ります。

入れずに、`.tar.gz` を好きなフォルダに展開して `./PC-G850` で動かすこともできます。そのときのデータは、展開したフォルダの `rom` と `state` です。

## 起動する

```sh
pc-g850                      # 「ROMを開く」で最後に開いた ROM、なければ rom フォルダの ROM で起動する
pc-g850 ~/PC-G850V.ROM       # その ROM で起動する
pokecom-g850 version         # コマンドラインの版を出す
```

データのフォルダ（`rom` と `state`）は、プログラムと同じフォルダです。`.deb` で入れたものは、利用者ごとの `~/.local/share/PockeComG850` を使います（目印のファイル `PockeComG850.installed` があるときの決まりで、Windows 版のインストーラーと同じ作り）。

操作は [3章](03_FIRST_STEPS.md) からの説明のとおりです。

## 更新とアンインストール

新しいバージョンが出ると、ツールバーに「新しいバージョン」のボタンが出ます（1日に1回まで GitHub に問い合わせます。「設定」の「起動時に新しいバージョンを確認する（1日に1回）」で止められます。右クリックのメニューの「新しいバージョンを確認...」でいつでも確認できます）。ROM・設定・RAM・状態は、更新してもそのまま残ります。

[入れかた](#入れかた)の `install.sh` で（`--deb` なしで）入れたときは、ボタンを押して出るお知らせの「インストール」で更新できます。エミュレータが新しい `PC-G850-Emulator-<版>-linux-x64.tar.gz` をダウンロードし、リリースのものと同じかを SHA-256 で確かめ、そのリリースの `install.sh` で今のフォルダに上書きしてから起動し直します。

`--deb` で入れたときは、お知らせに更新のコマンドが出て、「コマンドをコピー」でコピーできます。`.tar.gz` を自分で展開して使っているときは、お知らせからはリリースのページを開くだけです。手で更新するときは、次のようにします。

1. エミュレータを終了します。
2. [入れかた](#入れかた)の1行をもう一度実行します。いちばん新しいバージョンを取って、今のものに上書きします。

   ```sh
   wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
   ```

   `--deb` で入れたときは、`--deb` を付けます。

   ```sh
   wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh -s -- --deb
   ```

3. `pokecom-g850 version` で、新しいバージョンになったことを確かめます。

消すときは、次のようにします。`--deb` なしで入れたときはデータも消えるので、ROM などを先に移してから実行してください。

```sh
rm -r ~/pockecom/Emulator-G850
rm ~/.local/bin/pc-g850 ~/.local/bin/pokecom-g850 ~/.local/share/applications/pc-g850.desktop
```

`--deb` で入れたときは、こちらです。データ（`~/.local/share/PockeComG850`）は残ります。

```sh
sudo apt remove pc-g850-emulator
```

## 確かめたこと

WSL の Ubuntu 26.04 で、次のことを確かめました。

- 起動して、メモリの初期化に Y で答え、`PRINT 1+2` で `3.` が出る。
- PC-G850 系・E200 系・G813・G815 の ROM で起動し、外観（PC-G850・G850S・G850V・G850VS、PC-E200・E220・G801・G802・G803・G805・G811・G813・G820・G830、PC-G815）が Windows 版と同じ絵で描かれる。
- 「画面だけ」「本体だけ」の表示と、液晶のリアル表示。
- 「設定」「画面」「文字入出力」「コントローラー」「デバッグ」「機械語の領域」「11ピン通信（SIO）」「BIN書込み」「BIN書出し」のウィンドウが開く。
- BASIC のプログラムの読み込みと RUN、BASIC保存（書き出したファイルは、Windows 版と同じく行の終わりが CR LF）。
- `--smoke-test` の試験が、Windows 版と同じ項目で全部通る：機械語の読み込み（機械語の領域の確保、CALL する番地の推定と CALL）、「機械語の領域」の窓、デバッグのメモリマップと BIN・Intel HEX の書込み・書出し、11 ピン通信（本体 → PC の `PRINT #1`、PC → 本体のモニタの `R`）、右クリックのメニューの「機械語の領域...」「11ピン通信（SIO）...」、ステータスバーの「機械語」「SIO」の欄。
- 自動保存：`state` に、ROM ごとの RAM と状態ができる。
- 音の出力がない WSL では、ステータスバーに「音声出力を開けません」と出て、そのまま動く。
- `pokecom-g850` で `exec 'PRINT 1+2'` の答えが `3.` になる。

## 確かめていないこと

次のことは、まだ確かめていません。

- 音が出ること（音は ALSA の既定の出力に出す作り）
- PC のキーボードとマウスで操作すること、ファイルを選ぶ画面、ウィンドウの移動と大きさの変更
- コントローラー（Linux のジョイスティック `/dev/input/js*` を読む作り）
- 11 ピン通信の COM ポート（USB シリアルのケーブルなど。[15章](15_SIO.md#com-ポートにつなぐ実機とつなぐ)）
- テーマの「システムに合わせる」、言語・テーマを変えたときの起動し直し
- `.deb` を `apt` で入れること
- リリースから取って入れること（[入れかた](#入れかた)の1行）と、お知らせの「インストール」での更新

---

[目次](README.md) ｜ [2. ROM を用意する →](02_ROM.md)
