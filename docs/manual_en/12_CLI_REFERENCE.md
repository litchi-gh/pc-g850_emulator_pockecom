# 12. pokecom-g850 commands

Every command of [Chapter 11](11_CLI.md). `pokecom-g850 help <command>` shows them too. The MCP tools ([Chapter 13](13_MCP.md)) are the same, with `-` in the names made `_`.

- `<...>` is required and `[...]` may be left out. Arguments that can be written without a name can also be written as `--name value`.
- A number in brackets is the value when left out. Seconds are the emulator's own time.
- Addresses and byte counts are hex (`100`, `&H100`, `0x100`, `$100`, `100H`). Only the byte count of `memory` is decimal.

## Options for every command

| Option | What it does |
|---|---|
| `--rom <file>` | The ROM (left out, `POKECOM_G850_ROM` or one in a `rom` folder) |
| `--state <file>` | Starts from this state and writes the state at the end back (makes it when it is not there) |
| `--png <file>` | Saves the LCD at the end as a PNG |
| `--no-printer` | Without the CE-126P |
| `--json` | Answers in JSON |
| `--lang <ja or en>` | The language of the messages |
| `--help` | Shows the help |

## The machine

### start

```
pokecom-g850 start [rom]
```

Starts a fresh machine (the RAM empty, the memory initialised) at BASIC's RUN prompt. Other commands start a machine by themselves when needed; use this to start over or to change to another ROM. It can be used only in scripts and MCP.

| Argument | What it is |
|---|---|
| `rom` | The ROM file (left out, kept as it is, or looked for) |

### info

```
pokecom-g850 info
```

Shows the ROM, the clock, the power, the symbols lit, the CE-126P and auto power off, the machine-code area, BASIC's free memory and the time passed in the emulator.

### configure

```
pokecom-g850 configure
```

Changes the set-up; the machine keeps running.

| Argument | What it is |
|---|---|
| `--printer` | Connect the CE-126P printer (`on` or `off`; `on` at the start) |
| `--auto-power-off` | Let the machine switch itself off when left alone, after about 10 minutes (`on` or `off`; `off` at the start) |

### reset

```
pokecom-g850 reset
```

Presses the RESET hole. The ROM asks `MEMORY CLEAR O.K.?` and is answered N, so the data stays.

### all-reset

```
pokecom-g850 all-reset [answer]
```

Presses the RESET hole and answers the ROM's `MEMORY CLEAR O.K.?`.

| Argument | What it is |
|---|---|
| `answer` | `yes` erases everything, `no` keeps it. Left out, it stops at the question |

### save-state

```
pokecom-g850 save-state <path>
```

Saves the machine's state to a file (the emulator with a window reads it too).

| Argument | What it is |
|---|---|
| `path` | A file name ending in `.g850state` |

### load-state

```
pokecom-g850 load-state <path>
```

Goes back to a saved state (of the same ROM).

| Argument | What it is |
|---|---|
| `path` | A file name ending in `.g850state` |

### roms

```
pokecom-g850 roms
```

Lists the ROMs found.

## Programs

### run

```
pokecom-g850 run [file]
```

Replaces the BASIC program with this one, runs it and shows the screen.

