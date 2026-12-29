# 第三者のコード

このプロジェクトのコードは GPL-2.0-or-later（[LICENSE](LICENSE)）。中に含む第三者のコードは次のとおり。

| もの | 場所 | ライセンス | 由来 |
|---|---|---|---|
| Z80 の CPU | src/native/z80.c・z80.h | MIT（src/native/z80-LICENSE.txt） | [superzazu/z80](https://github.com/superzazu/z80)（Copyright (c) 2019 Nicolas Allemand）。手を入れた所は src/native/z80-SOURCE.txt |
| PC-G850 の機種の部分（ポート・液晶・キー・割り込み・タイマ・ブザー） | src/native/g850.cpp・g850.h | BSD-2-Clause（g850.cpp の先頭に原文） | g800（Copyright 2011~2017 maruhiro）の Java 版を C++ に移したもの。PC-E200 系・PC-G815 の液晶とポートも g800 から移した |
| 画面・テーマ・液晶の表示・コントローラーなどの UI、コマンドライン、カセット、プリンタ CE-126P | src/avalonia・src/ui・src/shared・src/cli・src/native/cassette.h・ce126p.h | GPL-2.0-or-later | PC-E500 エミュレータ（pc-e500_emulator_pockecom）から |
| .NET のランタイムとライブラリ（System.IO.Ports・System.Drawing.Common を含む） | 配布物に同梱 | MIT（third_party/dotnet） | Microsoft |
| Avalonia、Tmds.DBus.Protocol、MicroCom.Runtime | Windows・Linux 版（src/avalonia）の配布物に同梱 | MIT（third_party/avalonia/AVALONIA-LICENSES.txt） | [AvaloniaUI/Avalonia](https://github.com/AvaloniaUI/Avalonia)、[tmds/Tmds.DBus](https://github.com/tmds/Tmds.DBus)、[kekekeks/MicroCom](https://github.com/kekekeks/MicroCom) |
| SkiaSharp、HarfBuzzSharp（中の Skia・HarfBuzz などを含む） | Windows・Linux 版の配布物に同梱 | MIT ほか（third_party/avalonia/AVALONIA-LICENSES.txt、SKIA-THIRD-PARTY-NOTICES.txt） | [mono/SkiaSharp](https://github.com/mono/SkiaSharp) |
| ANGLE（av_libglesv2.dll） | Windows 版の配布物に同梱 | BSD-3-Clause（third_party/avalonia/ANGLE-LICENSE.txt） | [AvaloniaUI/angle](https://github.com/AvaloniaUI/angle)（[ANGLE](https://chromium.googlesource.com/angle/angle) を Avalonia 用に作ったもの） |

ROM イメージはシャープの著作物で、含めない。
