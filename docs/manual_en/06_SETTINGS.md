# 6. Settings and display

## Settings

Settings on the toolbar opens it. Change values and press Apply: they take effect and the window closes. The settings are saved in `state\settings.json`.

| Group | Item | What it does |
|---|---|---|
| Display | Language / 言語 | 日本語 or English. At the first start it follows Windows' display language |
| Display | Theme | As the system, Light, Dark |
| Machine | Appearance | Chosen from the cases that suit the ROM open (table below) |
| Load program | Run after loading (the same as the check box in the file window) | The same as the check box in Load program's file window (changing either changes both). Also used for a file dropped on the window (off by default). The four items below can be chosen only while this is checked |
| Load program | RUN BASIC | With Run after loading, BASIC is started with `RUN` (on by default) |
| Load program | CALL machine code | With Run after loading, machine code is started with `CALL` (on by default) |
| Load program | Ask first when the address to CALL is a guess from the bytes | Cleared, `CALL` is typed without asking even when the address is a guess. It can be chosen only while "CALL machine code" is checked (on by default) |
| Load program | Compile and run C, assemble assembler (G850 series) | With Run after loading, a source for the machine's C or assembler is run (on by default) |
| Cassette | Type BLOAD (BLOAD M) after loading a WAV | Cleared, a WAV is only put in as a tape ([Chapter 7](07_PROGRAMS.md#cassette-bsave-bload)). `CLOAD` on the PC-E200 family, PC-G813 and PC-G815 (on by default) |
| Sound and more | Volume (%) | 0 to 100 (50 by default) |
| Sound and more | Mute | The buzzer makes no sound. The sound field of the status bar switches it too |
| Sound and more | Auto power off (as the real one) | Cleared, the machine left alone does not switch itself off. Checked, it does after about 10 minutes of the machine's time (about 9 on the PC-E200 family and PC-G815) (on by default) |
| Sound and more | Always on top | The same as "Always on top" in the right-click menu |
| Sound and more | Check for a new version at start-up (once a day) | At start-up, once a day at most, GitHub is asked whether a new version is out, and a new one is announced ([Chapter 1](01_WINDOWS.md#new-versions)). Cleared, GitHub is asked only when you choose "Check for a new version..." in the right-click menu (on by default) |

Applying a new language or theme restarts the emulator (the state is saved).

### The case (Appearance)

The cases you can choose follow from the kind of LCD the ROM open drives.

| ROM | Cases |
|---|---|
| PC-G850 series | PC-G850, PC-G850S, PC-G850V, PC-G850VS (the same keys; the colour and model name of the case change) |
| PC-E200, E220, G802, G813 (an LCD with gaps between the character cells) | PC-E200, PC-E220, PC-G801, PC-G802, PC-G803, PC-G805, PC-G811, PC-G813, PC-G820(S), PC-G830(S) |
| PC-G815 (an LCD with no gaps) | PC-G815 |

- The case chosen is kept for each ROM.
- A ROM opened for the first time gets its own case when its model is known (G813, G815, G802, E220); otherwise it gets the case last chosen for the same kind of LCD.
- **The PC-G801, G803, G805, G811, G820 and G830 have no ROM, so their cases are drawn from photographs** (the G801 and G811 have the case of the PC-G802; the G803, G805, G820 and G830 that of the PC-G813). They can be chosen with ROMs whose LCD has gaps between the character cells.

| PC-E220 | PC-G815 | PC-G820 |
|---|---|---|
| ![PC-E220 case](../../app/manual/images/body-e220.png) | ![PC-G815 case](../../app/manual/images/body-g815.png) | ![PC-G820 case](../../app/manual/images/body-g820.png) |

When the settings file is broken and cannot be read, "The settings file could not be read, so the emulator starts with the default settings." is shown, and the file is kept as `settings.json.bad-<date and time>`.

## Display settings

Display on the toolbar opens it (the window's title is "Display"). Changes show on the machine's picture at once and are saved when the window is closed.

| Group | Item | What it does |
|---|---|---|
| LCD | Standard (dots packed together) | Draws the dots with no gaps |
| LCD | Real (dots apart, as on the real LCD) | Draws the dots a little apart |
| LCD afterimage | No afterimage | Draws dots as they come on and go off, at once |
| LCD afterimage | Easy-to-read afterimage (frame interpolation) | Slides things that move a dot at a time smoothly, and keeps flicker down. The default |
| LCD afterimage | Afterimage like the real LCD | Draws the dots as fast and as dark as the real LCD, as filmed (see "Afterimage like the real LCD" below) |
| LCD contrast | 0 to 100 | The dots and the symbols get darker or lighter together (as with the real machine's knob). "Default" sets it back to 50 |
| Window | Normal, Case only, Screen only | As in [Chapter 5](05_WINDOW.md#window-views-switched-by-double-clicking) |

![The LCD in the real look](../../app/manual/images/lcd-real.png)

### Afterimage like the real LCD

The real LCD is slow: a dot switched on or off takes 0.1 to 0.2 seconds to get there, and fast blinking is seen as a grey that depends on how much of the time it is on. Programs made with this in mind are drawn for it. "Afterimage like the real LCD" copies it, with values measured by filming a PC-G850VS's LCD at 120 frames a second.

- A dot follows what it is told with a time constant of about 86 milliseconds (the same coming on and going off).
- The grey of blinking is not as dark as the share of the time it is on: on half the time gives about 0.36 of the light of a dot fully on, a third 0.12, two thirds about 0.69.
- The LCD drives its 48 rows one at a time from the top, round in about 6.2 milliseconds. Blinking close to a whole fraction of that (1 millisecond on and 1 off, for example) is darker in some rows than others, and the bands run, as on the real machine.
- Moving things leave a trail; the sliding of things moving a dot at a time is not used.

The values are from one PC-G850VS, filmed once. The LCD is faster or slower with the temperature, and the scan may differ a little from one machine to another. ROMs of the PC-E200 family, the PC-G813 and the PC-G815 use the same values (not measured on those machines).

---

[← 5. The window](05_WINDOW.md) ｜ [Contents](README.md) ｜ [7. Programs and text →](07_PROGRAMS.md)
