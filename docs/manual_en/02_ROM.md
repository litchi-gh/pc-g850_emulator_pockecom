# 2. Getting the ROM

**ROM images are not included.** Dump the ROM from your own machine and put it in the data folder's `rom`.

| System | Where |
|---|---|
| Windows (zip, source build) | `rom` beside `PC-G850.exe` (`app\rom\` when built) |
| Windows (installer) | `%LocalAppData%\PockeComG850\rom\` |
| Linux (`--deb`) | `~/.local/share/PockeComG850/rom/` |
| Linux and macOS (`install.sh` without `--deb`) | `~/pockecom/Emulator-G850/rom/` |

"Open the data folder" in the right-click menu opens the data folder. Installed, the Start menu's "PC-G850 Emulator data folder" opens it too.

## Supported ROMs

| Model | ROM banks (16KB) | CPU (Z80) clock | LCD |
|---|---|---|---|
| PC-G850 | 18 banks | 8MHz | 144×48 dots and 17 symbols |
| PC-G850S | 19 banks | 8MHz | The same |
| PC-G850V, PC-G850VS | 22 banks | 8MHz | The same |
| PC-E200, PC-E220 | 5 banks (PC-E200), 8 banks (PC-E220) | 4MHz | 24 characters × 4 lines, with gaps between the character cells |
| PC-G802, PC-G813 | 16 banks | 4MHz | 24 characters × 4 lines, with gaps between the character cells |
| PC-G815 | 16 banks | 4MHz | 144×32 dots with no gaps |

Every model has 32KB of RAM. The ROM's family and its number of banks show in the status bar, as in "ROM G850V/VS (22 banks)". The family is one of `G850`, `G850/G850S`, `G850V/VS`, `E200/E220`, `G802`, `G813` and `G815`.

## File format

- The 16KB banks in order from bank 0. The size is a multiple of 16KB (up to 64 banks).
- g800's 64-byte RAM image (base.bin) may come in front. On the G850 series it is skipped, and the ROM's start-up code makes the start of RAM. On the E200 series, the G813 and the G815 it is copied to the start of RAM at every start (without it, the same values as g800's are copied).
- The extension is `.rom` or `.bin` (Open ROM also offers "All files").

A file in another format brings up "Choose a PC-G850, PC-E200 series, PC-G813 or PC-G815 ROM image (16KB pages in order, optionally with the 64-byte RAM image in front)."

### A ROM split into banks (as g800 keeps it)

The files of one bank each, as g800 uses them, work as they are. Put them in the `rom` folder, and at start-up the banks are joined into `joined.rom` in the same folder, which is opened.

| Files | What they hold |
|---|---|
| `rom00.txt`, `rom01.txt`, … (`.ihx` and `.hex` too) | One bank each (16KB) in Intel HEX, numbered in two hex digits (as g800; dumped with the monitor's `W`) |
| `rom00-c000.ihx` to `rom00-f000.ihx`, … | Dumped 4KB at a time on a machine with 8KB of RAM (as [readrom](https://github.com/fu-sen/readrom) does). The four make one bank, with no need for hexfile_merger |
| `rom00.bin`, `rom01.bin`, … | One bank each (16KB) in binary |
| `bank0.bin`, `bank1.bin`, … | One bank each (16KB) in binary, numbered in decimal |
| `base.txt` (`.ihx`, `.hex`, `.bin` too; may be left out) | The 64-byte RAM image (the monitor's `W0,3F`), put in front of `joined.rom` |

Intel HEX is read from the `:` of each line on (a line number or the like may come in front).

- The banks start at 0 with none missing, and there are 5, 8, 16, 18, 19 or 22 of them (the table in [Supported ROMs](#supported-roms)). When one is missing or of the wrong size, the reason is shown and nothing opens.
- The bank files themselves are not taken as ROMs. `joined.rom` is made again at every start (not written when it is the same).
- Choosing a bank file (`rom00.txt` and so on) with Open ROM opens the `joined.rom` of its folder too; so does `--rom` on the command line.
- To use `joined.rom` under another name (`PC-G850V.ROM` and so on), move the bank files out of the `rom` folder.

## The ROM opened at start-up

1. The ROM last opened with Open ROM (when the file is there).
2. Otherwise, a `.rom` or `.bin` of a ROM's size in the `rom` folder: the first there of `PC-G850VS.ROM`, `PC-G850V.ROM`, `PC-G850S.ROM` and `PC-G850.ROM` (the newest model first), else the first by name in character-code order (the same order as the command line's `pokecom-g850` and the VS Code extension's `g850`; [Chapter 11](11_CLI.md#finding-the-rom)).

With no ROM at all, the LCD says "Open a ROM". Choose one with Open ROM on the toolbar; a ROM anywhere else opens too.

## Kept for each ROM

A ROM is told by its contents (SHA-256). These are kept apart for each ROM:

- The RAM and the autosaved state ([Chapter 10](10_SAVE.md))
- The case ([Chapter 6](06_SETTINGS.md))

Switching ROMs saves the RAM and state of the ROM until then, and then reads the RAM and state of the new one.

## PC-E500 series ROMs

A ROM of the PC-E500 series (PC-E500, PC-E650, PC-1490U and others) brings up "This looks like a ROM of the PC-E500 series (PC-E500, PC-E650, PC-1490U ...). This emulator is for the PC-G850 series (PC-G850, PC-E200, PC-G813, PC-G815 ...)." and is not opened. Use PC-E500 series ROMs with the PC-E500 emulator.

---

[← 1. On Windows](01_WINDOWS.md) ｜ [Contents](README.md) ｜ [3. First steps →](03_FIRST_STEPS.md)
