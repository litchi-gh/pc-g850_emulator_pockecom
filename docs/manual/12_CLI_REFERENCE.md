# 12. pokecom-g850 のコマンド一覧

[11章](11_CLI.md)のコマンドをすべて並べています。`pokecom-g850 help <コマンド>` でも見られます。MCP のツール（[13章](13_MCP.md)）も同じもので、名前の `-` は `_` になります。

- `<...>` は必ず要るもの、`[...]` は省けるものです。名前なしで書ける引数も、`--名前 値` の形で書けます。
- かっこの中の数は省いたときの値です。秒はエミュレータの中の時間です。
- 番地とバイト数は16進です（`100`・`&H100`・`0x100`・`$100`・`100H`）。`memory` のバイト数だけは10進です。

## どのコマンドにも付けられるオプション

| オプション | 内容 |
|---|---|
| `--rom <ファイル>` | ROM（省くと `POKECOM_G850_ROM`、または `rom` フォルダのもの） |
| `--state <ファイル>` | この状態から始め、終わりの状態を書き戻す（なければ作る） |
| `--png <ファイル>` | 終わりの液晶を PNG に保存 |
| `--no-printer` | CE-126P をつながない |
| `--json` | JSON で答える |
| `--lang <ja か en>` | メッセージの言語 |
| `--help` | 説明を表示 |

## 本体

### start

```
pokecom-g850 start [rom]
```

まっさらな本体（RAM は空、メモリを初期化したもの）を起動し、BASIC の RUN の表示にします。ほかのコマンドも、必要なら本体を起動するので、やり直したいときや、別の ROM にするときに使います。スクリプトと MCP だけで使えます。

| 引数 | 内容 |
|---|---|
| `rom` | ROM のファイル（省くと今のまま、または探す） |

### info

```
pokecom-g850 info
```

ROM、クロック、電源、点いている表示シンボル、CE-126P と自動電源 OFF の設定、機械語の領域、BASIC の空き、エミュレータの中の経過時間を表示します。

### configure

```
pokecom-g850 configure
```

構成を変えます。本体は動いたままです。

| 引数 | 内容 |
|---|---|
| `--printer` | CE-126P をつなぐ（`on`・`off`。初めは `on`） |
| `--auto-power-off` | 自動電源 OFF（放っておくと約 10 分で切れる）を働かせる（`on`・`off`。初めは `off`） |

### reset

```
pokecom-g850 reset
```

RESET 穴を押します。ROM が `MEMORY CLEAR O.K.?` と聞くので N で答え、データは残ります。

### all-reset

```
pokecom-g850 all-reset [answer]
```

RESET 穴を押し、ROM の `MEMORY CLEAR O.K.?` に答えます。

| 引数 | 内容 |
|---|---|
| `answer` | `yes` で全消去、`no` で残す。省くと、聞かれた所で止まる |

### save-state

```
pokecom-g850 save-state <path>
```

本体の状態をファイルに保存します（画面のあるエミュレータでも読めます）。

| 引数 | 内容 |
|---|---|
| `path` | `.g850state` で終わるファイル名 |

### load-state

```
pokecom-g850 load-state <path>
```

保存した状態に戻します（同じ ROM のもの）。

| 引数 | 内容 |
|---|---|
| `path` | `.g850state` で終わるファイル名 |

### roms

```
pokecom-g850 roms
```

見つかった ROM の一覧を表示します。

## プログラム

### run

```
pokecom-g850 run [file]
```

BASIC のプログラムを入れ替えて実行し、画面を表示します。