Machine code (a BIN written at `--address`, or an Intel HEX) is written with the machine-code area reserved that far, and run by `CALL` at `--call`, or at a sure address (the start-address record of an Intel HEX, or the one `CALL &H…` into its range in the BASIC program). With neither, it is only loaded, and the address to `CALL` guessed from its contents is told (how it is settled: [Chapter 7](07_PROGRAMS.md#run-after-loading-machine-code)).

A source for the machine's C (`.c`) or assembler (`.asm`) goes into TEXT (a C file's `#include` files onto the RAM disk). C is compiled and run with 2ndF, TEXT, G, and waited for until `*EXIT` shows; assembler is assembled with 2ndF, BASIC, A, A, and waited for until `complete !` shows (run it with `exec "CALL &H100"` or the like). These keys work on the PC-G850 series only.

| Argument | What it is |
|---|---|
| `file` | The program file: BASIC text (UTF-8 or Shift_JIS), a BIN (`.bin`), an Intel HEX (`.ihx`, `.hex`), or a source for the machine's C (`.c`) or assembler (`.asm`). `-` is standard input |
| `--program` | The program's text, one line number to a line |
| `--input` | Typed while it runs, one line for each `INPUT` |
| `--address` | The address to write a BIN at (hex) |
| `--call` | The address to `CALL` machine code at (hex) |
| `--seconds` | Seconds to wait for it to end (60) |

### load

```
pokecom-g850 load [file]
```

Loads a program (without running it). As the emulator's Load program does, BASIC text goes straight into RAM, a BIN to `--address` and an Intel HEX to the addresses in the file (with the machine-code area reserved that far). A C (`.c`) or assembler (`.asm`) source goes into TEXT. For machine code, the address to `CALL` is told too.

```console
> pokecom-g850 load prog.bin --address 100
Reserved 0100-014B for machine code and wrote 0100-014B. The address to CALL looks like 0120h (guessed from its contents, confidence: high; others: 0127h, 0129h).
```

| Argument | What it is |
|---|---|
| `file` | The file. `-` is standard input |
| `--program` | BASIC text itself |
| `--address` | The address to write a BIN at (hex) |
| `--no-reserve` | Does not reserve the machine-code area, even for machine code outside it |

### program

```
pokecom-g850 program
```

Takes the BASIC program in the machine out as text. Nothing in the machine changes.

| Argument | What it is |
|---|---|
| `--to` | Writes it to this file instead of showing it |

### exec

```
pokecom-g850 exec <line>
```

Runs a line of BASIC at the RUN prompt (`PRINT 12*34`, `RUN` and so on; `LIST` is for PRO mode). A program running is stopped.

| Argument | What it is |
|---|---|
| `line` | The line (no ENTER needed) |
| `--seconds` | Seconds to wait for it to end (60) |

### reserve

```
pokecom-g850 reserve <size>
```

Sets the size of the machine-code area (from 0100h; the monitor's `USER`). 0 gives it back. The files and the BASIC program move up and stay.

| Argument | What it is |
|---|---|
| `size` | Bytes (hex) |

## Keys and screen

### type

```
pokecom-g850 type <text>
```

Types text with the machine as it stands (a newline is ENTER). Letters come out as capitals.

| Argument | What it is |
|---|---|
| `text` | The text. `\n` is a newline |
| `--seconds` | Seconds to run after typing (0.5) |

### key

```
pokecom-g850 key <keys...>
```

Presses keys one after another. The names are letters and digits, `ENTER` `SPACE` `BS` `INS` `TAB` `LEFT` `RIGHT` `UP` `DOWN` `SHIFT` `BASIC` `TEXT` `CAPS` `KANA` `2ndF` `CLS` `ON` (BREAK) `OFF` `ANS` `CONST` `MDF`, and what is printed on the other keys. Written as `SHIFT+Q`, Q is pressed with SHIFT held.

| Argument | What it is |
|---|---|
| `keys` | The keys to press (in order) |
| `--hold` | Seconds to hold each (0 for a tap) |
| `--seconds` | Seconds to run after pressing (0.3) |

### key-down

```
pokecom-g850 key-down <keys...>
```

Holds keys down (a game's keys and the like; put `wait` between). It can be used only in scripts and MCP.

| Argument | What it is |
|---|---|
| `keys` | The keys to press |

### key-up

```
pokecom-g850 key-up [keys...]
```

Lets go of keys. It can be used only in scripts and MCP.

| Argument | What it is |
|---|---|
| `keys` | The keys to let go. Left out, all of them |

### wait

```
pokecom-g850 wait [seconds]
```

Lets the machine run for a while.

| Argument | What it is |
|---|---|
| `seconds` | Seconds (1) |

### wait-text

```
pokecom-g850 wait-text <text>
```

Runs until a text shows on the screen. When it does not, the exit code is 3.

| Argument | What it is |
|---|---|
| `text` | The text to wait for |
| `--seconds` | Seconds to wait at most (60) |

### screen

```
pokecom-g850 screen
```

Shows the LCD: the characters read from it (24×6 on the PC-G850 series, 24×4 on the others), the symbols lit, and a picture of its dots.

| Argument | What it is |
|---|---|
| `--picture` | Also returns the dots as a PNG (for MCP) |
| `--png` | Saves the dots as a PNG |
| `--scale` | Pixels for a dot, 1 to 16 (4) |

## Sound

### record

```
pokecom-g850 record <to>
```

Records the sound (BEEP) to a WAV while the machine runs. Given a line of BASIC, it records while running it.

| Argument | What it is |
|---|---|
| `to` | The WAV file |
| `--line` | A line of BASIC to run first |
| `--seconds` | Seconds to record (3) |

## The CE-126P printer

What `LPRINT` and `LLIST` print also comes with the results of `run` and `exec`, as "Printed:". Once `sio-send` or `sio-received` has plugged a PC in, nothing prints ([Chapter 16](16_CE-126P.md)).

### printed

```
pokecom-g850 printed
```

Shows everything on the paper.

| Argument | What it is |
|---|---|
| `--to` | Save it as a text file |
| `--png` | Save a picture of the paper as a PNG file |

### paper-cut

```
pokecom-g850 paper-cut
```

Cuts the paper: what was printed is gone.

## The 11-pin SIO

These work with the PC-G850 series, PC-E200 family (PC-E200, PC-E220, PC-G802, PC-G813) and PC-G815 ROMs. The first use plugs a PC into the machine's 11 pins ([Chapter 15](15_SIO.md)). The speed and form follow the machine's setting (TEXT → `Sio` → `Format`).

### sio-send

```
pokecom-g850 sio-send [file]
```

Gives bytes for the machine to take. The machine takes them with TEXT's `Sio` → `Load`, the monitor's `R` (Intel HEX), or `INPUT #1` after `OPEN "COM:"`. They go at the machine's speed while it shows it can take them (RTS).

Text is sent with its newlines made the machine's end of line, and the end-of-file code (`1Ah` at first) last. Text with characters not on the machine (ASCII, half-width katakana) is not sent.

A machine-code file (`.bin`, `.hex`, `.ihx`, and a `.txt` of Intel HEX lines only) is sent as the Intel HEX the monitor's `R` takes (16 bytes a line, data and end records only). A BIN is put at the `--address` address. The end-of-file code is added only for the PC-G850 series, whose `R` waits for it. What to do on the machine (`USER`, `R`, the `INFO:` at the end of receiving, `G` to run it) is shown.

| Argument | What it is |
|---|---|
| `file` | The file to send |
| `--text` | Text to send instead of a file |
| `--raw` | Sends it as it is, with neither the end of line nor the end of file changed (machine code is not changed either) |
| `--address` | The address a BIN is put at (hex; `100`) |
| `--seconds` | Seconds to run afterwards (0) |

### sio-received

```
pokecom-g850 sio-received
```

Shows what the machine sent (TEXT's `Sio` → `Save`, the monitor's `W`, `PRINT #1`) since it was last asked, and forgets it. The end-of-file code (`1Ah`) at the end is not made text.

| Argument | What it is |
|---|---|
| `--to` | Writes the bytes received to this file as they are, instead of showing them |
| `--hex` | Shows them in hex instead of as text |

```console
> pokecom-g850 script -
sio-received
run --program "10 OPEN ""COM:"":PRINT #1,""HELLO PC"":CLOSE"
sio-received --hex
(nothing received)
RUN
>
0000: 48 45 4C 4C 4F 20 50 43 0D 0A 1A
```

With no PC plugged in, the machine stops at `PRINT #1` (it waits for CTS, its leave to send). The first `sio-received` above is there to plug the PC in.

## Debugging

### registers

```
pokecom-g850 registers
```

Shows the Z80's registers (PC, SP, A, F and the flags, BC, DE, HL, IX, IY, the alternate registers, I, R, IFF1, IM, and the ROM bank).

### set-register

```
pokecom-g850 set-register <name> <value>
```

Writes a Z80 register.

| Argument | What it is |
|---|---|
| `name` | `A` `F` `BC` `DE` `HL` `IX` `IY` `SP` `PC` `AF'` `BC'` `DE'` `HL'` `I` `R` |
| `value` | The value (hex) |

### memory

```
pokecom-g850 memory <address> [length]
```

Shows memory as the CPU sees it, in hex (RAM 0000-7FFF, ROM above).

| Argument | What it is |
|---|---|
| `address` | The first address (hex) |
| `length` | Bytes (decimal), up to 4096 (64) |

### poke

```
pokecom-g850 poke <address> <bytes>
```

Writes RAM (0000-7FFF).

| Argument | What it is |
|---|---|
| `address` | The first address (hex) |
| `bytes` | The bytes to write (hex, as in `"3E 41 C9"`) |

### ram-map

```
pokecom-g850 ram-map
```

Shows how the RAM is laid out: the header, the machine-code area, the files (each by name), TEXT, the BASIC program, free space, the variables, the work area and the stack. It is the same as the memory map of the Debug window ([Chapter 9](09_DEBUGGER.md#memory-map)).

```console
> pokecom-g850 ram-map
0000-00FF    256B  Header (RST, interrupt)
0100-01FF    256B  Machine code
0200-0218     25B  Files header
0219-021A      2B  TEXT
021B-021C      2B  BASIC program
021D-76FF  29.2KB  Free
7700-77FF    256B  Work area
7800-78CF    208B  Variables A-Z
78D0-7F4B   1.6KB  Work area
7F4C-7FFD    178B  Stack
7FFE-7FFF      2B  Work (FILETOP)
```

(The above is after `reserve 100`, with the messages in English. With `--lang ja` the names are in Japanese.)

### load-bin

```
pokecom-g850 load-bin <file> [address]
```

Writes a file's bytes to RAM. A BIN goes to the address, an Intel HEX to the addresses in the file (moved to `address` when it is given). The machine-code area is not touched.

| Argument | What it is |
|---|---|
| `file` | The file |
| `address` | The first address (hex) |

### save-bin

```
pokecom-g850 save-bin <file> <address> <length>
```

Saves a range of memory to a file: the bytes as they are, or Intel HEX (with `--hex`, or a name ending in `.ihx` or `.hex`; it loads back to its place).

| Argument | What it is |
|---|---|
| `file` | The file |
| `address` | The first address (hex) |
| `length` | Bytes (hex) |
| `--hex` | Writes Intel HEX |

## Running several

| Command | What it does |
|---|---|
| `script <file>` | Runs commands, one to a line, in order on the same machine (`-` is standard input; [Chapter 11](11_CLI.md#running-several-script)) |
| `mcp` | An MCP server (on standard input and output; [Chapter 13](13_MCP.md)) |
| `help [command]` | Help |
| `version` | The version (`0.3.2`) |

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Fine |
| 1 | Error |
| 2 | Wrong use |
| 3 | It did not end in time (running, or waiting for input) |
| 4 | A BASIC error |

---

[← 11. The command line (pokecom-g850)](11_CLI.md) ｜ [Contents](README.md) ｜ [13. The MCP server (from AI tools) →](13_MCP.md)
