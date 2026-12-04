# 1. On macOS

A script makes the package for macOS. It holds the emulator with the same window as the Windows one (`PC-G850`) and the command line and MCP server (`pokecom-g850`, [Chapter 11](11_CLI.md)).

**The steps in this chapter have not been checked on a real Mac yet.**

## The packages

When [Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases) carries the macOS packages, use those. Otherwise make them from the source on a Mac, with the Xcode command line tools and the .NET 10 SDK ([Building and testing](../BUILD.md)).

```sh
cd Emulator
sh tools/package-macos.sh
```

`PC-G850-Emulator-<version>-osx-arm64.tar.gz` for Apple silicon and `PC-G850-Emulator-<version>-osx-x64.tar.gz` for Intel appear in `dist/`. No ROM is in them. The programs and libraries in them are signed without a developer's name (ad hoc).

## Installing

`install.sh` puts the `.tar.gz` in your own folders. When the release has the macOS packages, this line in Terminal fetches the newest and installs it (Apple silicon or Intel is chosen for you):

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

A package you made yourself is given with `--emulator`:

```sh
sh install.sh --emulator dist/PC-G850-Emulator-0.1.0-osx-arm64.tar.gz --rom ~/PC-G850V.ROM
```

| What goes in | Where |
|---|---|
| The programs, ROMs, settings, RAM and state | `~/pockecom/Emulator-G850` |
| The terminal commands `pc-g850` and `pokecom-g850` | `~/.local/bin` |

You can also unpack the `.tar.gz` in any folder and use it there. One downloaded with a browser needs `xattr -dr com.apple.quarantine .` run once in that folder first, to lift macOS's restriction on running it (it has not been notarised by Apple).

```sh
./PC-G850               # the emulator
./pokecom-g850 help     # the command line
```

## Updating

The emulator announces new versions as on Windows and Linux (once a day at most; Settings can stop it). On macOS it cannot update from the notice: "Open the download page" opens the release page. Quit the emulator and run `install.sh` again as in [Installing](#installing); it puts the new version over the one there. ROMs in `rom`, settings, RAM and state stay.

Check with `pokecom-g850 version` that the new version is in. An AI tool that uses it starts the new `pokecom-g850` once it is opened again.

## Differences from Windows and Linux

By the way it is made, these two differ.

| Item | macOS |
|---|---|
| Sound | None. The status bar says "No sound on this system" |
| Controllers | Not read (only Windows' and Linux's controllers are read) |

---

[Contents](README.md) ｜ [2. Getting the ROM →](02_ROM.md)
