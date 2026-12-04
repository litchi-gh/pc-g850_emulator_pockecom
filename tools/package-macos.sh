#!/bin/sh
# Made after PockeCom_PC-E500/Emulator/tools/package-macos.sh (2026-12-05), for the PC-G850.
# Builds pokecom-g850 (the command line and MCP server) for macOS into dist/, for Apple silicon and Intel:
# dist/pokecom-g850-<version>-osx-arm64.tar.gz and -osx-x64.tar.gz. No ROM goes in.
# Run on macOS with the .NET 10 SDK and Xcode's command line tools (.github/workflows/macos-cli.yml does it on GitHub's Macs).
# dist/ に macOS 用の pokecom-g850（コマンドラインと MCP サーバー）を作る。ROM は入れない。
# macOS で、.NET 10 SDK と Xcode のコマンドラインツールを使う（.github/workflows/macos-cli.yml が GitHub の Mac で行う）。
set -e
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
VERSION=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' src/cli/*.csproj | tr -d '\r')
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
mkdir -p dist
sh tools/build-native.sh
for rid in osx-arm64 osx-x64; do
    NAME=pokecom-g850-$VERSION-$rid
    dotnet publish src/cli/*.csproj -c Release -r $rid --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none -o "$WORK/$rid" --nologo -v quiet
    OUT=$WORK/$NAME
    mkdir -p "$OUT/rom"
    cp "$WORK/$rid/pokecom-g850" "$WORK/$rid/libg850core.dylib" LICENSE THIRD_PARTY_NOTICES.md third_party/dotnet/DOTNET-*.txt "$OUT/"
    sed "s/@VERSION@/$VERSION/" packaging/macos/README.txt > "$OUT/README.txt"
    chmod 755 "$OUT/pokecom-g850"
    # Signed ad hoc, without an Apple developer's name: Apple silicon runs nothing unsigned.
    # 開発者の名前なしで署名する（Apple シリコンは署名のないものを動かさない）。
    codesign --force --sign - "$OUT/libg850core.dylib"
    codesign --force --sign - "$OUT/pokecom-g850"
    tar czf "dist/$NAME.tar.gz" -C "$WORK" "$NAME"
    ls -l "dist/$NAME.tar.gz"
done
