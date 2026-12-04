PC-G850 Series Emulator for macOS (PokeComG850) @VERSION@
対応する ROM / ROMs: PC-G850, PC-G850S, PC-G850V, PC-G850VS, PC-E200, PC-E220, PC-G802, PC-G813, PC-G815

動作環境 / Requirements: macOS 14 以降、Apple シリコンか Intel / macOS 14 or later, Apple silicon or Intel
（Mac の実機では確かめていません / not yet tried on a Mac）

ターミナルでこのフォルダに移って使います。ブラウザでダウンロードしたときは、初めに一度、
実行の制限を外してください（Apple の公証を受けていないため。curl なら要りません）。
In Terminal, in this folder. If it was downloaded with a browser, once, first, lift
the block macOS puts on it (these are not notarized by Apple; not needed with curl):

  xattr -dr com.apple.quarantine .

  ./PC-G850             エミュレータ（音は出ません）/ the emulator (no sound)
  ./pokecom-g850 help   コマンドラインと MCP サーバー / command line and MCP server

ROMイメージは含まれていません。お手持ちの実機から吸い出した ROM を rom/ フォルダに
置くか、--rom で指定してください。
No ROM image is included: dump one from your own machine, and put it in rom/ or
name it with --rom.

ライセンス / License: GPL-2.0-or-later (LICENSE, THIRD_PARTY_NOTICES.md)