機械語（`--address` の番地に書く BIN、または Intel HEX）は、機械語の領域をそこまで確保して書き、`--call` の番地か、確かな番地（Intel HEX の開始番地のレコード、または BASIC のプログラムにあるその範囲への `CALL &H…` が1つのとき）を `CALL` して実行します。どちらもなければ読み込むだけで、中身から推定した `CALL` する番地を知らせます（決め方は [7章](07_PROGRAMS.md#読み込んだら実行する機械語)）。

本体の C（`.c`）とアセンブラ（`.asm`）のソースは TEXT に入れ（C の `#include` のファイルは RAM ディスクへ）、C は 2ndF → TEXT → G でコンパイルして実行し、`*EXIT` が出るまで待ちます。アセンブラは 2ndF → BASIC → A → A でアセンブルし、`complete !` が出るまで待ちます（実行は `exec "CALL &H100"` などで）。このキーは PC-G850 系でだけ使えます。

| 引数 | 内容 |
|---|---|
| `file` | プログラムのファイル：BASIC のテキスト（UTF-8 か Shift_JIS）、BIN（`.bin`）、Intel HEX（`.ihx`、`.hex`）、本体の C（`.c`）かアセンブラ（`.asm`）のソース。`-` は標準入力 |
| `--program` | プログラムの文字。1行に1つの行番号 |
| `--input` | 実行中に打つ文字。`INPUT` 1つに1行 |
| `--address` | BIN を書く番地（16進） |
| `--call` | 機械語を `CALL` する番地（16進） |
| `--seconds` | 終わるのを待つ秒数（60） |

### load

```
pokecom-g850 load [file]
```

プログラムを読み込みます（実行はしません）。エミュレータの「プログラム読込」と同じく、BASIC のテキストは RAM へ直接、BIN は `--address` の番地へ、Intel HEX はファイルの番地へ書きます（機械語の領域をそこまで確保します）。C（`.c`）とアセンブラ（`.asm`）のソースは TEXT に入れます。機械語では、`CALL` する番地も知らせます。

```console
> pokecom-g850 load prog.bin --address 100
機械語の領域を 0100-014B に確保し、0100-014B に書き込みました。 CALL する番地は 0120h のようです（中身からの推定、確かさ：高。ほかの候補：0127h、0129h）。
```

| 引数 | 内容 |
|---|---|
| `file` | ファイル。`-` は標準入力 |
| `--program` | BASIC の文字 |
| `--address` | BIN を書く番地（16進） |
| `--no-reserve` | 機械語の領域の外の機械語でも、領域を確保しない |

### program

```
pokecom-g850 program
```

本体にある BASIC のプログラムをテキストで取り出します。本体は何も変わりません。

| 引数 | 内容 |
|---|---|
| `--to` | 表示の代わりに、このファイルに書く |

### exec

```
pokecom-g850 exec <line>
```

RUN の表示で BASIC の1行を実行します（`PRINT 12*34`、`RUN` など。`LIST` は PRO モードのものです）。動いているプログラムは止めます。

| 引数 | 内容 |
|---|---|
| `line` | 1行（ENTER は要りません） |
| `--seconds` | 終わるのを待つ秒数（60） |

### reserve

```
pokecom-g850 reserve <size>
```

機械語の領域（0100h から。モニタの `USER`）の大きさを決めます（0 で返します）。ファイルと BASIC のプログラムは上へずれて残ります。

| 引数 | 内容 |
|---|---|
| `size` | バイト数（16進） |

## キーと画面

### type

```
pokecom-g850 type <text>
```

今の状態のまま、文字を打ちます（改行は ENTER）。英字は大文字になります。

| 引数 | 内容 |
|---|---|
| `text` | 文字。`\n` が改行 |
| `--seconds` | 打ったあとに動かす秒数（0.5） |

### key

```
pokecom-g850 key <keys...>
```

キーを順に押します。名前は英数字、`ENTER` `SPACE` `BS` `INS` `TAB` `LEFT` `RIGHT` `UP` `DOWN` `SHIFT` `BASIC` `TEXT` `CAPS` `KANA` `2ndF` `CLS` `ON`（BREAK）`OFF` `ANS` `CONST` `MDF` と、ほかのキーの印字です。`SHIFT+Q` のように書くと、SHIFT を押したまま Q を押します。

| 引数 | 内容 |
|---|---|
| `keys` | 押すキー（順に） |
| `--hold` | 1つを押し続ける秒数（0 なら軽く押す） |
| `--seconds` | 押したあとに動かす秒数（0.3） |

### key-down

```
pokecom-g850 key-down <keys...>
```

キーを押したままにします（ゲームのキーなど。間に `wait` を入れます）。スクリプトと MCP だけで使えます。

| 引数 | 内容 |
|---|---|
| `keys` | 押すキー |

### key-up

```
pokecom-g850 key-up [keys...]
```

キーを離します。スクリプトと MCP だけで使えます。

| 引数 | 内容 |
|---|---|
| `keys` | 離すキー。省くと全部 |

### wait

```
pokecom-g850 wait [seconds]
```

本体を動かして待ちます。

| 引数 | 内容 |
|---|---|
| `seconds` | 秒数（1） |

### wait-text

```
pokecom-g850 wait-text <text>
```

画面に文字が出るまで動かします。出なければ終了コードは 3 です。

| 引数 | 内容 |
|---|---|
| `text` | 待つ文字 |
| `--seconds` | 長くて待つ秒数（60） |

### screen

```
pokecom-g850 screen
```

液晶を表示します。読み取った文字（PC-G850 系は 24×6、ほかは 24×4）と点いている表示シンボル、ドットの絵です。

| 引数 | 内容 |
|---|---|
| `--picture` | ドットを PNG でも返す（MCP 用） |
| `--png` | ドットを PNG に保存 |
| `--scale` | 1ドットのピクセル数、1〜16（4） |

## 音

### record

```
pokecom-g850 record <to>
```

動かしながら音（BEEP）を WAV に録ります。BASIC の1行を渡せば、それを実行しながら録ります。

| 引数 | 内容 |
|---|---|
| `to` | WAV のファイル |
| `--line` | 先に実行する BASIC の1行 |
| `--seconds` | 録る秒数（3） |

## CE-126P（プリンタ）

`LPRINT`・`LLIST` の印字は、`run`・`exec` の結果にも「印字:」として付きます。`sio-send`・`sio-received` で PC をつないだあとは印字されません（[16章](16_CE-126P.md)）。

### printed

```
pokecom-g850 printed
```

紙の文字をすべて表示します。

| 引数 | 内容 |
|---|---|
| `--to` | テキストに保存 |
| `--png` | 紙の絵を PNG に保存 |

### paper-cut

```
pokecom-g850 paper-cut
```

紙を切ります（それまでの印字は消えます）。

## 11 ピンの SIO

PC-G850 系、PC-E200 系（PC-E200・PC-E220・PC-G802・PC-G813）、PC-G815 の ROM で使えます。最初に使ったときに、本体の 11 ピンに PC をつなぎます（[15章](15_SIO.md)）。速さと形は本体の設定（TEXT → `Sio` → `Format`）に合わせます。

### sio-send

```
pokecom-g850 sio-send [file]
```

本体に受け取らせるバイトを渡します。本体は、TEXT の `Sio` → `Load`、モニタの `R`（Intel HEX）、`OPEN "COM:"` のあとの `INPUT #1` で受け取ります。本体が受け取れる印（RTS）を出している間に、本体の速さで送ります。

テキストは、改行を本体の設定の行の終わりにし、最後にファイルの終わりのコード（初めは `1Ah`）を付けて送ります。本体の文字（ASCII、半角カナ）にない文字があるときは、送りません。

機械語のファイル（`.bin`・`.hex`・`.ihx`、Intel HEX の行だけの `.txt`）は、モニタの `R` が受ける Intel HEX（1 行 16 バイト、データと終わりのレコードだけ）にして送ります。BIN は `--address` の番地に置きます。ファイルの終わりのコードは、`R` がそれを待つ PC-G850 系にだけ付けます。本体ですること（`USER`、`R`、受け終わりの `INFO:`、実行の `G`）を出します。

| 引数 | 内容 |
|---|---|
| `file` | 送るファイル |
| `--text` | ファイルの代わりに送る文字 |
| `--raw` | 行の終わりもファイルの終わりも変えずに、そのまま送る（機械語も変えない） |
| `--address` | BIN を置く番地（16 進。`100`） |
| `--seconds` | 渡したあとに動かす秒数（0） |

### sio-received

```
pokecom-g850 sio-received
```

本体が送ったもの（TEXT の `Sio` → `Save`、モニタの `W`、`PRINT #1`）を、前に聞いたとき以降の分だけ表示し、忘れます。最後のファイルの終わりのコード（`1Ah`）は文字にしません。

| 引数 | 内容 |
|---|---|
| `--to` | 表示の代わりに、受け取ったバイトをそのままファイルに書く |
| `--hex` | 文字ではなく16進で表示する |

```console
> pokecom-g850 script -
sio-received
run --program "10 OPEN ""COM:"":PRINT #1,""HELLO PC"":CLOSE"
sio-received --hex
（受け取ったものはありません）
RUN
>
0000: 48 45 4C 4C 4F 20 50 43 0D 0A 1A
```

本体は、PC がつながっていないと `PRINT #1` で止まります（送ってよい印の CTS を待つため）。上の例の最初の `sio-received` は、PC をつなぐためのものです。

## デバッグ

### registers

```
pokecom-g850 registers
```

Z80 のレジスタを表示します（PC・SP・A・F とフラグ、BC・DE・HL・IX・IY、裏のレジスタ、I・R・IFF1・IM、ROM の頁）。

### set-register

```
pokecom-g850 set-register <name> <value>
```

Z80 のレジスタに書きます。

| 引数 | 内容 |
|---|---|
| `name` | `A` `F` `BC` `DE` `HL` `IX` `IY` `SP` `PC` `AF'` `BC'` `DE'` `HL'` `I` `R` |
| `value` | 値（16進） |

### memory

```
pokecom-g850 memory <address> [length]
```

CPU から見たメモリを16進で表示します（RAM 0000〜7FFF、その上は ROM）。

| 引数 | 内容 |
|---|---|
| `address` | 先頭の番地（16進） |
| `length` | バイト数（10進）、4096 まで（64） |

### poke

```
pokecom-g850 poke <address> <bytes>
```

RAM（0000〜7FFF）に書きます。

| 引数 | 内容 |
|---|---|
| `address` | 先頭の番地（16進） |
| `bytes` | 書くバイト列（16進、`"3E 41 C9"` など） |

### ram-map

```
pokecom-g850 ram-map
```

RAM の並びを表示します：見出し、機械語の領域、ファイル（1つずつ名前で）、TEXT、BASIC のプログラム、空き、変数、ワークエリア、スタック。デバッグのウィンドウのメモリマップ（[9章](09_DEBUGGER.md#メモリマップ)）と同じものです。

```console
> pokecom-g850 ram-map
0000-00FF    256B  見出し（RST・割り込み）
0100-01FF    256B  機械語の領域
0200-0218     25B  ファイルの見出し
0219-021A      2B  TEXT
021B-021C      2B  BASIC のプログラム
021D-76FF  29.2KB  空き
7700-77FF    256B  ワーク
7800-78CF    208B  変数 A〜Z
78D0-7F4B   1.6KB  ワーク
7F4C-7FFD    178B  スタック
7FFE-7FFF      2B  ワーク（FILETOP）
```

（上は `reserve 100` のあとの例です。`--lang en` で英語の名前になります。）

### load-bin

```
pokecom-g850 load-bin <file> [address]
```

ファイルのバイトを RAM に書きます。BIN は番地へ、Intel HEX はファイルの番地へ（`address` があればそこへずらして）書きます。機械語の領域には触れません。

| 引数 | 内容 |
|---|---|
| `file` | ファイル |
| `address` | 先頭の番地（16進） |

### save-bin

```
pokecom-g850 save-bin <file> <address> <length>
```

メモリの範囲をファイルに保存します。そのままのバイトか、Intel HEX（`--hex`、または名前が `.ihx` か `.hex` で終わるとき。元の番地に読み戻せます）です。

| 引数 | 内容 |
|---|---|
| `file` | ファイル |
| `address` | 先頭の番地（16進） |
| `length` | バイト数（16進） |
| `--hex` | Intel HEX で書く |

## まとめて動かす

| コマンド | 内容 |
|---|---|
| `script <file>` | 1行に1つのコマンドを、同じ本体で順に実行します（`-` は標準入力。[11章](11_CLI.md#まとめて動かすscript)） |
| `mcp` | MCP サーバー（標準入出力。[13章](13_MCP.md)） |
| `help [コマンド]` | 説明 |
| `version` | バージョン（`0.3.2`） |

## 終了コード

| コード | 意味 |
|---|---|
| 0 | 正常 |
| 1 | エラー |
| 2 | 使い方の誤り |
| 3 | 時間内に終わらなかった（実行中か入力待ち） |
| 4 | BASIC のエラー |

---

[← 11. コマンドライン（pokecom-g850）](11_CLI.md) ｜ [目次](README.md) ｜ [13. MCP サーバー（AI から使う） →](13_MCP.md)
