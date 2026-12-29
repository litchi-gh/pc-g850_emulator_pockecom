# 11. The command line (pokecom-g850)

`pokecom-g850` runs the emulator with no window. Running a line of BASIC, running a program and taking its results, pressing keys and reading the LCD: these can be done from a terminal, a script or automated tests.

```console
> pokecom-g850 exec "PRINT 12*34"
PRINT 12*34
                    408.
>
```

- The real machine's ROM runs as it is. The machine is the same as in the emulator with a window (`g850core.dll`).
- It runs as fast as the PC goes. Every "second" is a second of the emulator's own time.
- The machine starts afresh every time. At start it answers Y to `MEMORY CLEAR O.K.?` and goes to BASIC's RUN prompt. **The RAM, settings and autosave of the emulator with a window are never touched.**

## What you need

`pokecom-g850.exe` comes in the installer and in `PC-G850-Emulator-<version>-win-x64.zip` on [Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases); `pokecom-g850-<version>-win-x64.zip` holds the command line alone ([Chapter 1](01_WINDOWS.md)). Building from the source with `build.ps1` ([Chapter 1](01_WINDOWS.md#building-from-the-source)) gives `app\pokecom-g850.exe`. To call it from anywhere, add its folder to the PATH, or call it by its full path. The examples in this chapter write `pokecom-g850`.

### Finding the ROM

It is looked for in this order, and the first found is used.

1. The file given with `--rom`
2. The file in the environment variable `POKECOM_G850_ROM`
3. In a `rom` folder. `rom` in the current folder, `rom` in the folder of `pokecom-g850.exe`, and `%LocalAppData%\PockeComG850\rom` are looked at in that order, and the first folder with a ROM is used. In it, the first there of `PC-G850VS.ROM`, `PC-G850V.ROM`, `PC-G850S.ROM` and `PC-G850.ROM` (the newest model first) is used; otherwise the first by name in character-code order (capitals and small letters told apart). The VS Code extension's `g850` command, and the emulator with a window at its first start, pick in the same order (with `PC-G850VS.ROM` in `app\rom`, all of them use it)

In a `rom` folder, a file is taken as a ROM when its extension is `.rom` or `.bin` and its size is a multiple of 16KB (32KB or more; 64 bytes may come in front). PC-E500 series ROMs are left out. g800's files of one bank each (`rom00.txt` and so on) are joined into `joined.rom`, which is used ([chapter 2](02_ROM.md#a-rom-split-into-banks-as-g800-keeps-it)).

`pokecom-g850 roms` lists the ROMs found. `pokecom-g850 info` tells the ROM in use.

```console
> pokecom-g850 info
ROM: PC-G850VS.ROM, 22 pages (G850V/VS)
Clock: 8 MHz
RAM: 32KB
Power: on
Symbols: RUN CAPS DEG
Machine-code area: none
Free for BASIC: 30179 bytes
Emulated time: 2.7 s
```

## Basic use

```
pokecom-g850 <command> [arguments] [options]
```

`pokecom-g850 help` lists the commands, and `pokecom-g850 help <command>` explains one. Every command is in [Chapter 12](12_CLI_REFERENCE.md).

### Running a line of BASIC: exec

```console
> pokecom-g850 exec "PRINT 1+2"
PRINT 1+2
                      3.
>
```

At the end it shows the LCD's text. It is taken as ended when `>` shows, when an error shows, or when an answer is shown at the right, as for `A=5` or `1+2`, and the screen stays as it is.

### Running a program: run

```console
> type sq.bas
10 INPUT "N=";N
20 FOR I=1 TO N
30 PRINT I;I*I
40 NEXT I
50 PRINT "OK"

> pokecom-g850 run sq.bas --input 3
N=3
1.1.
2.4.
3.9.
OK
>
```

- `--input` is what is typed for `INPUT`. For several lines, separate them with `\n` (`--input "3\n5"`).
- Only the last six lines stay on the LCD (four with ROMs of the PC-E200 series, the PC-G813 and the PC-G815).
- A file name of `-` reads standard input. `--program "10 PRINT 1\n20 PRINT 2"` gives the program directly.
- BASIC text (UTF-8 or Shift_JIS), BIN (`.bin`), Intel HEX (`.ihx`, `.hex`) and sources for the machine's C and assembler (`.c`, `.asm`; put into TEXT and built before running; [Chapter 12](12_CLI_REFERENCE.md)) can be read. BASIC goes straight into RAM, as Load program of the emulator with a window does.
- `--seconds` sets how long to wait for it to end (60 seconds by default).

### Keeping the state: --state

The machine is made afresh every time, so to go on from where it was, add `--state`. When the file is there it starts from that state, and the state at the end is written back (the file is made when it is not there).

```console
> pokecom-g850 run --program "10 A=5" --state work.g850state
RUN
>
> pokecom-g850 exec "PRINT A" --state work.g850state
PRINT A
                      5.
>
```

The state file has the same format as Save state and Load state of the emulator with a window.

### Running several: script

Runs a file of commands, one to a line, in order on the same machine.

```console
> type demo.txt
# one command to a line; from # on is skipped
load sq.bas
type "RUN\n"
wait-text "N="
type "4\n"
wait 2
screen --png demo.png

> pokecom-g850 script demo.txt
```

- Words are separated by spaces. A word with spaces is put in `"..."`, and a `"` inside is written `""` (`load --program "10 PRINT ""DONE"""`).
- In the text of `type`, `run` and `load`, `\n` is a new line.
- It stops at a line with an error and shows its line number and the error. It also stops where a command returns an exit code other than 0.
- A file name of `-` reads standard input.
- `start` (start a fresh machine again) and `key-down` and `key-up` (hold keys down, let them go) can be used only in scripts and MCP.

### Keeping the screen and the sound

```console
> pokecom-g850 exec "PRINT 1" --png lcd.png
> pokecom-g850 screen --png lcd.png --scale 2
> pokecom-g850 record beep.wav --line "BEEP 3"
```

`--png` keeps the LCD at the end as a PNG, and `record` keeps the sound (BEEP) as a WAV. The LCD's PNG draws a dot as `--scale` pixels (4 by default). The PC-G850 series has 144×48 dots, the others 144×32.

## Options for every command

| Option | What it does |
|---|---|
| `--rom <file>` | The ROM |
| `--state <file>` | Starts from this state and writes the state at the end back (makes it when it is not there) |
| `--png <file>` | Saves the LCD at the end as a PNG |
| `--json` | Answers in JSON |
| `--lang ja` / `--lang en` | The language of the messages (Windows' display language when left out) |
| `--help` | Shows the help |

## Taking the results

### Exit codes

| Code | Meaning |
|---|---|
| 0 | Fine |
| 1 | Error (no such file, no ROM found, a wrong key name and so on) |
| 2 | Wrong use (an unknown command or option, arguments missing and so on) |
| 3 | It did not end in time (running, or waiting for input) |
| 4 | A BASIC error |

A BASIC error is told by a line `ERROR 10` or `ERROR 10 IN 20` on the LCD.

```console
> pokecom-g850 exec "PRIMT 5"
PRIMT 5
ERROR 10
BASIC error: ERROR 10
> echo $LASTEXITCODE
4
```

Results and the screen go to standard output; why something did not work goes to standard error.

### JSON

```console
> pokecom-g850 run sq.bas --input 3 --json
{"code":0,"text":"","screen":["N=3","1.1.","2.4.","3.9.","OK",">"],"symbols":["RUN","CAPS","DEG"]}
```

| Item | What it holds |
|---|---|
| `code` | The same number as the exit code |
| `text` | The result, or what went wrong |
| `screen` | The LCD's lines (only for commands that show the screen) |
| `symbols` | The symbols lit (`RUN`, `PRO`, `BUSY`, `CAPS`, `DEG` and others) |

`script` with `--json` puts out a line of JSON for each command.

## Examples

### Putting machine code in and calling it

```
# ml.txt: reserve 100h bytes of machine-code area, write 3 bytes and call them
reserve 100
poke 100 "3E 41 C9"
exec "CALL &H100"
registers
```

```console
> pokecom-g850 script ml.txt
```

BIN and Intel HEX files can be read with `run` and `load` too. When they reach outside the machine-code area, the area is reserved that far before they are written.

```console
> pokecom-g850 run code.ihx --call 100
CALL &H0100
>
Reserved 0100-0102 for machine code and wrote 0100-0102. Ran it with CALL &H0100.
```

For a BIN, `--address` gives the address to write it at. With neither `--call` nor a `CALL &H…` in the BASIC program, it is only loaded, and the address it seems to be called at is told.

### Holding a game's keys

```
# game.txt
load game.bas
type "RUN\n"
wait 2
key-down RIGHT
wait 1.5
key-up RIGHT
screen --png after.png
```

The key names are letters and digits, `ENTER` `SPACE` `BS` `INS` `TAB` `LEFT` `RIGHT` `UP` `DOWN` `SHIFT` `BASIC` `TEXT` `CAPS` `KANA` `2ndF` `CLS` `ON/BRK` `OFF` `ANS` `CONST` `MDF`, and what is printed on the other keys (`SIN` `COS` `SQRT` `PI` `M+` `R-CM` `FSE` `DEG` `NPR` and so on). `ON/BRK` can also be written `ON`, `BRK` or `BREAK`. Joined with `+`, as in `SHIFT+Q`, keys are pressed together.

### Trying other ROMs

```powershell
foreach ($rom in Get-ChildItem roms\*.ROM) {
  pokecom-g850 run test.bas --rom $rom.FullName
  if ($LASTEXITCODE -ne 0) { break }
}
```

---

[← 10. Saving and resetting](10_SAVE.md) ｜ [Contents](README.md) ｜ [12. pokecom-g850 commands →](12_CLI_REFERENCE.md)
