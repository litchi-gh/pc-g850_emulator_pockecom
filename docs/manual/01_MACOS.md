# 1. macOS で使う（コマンドライン）

Mac では画面のあるエミュレータの代わりに、コマンドラインの `pokecom-g850` が使えます。[11章](11_CLI.md)のコマンドと、AI のツールから使う [MCP サーバー](13_MCP.md)は、Windows・Linux と同じです。

配布物は GitHub の Mac（GitHub Actions）で作り、起動と署名までを確かめています。**Mac の実機ではまだ確かめていません。**

## 動作環境

| 項目 | 内容 |
|---|---|
| OS | macOS 15 以降（14 でも動く見込み） |
| CPU | Apple シリコン、Intel |
| 入れておくもの | なし（.NET のランタイムを同梱しています） |

## 入れかた

「ターミナル」（「アプリケーション」→「ユーティリティ」）を開いて、次の1行を貼り付けます。いちばん新しいバージョンを GitHub から取って、入れ終わりまで進みます。新しくするときも同じ行をもう一度実行します（ROM はそのまま残ります）。

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

`curl -fsSL アドレス` が、インストール用のスクリプト `install.sh` を GitHub から取り、`| sh` がそれを実行します。オプションは `| sh -s --` の後ろに書きます。自分の ROM（例 `~/PC-G850V.ROM`）も一緒に置くなら、次のようにします。

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh -s -- --rom ~/PC-G850V.ROM
```

中身を見てから実行したいときは、次のように分けます。

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh > install.sh
less install.sh
sh install.sh
```

| コマンド | 何をするか |
|---|---|
| `curl -fsSL アドレス > install.sh` | スクリプトを取って、いまいるフォルダに保存する |
| `less install.sh` | 中身を見る（`q` で終わる） |
| `sh install.sh` | 実行する |

| オプション | 意味 |
|---|---|
| `--rom ファイル` | 自分の ROM を `rom` フォルダにコピーする |
| `--emulator ファイル` | 取ってくる代わりに、手元の `.tar.gz` を使う |

### 入るもの

| もの | 場所 |
|---|---|
| `pokecom-g850` と `libg850core.dylib`（同じフォルダに置いたままにします） | `~/pockecom/Emulator-G850` |
| `pokecom-g850` と打つためのファイル | `~/.local/bin/pokecom-g850` |
| ROM | `~/pockecom/Emulator-G850/rom` |

- `sudo` を付けずに実行します。自分のフォルダだけに入れるので、管理者の権限は要りません。Apple シリコンか Intel かは、スクリプトが調べます。
- `~/.local/bin` が PATH（コマンドを探すフォルダの一覧）になければ、スクリプトが `~/.zshrc` に1行足します。**新しいターミナルを開くと**、`pokecom-g850` が打てるようになります。
- `~/pockecom` を別の場所にするには、`POCKECOM_HOME=フォルダ sh install.sh` のように書きます。
- ブラウザで取ったファイルには macOS の「実行の制限」の印が付きます（Apple の公証を受けていないため）。`--emulator` で入れれば、スクリプトが外します。`.tar.gz` を自分で展開して使うときは、そのフォルダで一度 `xattr -dr com.apple.quarantine .` を実行します。

入ったかどうかを確かめます。

```sh
pokecom-g850 version
pokecom-g850 roms
```

| コマンド | 何をするか | 正しいとき |
|---|---|---|
| `pokecom-g850 version` | バージョンを表示する | `0.1.0` など |
| `pokecom-g850 roms` | 見つかった ROM を並べる | 自分の ROM が出る |

### 更新する

`pokecom-g850` は新しいバージョンが出ても知らせません。[リリース](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases)で新しいバージョンが出ているのを見たら、[入れかた](#入れかた)の1行をもう一度実行します。いちばん新しいバージョンを取って、今のものに上書きします。`rom` に置いた ROM はそのまま残ります。

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

`pokecom-g850 version` で、新しいバージョンになったことを確かめます。AI のツールから使っているときは、そのツールを開き直すと新しい `pokecom-g850` が使われます。

### アンインストール

```sh
rm -r ~/pockecom/Emulator-G850
rm ~/.local/bin/pokecom-g850
```

`rm -r フォルダ` はフォルダを中身ごと、`rm ファイル` はファイルを消します。`rom` に置いた ROM も消えるので、先に移してください。

## ROM を置く

`--rom` を付けて入れたときは、もう置いてあります。あとから置くときは、[実機から吸い出した ROM](02_ROM.md) を次のどれかに置きます。

- `pokecom-g850` のあるフォルダの `rom`（`~/pockecom/Emulator-G850/rom`）
- `~/Library/Application Support/PockeComG850/rom`
- いまいるフォルダの `rom`

自分の ROM が `~/PC-G850V.ROM`（ホーム）にある例です。`cp 元 先` はファイルをコピーします。

```sh
cp ~/PC-G850V.ROM ~/pockecom/Emulator-G850/rom/
```

`pokecom-g850 roms` で見つかった ROM の一覧が出ます。

```sh
pokecom-g850 roms
pokecom-g850 exec "PRINT 12*34"
```

別の場所の ROM は `--rom` か環境変数 `POKECOM_G850_ROM` で指定します。

```sh
pokecom-g850 exec "PRINT 1+2" --rom ~/PC-G850V.ROM
```

## 次に読む章

- [11章 コマンドライン](11_CLI.md)
- [13章 MCP サーバー](13_MCP.md)

---

[目次](README.md) ｜ [2. ROM を用意する →](02_ROM.md)
