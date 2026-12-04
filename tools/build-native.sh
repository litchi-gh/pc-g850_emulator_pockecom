#!/bin/sh
# Copied from PockeCom_PC-E500/Emulator/tools/build-native.sh (2026-12-02), for the PC-G850.
# Builds the core for Linux (bin/libg850core.so) or macOS (bin/libg850core.dylib, for Apple silicon and Intel in one).
# Linux 用のコア（bin/libg850core.so）か、macOS 用のコア（bin/libg850core.dylib。Apple シリコンと Intel の両方入り）を作る。
set -e
cd "$(dirname "$0")/.."
mkdir -p bin/obj
# z80.c is C, the rest C++; only the g850_* functions are exported (api.cpp marks them).
# z80.c は C、ほかは C++。外に見せるのは api.cpp が印を付けた g850_* だけ。
if [ "$(uname)" = Darwin ]; then
    ARCH="-arch arm64 -arch x86_64 -mmacosx-version-min=14.0"
    # shellcheck disable=SC2086
    "${CC:-clang}" -O2 -fPIC -fvisibility=hidden $ARCH -c src/native/z80.c -o bin/obj/z80.o
    # shellcheck disable=SC2086
    "${CXX:-clang++}" -std=c++17 -O2 -fPIC -dynamiclib -fvisibility=hidden $ARCH -install_name @rpath/libg850core.dylib src/native/g850.cpp src/native/api.cpp bin/obj/z80.o -o bin/libg850core.dylib
    echo "bin/libg850core.dylib"
    exit
fi
"${CC:-gcc}" -O2 -fPIC -fvisibility=hidden -c src/native/z80.c -o bin/obj/z80.o
"${CXX:-g++}" -std=c++17 -O2 -fPIC -shared -fvisibility=hidden src/native/g850.cpp src/native/api.cpp bin/obj/z80.o -static-libstdc++ -static-libgcc -o bin/libg850core.so
echo "bin/libg850core.so"
