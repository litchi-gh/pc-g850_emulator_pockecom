# Changes

The releases are tagged `v` and the version, as `v0.1.0` and `v0.2.0`. The Japanese version is [CHANGELOG.md](CHANGELOG.md).

## Next version (not released yet)

### Added

- The cassette. When the sound of `BSAVE` or `BSAVE M` ends, you are asked where to save it as a WAV; a WAV chosen with Load program is put in as a tape and `BLOAD` or `BLOAD M` is typed. `CSAVE` and `CLOAD` on the PC-E200 series, PC-G813 and PC-G815 work the same. A tape put in can be taken out from the right-click menu. A `BSAVE` that ends while the window asking where to save is open is not saved, and the status bar says so ([Chapter 7](manual_en/07_PROGRAMS.md#cassette-bsave-bload)).
- The CE-126P, the printer on the 11 pins. What `LPRINT` and `LLIST` print shows on 24-column paper in a window, can be saved as text or PNG, and can be sent on to a USB thermal printer or a printer of the PC. Nothing prints while a PC is on the SIO ([Chapter 16](manual_en/16_CE-126P.md)).
- Settings can keep the machine from switching itself off when left alone (clear "Auto power off"), and choose whether `BLOAD` or `CLOAD` is typed after loading a WAV ([Chapter 6](manual_en/06_SETTINGS.md)).
- The command line and MCP have `configure` (the CE-126P and auto power off), `printed`, `paper-cut` and `--no-printer`. The command line's machine no longer switches itself off when left alone, unless told to (it did after about 10 minutes) ([Chapter 12](manual_en/12_CLI_REFERENCE.md)).
- Record on the toolbar: records the machine's picture and sound as an MP4 video (1280×720, 60 frames a second, up to 10 minutes). Linux and macOS use ffmpeg ([Chapter 5](manual_en/05_WINDOW.md#recording)).
- Save BIN in Debug sets its range by an end address (that address included) as well as by a length ([Chapter 9](manual_en/09_DEBUGGER.md#load-bin-save-bin)).
- Save state as `.g850` saves only the machine-code area and the BASIC program; Load state, Load program or a drop reads it back, widening the area (the whole area is written, so nothing that was there stays). The browser version of the emulator reads it too ([Chapter 10](manual_en/10_SAVE.md#saving-as-g850-machine-code-and-basic-only)).

### Changed

- Save program on the toolbar is now called Save BASIC (the name the PC-E500 emulator uses).
- Controller is gone from the toolbar. It opens from the controller field in the status bar (shown as "Pad off" when not in use, too) or Controller... in the right-click menu.
- The PC's Shift on its own holds the machine's SHIFT while it is down, so games can use SHIFT as a button. Typing is unchanged ([Chapter 4](manual_en/04_KEYS.md)).
- SHIFT in the picture comes up with the mouse button after a long press, or when it was pressed together with another key. A short click still keeps it down until the next key.

### Fixed

- For machine code with no known run address, a program that sets things up at its start and then runs on into its main loop was offered an address other than its start (the candidate it called and looped into was taken).

## 0.3.2 (2026-12-24)

### Added

- The command line's `run` and `load` put a source for the machine's C (`.c`) or assembler (`.asm`) into TEXT (a C file's `#include` files onto the RAM disk). `run` compiles and runs C and waits for `*EXIT`, or assembles assembler and waits for `complete !` (PC-G850 series). They were read as BASIC before, and failed for want of line numbers ([Chapter 12](manual_en/12_CLI_REFERENCE.md#run)).

### Fixed

- A BASIC program written out had two spaces between keywords that follow each other (`IF A THEN  PRINT B` is now `IF A THEN PRINT B`). The program loaded back was the same before too.
- With the Settings window open, a mute from the status bar, or "Always on top" from the right-click menu, was undone by "Apply". So was Load program's "Run after loading". A mute, "Always on top", "Run after loading" or another ROM now closes the Settings window.
- A Shift_JIS file with half-width kana could fail to load with "not on the machine" (bytes such as those of `ﾃｷ` also read as UTF-8). Load program, the command line and files sent on the 11-pin SIO all take the reading that gives the machine's characters. A file that gives them either way (UTF-8 `é` is the same bytes as Shift_JIS `ﾃｩ`) is read as Shift_JIS, and you are told so.
- A broken controller settings file (`state/controller.json`) went back to the default preset without a word. The broken file is now kept under another name (`.bad-date`) and you are told at start.
- Pausing, applying Settings while paused, and resuming turned a grey made by blinking into black or white.
- The afterimage (real-like, and smooth with motion) ran on the wall clock whatever the speed. It now runs on the machine's time: at 2x or 4x the afterimage and the motion keep pace with the program, and pausing stops it.
- On Linux, no permission to read a controller showed as "No controller found". The Controller window now says to add the user to the input group.
- Loading a C source with `#include` files could stop with "Not enough free memory" partway, although there was room for the whole.
- An Intel HEX of machine code larger than about 23KB could not be loaded with Load program (files up to 256KB are read now).
- In the VS Code extension's debugger, a step while HALTed after a state was loaded could make the machine's time jump.

### Changed

- Counting how dark the LCD's dots are is lighter: running the emulated machine takes about a quarter of the time it did.
- The older ways to take pictures (`--shot out.png` and `--script`) are gone. Use `--shot <ROM> <out.png> [steps...]` ([Chapter 1](manual_en/01_WINDOWS.md)).

## 0.3.1 (2026-12-21)

### Fixed

- The LCD in the Display window could not be set back from "Real" to "Standard". The choice moved to "Standard", but the LCD stayed as "Real", and was saved so.

## 0.3.0 (2026-12-17)

### Added

- "Afterimage like the real LCD" in the Display window's afterimage: the dots are drawn as fast (a time constant of about 86 milliseconds) and as dark as a PC-G850VS's LCD, as filmed. Fast blinking gives the same greys as on the real machine, and blinking close to the LCD's scan (48 rows round in about 6.2 milliseconds) gives running bands, as on the real glass ([Chapter 6](manual_en/06_SETTINGS.md#afterimage-like-the-real-lcd)). The afterimage there was is kept as "Easy-to-read afterimage (frame interpolation)", still the default.
  - The afterimage in the Display window is now a choice of three: "No afterimage", "Easy-to-read afterimage (frame interpolation)" and "Afterimage like the real LCD". The choice is saved in the settings.
  - The same test program as on the real machine was run in this emulator, recorded and compared with the film of the real machine. The speed of turning on and off, the greys of blinking, and the spacing, direction and speed of the bands agree. A short light of only 10 to 20 milliseconds comes out fainter than on the real machine, and blinking 2 milliseconds on and off a little darker.
- The picture mode (`--shot`) has a new step, `afterimage:real` (afterimage like the real LCD) ([Chapter 1](manual_en/01_WINDOWS.md)).

### Changed

- The Controller window's picture is drawn anew. The body is shaped like a real controller, with grips and shoulder buttons. The shoulder buttons sit over the top corners: LB and RB in front, LT and RT behind (numbers on a DirectInput pad). A stick is a cap in a ring, and a button a dark circle with white letters. What is pressed lights, as before.

### Fixed

- When the saved RAM file (`internal-32KB.ram`) had the wrong size or could not be read, its ROM could not be opened at any start. The file is now kept under another name (`.bad-` and the date) and the machine starts with a cleared RAM (or goes on from the autosaved state, if there is one).
- With English shown, the controller presets that come with the emulator were still named in Japanese. They are now named in the language shown, "Number keys 2/4/6/8" and "Cursor keys". A preset you have made with that name keeps it.
- The main window pictures of the manual and the README showed `PRINT 1+2` and the answer `3.` faint (they were drawn with the darkness averaged from the middle of the typing).
- The manual and the README now say that the emulator does not start while Windows 11's Smart App Control is on (it is not signed), and how to turn it off ([Chapter 1](manual_en/01_WINDOWS.md#when-smart-app-control-is-on)).

## 0.2.0 (2026-12-13)

### Added

- A ROM split into banks, as g800 keeps it, works as it is. Put the files in the `rom` folder, and at start-up the banks are joined into `joined.rom` in the same folder, which is opened ([chapter 2](manual_en/02_ROM.md#a-rom-split-into-banks-as-g800-keeps-it)).
  - It reads `rom00.txt`, `rom01.txt`, … in Intel HEX as the monitor's `W` dumps them (`.ihx` and `.hex` too), the binary `rom00.bin`, … and `bank0.bin`, …, and the RAM image `base.txt` or `base.bin`.
  - `rom00-c000.ihx` to `rom00-f000.ihx`, dumped 4KB at a time on a machine with 8KB of RAM (as [readrom](https://github.com/fu-sen/readrom) does), make one bank, with no need for hexfile_merger.
  - Choosing one bank file with Open ROM, or with `--rom` on the command line, opens the banks of its folder joined. Open ROM has a new file type, "One bank of a split ROM".
  - When a bank is missing or the count is wrong, it says which file is missing and opens nothing.
- With PC-E200 family (PC-E200, PC-E220, PC-G802, PC-G813) and PC-G815 ROMs, the 11-pin SIO window and the SIO field of the status bar work too, and so does a real machine on a COM port. Until now they worked with the PC-G850 series only, and the other models had the command line and MCP only ([chapter 15](manual_en/15_SIO.md)).
- With PC-E200 family and PC-G815 ROMs, the Machine-code area window works too. Until now it said "The machine-code area cannot be read from the RAM now" and did not open.

### Changed

- The Windows program is now the same Avalonia program as the Linux one (the Windows-only program written with WinForms is gone). The buttons, menu, windows, keys, settings and data folder are as before, and the ROMs, RAM, states, settings and controller bindings carry on as they are. The packages now hold the libraries the window is drawn with (`libSkiaSharp.dll`, `libHarfBuzzSharp.dll`, `av_libglesv2.dll`) and their licenses.
- Being one program, what only the Windows program had works on Linux too:
  - The 11-pin SIO window's COM port (to a real machine on a USB serial cable). On Linux, choose `/dev/ttyUSB0` and the like.
  - Machine code (`.bin`, `.hex`, `.ihx`) sent as the Intel HEX the monitor's `R` takes, and received Intel HEX saved as a BIN.
  - The right-click menu on the toolbar and the status bar, the draggable line between the Z80 and the memory in Debug, and the column names in the Controller window.
  - A message cut short on the status bar can be read whole by hovering over it. Reading the screen again in the text window keeps the selection.
  - The address box in Debug does not turn the Japanese input method on.
  - The settings and 11-pin SIO windows scroll when they do not fit on the screen.
  - In the frameless views, the window's place is saved after every move.
  - When the emulator cannot start, a window says why.
  - The picture mode `--shot <ROM> <out.png> [steps...]` (the Windows program's form and steps), and the theme (`Light`, `Dark`) for `--manual-shots`.

### Fixed

- With PC-E200 family and PC-G815 ROMs, the free RAM and the RAM map are read right. These models keep their variables from 7800h down, not from 7700h as the PC-G850 series does.
  - "Free for BASIC" in the command line's `info` said 0 bytes.
  - The RAM map of the debugger and of `ram-map` was one "Unknown (pointers unreadable)" region.
- With PC-E200 family and PC-G815 ROMs, `reserve` on the command line run twice in a row could miss a key and end in MEMORY ERROR.
- The manual said the PC-E200 and E220 have 8 banks: the PC-E200 has 5, the PC-E220 8.
- On the PC-G815's LCD, the left edge (x=0) and the first column of the right controller could not be read back: `POINT` gave wrong answers there, and machine code reading the LCD misread the left edge. The same for the left edge of the PC-E200 family's LCD.
- With PC-G802, G813 and G815 ROMs, Load program could not put a C or assembler source into TEXT (it said RAM did not seem to be set up). These models have no RAM disk, so when `#include` files sit beside the source, it says so and loads nothing.
- Loading a C source again with an `#include` file shorter than before broke the files after it on the RAM disk and the head of TEXT.
- BASIC text whose lines end in CR alone was read as one line.
- The functions of the emulator's core (`g850core`) that read and write memory let a very large address or length (7FFFFFFFh and so on) slip past their range check.
- Loading Intel HEX or BIN with the machine-code area reserved, code that starts below 0100h and runs past it is refused, so as not to write over the system's area (`load-bin` still writes it).
- Closing SIO on a COM port while data was flowing could hang or crash.
- Using the old machine right after the ROM was changed could crash the app: it now gives an error message.
- On Ubuntu, an error while showing Help crashed the app.
- On Ubuntu, Browse in Load BIN and Save BIN crashed the app where there is no way to choose a file (Linux with neither the portal nor GTK, for example): it now gives an error message.
- BASIC with a label whose name holds a keyword (`*TOTAL`, `*TOP`, `*SCORE` and so on) was loaded with keywords made inside the label, and RUN gave ERROR 10. A program typed on the machine, saved and loaded back, broke the same way.
- After loading a state saved earlier than the present, the 11-pin SIO received nothing until the time caught up with the moment it was saved.
- The MCP server stopped on a request with a lone surrogate (`\ud800` and so on), and did not save the `--state` state.
- On the command line, `program --to` emptied the file when the machine had no program (without `--state`, for example). It now leaves the file alone and gives an error.
- On the command line, the `--state` state was not saved when a line of `script` failed, or when the `--png` file could not be written.
- Save program, and on the command line `program --to`, `save-bin`, `record`, `screen --png`, `--png` and the like, write to a temporary file first and then replace the file: a failure on the way leaves the old file whole.
- On Ubuntu, `--smoke-test` ended with exit code 0 even when a test failed.
- The key-row ports 11h and 12h are now separate latches. Writing one wiped the rows of the other, so machine code that asks "is any key down?" as the ROM does (11h=FFh, 12h=03h) got 0 with a key held, and its waiting loop never ended.
- When the settings file (state/settings.json) could not be opened (being synced, no right to read it and so on), the app crashed at start. It now starts on the default settings and, not to write over the file, does not save settings meanwhile.
- Started where its data folder cannot be made (the zip copy put under Program Files, for example), the app ended with a stack trace or with nothing shown. It now says why.
- Loading machine code with a long run of 00h padding before it (and the like) took 10 to 90 seconds guessing the address to CALL, with the window not answering. The guess now stops after a set number of steps (about 2 seconds on today's PCs) and is then rated low. Counted in steps, it does not change with the PC's speed.
- A program saved through the machine's SIO (which ends in 1Ah) was not taken for BASIC by Load program, and was typed in as keys.
- When reserving the machine-code area and the question whether to CALL the guessed address overlapped, answering Yes could leave the CALL undone.
- On the PC-E200 family and the PC-G815 (the 4MHz models), a typed key was now and then lost: the key interrupt of a key pressed while the ROM had interrupts off was thrown away. A lost digit of a line number could even write over another line. (Typing 60 lines, 6 came out wrong on the E200 and 9 on the G802 and G813; now none.)
- The PC's Delete key gave the machine's BS (delete to the left), not DEL (delete at the cursor). The machine's DEL is SHIFT+INS, and on the PC-E220 the key at CONST's place. The command line's key name `DEL` is the same now.
- When the ROM was changed or a state loaded while a question about loading machine code was open, what had been decided for the old machine (writing, CALL) could be done to the new one, writing over its machine-code area.
- On Ubuntu, a data folder that cannot be made said "already running". It now says why.
- The Linux chapter says that Ubuntu 24.04 or later is needed (on older ones the emulator's core does not run).
- The manual's "addresses and byte counts are hex" now says that only the byte count of `memory` is decimal.
- In the Linux build, where the Z80's `JR` went could depend on the C compiler's order of evaluation. The repeat timing of `OTDR` (21 states) is fixed too.

## 0.1.0 (2026-12-05)

The first release.

- The machine: an emulator of the PC-G850 series (PC-G850, G850S, G850V, G850VS): the Z80 (8MHz on the G850 series), the LCD (real look, contrast, afterimage), the keys, the timer and the buzzer. ROMs of the PC-E200 family (PC-E200, E220, G802), the PC-G813 and the PC-G815 run too. The case is chosen for each ROM.
- Load program: BASIC straight into RAM, machine code (BIN, Intel HEX) into RAM, sources for the machine's C and assembler into TEXT. It can go on to RUN, CALL or compile. When the address to CALL is not known, it is guessed from the bytes.
- The 11-pin SIO: talks to TEXT's Sio, the monitor's `R` and `W`, and `OPEN "COM:"`. Through a COM port of the PC it can talk to a real machine.
- Debugger: the Z80's registers, the RAM map, viewing and changing memory, loading and saving BIN and Intel HEX.
- Command line and MCP: `pokecom-g850` runs BASIC and programs without a window. `pokecom-g850 mcp` is an MCP server for AI tools.
- Updates: a new version is announced on the toolbar. The installer copy and the Ubuntu `install.sh` copy can update from there.
- Packages: Windows (installer, zip, command line), Ubuntu (tar.gz, `.deb`), Mac (command line only; Apple silicon and Intel).
