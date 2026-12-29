# 7. Programs and text

## Load program

Choose a file with Load program on the toolbar and it is loaded into the machine. Under the file chooser is a check box, "**Run after loading (RUN for BASIC, CALL for machine code)**". The check box and the folder last chosen are kept for the next load. What the check box does for each kind of file (RUN for BASIC, CALL for machine code, whether to ask about a guessed address, C and assembler) is set under Load program in Settings ([Chapter 6](06_SETTINGS.md)). The file chooser of the Linux version has no such check box, so it asks "Run (file name) after loading it?" once the file is chosen (the answer is kept as the check box is).

How a file is loaded depends on its kind.

| File | How it is loaded |
|---|---|
| A BASIC program (text whose non-empty lines all begin with a line number) | Goes straight into RAM, in place of the program there |
| `.bin` | Written to RAM from the address you are asked for |
| `.ihx`, `.hex` (Intel HEX) | Written to RAM at the addresses in the file |
| `.c`, `.asm` (sources for the machine's C and assembler) | Put into TEXT (in place of the TEXT there). Files a C program reads with `#include "…"` are put on the machine's RAM disk when they are beside it |
| Other text (`.bas`, `.txt`) | Typed on the keys as it is (a newline is Enter) |
| `.wav` | Put in the cassette deck as a tape, and `BLOAD` (`BLOAD M`) typed (Cassette below) |
| `.g850` (machine code and BASIC) | Takes the place of the BASIC program, widens the machine-code area to its size when saved and writes the area ([Chapter 10](10_SAVE.md#saving-as-g850-machine-code-and-basic-only)) |
| Files of any other kind, and contents that are not text (with NUL or control characters) | Not loaded (so that they are not typed in as keys) |

- Text is read as UTF-8, and as Shift_JIS when it is not UTF-8. Files over 64KB cannot be loaded.
- Nothing loads while paused. While the last load is still typing keys, wait for it to finish.
- What was loaded (lines, bytes, addresses) shows in the status bar.

### Sources for the machine's C and assembler

`.c` and `.asm` files are put into TEXT as sources for the machine's own C or assembler, in the same form as when TEXT's `Sio` `Load` receives them.

- A source without line numbers is numbered `10`, `20` … (by the machine's own step, 10 at first). A source whose lines all begin with a line number keeps those numbers.
- Empty lines are left out. Tabs go in as they are. A character not on the machine (kanji and so on) stops the load. A line holds up to 254 characters.
- When a file named in C's `#include "name"` is in the same folder as the source, it is put on the machine's RAM disk (a file of the same name there is replaced).
- With "Run after loading" checked, the PC-G850 series gets the keys below. On the other models the steps are told.
  - C: `2ndF`, `TEXT`, `G` (compile and run)
  - Assembler: `2ndF`, `BASIC`, `A`, `A` (assemble). After `complete !`, `CLS` goes to the monitor, where `G100` or the like runs it. When there is no machine-code area (the monitor's `USER`), it is not assembled and you are told so.
- C works with ROMs of the PC-G850 series, the G813 and the G815; the assembler with ROMs of the PC-G850 series, the G802, the G813 and the G815.
- Sources written for g850asm (with `INCLUDE` and so on) cannot be read by the machine's assembler.
- On a PC-G850V ROM, loading and running a `.c` without line numbers (one that reads two files with `#include` too) and an `.asm` was tried and worked (an experiment).

### BASIC programs

Load them at BASIC's RUN or PRO mode (with `>` showing). They cannot be loaded while a program runs (while BUSY is lit) or in another mode such as TEXT.

- The program goes into RAM in the form the lines would take typed on the machine, so it goes in faster than typing.
- Loading shows, for example, "Loaded 5 lines (53 bytes) as the BASIC program (011C-0150)."
- With a character not on the machine, a line too long, or not enough free memory, nothing is loaded and the reason is shown.
- With "Run after loading" checked, from PRO mode the BASIC key goes to RUN mode, and CLS is pressed before `RUN` is typed.

### Machine code (BIN, Intel HEX)

Machine code can be written to RAM (0000-7FFF) only.

- **BIN**: a file of 1 byte to 32KB. You are asked for the address (hex) to write it at. A name of four hex digits such as `7000.bin` gives the first value (the form of the names Save BIN of Debug gives); otherwise it is `0100`. `&H` or `0x` may be written in front.
- **Intel HEX**: its records carry the addresses, so nothing is asked. It is the form the assembler (`g850asm -f hex`) and the monitor's `W` put out. Lines may end in CR alone, and a 1Ah may come last. A start-address record (`03`, `05`) gives the address to `CALL`. A file with records that change the high part of the address (`02`, `04`) is not loaded.

Writing it shows, for example, "Wrote code.bin to 0100-0102 (3 bytes)." When the range would overlap the BASIC program, the variables and system area, or the system area 0000-00FF, you are asked before it is written.

### Machine-code area (the monitor's USER)

Machine code belongs in the "machine-code area" of RAM from 0100h, which the monitor's `USER` reserves. Above it are the files, TEXT and the BASIC program; machine code written outside the area may break them, or be written over by them later.

When the machine code to load is above 0100h and reaches outside the machine-code area, you are asked "Reserve 0100-XXXX for machine code first, then load?".

| Answer | What happens |
|---|---|
| Yes | `MON`, `USERxxxx` and the BASIC key are typed to reserve the area (the ROM moves the files and the BASIC program up), and the bytes are written once that is done |
| No | It is written as it is, with nothing reserved |
| Cancel | Nothing is loaded |

Reserving can be done at BASIC's RUN or PRO prompt. Without enough free memory, or away from BASIC's prompt, the reason it cannot be reserved is shown and you are asked whether to load it as it is.

### The machine-code area window

"**Machine-code area...**" in the right-click menu, or a click on the ML field of the status bar, opens the Machine-code area window. At the top, bars show the RAM as it is and as it will be once the size is changed (in the colours of the memory map of [Chapter 9](09_DEBUGGER.md#memory-map)).

| Item | What it does |
|---|---|
| Size (hex) | The size taken from 0100h. `400` is 0100-04FF. 0 gives it back |
| Apply | Types CLS, `MON`, `USER` (with the last address) and the BASIC key. The ROM moves the files, TEXT and the BASIC program, which stay |

- The largest size is the size now plus BASIC's free space, less 100h bytes left for BASIC (in steps of 10h).
- Use it at BASIC's RUN or PRO prompt with no program running. Otherwise the reason is shown and nothing is done.
- 0 types `USER00FF` and gives the area back.
- The ML field of the status bar shows the size now (`ML 512B` and so on, or `ML none`).

All of this is the same as typing `USER` in the monitor (user's guide p.130; chapter 11 §11.2 of the analysis documents).

The RAM, from the bottom, is laid out as below (the debugger's memory map and the command line's `pokecom-g850 ram-map` show the layout now).

| Address | What is there |
|---|---|
| 0000-00FF | System area (RST, interrupts) |
| 0100- | Machine-code area (as far as USER reserved) |
| Above | Files, TEXT, the BASIC program |
| Above | Free space |
| -76FF | Variables |
| 7700-7FFF | Work area, fixed variables A-Z, stack |

### Run after loading (machine code)

A BIN of the PC-G850 series carries neither the address to put it at nor the address to run it at. Intel HEX carries the addresses to put it at, and has a record for the address to run it at (types `03`, `05`), but neither `g850asm` nor the monitor's `W` writes it (`docs/tools/12_FILE_FORMATS.md` §12.2 and §12.3 of pc-g850_tools). So the address to `CALL` machine code is settled in this order:

1. The address of the start-address record (`03` or `05`) when the Intel HEX has one (sure)
2. The address of the one `CALL &H…` into the range loaded in the BASIC program, when there is just one (sure)
3. An address guessed from the contents ("How the guess is made" below). Up to three candidates are told
4. When nothing can be guessed, the first address of the range loaded

When it is not sure, you are asked "Run it with CALL &HXXXX?" before it is run. To run it, CLS is pressed and then `CALL &HXXXX` is typed. With the box unchecked, the address to `CALL` is still told in the status bar (for example "The address to CALL looks like 011Ah (guessed from its contents, confidence: medium; others: 010Eh, 0113h).").

#### How the guess is made

Every address of the bytes loaded is taken as an entry, and the instructions are followed from there (both ways at a branch, into a `CALL`, along a `JP` or `JR`). What goes wrong on the way (instructions in forms no assembler writes, a branch into RAM outside the block, instructions overlapping, running past the end) is dropped. Of the rest, one is chosen in this order:

1. One that gets back to BASIC (a `RET` that is not the end of a routine it called, or a `JP` into the ROM)
2. One that reads no register before a value is put in it, in its first dozen or so instructions. Just after BASIC's `CALL`, A, F, BC, DE, HL, IX and IY hold no set values (chapter 11 §11.4.3 of the analysis documents). Text read as instructions does read them (`HELLO` is `LD C,B`, `LD B,L` …), so it drops out here
3. One that goes through more instructions

When the start of the range loaded is a clean entry, the start is chosen, for programs are mostly made to be called from their start; but not when it runs straight into the candidate above with no `CALL` or branch on the way (data before the code that happens to read as instructions).

The confidence is told as high, medium or low. It was checked on 24 Z80 programs written for it, and on 192 cases with random bytes, text, zeros or another program before and after them (`tests/entry_bench`; as of 2026-12-02 the first candidate was the right entry for all 24 as they are, and for 164 of the 168 with something before or after them). Other programs written by people may be guessed wrong more often.

## Save BASIC

Save BASIC on the toolbar saves the BASIC program in RAM as text with line numbers.

- The name is `PROGRAM.bas` at first. It is saved as BASIC (*.bas) or Text (*.txt).
- UTF-8 (without a BOM), lines ending in CR LF. Loaded back with Load program, the RAM is the same.
- Characters with no PC character become `?`, and how many is told.
- With no BASIC program, it says "There is no BASIC program."

## Cassette (BSAVE, BLOAD)

WAV files stand in for cassette tapes. On the PC-E200 series, PC-G813 and PC-G815 the commands are `CSAVE` and `CLOAD`; the rest is the same.

- Saving: when the sound of `BSAVE` or `BSAVE M` ends, you are asked where to save it as a WAV. The name offered is the tape file's name (`TAPE` without one). The emulator listens to what the machine puts out on XOUT of the 11 pins all the time and asks only when one whole tape file has come, so a `BEEP` or an SIO send never asks.
- Loading: a WAV chosen with Load program (or dropped on the window) is put in as a tape. `BLOAD` or `BLOAD M`, whichever fits the file, is typed, and the tape plays once the machine starts reading. It is typed only at BASIC's RUN or PRO prompt (and not at all when [Settings](06_SETTINGS.md) says so); elsewhere the tape is only put in, and is read when you type `BLOAD` or the like.
- A tape that has played to its end is taken out. To take it out before that, use Take out the tape in the right-click menu. A reset, All Reset, Load state and another ROM take it out too.
- The WAVs read are PCM (8, 16, 24 or 32 bits) and 32-bit floating point; stereo is read with both channels mixed. WAVs are saved as 44.1 kHz, 8-bit mono.
- While `BSAVE` runs, the state is not autosaved (the RAM is).

## Drag and drop

A file dropped on the window is loaded as its kind calls for. When several files are dropped, only the first is loaded.

| File | What happens |
|---|---|
| `.g850state` (a state) | Loaded as Load state does (the RAM and state now are saved first) |
| `.rom` (a ROM) | Opened as Open ROM does, and used at the next start too |
| Others | Loaded as Load program does (only the kinds in the table above; others are not loaded). "Run after loading" is as last chosen in the Load program window |

## Text I/O

Text I/O on the toolbar (Ctrl+C) opens the "LCD text copy and paste" window.

| Button | What it does |
|---|---|
| Refresh | Reads the LCD's text again (it is read when the window opens too) |
| Select all | Selects all of it |
| Copy selection | Copies the selection (all of it when nothing is selected) to the clipboard |
| Paste from clipboard | Types the clipboard's text on the keys |

- The LCD's text is read as 24 characters × 6 lines on the PC-G850 series, and 24 × 4 on the PC-E200 series, the PC-G813 and the PC-G815.
- Pasting types a newline as Enter and a tab as four spaces. Characters with no key on the machine are left out, and how many is told. Up to 4096 characters go at a time.
- **Ctrl+V** in the main window types the clipboard's text directly too.

---

[← 6. Settings and display](06_SETTINGS.md) ｜ [Contents](README.md) ｜ [8. Controller →](08_CONTROLLER.md)
