# PC-G850 Series Emulator (PokeComG850)

[日本語](README.md) · [Manual](docs/manual_en/README.md)

An emulator that runs the SHARP **PC-G850 series** pocket computers (PC-G850, G850S, G850V, G850VS) on a PC, straight from the real machine's ROM. On Windows and Ubuntu it runs in a window, and it can also be driven from the command line or from AI tools (MCP). Everything from the CPU (Z80) to the LCD, the keys and the 11-pin interface is emulated, so BASIC, C and the assembler all run as the ROM of the real machine runs them.
ROMs of the PC-E200 family (PC-E200, E220, G802), the PC-G813 and the PC-G815 run too. Its window is made after the [PC-E500 emulator](https://github.com/litchi-gh/pc-e500_emulator_pockecom).

![Main window (PC-G850V)](app/manual/images-en/main-g850v.png)

## Models

| Model | ROM | CPU (Z80) clock | LCD |
|---|---|---|---|
| PC-G850, G850S, G850V, G850VS | 288KB to 352KB (18 to 22 banks) | 8MHz | 144×48 dots and 17 symbols |
| PC-E200, E220, G802, G813 | 80KB, 128KB, 256KB (5, 8, 16 banks) | 4MHz | 24 characters × 4 lines, with gaps between the character cells |
| PC-G815 | 256KB (16 banks) | 4MHz | 144×32 dots with no gaps |

**No ROM is included.** Dump it from your own machine and put it in the `rom` folder of the data folder (see [ROM](#rom) below).

## Requirements

| System | What runs | Details |
|---|---|---|
| Windows 10 / 11 (x64) | The emulator with a window, the command line, MCP | [Chapter 1](docs/manual_en/01_WINDOWS.md) |
| Ubuntu 24.04 or later (x86-64) | The emulator with a window, the command line, MCP | [Chapter 1 (Linux)](docs/manual_en/01_LINUX.md) |
| macOS 15 or later (14 should work too), Apple silicon or Intel | The command line, MCP (not yet tried on a real Mac) | [Chapter 1 (macOS)](docs/manual_en/01_MACOS.md) |

The Windows version in more detail:

| Item | Requirement |
|---|---|
| OS | **Windows 10 / 11 (64-bit, x64)**. The .NET runtime is included, so nothing else needs installing |
| CPU | An x64 CPU. Any PC from the last ten years or so is enough |
| Memory | The app uses about 100MB |
| Disk | About 190MB (ROMs, states and other data not counted) |
| Screen | 1280×800 or more is recommended (the window can be resized) |
| Sound | A sound device for the buzzer (it runs without one) |

- Measured on a Core i5-1235U, the emulation runs about 40 times as fast as the real machine on one core. At normal speed the app used about 7% of one core (drawing included) and about 100MB of memory.
- It was tried on Windows 11 (x64). Windows 10 and Windows on ARM have not been tried.

## Highlights

### A case like the real one

The keys' places, shapes and labels and the LCD's symbols follow measurements from photos of the real machines. The case is chosen for each ROM: the four PC-G850 series looks, and for the E200 family, G813 and G815 ROMs the PC-E200, E220, G801 to G830 and G815 looks. The keys can be pressed with the mouse or the PC keyboard.

| | |
|---|---|
| ![PC-E220 case](app/manual/images/body-e220.png) | ![PC-G815 case](app/manual/images/body-g815.png) |
| The PC-E220 case | The PC-G815 case |

### The real-look LCD and contrast

Choose a real-look display with gaps between the dots, and the contrast (0 to 100). The symbols that are off also get lighter or darker with the contrast, as on the real machine.

![The LCD in the real look](app/manual/images/lcd-real.png)

### The LCD's afterimage (smooth movement, or the real machine's look)

With "Easy-to-read afterimage (frame interpolation)", things that move a dot at a time (the player in a game, for example) slide smoothly from one place to the next. Even when a game redraws the screen only a few times a second, the movement does not jerk.

With "Afterimage like the real LCD", the dots are drawn as slow and as dark as the real LCD, as filmed. Programs made for the afterimage, or for the greys of blinking, look as on the real machine ([Chapter 6](docs/manual_en/06_SETTINGS.md#afterimage-like-the-real-lcd)).

### Play with a game controller

Assign the machine's keys to the buttons of an Xbox-style (XInput) pad, or of a PlayStation, Switch or generic USB pad (the DirectInput kind). The button you press lights up on the picture of the pad, so you can check the assignments as you make them. Keep as many sets of assignments as you like as presets.

![Controller](app/manual/images-en/controller.png)

### Case-only and screen-only windows

Double-click where there are no keys on the case to go "normal → case only → screen only". Everything is in the right-click menu.

| Case only | Screen only | Right-click menu |
|---|---|---|
| ![Case-only view](app/manual/images-en/window-body.png) | ![Screen-only view](app/manual/images-en/window-screen.png) | ![Right-click menu](app/manual/images-en/context-menu.png) |

### Loading and running programs

Load a program written on the PC with the toolbar or by drag and drop. BASIC goes straight into RAM, machine code (BIN, Intel HEX) is written to RAM, and a source for the machine's C or assembler goes into TEXT. With "Run after loading", BASIC is RUN, machine code CALLed, C compiled and run, and assembler assembled. When the address to CALL is not known, it is guessed from the bytes by following the Z80 instructions.

### The 11-pin SIO and the machine-code area

Plug a PC into the 11 pins and exchange data with TEXT's Sio, the monitor's R and W, and `OPEN "COM:"`. Through a COM port of the PC, the emulator can also talk to a real machine (tried with one). The machine-code area window shows the RAM as a bar and sets the size `USER` reserves.

| | |
|---|---|
| ![11-pin SIO window](app/manual/images-en/sio.png) | ![Machine-code area window](app/manual/images-en/machine-code.png) |
| The 11-pin SIO | The machine-code area |

### Copying the screen's text and pasting programs

The LCD's text can be read and copied. Text on the clipboard can be sent as key presses, so a program written on the PC can be pasted in.

![Text I/O](app/manual/images-en/text-transfer.png)

### Debugger

See the Z80's registers, flags and stack and the 64KB of memory, and change the RAM where it stands. The RAM map colours the machine-code area, the files, TEXT, BASIC, the free space, the variables and the work areas. BIN and Intel HEX files can be loaded and saved, and the memory view has a checksum for every 8 bytes.

![Debug window](app/manual/images-en/debugger.png)

### The command line and AI tools (MCP)

`pokecom-g850` runs the emulator without a window. It can run BASIC and give back the LCD, so it is also good for testing programs automatically. `pokecom-g850 mcp` is an MCP server, with which AI tools such as Claude Code can write programs and run them for real (see [The command line and MCP](#the-command-line-and-mcp) below).

```console
> app\pokecom-g850.exe exec "PRINT 12*34"
PRINT 12*34
                    408.
>
```

### And more

- Saving: the RAM and the state are saved for each ROM every 5 seconds, at power off and at exit, and the next start goes on from there. A state can be saved and loaded at any time.
- The RESET hole and All Reset bring up the ROM's "MEMORY CLEAR O.K.?"; N keeps the memory.
- Speed: 0.5 to 4 times. The buzzer sounds too.
- Language and theme: Japanese and English, light and dark.
- Linux (Ubuntu): the same emulator with a window and the command line, installed by pasting one line into a terminal (see Getting started below).
- Updates: the emulator with a window tells you on its toolbar when a new version is out. A copy installed with the installer or `install.sh` updates itself from that notice. The zip, the `.deb` and the command line are updated by hand ([Windows](docs/manual_en/01_WINDOWS.md#updating), [Linux](docs/manual_en/01_LINUX.md#updating-and-uninstalling), [macOS](docs/manual_en/01_MACOS.md#updating)).

Not there yet: the UART (`COM1:`) of the 11 pins.

<details>
<summary>All the features</summary>

- The machine: the Z80 (8MHz on the G850 series, from about 8.03MHz measured by recording the sound of a real PC-G850VS (g800 counts 9MHz); 4MHz on the others), switching ROM banks, 32KB of RAM, the keys, the timer, the buzzer
- LCD: 144×48 dots and 17 symbols on the G850 series. 24 characters × 4 lines with gaps between the character cells on the E200 family and the G813; 144×32 dots with no gaps on the G815
- The picture of the machine: key places measured on photographs of the real machines. The case is chosen for each ROM ("Cases" below)
- The LCD's look: the real look (dots apart), contrast, afterimage (easy to read, by frame interpolation, or like the real LCD, as filmed), the grey of blinking
- Saving: the RAM and state of each ROM are saved every 5 seconds, at power-off and at exit, and the next start goes on from there. Save state and Load state
- The RESET hole and All Reset (the ROM's "MEMORY CLEAR O.K.?" shows; N keeps the memory)
- Text I/O: reading the LCD's text (24 characters × 6 lines; 4 lines on the E200 family, the G813 and the G815), typing from the clipboard
- Load program (from the toolbar or by drag and drop): BASIC (text with every line numbered) goes straight into RAM (in RUN or PRO mode, in place of the program there). Machine code is written to RAM: a BIN at the address asked for, an Intel HEX (.ihx, .hex) at the addresses in the file. A source for the machine's C or assembler (.c, .asm) goes into TEXT. Other text (.bas, .txt) is typed on the keys. A WAV (.wav) is put in the cassette deck as a tape. A .g850 brings back the machine-code area and BASIC (".g850" below). Files of other kinds and contents that are not text are not loaded. A state (.g850state) dropped on the window is loaded, and a ROM (.rom) opened
- The machine-code area: when machine code reaches outside the machine-code area (from 0100h, reserved with the monitor's `USER`), you are asked whether to reserve it first. With Yes, `MON` and `USER` are typed to reserve the area before the code is written (the ROM moves the files and the BASIC program up)
- The Machine-code area window (the right-click menu, the status bar): bars show the RAM as it is and as it will be after a new size, and the size is set by typing `USER`
- Run after loading: the check box of the file chooser types RUN for BASIC and CALL for machine code, compiles and runs the machine's C and assembles an assembler source (each kind chosen in Settings). The address to CALL is the start address of the Intel HEX, the one `CALL &H…` into its range in the BASIC program when there is one, or else an address guessed from its contents (chosen by following the Z80 instructions; you are asked before it is run)
- Save BASIC: saves the BASIC program in RAM as text with line numbers (UTF-8). Loaded back with Load program, the RAM is the same
- .g850: Save state with the file type .g850 saves only the machine-code area and the BASIC program. Load state, Load program or a drop brings both back, widening the area (the browser version of the emulator reads it too)
- Debug: the Z80's registers, flags and stack, a memory map of the RAM (machine-code area, files, TEXT, BASIC, free, variables, work area), viewing and changing the 64KB of memory (RAM only), loading and saving BIN and Intel HEX (saving a length or up to an end address)
- Cassette: the sound of `BSAVE` and `BSAVE M` is saved as a WAV, and a WAV put in with Load program is read by `BLOAD` and `BLOAD M` (`CSAVE` and `CLOAD` on the PC-E200 family, PC-G813 and PC-G815)
- Recording: the machine's picture and sound as an MP4 (1280×720, 60 frames a second; ffmpeg on Linux)
- The 11-pin SIO: plugs a PC into the 11 pins and exchanges with TEXT's Sio Save and Load, the monitor's R and W, and `PRINT #` and `INPUT #` after `OPEN "COM:"`. A COM port of the PC can take its place, to exchange with a real machine (with PC-E200 family, PC-G813 and PC-G815 ROMs too)
- The CE-126P printer: `LPRINT` and `LLIST` print on 24-column paper, which can be saved as text or PNG and sent on to a USB thermal printer or a printer of the PC ([docs/manual_en/16_CE-126P.md](docs/manual_en/16_CE-126P.md))
- Controllers (gamepads), speed 0.5 to 4 times, Case only and Screen only windows, Japanese and English, light and dark

- The command line and MCP: `app\pokecom-g850.exe` runs the machine with no window ("The command line and MCP" below)

- Linux (Ubuntu): the emulator with the same window as on Windows, and the command line, installed from Releases with `install.sh` (the window and the command line checked on Ubuntu under WSL; [docs/manual_en/01_LINUX.md](docs/manual_en/01_LINUX.md))
- macOS: the command line `pokecom-g850` (built and started on GitHub's Macs; not checked on a real Mac yet; [docs/manual_en/01_MACOS.md](docs/manual_en/01_MACOS.md))

- Updates: the emulator with a window announces a newer release on the toolbar; a copy put in with the installer or `install.sh` updates from that notice. The zip, the `.deb` and the command line are updated by hand ([Windows](docs/manual_en/01_WINDOWS.md#updating), [Linux](docs/manual_en/01_LINUX.md#updating-and-uninstalling), [macOS](docs/manual_en/01_MACOS.md#updating))

</details>

## Getting started (Windows)

For Ubuntu see [chapter 1 (Linux)](docs/manual_en/01_LINUX.md#installing), for a Mac [chapter 1 (macOS)](docs/manual_en/01_MACOS.md#installing): on both, one line pasted in a terminal downloads and installs.

Ubuntu:

```sh
wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

Mac (the command line `pokecom-g850`):

```sh
curl -fsSL https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

What follows is for Windows.

1. Get the installer (`-setup.exe`) or the zip from [Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases). It is for Windows x64 and needs no separate .NET install. The release notes list each file's SHA-256: compare it with what PowerShell's `Get-FileHash <file>` prints to check a download. The files are not signed, so they do not start while Windows 11's Smart App Control is on: turn it off first ([how](docs/manual_en/01_WINDOWS.md#when-smart-app-control-is-on)).
2. Put the ROM dumped from your machine in the data folder's `rom`. "Open the data folder" in the right-click menu opens it (`%LocalAppData%\PockeComG850\rom` when installed, `rom` beside `PC-G850.exe` with the zip).
3. Start it and answer Y to `MEMORY CLEAR O.K.?`.

To build it from the source, see "Building" below.

## Cases

The case is chosen with Appearance in Settings, from those that suit the kind of LCD the open ROM drives.

| ROM | Cases |
|---|---|
| PC-G850 series | PC-G850, PC-G850S, PC-G850V, PC-G850VS (the colour and model name change) |
| PC-E200, E220, G802, G813 (an LCD with gaps between the character cells) | PC-E200, PC-E220, PC-G801, PC-G802, PC-G803, PC-G805, PC-G811, PC-G813, PC-G820(S), PC-G830(S) |
| PC-G815 (an LCD with no gaps) | PC-G815 |

The case chosen is kept for each ROM. A ROM opened for the first time gets its own case when its model is known (G813, G815, G802, E220); otherwise the case last chosen for the same kind of LCD.
The PC-G801, G803, G805, G811, G820 and G830 have no ROM, so their cases are drawn from photographs (the G801 and G811 have the case of the PC-G802; the G803, G805, G820 and G830 that of the PC-G813).

## ROM

**ROM images are not included.** Dump the ROM from your own machine and put it in the data folder's `rom` (beside `PC-G850.exe` with the zip or a build, `%LocalAppData%\PockeComG850\rom` when installed).
At start-up the ROM last opened with Open ROM is opened. Without it, of the `.rom` and `.bin` files in `app\rom`, the first of `PC-G850VS.ROM`, `PC-G850V.ROM`, `PC-G850S.ROM` and `PC-G850.ROM` (the newest model first) is opened, else the first by name in character-code order (the command line and the VS Code extension pick in the same order).
The format is the 16KB banks in order (18 banks on the PC-G850, 19 on the PC-G850S, 22 on the PC-G850V and G850VS, 5 on the PC-E200, 8 on the PC-E220, 16 on the PC-G802, G813 and G815).
g800's 64-byte RAM image (base.bin) may come in front. On the G850 series it is skipped, and the ROM's start-up code makes the start of RAM. On the E200 family, the G813 and the G815 it is copied to the start of RAM at every start, as g800 does (without it, the same values as g800's are copied).
g800's files of one bank each (`rom00.txt`, `rom01.txt`, … or `.ihx`, `.bin`) are joined into one at start-up when put in the `rom` folder ([chapter 2](docs/manual_en/02_ROM.md#a-rom-split-into-banks-as-g800-keeps-it)).
A ROM of the PC-E500 series is told to be not for this emulator.

## PC keys

| PC | Machine |
|---|---|
| Letters, digits, symbols | That key (symbols are sent with SHIFT) |
| Enter, BackSpace, Insert, Tab, arrows | ↵, BS, INS, TAB, cursor keys |
| Delete | DEL (SHIFT+INS; on the PC-E220 the key at CONST's place) |
| Esc | ON (BREAK) |
| F1 / F2 | BASIC / TEXT |
| F3, Home | CLS |
| F4 | 2ndF |
| F5 / F6 / F7 | ANS / CONST / MDF |
| F8 / F9 | KANA / CAPS |
| Ctrl+C / Ctrl+V / Ctrl+D | Text I/O / paste / Debug |

A short click on SHIFT in the picture holds it for the next key. After a long press, or when pressed together with another key, it comes up with the button. While the PC's Shift alone is held, the machine's SHIFT is held too (as a game's button).
On the E200 family, the G813 and the G815, the PC keys reach the keys in the places of the G850's (on the E220, for example, F1 is CAL and F2 is BASIC).

## The command line and MCP

`app\pokecom-g850.exe` runs the emulator with no window. Running a line of BASIC, running a program and taking the screen, pressing keys and reading the LCD can be done from a terminal or a script. `pokecom-g850 mcp` is an MCP server through which AI tools such as Claude Code do the same.

```console
> app\pokecom-g850.exe exec "PRINT 12*34"
PRINT 12*34
                    408.
>
```

- The machine starts afresh every time, and the RAM, settings and autosave of the emulator with a window are never touched. `--state` keeps the state.
- It runs as fast as the PC goes. A "second" is a second of the emulator's own time.
- The ROM is looked for with `--rom`, then the environment variable `POKECOM_G850_ROM`, then a `rom` folder (in the current folder, in the folder of `pokecom-g850.exe` and so on).
- `pokecom-g850 help` lists the commands, and `pokecom-g850 help run` explains one. The exit codes are 0 fine, 1 an error, 2 wrong use, 3 not ended in time, 4 a BASIC error.
- Its use follows the PC-E500 emulator's `pokecom-e500`. There are no commands for what the G850 lacks (CE-140F, RAM cards). `sio-send` and `sio-received` of the 11-pin SIO are commands of the G850 only.

## Building

The Visual Studio C++ x64 build tools and the .NET 10 SDK are used.

```powershell
./build.ps1   # makes bin\g850core.dll and puts out app\PC-G850.exe and app\pokecom-g850.exe
./test.ps1    # the core test (starts with a ROM in app\rom and computes 1+2), the command line test, the window test (--smoke-test), and the bench of the guess of where to CALL
```

Building the Linux and macOS versions, and making the packages (zip, tar.gz, .deb), are in [docs/BUILD.md](docs/BUILD.md).

For checking, there is a mode that takes a picture of the window (settings and RAM are not saved). The output folder is made when it is not there. Errors show no dialog: they go to standard error, with exit code 1.

```powershell
app\PC-G850.exe --shot app\rom\PC-G850.ROM out.png tap:Y run:1 tap:CLS "type:PRINT 1+2\n" text
```

The steps are run:seconds, tap:key, type:text, press:key, model:case, real, save:file, load:file, reset, resetpin (the RESET hole), view:view, afterimage (afterimage:real for the one like the real LCD), flush, program:file (Load program; a BIN as program:file@address), programrun:file (load and run), export:file (Save BASIC), ram:file (write out the RAM), sound:seconds, and text (put out the LCD's text).

## Documents

| File | What is in it |
|---|---|
| [docs/manual_en/README.md](docs/manual_en/README.md) | The manual's contents (Windows, Linux, macOS, using it, the command line, MCP, troubleshooting, the 11-pin SIO) |
| [app/manual/index_en.html](app/manual/index_en.html) | The manual with pictures (Help on the toolbar opens it) |
| [docs/BUILD.md](docs/BUILD.md) | Building, testing, making the packages, and how the code is laid out (in Japanese) |
| [docs/CHANGELOG_en.md](docs/CHANGELOG_en.md) | What changed in each version |

## Licence

Where everything comes from is in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). SHARP, PC-G850 and other names are trademarks of their owners. This project has nothing to do with SHARP Corporation.
