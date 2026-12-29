# 15. The 11-pin SIO

The PC-G850 series machines can make their 11-pin connector a serial line (SIO) and exchange programs and text with a PC. This emulator puts a PC on the end of the 11 pins: from the PC side you can send to the machine and take what the machine sends.

The 11-pin SIO window below, the command line (`sio-send`, `sio-received`) and MCP work with PC-G850 series ROMs (PC-G850, PC-G850S, PC-G850V, PC-G850VS) and with the PC-E200, PC-E220, PC-G802, PC-G813 and PC-G815 ROMs too. The window was checked with the PC-G850V's ROM, and with the PC-E200's and PC-G815's ROMs for what the machine sends to the PC (`PRINT #1`); the command line and the emulator's core with the PC-G850V, PC-G850, PC-E200, PC-E220, PC-G802, PC-G813 and PC-G815 ROMs (experiment).

## What talks to it

| On the machine | Works? |
|---|---|
| TEXT's `Sio` → `Save` / `Load` | Yes |
| The monitor's `R` / `W` (Intel HEX) | Yes |
| BASIC's `PRINT #1`, `INPUT #1` and `CLOSE` after `OPEN "COM:"` | Yes |
| `OPEN "COM1:"` (the SIO through the UART circuit) | No (the circuit is not there) |
| The CE-126P printer (`LPRINT` and the like) | Only while no PC is plugged in ([Chapter 16](16_CE-126P.md)) |
| The cassette (`BSAVE`, `BLOAD`) | With WAV files, not on the 11 pins ([Chapter 7](07_PROGRAMS.md#cassette-bsave-bload)) |

The machine's SIO is made by the ROM moving bits of ports 18h and 1Fh one at a time (chapter 23 §23.3 of the analysis documents). The emulator turns what the ROM puts out on TXD (bit 7 of 18h) into bytes, and turns the bytes it is given into the signal on RXD (bit 2 of 1Fh). The speed, the data bits, the parity and the stop bits follow the machine's setting (TEXT → `Sio` → `Format`; 1200 bits a second, 8 bits, no parity, 1 stop bit at first). The monitor's `R` and `W` were checked to go through at 300, 1200, 2400 and 9600 bits a second, with even and odd parity, and with 7 bits and 2 stop bits (experiment).

The PC-E200 family (PC-E200, PC-E220, PC-G802, PC-G813) and the PC-G815 ROMs make the SIO on the same bits of the same ports (ROM). Their CPU speed and wait loops differ, so the length of a bit is a value measured by running the ROM's sending routine, one set for each family.

| Machines | Length of a bit (CPU states; 300, 600, 1200, 2400, 4800, 9600 bits a second) |
|---|---|
| PC-G850 series | 26885, 13422, 6733, 3343, 1667, 822 |
| PC-E200 family, PC-G815 | 10249, 5138, 2577, 1299, 659, 328 |

The `Format` of the PC-E200 family and the PC-G815 has no flow item and goes up to 4800 bits a second. Right after a memory clear the setting is 1200 bits a second, 8 bits, end of line CR LF; only the PC-E200 has 7 bits and end of line CR (experiment). The PC-E220 opens TEXT with `SHIFT` + `CAL`.

## The 11-pin SIO window

"**11-pin SIO...**" in the right-click menu, or a click on the SIO field of the status bar, opens it.

| Item | What it does |
|---|---|
| Plug in the PC | Checked, a PC is on the 11 pins. Unchecking drops the bytes not sent yet |
| The machine's setting | The machine's SIO setting (speed, bits, stop bits, parity, end of line, end-of-file code). When characters of the wrong form were received, how many is shown too |
| Address for a BIN | The address a machine-code BIN is put at when it is sent (hex; `100` at first) |
| Send as text | Checked, newlines are sent as the machine's end of line, and the end-of-file code (1Ah at first) is sent last. Unchecked, the file's bytes are sent as they are. Not used for machine-code files |
| Send a file... | Chooses a file and adds it to what goes to the machine (up to 256KB). Machine code (`.bin`, `.hex`, `.ihx`, and a `.txt` of Intel HEX lines only) is sent as the Intel HEX the monitor's `R` takes, and what to do on the machine (`USER`, `R`, the `INFO:` at the end of receiving, `G` to run it) is shown below. When sending is over, that is shown too |
| Send the text below | Adds the text written in the box to what goes to the machine |
| Stop sending | Drops the bytes not sent yet |
| The Machine → PC box | Shows what the machine sent, as text. Characters not on the machine show as `?` |
| Save... | Writes the bytes the machine sent to a file as they are. With `.bin` chosen, the Intel HEX the monitor's `W` sent is written as a BIN (from the lowest address; 00h between the blocks) |
| Clear | Clears what the machine sent |

- What is to be sent goes a little at a time, at the machine's speed, while the machine shows it can take it (RTS). It may be given first and taken on the machine afterwards.
- Sent as text, nothing is sent when there are characters the machine does not have (letters, digits, symbols and half-width katakana). Files are read as UTF-8.
- At 1200 bits a second a byte takes about 9 milliseconds of the emulator's time. Long ones finish sooner at speed 4x.
- Whether the PC is plugged in is not kept in the settings. Started again, the emulator has nothing plugged in.

## Connecting a COM port (to a real machine)

Choose one of the PC's COM ports in the window's "COM port" field and press "Open": the COM port takes the place of the PC on the end of the 11 pins. What the machine sends goes out of the COM port, and what comes into the COM port is taken by the machine. With a USB serial cable to a real machine's 11 pins, the emulator and the real machine can exchange.

| Item | What it does |
|---|---|
| COM port, Refresh | The port to connect. "Refresh" reads the list again |
| Open / Close | Opens or closes the COM port. Opening it checks "Plug in the PC" too |
| The PC's speed | The port's speed. "As the machine's Format" at first. 300 to 9600 can be chosen, and it can be changed while open |
| Wait a little after each line | Sending to a real machine, waits after each line for its time on the line plus 150 milliseconds. The real machine works on each line as it takes it (the same wait as G850Transfer's) |
| Status | The port's setting, the bytes received and sent, what is still to go out, and failures (a cable pulled out and so on) |

- The emulator's machine only passes bytes, so the port's speed needs to match the real machine's Format, not the emulator's ("The PC's speed"). The data bits, parity and stop bits are those of the emulator's machine's Format when the port is opened. Set the real machine's Format the same.
- Flow control is RTS/CTS. The real machine waits for CTS (the PC's RTS) before sending, and raises RTS only while it is receiving.
- How to connect a real machine (the cable, the levels and inverting them) is in the chapter on sending to a real machine in the tools' documents.
- Example: `W100,1FF` in the emulator's monitor → `R` in the real machine's monitor (take the `USER` area on the real machine first and type `R`, then `W` on the emulator). The other way works too, and so do TEXT's Sio Save and Load, and BASIC's `OPEN "COM:"` on both sides.
- Between two emulators (passing bytes between two cores instead of a COM port), the monitor's `W` on one was checked to be taken by `R` on the other (experiment). With a real machine too, connected with a USB serial cable, exchanging went through with the steps of `tests/sio_bridge` (checked by a user, 2026-12-03). That was with the Windows program of the time (WinForms); the Windows program now (Avalonia) and the Linux one have not been tried with a real machine.
- On Linux the ports have names such as `/dev/ttyUSB0` and `/dev/ttyACM0`. If one does not open, add the user to the `dialout` group (`sudo usermod -aG dialout $USER`) and log in again.

## Examples

### Sending a BASIC program written on the PC

1. In the window, check "Plug in the PC", leave "Send as text" checked, and choose the program's file with "Send a file...".
2. On the machine, press the TEXT key (F2 on the PC), `S` (Sio) and `L` (Load). After "--- RECEIVING ---", it goes back to the Sio menu when everything is received.
3. Go back to the main menu with BREAK (Esc), and make it a BASIC program with `B` (Basic) and `B` (Basic←text).
4. Go back to BASIC with the BASIC key (F1) and run it with `RUN`.

BASIC programs also go straight into RAM with Load program ([Chapter 7](07_PROGRAMS.md)). Use this way to see the machine's TEXT and SIO at work.

### Taking the machine's program to the PC

1. Check "Plug in the PC".
2. On the machine, make the BASIC program TEXT with TEXT's `B` (Basic) and `T` (Text←basic), then press `S` (Sio) and `S` (Save).
3. Save what shows in the Machine → PC box to a file with "Save...".

### Taking and sending machine code with the monitor

- Taking: choose the machine-code file with "Send a file...".
  - Intel HEX (made with `g850asm -f hex` and so on) is put at the addresses in the file. A BIN is put at "Address for a BIN".
  - Either is sent as the Intel HEX the monitor's `R` takes (16 bytes a line, data and end records only). The start-address record is not sent (with it, `R` stops with `I/O DEVICE ERROR`).
  - On the machine, type `MON`, the `USER` shown in the window (`USER4410`, say) and `R`. When it is all received, the range put in shows, as in `INFO:0100-4410`. To run it, type the `G100` or the like shown in the window.
  - The PC-G850 series' `R` waits for the end-of-file code after the end record before it shows `INFO:`, so the code is added for that family only (the other models' `R` ends at the end record; experiment).
- Sending: type `W0100,0116` or the like in the machine's monitor, and the Intel HEX shows in the Machine → PC box. "Save..." with `.bin` chosen writes it as a BIN, with `.ihx` as the Intel HEX it is.

Reserve the place for the machine code as the machine-code area first ([Chapter 7](07_PROGRAMS.md#machine-code-area-the-monitors-user)).

### Sending a source for the machine's assembler or C

1. On the machine, set `line number` in TEXT → `S` (Sio) → `F` (Format) to `yes` for a source with line numbers, `no` for one without (with `no` the machine numbers it `10`, `20` …).
2. Wait with `BREAK` → `L` (Load), and send the source file (`.asm`, `.c`) with "Send as text" left checked. The text in TEXT before is replaced.
3. Run the assembler with `2ndF` → `BASIC` → `A` → `A` (take the machine-code area with the monitor's `USER` first), C with `2ndF` → `TEXT` → `G`.

On a PC-G850V ROM, an `.asm` and a `.c` without line numbers were taken this way, then assembled and run, and compiled and run (experiment). To put one in quickly, Load program puts it into TEXT too ([Chapter 7](07_PROGRAMS.md)).

### Exchanging from a BASIC program

```basic
10 OPEN "COM:"
20 PRINT #1,"HELLO PC"
30 INPUT #1,A$,B
40 CLOSE
50 PRINT A$;B
```

What `PRINT #1` sends shows in the Machine → PC box. `INPUT #1` reads a line sent from the PC (`ABC,123` and so on). With `ABC,123` given to be sent first and then `RUN`, `HELLO PC` reached the PC and `ABC` and `123` showed on the machine (experiment). `CLOSE` sends the end-of-file code (1Ah) last.

## Things to watch

- With no PC plugged in, `PRINT #1` after `OPEN "COM:"` stays stopped (the ROM keeps waiting for CTS, its leave to send; chapter 23 §23.3.2 of the analysis documents). BREAK (Esc) stops it.
- The same pins serve the CE-126P printer ([Chapter 16](16_CE-126P.md)). There is one connector, so the CE-126P is off it while the PC is plugged in. The emulator gives CTS only while the machine holds DTR (bit 1 of 18h) up, so `LPRINT` and the like then work as with nothing plugged in (no printer is found).
- What arrives at another speed or form than the machine's setting is not made text (the window shows how many). A signal held at space (a break) is not counted.
- Sent as text, the end of line and the end-of-file code follow the machine's setting at the time of sending. With `end of line` set to CR, the newlines of the text sent become CR.
- On the PC-G850 series the monitor's `R` ends when the end-of-file code comes after the end record (`:00000001FF`). On the PC-E200 family and the PC-G815 it ends at the end record and leaves the end-of-file code after it unread. What is left is read as soon as TEXT's `Load` starts next, and that `Load` ends with nothing received. Send Intel HEX to these machines without the end-of-file code (experiment).

## From the command line

`sio-send` (send to the machine) and `sio-received` (what the machine sent) of `pokecom-g850` do the same ([Chapter 12](12_CLI_REFERENCE.md#the-11-pin-sio)). The MCP tools are `sio_send` and `sio_received`.

```console
> pokecom-g850 script -
sio-send prog.ihx
type "MON\n"
type "R\n"
wait 8
memory 100 16
```

---

[← 14. Troubleshooting](14_TROUBLESHOOTING.md) ｜ [Contents](README.md) ｜ [16. The CE-126P (printer) →](16_CE-126P.md)
