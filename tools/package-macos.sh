#!/bin/sh
# Copied from PockeCom_PC-E500/Emulator/tools/package-macos.sh (2026-12-02), for the PC-G850; the emulator with a window
# (src/avalonia) goes in beside pokecom-g850. Not yet tried on a Mac.
# Builds dist/PC-G850-Emulator-<version>-osx-arm64.tar.gz and -osx-x64.tar.gz (Apple silicon and Intel).
# Run on macOS with the .NET 10 SDK and Xcode's command line tools. No ROM goes in.
# dist/ に macOS 用の配布物（Apple シリコン用と Intel 用の tar.gz）を作る。中身はエミュレータ（src/avalonia）と pokecom-g850。
# macOS で、.NET 10 SDK と Xcode のコマンドラインツールを使う。ROM は入れない。Mac の実機ではまだ試していない。
set -e
cd "$(dirname "$0")/.."
export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
VERSION=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' src/avalonia/PcG850.Avalonia.csproj | tr -d '\r')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
mkdir -p dist
sh tools/build-native.sh
for rid in osx-arm64 osx-x64; do
    NAME=PC-G850-Emulator-$VERSION-$rid
    for project in src/avalonia/*.csproj src/cli/*.csproj; do
        dotnet publish "$project" -c Release -r $rid --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none -o "$WORK/$rid" --nologo -v quiet
    done
    OUT=$WORK/$NAME
    mkdir -p "$OUT/rom"
    cp "$WORK/$rid/PC-G850" "$WORK/$rid/pokecom-g850" "$WORK/$rid/"*.dylib src/avalonia/pc-g850.png LICENSE THIRD_PARTY_NOTICES.md third_party/dotnet/DOTNET-*.txt third_party/avalonia/*.txt "$OUT/"
    sed "s/@VERSION@/$VERSION/" packaging/macos/README.txt > "$OUT/README.txt"
    if [ -f app/manual/index.html ]; then mkdir -p "$OUT/manual"; cp -r app/manual/*.html app/manual/images "$OUT/manual/"; if [ -d app/manual/images-en ]; then cp -r app/manual/images-en "$OUT/manual/"; fi; fi
    chmod 755 "$OUT/PC-G850" "$OUT/pokecom-g850"
    # Signed ad hoc, without an Apple developer's name: Apple silicon runs nothing unsigned.
    # 開発者の名前なしで署名する（Apple シリコンは署名のないものを動かさない）。
    for f in "$OUT"/*.dylib "$OUT/PC-G850" "$OUT/pokecom-g850"; do codesign --force --sign - "$f"; done
    tar czf "dist/$NAME.tar.gz" -C "$WORK" "$NAME"
    ls -l "dist/$NAME.tar.gz"
done
