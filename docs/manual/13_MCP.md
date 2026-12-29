# 13. MCP サーバー（AI から使う）

`pokecom-g850 mcp` は、AI のツール（Claude Code、Claude Desktop、VS Code など）からエミュレータを操作するための MCP サーバーです。AI が BASIC のプログラムを書き、実際に動かし、液晶を見て直す、といった使い方ができます。

[MCP](https://modelcontextprotocol.io/)（Model Context Protocol）は、AI のツールに外の道具をつなぐための共通の取り決めです。

```mermaid
flowchart LR
  U["使う人"] --> C["AI のツール<br/>(MCP クライアント)"]
  C -- "標準入出力<br/>JSON-RPC" --> P["pokecom-g850 mcp<br/>(MCP サーバー)"]
  P --> E["エミュレータの本体<br/>(実機の ROM)"]
```

- 通信は標準入出力だけです。1行に1つの JSON-RPC のメッセージを読み書きします。ネットワークのポートは開きません。
- [12章](12_CLI_REFERENCE.md)の操作がすべて MCP のツールになっています（`script` と `mcp` を除く 29 個）。
- 本体は1台です。最初に使われたときに起動し、AI のツールが終わるまで同じ本体を使い続けます。
- 画面のあるエミュレータの RAM・設定には触れません。開いているウィンドウを操作するものではありません。

## 用意するもの

1. `pokecom-g850.exe`（[11章](11_CLI.md#用意するもの)）
2. ROM（[ROM の探し方](11_CLI.md#rom-の探し方)）。AI のツールが思わぬフォルダでサーバーを起動することがあるので、**環境変数 `POKECOM_G850_ROM` か `--rom` で場所をはっきり指定する**のが確実です

先に、端末で動くことを確かめておきます。

```console
> C:\Tools\PockeComG850\app\pokecom-g850.exe exec "PRINT 1+2" --rom C:\Tools\PockeComG850\app\rom\PC-G850V.ROM
PRINT 1+2
                      3.
>
```

この章の例では、ビルドした `app` フォルダを `C:\Tools\PockeComG850\app` に置いたことにしています。自分の場所に読み替えてください。

## つなぎかた

どのツールでも、決めることは3つだけです。

| 項目 | 値 |
|---|---|
| コマンド | `pokecom-g850.exe` のフルパス（JSON では `\` を2つ書きます） |
| 引数 | `mcp` と、要るオプション（`--rom` など） |
| 種類 | stdio（標準入出力） |

### Claude Code

```powershell
claude mcp add pokecom-g850 -- C:\Tools\PockeComG850\app\pokecom-g850.exe mcp --rom C:\Tools\PockeComG850\app\rom\PC-G850V.ROM
```

プロジェクトで共有するなら、フォルダに `.mcp.json` を置きます。

```json
{
  "mcpServers": {
    "pokecom-g850": {
      "command": "C:\\Tools\\PockeComG850\\app\\pokecom-g850.exe",
      "args": ["mcp"],
      "env": { "POKECOM_G850_ROM": "C:\\Tools\\PockeComG850\\app\\rom\\PC-G850V.ROM" }
    }
  }
}
```

`/mcp` でつながっているかを確かめられます。

### Claude Desktop

設定の「開発者」から設定ファイル（`%APPDATA%\Claude\claude_desktop_config.json`）を開き、`mcpServers` に書き加えて、起動し直します。

```json
{
  "mcpServers": {
    "pokecom-g850": {
      "command": "C:\\Tools\\PockeComG850\\app\\pokecom-g850.exe",
      "args": ["mcp"],
      "env": { "POKECOM_G850_ROM": "C:\\Tools\\PockeComG850\\app\\rom\\PC-G850V.ROM" }
    }
  }
}
```

### VS Code（GitHub Copilot など）

`.vscode/mcp.json` に書きます。

```json
{
  "servers": {
    "pokecom-g850": {
      "type": "stdio",
      "command": "C:\\Tools\\PockeComG850\\app\\pokecom-g850.exe",
      "args": ["mcp"],
      "env": { "POKECOM_G850_ROM": "C:\\Tools\\PockeComG850\\app\\rom\\PC-G850V.ROM" }
    }
  }
}
```

### そのほかのツール

標準入出力（stdio）の MCP サーバーを登録できるツールなら、同じ3つを設定すれば使えます。MCP のプロトコルのバージョンは `2025-06-18`・`2025-03-26`・`2024-11-05` に対応しています。

## 使ってみる

つないだら、ふつうの言葉で頼みます。

| 頼みごと | AI が使うツール |
|---|---|
| 「PC-G850 の BASIC で素数を求めるプログラムを書いて、動かして」 | `run` |
| 「この game.bas を読み込んで、右キーを2秒押したときの画面を見せて」 | `load`、`type`、`key_down`、`wait`、`key_up`、`screen` |
| 「0100 から 64 バイトを見せて」 | `memory` |
| 「この HEX を読み込んで、CALL した後のレジスタを見せて」 | `load`、`exec`、`registers` |

### うまく頼むこつ

- **液晶は6行（PC-E200 系・PC-G813・PC-G815 は4行）しかない。** 本体は同じものを使い続けるので、結果を変数に入れておき、あとで `exec` で `PRINT` させることもできます。
- **`INPUT` のあるプログラムは答えも伝える。** `run` の `input` に入ります。
- **図形は絵で見せる。** `screen` に `picture` を付けると、液晶のドットを PNG で返します。
- **入力待ちや無限ループは時間切れで返る。** `seconds` を延ばすか、`key` で `ON`（BREAK）を押させます。
- **やり直しの前に状態を残す。** `save_state` と `load_state` で、同じ所から何度でも試せます。

## ツールの一覧

引数は [12章](12_CLI_REFERENCE.md)と同じです。MCP では、名前の `-` が `_` になります（`wait-text` は `wait_text`）。

| 分類 | ツール |
|---|---|
| 本体 | `start` `info` `configure` `reset` `all_reset` `save_state` `load_state` `roms` |
| プログラム | `run` `load` `program` `exec` `reserve` |
| キーと画面 | `type` `key` `key_down` `key_up` `wait` `wait_text` `screen` |
| 音 | `record` |
| CE-126P | `printed` `paper_cut` |
| 11 ピンの SIO | `sio_send` `sio_received` |
| デバッグ | `registers` `set_register` `memory` `poke` `ram_map` `load_bin` `save_bin` |

### 返ってくるもの

```
Screen:
RUN
                     25.
>
Symbols: RUN CAPS DEG
```

- 画面を見せるツールは、液晶の文字と、点いている表示シンボルを返します。
- `screen` に `picture: true` を付けると、PNG の画像も付きます。
- 失敗すると `isError` が付き、理由が文字で返ります。サーバーは止まりません。
- 標準入力は通信に使うので、`file` に `-` は使えません。プログラムは `program` に直接書きます。

### 番地とバイト列の書き方

番地は16進の文字列で書きます（`"100"`、`"&H100"`、`"0x100"`）。バイト列は `"3E 41 C9"` のように書きます。

## ファイルの扱い

サーバーは起動した利用者の権限で動きます。ツールの引数にファイル名を書けば、その利用者が読み書きできるファイルを読み書きします（`run`・`load`・`load_bin` のファイル、`save_state`・`save_bin`・`record`・`program` の `to`、`screen` の `png` など）。

多くの AI のツールは、ツールを使う前に確認を出します。初めのうちは確認を出したまま使うことを勧めます。

## つながらないとき

| 症状 | 見るところ |
|---|---|
| サーバーが起動しない | コマンドのパスを端末で実行できるか |
| 「ROM が見つかりません」 | `POKECOM_G850_ROM` か `--rom` をフルパスで指定したか |
| ツールが出てこない | ツールの設定を読み直したか（多くは再起動が要ります） |
| 画面が変わらない | 前のプログラムが動いたままでないか。`key` で `ON`（BREAK）、または `start` でまっさらにします |
| 自分で通信を見たい | 下のように、1行の JSON を流せます |

```powershell
@'
{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}
{"jsonrpc":"2.0","method":"notifications/initialized"}
{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"run","arguments":{"program":"10 PRINT 5*5"}}}
'@ | pokecom-g850 mcp
```

`run` の答えは次のようになります。

```json
{"jsonrpc":"2.0","id":2,"result":{"content":[{"type":"text","text":"Screen:\nRUN\n                     25.\n>\nSymbols: RUN CAPS DEG"}]}}
```

---

[← 12. pokecom-g850 のコマンド一覧](12_CLI_REFERENCE.md) ｜ [目次](README.md) ｜ [14. 困ったとき →](14_TROUBLESHOOTING.md)
