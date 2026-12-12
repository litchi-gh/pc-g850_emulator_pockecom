#!/bin/sh
# Copied from PockeCom_PC-E500/Emulator/tools/package-linux.sh (2026-12-02), for the PC-G850.
# Builds the Linux packages (tar.gz and .deb) into dist/. Run on Ubuntu x86-64 with the .NET 10 SDK and g++.
# No ROM goes in: the rom folder is shipped empty.
# dist/ に Linux 用の配布物（tar.gz と .deb）を作る。Ubuntu（x86-64）で、.NET 10 SDK と g++ を使う。ROM は入れない（rom フォルダは空）。
set -e
cd "$(dirname "$0")/.."
export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
VERSION=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' src/avalonia/PcG850.Avalonia.csproj | tr -d '\r')
NAME=PC-G850-Emulator-$VERSION-linux-x64
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
sh tools/build-native.sh
for project in src/avalonia/*.csproj src/cli/*.csproj; do
    dotnet publish "$project" -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=none -o "$WORK/out" --nologo -v quiet
done
OUT=$WORK/$NAME
mkdir -p "$OUT" dist
# libSystem.IO.Ports.Native.so: the COM port of the 11-pin SIO window (src/ui/SioComBridge.cs).
# libSystem.IO.Ports.Native.so は 11 ピンの SIO の COM ポート（src/ui/SioComBridge.cs）。
for f in PC-G850 pokecom-g850 libg850core.so libSkiaSharp.so libHarfBuzzSharp.so libSystem.IO.Ports.Native.so; do cp "$WORK/out/$f" "$OUT/"; done
cp src/avalonia/pc-g850.png LICENSE THIRD_PARTY_NOTICES.md third_party/dotnet/DOTNET-*.txt third_party/avalonia/AVALONIA-LICENSES.txt third_party/avalonia/SKIA-THIRD-PARTY-NOTICES.txt "$OUT/"
sed "s/@VERSION@/$VERSION/" packaging/linux/README.txt > "$OUT/README.txt"
# The manual (the HTML the Help button opens), when it is here; the program opens it, or says how, without it.
# 使い方の HTML（「使い方」で開くもの）。なければ入れない（そのときプログラムは使い方を窓で見せる）。
if [ -f app/manual/index.html ]; then
    mkdir -p "$OUT/manual"
    cp -r app/manual/*.html app/manual/images "$OUT/manual/"
    if [ -d app/manual/images-en ]; then cp -r app/manual/images-en "$OUT/manual/"; fi
else
    echo "warning: no app/manual/index.html; the package has no manual folder" >&2
fi
mkdir "$OUT/rom"
find "$OUT" -type d -exec chmod 755 {} +
find "$OUT" -type f -exec chmod 644 {} +
chmod 755 "$OUT/PC-G850" "$OUT/pokecom-g850"
# Nothing of the PC it was made on: no ROM, no settings.
# 作った PC のものは入れない（ROM・設定なし）。
if [ -n "$(find "$OUT" -iname '*.rom' -o -name '*.g850state' -o -name 'settings.json')" ]; then echo "A ROM or a state is in the package." >&2; exit 1; fi
tar czf "dist/$NAME.tar.gz" --owner=0 --group=0 -C "$WORK" "$NAME"
# The .deb: the program in /opt, its data per user in ~/.local/share/PockeComG850 (told by the marker).
# .deb：プログラムは /opt、データは利用者ごとの ~/.local/share/PockeComG850（目印のファイルで分かる）。
DEB=$WORK/deb
mkdir -p "$DEB/DEBIAN" "$DEB/opt/pc-g850" "$DEB/usr/bin" "$DEB/usr/share/applications" "$DEB/usr/share/icons/hicolor/256x256/apps"
cp -r "$OUT/." "$DEB/opt/pc-g850/"
rmdir "$DEB/opt/pc-g850/rom"
cp packaging/linux/PockeComG850.installed "$DEB/opt/pc-g850/"
ln -s /opt/pc-g850/PC-G850 "$DEB/usr/bin/pc-g850"
ln -s /opt/pc-g850/pokecom-g850 "$DEB/usr/bin/pokecom-g850"
cp packaging/linux/pc-g850.desktop "$DEB/usr/share/applications/"
cp src/avalonia/pc-g850.png "$DEB/usr/share/icons/hicolor/256x256/apps/"
# The C library the programs need at least: the newest GLIBC_ version their symbols ask for.
# 要る C ライブラリの版：プログラムの記号が求める GLIBC_ の版のうち、いちばん新しいもの。
GLIBC=$(for f in "$OUT/PC-G850" "$OUT/pokecom-g850" "$OUT"/*.so; do objdump -T "$f"; done | grep -o 'GLIBC_[0-9.]*' | sed 's/GLIBC_//' | sort -t. -k1,1n -k2,2n -k3,3n -u | tail -n 1)
sed -e "s/@VERSION@/$VERSION/" -e "s/@SIZE@/$(du -sk "$DEB/opt" | cut -f1)/" -e "s/@GLIBC@/$GLIBC/" packaging/linux/control > "$DEB/DEBIAN/control"
find "$DEB" -type d -exec chmod 755 {} +
chmod 644 "$DEB/DEBIAN/control" "$DEB"/usr/share/applications/* "$DEB"/usr/share/icons/hicolor/256x256/apps/* "$DEB/opt/pc-g850/PockeComG850.installed"
dpkg-deb --root-owner-group -Zxz --build "$DEB" "dist/pc-g850-emulator_${VERSION}_amd64.deb" >/dev/null
ls -l "dist/$NAME.tar.gz" "dist/pc-g850-emulator_${VERSION}_amd64.deb"
