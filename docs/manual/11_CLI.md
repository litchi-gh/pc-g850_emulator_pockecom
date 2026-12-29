# 11. コマンドライン（pokecom-g850）

`pokecom-g850` はエミュレータを画面なしで動かすコマンドです。BASIC の1行を実行する、プログラムを走らせて結果を受け取る、キーを押して液晶を読む、といったことが、端末・スクリプト・自動テストからできます。

```console
> pokecom-g850 exec "PRINT 12*34"
PRINT 12*34
                    408.
>
```

- 実機の ROM がそのまま動きます。画面のあるエミュレータと同じ本体（`g850core.dll`）です。
- PC の速さいっぱいで動きます。「秒」はすべてエミュレータの中の時間です。
- 本体は毎回まっさらな状態から始まります。起動すると `MEMORY CLEAR O.K.?` に Y で答え、BASIC の RUN の表示にします。**画面のあるエミュレータの RAM・設定・自動保存には触れません。**

## 用意するもの

`pokecom-g850.exe` は、[リリース](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases)のインストーラーと `PC-G850-Emulator-<バージョン>-win-x64.zip` に入っています。コマンドラインだけの `pokecom-g850-<バージョン>-win-x64.zip` もあります（[1章](01_WINDOWS.md)）。ソースから `build.ps1`（[1章](01_WINDOWS.md#ソースからビルドする)）でビルドすると、`app\pokecom-g850.exe` ができます。どこからでも呼べるようにするには、そのフォルダを PATH に加えるか、フルパスで呼びます。この章の例では `pokecom-g850` と書いています。

### ROM の探し方

次の順に探し、見つかったものを使います。

1. `--rom` で指定したファイル
2. 環境変数 `POKECOM_G850_ROM` のファイル
3. `rom` フォルダの中。いまいるフォルダの `rom`、`pokecom-g850.exe` のあるフォルダの `rom`、`%LocalAppData%\PockeComG850\rom` の順に見て、ROM のある最初のフォルダを使います。その中に `PC-G850VS.ROM`、`PC-G850V.ROM`、`PC-G850S.ROM`、`PC-G850.ROM` の順（新しい機種から）で最初にあるものを、なければ名前を文字コードの順（大文字と小文字を区別する順）に並べて最初のものを使います。VS Code 拡張の `g850` コマンドと、画面のあるエミュレータが初めて起動するときも、同じ順で選びます（`app\rom` に `PC-G850VS.ROM` があれば、どれもそれを使います）

`rom` フォルダの中では、拡張子が `.rom` か `.bin` で、大きさが 16KB の倍数（32KB 以上。先頭に 64 バイトが付いていてもよい）のファイルを ROM とみなします。PC-E500 シリーズの ROM は除きます。g800 の頁ごとのファイル（`rom00.txt` など）は、つないだ `joined.rom` を作ってそれを使います（[2章](02_ROM.md#頁ごとに分かれた-romg800-の形)）。

`pokecom-g850 roms` で、見つかった ROM の一覧が出ます。`pokecom-g850 info` で、使っている ROM が分かります。

```console
> pokecom-g850 info
ROM: PC-G850VS.ROM, 22 pages (G850V/VS)
Clock: 8 MHz
RAM: 32KB
Power: on
Symbols: RUN CAPS DEG
Machine-code area: none
Free for BASIC: 30179 bytes
Emulated time: 2.7 s
```

## 基本の使い方

```
pokecom-g850 <コマンド> [引数] [オプション]
```

`pokecom-g850 help` で一覧、`pokecom-g850 help <コマンド>` でくわしい説明が出ます。全部のコマンドは [12章](12_CLI_REFERENCE.md)にあります。

### BASIC の1行を実行する：exec

```console
> pokecom-g850 exec "PRINT 1+2"
PRINT 1+2
                      3.
>
```

終わると、液晶の文字を表示します。`>` が出たとき、エラーが出たとき、`A=5` や `1+2` のように答えを右に寄せて出したまま画面が変わらないときを、終わりと見なします。

### プログラムを走らせる：run

```console
> type sq.bas
10 INPUT "N=";N
20 FOR I=1 TO N
30 PRINT I;I*I
40 NEXT I
50 PRINT "OK"

> pokecom-g850 run sq.bas --input 3
N=3
1.1.
2.4.
3.9.
OK
>
```

- `--input` は `INPUT` に答える文字です。何行か答えるときは `\n` で区切ります（`--input "3\n5"`）。
- 液晶には最後の6行（PC-E200 系・PC-G813・PC-G815 の ROM では4行）しか残りません。
- ファイル名を `-` にすると、標準入力から読みます。`--program "10 PRINT 1\n20 PRINT 2"` で、直接書くこともできます。
- BASIC のテキスト（UTF-8 か Shift_JIS）、BIN（`.bin`）、Intel HEX（`.ihx`、`.hex`）、本体の C・アセンブラのソース（`.c`、`.asm`。TEXT に入れてビルドしてから動かす。[12章](12_CLI_REFERENCE.md)）を読めます。BASIC は画面のあるエミュレータの「プログラム読込」と同じく、RAM へ直接入れます。
- `--seconds` で、終わるのを待つ時間（既定は60秒）を決めます。

### 状態を引き継ぐ：--state

1回ごとに本体が作り直されるので、続きから動かすには `--state` を付けます。ファイルがあればその状態から始め、終わりの状態を書き戻します（なければ作ります）。

```console
> pokecom-g850 run --program "10 A=5" --state work.g850state
RUN
>
> pokecom-g850 exec "PRINT A" --state work.g850state
PRINT A
                      5.
>
```

状態ファイルは、画面のあるエミュレータの「ステータス保存」「ステータス読込」と同じ形式です。

### まとめて動かす：script

1行に1つのコマンドを書いたファイルを、同じ本体で順に実行します。

```console
> type demo.txt
# 1行に1コマンド。# から後は読み飛ばします
load sq.bas
type "RUN\n"
wait-text "N="
type "4\n"
wait 2
screen --png demo.png

> pokecom-g850 script demo.txt
```

- 空白で区切ります。空白を含む語は `"..."` でくくり、その中の `"` は `""` と書きます（`load --program "10 PRINT ""DONE"""`）。
- `type`・`run`・`load` の文字では、`\n` が改行です。
- エラーが出た行で止まり、行番号とエラーを表示します。コマンドが 0 でない終了コードを返したときも、そこで止まります。
- ファイル名を `-` にすると標準入力から読みます。
- `start`（まっさらな本体を起動し直す）、`key-down`・`key-up`（キーを押したままにする・離す）は、スクリプトと MCP だけで使えます。

### 画面と音を残す

```console
> pokecom-g850 exec "PRINT 1" --png lcd.png
> pokecom-g850 screen --png lcd.png --scale 2
> pokecom-g850 record beep.wav --line "BEEP 3"
```

`--png` は終わりの液晶を PNG に、`record` は音（BEEP）を WAV に残します。液晶の PNG は、1ドットを `--scale` のピクセル（既定は 4）で描きます。PC-G850 系は 144×48 ドット、ほかは 144×32 ドットです。

## どのコマンドにも付けられるオプション

| オプション | 内容 |
|---|---|
| `--rom <ファイル>` | ROM |
| `--state <ファイル>` | この状態から始め、終わりの状態を書き戻す（なければ作る） |
| `--png <ファイル>` | 終わりの液晶を PNG に保存する |
| `--json` | JSON で答える |
| `--lang ja` / `--lang en` | メッセージの言語（省くと Windows の表示言語） |
| `--help` | 説明を表示する |

## 結果を受け取る

### 終了コード

| コード | 意味 |
|---|---|
| 0 | 正常 |
| 1 | エラー（ファイルがない、ROM が見つからない、キーの名前が違うなど） |
| 2 | 使い方の誤り（知らないコマンド・オプション、引数が足りないなど） |
| 3 | 時間内に終わらなかった（実行中か、入力待ち） |
| 4 | BASIC のエラー |

BASIC のエラーは、液晶の `ERROR 10` や `ERROR 10 IN 20` の行で見分けます。

```console
> pokecom-g850 exec "PRIMT 5"
PRIMT 5
ERROR 10
BASIC のエラー: ERROR 10
> echo $LASTEXITCODE
4
```

正常な結果と画面は標準出力へ、うまくいかなかった理由は標準エラー出力へ出します。

### JSON

```console
> pokecom-g850 run sq.bas --input 3 --json
{"code":0,"text":"","screen":["N=3","1.1.","2.4.","3.9.","OK",">"],"symbols":["RUN","CAPS","DEG"]}
```

| 項目 | 内容 |
|---|---|
| `code` | 終了コードと同じ数 |
| `text` | 結果やエラーの説明 |
| `screen` | 液晶の行（画面を見せるコマンドだけ） |
| `symbols` | 点いている表示シンボル（`RUN`・`PRO`・`BUSY`・`CAPS`・`DEG` など） |

`script` に `--json` を付けると、1コマンドごとに1行の JSON を出します。

## 例

### 機械語を置いて呼ぶ

```
# ml.txt：機械語の領域を 100h バイト確保し、3 バイトを書いて呼ぶ
reserve 100
poke 100 "3E 41 C9"
exec "CALL &H100"
registers
```

```console
> pokecom-g850 script ml.txt
```

BIN や Intel HEX のファイルは `run` と `load` でも読めます。機械語の領域の外にかかるときは、そこまで領域を確保してから書きます。

```console
> pokecom-g850 run code.ihx --call 100
CALL &H0100
>
機械語の領域を 0100-0102 に確保し、0100-0102 に書き込みました。 CALL &H0100 で実行しました。
```

BIN は `--address` で書く番地を指定します。`--call` も BASIC のプログラムの `CALL &H…` もないときは、読み込むだけで、`CALL` する番地の見当を知らせます。

### ゲームのキーを押し続ける

```
# game.txt
load game.bas
type "RUN\n"
wait 2
key-down RIGHT
wait 1.5
key-up RIGHT
screen --png after.png
```

キーの名前は、英数字、`ENTER` `SPACE` `BS` `INS` `TAB` `LEFT` `RIGHT` `UP` `DOWN` `SHIFT` `BASIC` `TEXT` `CAPS` `KANA` `2ndF` `CLS` `ON/BRK` `OFF` `ANS` `CONST` `MDF` と、ほかのキーの印字（`SIN` `COS` `SQRT` `PI` `M+` `R-CM` `FSE` `DEG` `NPR` など）です。`ON/BRK` は `ON`・`BRK`・`BREAK` とも書けます。`SHIFT+Q` のように `+` でつなぐと、同時に押します。

### ほかの ROM でも試す

```powershell
foreach ($rom in Get-ChildItem roms\*.ROM) {
  pokecom-g850 run test.bas --rom $rom.FullName
  if ($LASTEXITCODE -ne 0) { break }
}
```

---

[← 10. 保存とリセット](10_SAVE.md) ｜ [目次](README.md) ｜ [12. pokecom-g850 のコマンド一覧 →](12_CLI_REFERENCE.md)
