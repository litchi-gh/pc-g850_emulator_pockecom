pokecom-g850 for macOS @VERSION@ - SHARP PC-G850 series emulator, command line and MCP server
https://github.com/litchi-gh/pc-g850_emulator_pockecom
対応する ROM / ROMs: PC-G850, PC-G850S, PC-G850V, PC-G850VS, PC-E200, PC-E220, PC-G802, PC-G813, PC-G815

動作環境 / Requirements: macOS 15 以降（14 でも動く見込み）、Apple シリコンか Intel
                         macOS 15 or later (14 should work too), Apple silicon or Intel

ターミナルでこのフォルダに移って使います。ブラウザでダウンロードしたときは、初めに一度、
実行の制限を外してください（Apple の公証を受けていないため。curl なら要りません）。
In Terminal, in this folder. If it was downloaded with a browser, once, first, lift
the block macOS puts on it (these are not notarized by Apple; not needed with curl):

  xattr -dr com.apple.quarantine .

  ./pokecom-g850 help

ROMイメージは含まれていません。お手持ちの実機から吸い出した ROM を rom/ フォルダに
置くか、--rom で指定してください。
No ROM image is included: dump one from your own machine, and put it in rom/ or
name it with --rom.

ライセンス / License: GPL-2.0-or-later (LICENSE, THIRD_PARTY_NOTICES.md)
