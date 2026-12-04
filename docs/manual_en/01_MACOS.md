# 1. On macOS (command line)

On a Mac, instead of the emulator with a window, there is the command line `pokecom-g850`. Its commands ([chapter 11](11_CLI.md)) and the [MCP server](13_MCP.md) for AI tools are the same as on Windows and Linux.

The packages are made on GitHub's Macs (GitHub Actions), where starting the program and its signature are checked. **It has not been tried on a real Mac yet.**

## Requirements

| Item | Requirement |
|---|---|
| OS | macOS 15 or later (14 should work too) |
| CPU | Apple silicon, Intel |
| To install first | Nothing (the .NET runtime is included) |

## Installing

Open Terminal (Applications → Utilities) and paste this line. It fetches the newest version from GitHub and installs it to the end. Run the same line again to update (your ROMs stay).

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

`curl -fsSL address` fetches the install script `install.sh` from GitHub, and `| sh` runs it. Options go after `| sh -s --`. To put your own ROM (for example `~/PC-G850V.ROM`) in as well:

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh -s -- --rom ~/PC-G850V.ROM
```

To read it before running it, split it up:

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh > install.sh
less install.sh
sh install.sh
```

| Command | What it does |
|---|---|
| `curl -fsSL address > install.sh` | Fetches the script and saves it in the current folder |
| `less install.sh` | Shows it (`q` to quit) |
| `sh install.sh` | Runs it |

| Option | Meaning |
|---|---|
| `--rom FILE` | Copy your ROM into the `rom` folder |
| `--emulator FILE` | Use this `.tar.gz` instead of fetching one |

### What goes where

| What | Where |
|---|---|
| `pokecom-g850` and `libg850core.dylib` (keep them in the same folder) | `~/pockecom/Emulator-G850` |
| The file that lets you type `pokecom-g850` | `~/.local/bin/pokecom-g850` |
| ROMs | `~/pockecom/Emulator-G850/rom` |

- Run it without `sudo`. It installs only into your own folders, so no administrator rights are needed. It finds out whether the Mac is Apple silicon or Intel.
- If `~/.local/bin` is not on the PATH (the folders searched for commands), the script adds a line to `~/.zshrc`. **Open a new terminal**, and `pokecom-g850` can be typed.
- To put `~/pockecom` somewhere else, write `POCKECOM_HOME=folder sh install.sh`.
- A file fetched with a browser gets macOS's "quarantine" mark (these are not notarized by Apple). With `--emulator` the script removes it. When you unpack the `.tar.gz` yourself, run `xattr -dr com.apple.quarantine .` once in its folder.

Check that it went in:

```sh
pokecom-g850 version
pokecom-g850 roms
```

| Command | What it does | When it is right |
|---|---|---|
| `pokecom-g850 version` | Shows the version | `0.1.0` or the like |
| `pokecom-g850 roms` | Lists the ROMs found | Your ROM is listed |

### Updating

`pokecom-g850` does not announce new versions. When you see a new version on [Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases), run the line in [Installing](#installing) again. It fetches the newest version and puts it over the old one. The ROMs in `rom` stay.

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

Check the new version with `pokecom-g850 version`. If an AI tool uses it, reopen the tool and it uses the new `pokecom-g850`.

### Uninstalling

```sh
rm -r ~/pockecom/Emulator-G850
rm ~/.local/bin/pokecom-g850
```

`rm -r folder` removes a folder with everything in it, `rm file` a file. The ROMs in `rom` go too, so move them first.

## Putting the ROM in place

With `--rom` it is already there. To put it in later, put [the ROM dumped from your machine](02_ROM.md) in one of these:

- the `rom` folder beside `pokecom-g850` (`~/pockecom/Emulator-G850/rom`)
- `~/Library/Application Support/PockeComG850/rom`
- the `rom` folder in the current folder

An example with your ROM at `~/PC-G850V.ROM` (in your home folder). `cp from to` copies a file.

```sh
cp ~/PC-G850V.ROM ~/pockecom/Emulator-G850/rom/
```

`pokecom-g850 roms` lists the ROMs found.

```sh
pokecom-g850 roms
pokecom-g850 exec "PRINT 12*34"
```

A ROM elsewhere is given with `--rom` or the environment variable `POKECOM_G850_ROM`.

```sh
pokecom-g850 exec "PRINT 1+2" --rom ~/PC-G850V.ROM
```

## Read next

- [Chapter 11, the command line](11_CLI.md)
- [Chapter 13, the MCP server](13_MCP.md)

---

[Contents](README.md) ｜ [2. Getting the ROM →](02_ROM.md)
