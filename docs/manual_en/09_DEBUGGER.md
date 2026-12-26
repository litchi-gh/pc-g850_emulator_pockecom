# 9. Debug

Debug on the toolbar (Ctrl+D) opens the "Debug / Z80 registers and memory" window. The registers and memory can be watched with the machine running.

## Buttons at the top

| Item | What it does |
|---|---|
| Address | Type a hex address and Enter to move the memory view there (`&H`, `0x`, `$` or `&` in front is fine) |
| PC, SP, HL, IX, IY | Moves to the address that register points at |
| ROM | Moves to 8000h |
| Refresh | Reads the view again |
| Auto refresh | While on, reads it again every 0.25 s (on by default) |
| Load BIN | Opens the "Load BIN (file → memory)" window ("Load BIN, Save BIN" below) |
| Save BIN | Opens the "Save BIN (memory → file)" window |
| 16 bytes/row, 8 bytes/row | The bytes on a row of memory |

## Memory map

Under the buttons, the RAM (0000-7FFF) is drawn as a bar, low addresses at the left. Each region has the colour of its kind and a width in proportion to its size (those too thin are widened a little so that they show).

| Kind (colour) | Regions |
|---|---|
| Headers | 0000-00FF (RST, interrupts), the header of the files' area |
| Machine code | 0100- (as far as the monitor's `USER` reserved; [Chapter 7](07_PROGRAMS.md#machine-code-area-the-monitors-user)) |
| Files | The files of the RAM disk, each by name (data files with " (data)") |
| TEXT | The TEXT area |
| BASIC | The BASIC program |
| Free | Between the BASIC program and the variables |
| Variables | Variables such as arrays (down from 76FF), and the variables A-Z (7800-78CF) |
| Work area | The ROM's work area |
| Stack | 7F4C-7FFD (down from 7FFD, 178 bytes at most) |

- The borders are read from the pointers the machine keeps (7FFEh, 7973h, 7975h, 79E1h, 79E3h, 79FCh) and from the file headers (chapter 3 §3.6, chapter 10 §10.1 and chapter 20 of the analysis documents). When the pointers are out of order (before the memory is cleared, for example), it is one region, "Unknown".
- Hovering a region tells its name, range and size. Clicking it moves the memory view to its start.
- The ▲ under the bar is the place of the memory view (of the caret when there is one).
- The name of the region on the bottom line names the map's region too, in RAM ("RAM 32KB: Machine code" and so on).
- With a ROM that is not of the PC-G850 series (the PC-E200 series, the PC-G813, the PC-G815), the variables reach up to 77FFh and everything from 7800h up is one region, "Work area and stack" (the pointers are at the same addresses; the divisions of the work area were found on the PC-G850 series only).

## Load BIN, Save BIN

Load BIN and Save BIN copy bytes as they are between a file and memory. The address is at first the caret's (or the top of the view when there is no caret).

| Item | Load BIN | Save BIN |
|---|---|---|
| File | Choose it with Browse, or type its path. `.bin` is read as the bytes as they are, `.ihx` and `.hex` as Intel HEX (up to 256KB) | The file to save to. Its name is at first an address, as in `0100.bin` |
| Address (hex) | The address to write at. Not used when an Intel HEX goes to the addresses in the file | The first address to save |
| Length (hex), End address (hex) | − | Choose one to set the range. The length is the bytes to save (100 at first); the end address is the last address (saved too) |
| Check box | "Load the Intel HEX at the addresses in it" (can be chosen for an Intel HEX; unchecked, its lowest address is moved to the address box) | "Save as Intel HEX (a name ending in .ihx or .hex is Intel HEX)" (checked by itself for a name ending in `.ihx` or `.hex`) |

- Only RAM (0000-7FFF) can be written. When the range reaches outside RAM, nothing is written.
- Load BIN does not reserve the machine-code area. To put machine code in, use Load program ([Chapter 7](07_PROGRAMS.md#machine-code-area-the-monitors-user)), which reserves the area before writing.
- Save BIN reads the ROM (8000-FFFF) too. C000-FFFF is the bank switched in at the time.
- The size of the file chosen, and for an Intel HEX its range of addresses, show at the bottom of the window. A path typed in is looked at when Load is pressed; when it is an Intel HEX and the address changes, nothing is written and only what is shown changes (pressing again writes it).

## Z80 (left)

- State: "Running", "HALT" or "Power OFF", and the cycles so far.
- Registers: AF, BC, DE, HL, IX, IY, SP, PC, the alternate registers AF′, BC′, DE′, HL′, I, R, IM / IFF, and the ROM bank (the bank showing at C000h-FFFFh).
- Flags: S, Z, H, P/V, N, C. Those set light up.
- Stack (from SP): 16 words from SP.

## Memory (right)

The 64KB the Z80 sees, in hex.

| Address | What is there |
|---|---|
| 0000-7FFF | RAM 32KB |
| 8000-BFFF | ROM bank 0 |
| C000-FFFF | The switched ROM bank |

- Blue is ROM.
- After the ":" of each eight bytes is their checksum.
- The bottom line tells which region the range shown and the caret are in ("RAM 32KB", "ROM bank 0", "ROM bank 1 (switched)" and so on).

### Changing memory

Click a byte in the memory view and type two hex digits to change it in place. Only RAM (0000-7FFF) can be changed. The arrows, PageUp, PageDown, Home and End move the caret (Ctrl+Home to 0000, Ctrl+End to FFFF). The Japanese IME is turned off in the memory view and the address box, so the digits go in even with the IME on.

---

[← 8. Controller](08_CONTROLLER.md) ｜ [Contents](README.md) ｜ [10. Saving and resetting →](10_SAVE.md)
