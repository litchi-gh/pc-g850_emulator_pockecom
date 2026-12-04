#!/bin/sh
# Copied from PockeCom_PC-E500/Emulator/tools/test-native.sh (2026-12-02), for the PC-G850; the steps are test.ps1's.
# The core's test on Linux and macOS: boots a PC-G850 ROM, answers the memory clear and computes 1+2.
# Then, when the command line has been built (dotnet build src/cli -c Release), one line of BASIC on it.
# With no ROM (the argument, else one in app/rom whose name has G850) the tests are skipped.
# Linux・macOS でのコアの試験：PC-G850 の ROM で起動し、メモリの初期化に答えて 1+2 を計算する。
# コマンドラインをビルドしてあれば（dotnet build src/cli -c Release）、それで BASIC の 1 行も実行する。
# ROM（引数、なければ app/rom の名前に G850 を含むもの）がなければ、試験を飛ばす。
#   sh tools/test-native.sh [ROM]
set -e
cd "$(dirname "$0")/.."
ROM=${1:-}
if [ -z "$ROM" ]; then
    for f in app/rom/*G850*; do [ -f "$f" ] && ROM=$f && break; done
fi
if [ -z "$ROM" ] || [ ! -f "$ROM" ]; then
    echo "No PC-G850 ROM (give one, or put it in app/rom): the tests are skipped."
    exit 0
fi
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
"${CC:-cc}" -O2 -c src/native/z80.c -o "$out/z80.o"
"${CXX:-c++}" -std=c++17 -O2 tests/test_core.cpp src/native/g850.cpp "$out/z80.o" -o "$out/test-core"
"$out/test-core" "$ROM"
echo "Core: OK"
CLI=src/cli/bin/Release/net10.0/pokecom-g850
if [ -x "$CLI" ]; then
    text=$("$CLI" --rom "$ROM" exec 'PRINT 1+2')
    if ! printf '%s\n' "$text" | grep -Eq '^ +3\.$'; then
        echo "Command line test failed: $text" >&2
        exit 1
    fi
    echo "Command line: OK"
fi
