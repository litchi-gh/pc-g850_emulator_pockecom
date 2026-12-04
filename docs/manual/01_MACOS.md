# 1. macOS で使う

macOS 用の配布物を作るスクリプトがあります。中身は、Windows 版と同じ画面のエミュレータ（`PC-G850`）と、コマンドライン・MCP サーバー（`pokecom-g850`、[11章](11_CLI.md)）です。

**この章の手順は、Mac の実機ではまだ確かめていません。**

## 配布物

[リリース](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases)に macOS 用の配布物が付いていれば、それを使えます。ないときは、Mac でソースから作ります。Xcode のコマンドラインツールと .NET 10 SDK を使います（[ビルドとテスト](../BUILD.md)）。

```sh
cd Emulator
sh tools/package-macos.sh
```

`dist/` に、Apple シリコン用の `PC-G850-Emulator-<版>-osx-arm64.tar.gz` と、Intel 用の `PC-G850-Emulator-<版>-osx-x64.tar.gz` ができます。ROM は入っていません。中のプログラムとライブラリは、開発者の名前なしで署名（ad hoc）します。

## 入れかた

`install.sh` が、`.tar.gz` を自分のフォルダに入れます。リリースに macOS 用の配布物があるときは、「ターミナル」で次の1行を実行すると、いちばん新しいものを取って入れます（Apple シリコンか Intel かは自動で選びます）。

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

自分で作った配布物は、`--emulator` で渡します。

```sh
sh install.sh --emulator dist/PC-G850-Emulator-0.1.0-osx-arm64.tar.gz --rom ~/PC-G850V.ROM
```

| 入るもの | 場所 |
|---|---|
| プログラム、ROM、設定・RAM・状態 | `~/pockecom/Emulator-G850` |
| 端末のコマンド `pc-g850`・`pokecom-g850` | `~/.local/bin` |

`.tar.gz` を好きなフォルダに展開して使うこともできます。ブラウザでダウンロードしたものは、初めに一度、そのフォルダで `xattr -dr com.apple.quarantine .` を実行して、macOS の実行の制限を外します（Apple の公証を受けていないため）。

```sh
./PC-G850               # エミュレータ
./pokecom-g850 help     # コマンドライン
```

## 更新する

エミュレータは、Windows・Linux 版と同じく新しいバージョンを知らせます（1日に1回まで。「設定」で止められます）。macOS では、お知らせから更新はできず、「ダウンロードのページを開く」でリリースのページを開くだけです。エミュレータを終了して、[入れかた](#入れかた)のとおり `install.sh` をもう一度実行すると、今のものに上書きします。`rom` に置いた ROM と、設定・RAM・状態はそのまま残ります。

`pokecom-g850 version` で、新しいバージョンになったことを確かめます。AI のツールから使っているときは、そのツールを開き直すと新しい `pokecom-g850` が使われます。

## Windows・Linux 版との違い

作りの上で、次の 2 つが違います。

| 項目 | macOS |
|---|---|
| 音 | 出しません。ステータスバーに「このシステムでは音を出せません」と出ます |
| コントローラー | 読みません（Windows と Linux のコントローラーだけを読む作り） |

---

[目次](README.md) ｜ [2. ROM を用意する →](02_ROM.md)
