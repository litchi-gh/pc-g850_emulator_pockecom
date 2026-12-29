# 1. On Windows

PokeComG850 is an emulator for Windows (x64). It was checked on Windows 11 (x64).

Releases on the [releases page](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases) come as an installer (`PC-G850-Emulator-<version>-win-x64-setup.exe`) and a zip (`PC-G850-Emulator-<version>-win-x64.zip`). Neither is signed. The release notes list each file's SHA-256: compare it with what PowerShell's `Get-FileHash <file>` prints to check a download.

- **Installer**: install for you only (no administrator; the default) or for all users. The program goes to `%LocalAppData%\Programs\PockeComG850\` (or `C:\Program Files\PockeComG850\` for all users); ROMs, settings, RAM and state go per user to `%LocalAppData%\PockeComG850\` either way (the Start menu's "PC-G850 Emulator data folder", or "Open the data folder" in the right-click menu, opens it). A desktop icon is made only when chosen on the way (not by default). Its last page offers to open the `rom` folder (only while it holds no ROM) and to start the emulator. Uninstalling leaves the data.
- **Zip**: unpack it in any folder and run `PC-G850.exe`; the data (`rom` and `state`) stays beside it.

Both hold these:

| File | What it is |
|---|---|
| `PC-G850.exe` | The emulator (with a window) |
| `pokecom-g850.exe` | The command line and MCP server, with no window ([Chapter 11](11_CLI.md)) |
| `g850core.dll` | The core of the machine (the Z80, the LCD, the keys, the buzzer and so on), shared by the two above |
| `libSkiaSharp.dll`, `libHarfBuzzSharp.dll`, `av_libglesv2.dll` | The libraries the emulator draws its window with (Avalonia, as on Linux) |
| `manual\` | This manual in HTML. Help on the toolbar opens it |

Both exe files carry the .NET runtime with them (self-contained). To run them, nothing else needs installing. No ROM comes with them.

For the command line alone there is also `pokecom-g850-<version>-win-x64.zip` ([Chapter 11](11_CLI.md)).

It can also be built from the source ("Building from the source" below); building gives the same in the `app` folder.

## When Smart App Control is on

Neither the installer nor the exe files are signed, so with Windows 11's Smart App Control on, neither the installer nor the emulator can start (Windows says it blocked them, or nothing happens). Smart App Control cannot allow single apps. To use the emulator, turn it off:

1. Open Settings → Privacy & security → Windows Security → App & browser control.
2. Open "Smart App Control settings" and choose "Off".

With it off, Windows no longer stops apps it does not know. Virus protection (Microsoft Defender and the like) still works. On some versions of Windows, once it is off it cannot be turned back on without reinstalling Windows; decide with that in mind.

## Starting

Start "PC-G850 Emulator" from the Start menu (installed), `PC-G850.exe` (the zip) or `app\PC-G850.exe` (built from the source). No ROM comes with it, so first put one in the data folder's `rom` as [Chapter 2](02_ROM.md) tells.

The title bar shows the case's model name and the version, as in "PC-G850V Emulator v0.3.2 | PokeComG850".

Only one emulator runs for a data folder. Started again while it runs, it says "The PC-G850 emulator is already running." and the second one does not start (two would save their RAM and state over each other).

Started from the command prompt or PowerShell, it takes these arguments.

| Started as | What it does |
|---|---|
| `PC-G850.exe` | Starts with the ROM last opened with Open ROM, else a ROM in the `rom` folder |
| `PC-G850.exe <path of the ROM>` | Starts with that ROM |
| `PC-G850.exe --open-folder` | Opens the data folder in Explorer and ends (`--open-folder rom` opens the `rom` folder) |
| `PC-G850.exe --shot <ROM> <output.png> [steps...]` | Takes a picture of the window for checking and ends ("Picture mode for checking" below) |
| `PC-G850.exe --smoke-test <ROM> <output folder>` | Tests the window and ends ("The window test" below) |
| `PC-G850.exe --manual-shots <ROM> <output folder> [ja or en] [Light or Dark]` | Takes the manual's pictures and ends (the theme is Light when left out; "Taking the manual's pictures" below) |

## Folders

With the zip or a source build, the files the emulator uses are in the folder of `PC-G850.exe` (the `app` folder, when built), which can be moved elsewhere as a whole and works as it is. Installed, `rom` and `state` are in `%LocalAppData%\PockeComG850\`. The `rom` and `state` folders are made at start-up when they are not there.

| Folder | What it holds |
|---|---|
| `rom\` | ROM images. One is picked from here at start-up ([Chapter 2](02_ROM.md)) |
| `state\` | The settings (`settings.json`), the controller mapping (`controller.json`), the RAM and autosave of each ROM, and the state before All Reset ([Chapter 10](10_SAVE.md)) |
| `manual\` | This manual in HTML (`index.html` Japanese, `index_en.html` English). Help on the toolbar opens it |

The data folder (the folder holding `rom` and `state`) also opens with "Open the data folder" in the right-click menu.

## New versions

![New version notice](../../app/manual/images-en/update.png)

At start-up, once a day at most, the emulator asks GitHub [Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases) whether a new version is out, and announces it on the toolbar and in the right-click menu. The button shows what changed, and "Open the download page" opens the release page. A copy put in with the installer also gets an "Install" button that updates it (see Updating below). Nothing is ever downloaded on its own. "Skip this version" keeps that version from being announced again by the automatic check.

The question goes to GitHub's public API (`api.github.com`) without an account, sending only the running version (as the User-Agent). Turn the automatic check off with "Check for a new version at start-up (once a day)" in Settings; "Check for a new version..." in the right-click menu checks at any time.

## Updating

Do as fits the way it was installed. ROMs, settings, RAM and state stay whichever way.

| Installed with | How to update |
|---|---|
| The installer | Press "Install" in the new-version notice. The new `PC-G850-Emulator-<version>-win-x64-setup.exe` is downloaded, checked to be the release's own (SHA-256) and started; the emulator saves its state and quits, and you go through the installer. It installs over the old one. As with a download in a browser, Windows may ask first. To update by hand, quit the emulator and run the `-setup.exe` from [Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases) |
| The zip | Quit the emulator and unpack the new `PC-G850-Emulator-<version>-win-x64.zip` over the folder that holds `PC-G850.exe` now. The `rom` and `state` folders stay |
| The command line (`pokecom-g850`) | Unpacking the new `pokecom-g850-<version>-win-x64.zip` makes a new folder, `pokecom-g850-<version>-win-x64`. If you kept a ROM in the old folder's `rom`, move it to the new folder's `rom`. The old folder can then go |
| A build from the source | The notice only opens the release page. Get the new source and build again |

- With the command line's ROM in `%LocalAppData%\PockeComG850\rom`, nothing needs moving at an update ([Chapter 11](11_CLI.md#finding-the-rom)).
- If the PATH or an AI tool's settings name the old folder's `pokecom-g850.exe`, change them to the new folder.

To see that it worked, look at the title bar ("PC-G850V Emulator v0.3.2 | PokeComG850" or the like) or at what `pokecom-g850 version` prints.

## Building from the source

The Visual Studio C++ x64 build tools and the .NET 10 SDK are used. Run these from PowerShell in the `Emulator` folder.

```powershell
./build.ps1   # makes the core (g850core.dll) and puts out app\PC-G850.exe and app\pokecom-g850.exe
./test.ps1    # tests of the core, the command line and the window, and the bench of the guess of where to CALL
```

- `build.ps1` makes the core with `tools\build-native.cmd`, and puts the emulator (`src/avalonia`) and the command line in `app` with `dotnet publish`. At the end it shows `Ready: app\PC-G850.exe, app\pokecom-g850.exe`.
- `test.ps1` does the following in order, and stops at the first that fails.
  1. Starts with a ROM in `app\rom` whose name contains `G850`, answers the memory clear and computes 1+2 (the core test).
  2. When `app\pokecom-g850.exe` is there, checks that `exec 'PRINT 1+2'` answers `3.`.
  3. When `app\PC-G850.exe` is there, tests the window with `PC-G850.exe --smoke-test` ("The window test" below). The ROM is `app\rom\PC-G850V.ROM`, else the ROM of step 1.
  4. Measures the guess of the address to CALL machine code with `tests\entry_bench` ([Chapter 7](07_PROGRAMS.md#how-the-guess-is-made)). It uses `g850asm`, the assembler of pc-g850_tools, looked for in `pc-g850_tools` in the same place as the emulator (`PockeCom_PC-G850`), then in the environment variable `G850ASM`, then on the PATH; without it the step is skipped. It fails when fewer cases are right than in the results recorded before (`tests\entry_bench\baseline.csv`).

### The window test

```powershell
app\PC-G850.exe --smoke-test app\rom\PC-G850V.ROM $env:TEMP\pcg850-smoke
```

Runs the emulator's window without showing it and checks a BASIC sum, Load program (reserving the machine-code area, and guessing the address to CALL and running it), the start address of an Intel HEX, the Machine-code area window, Debug (the memory map, and loading and saving Intel HEX and BIN), the 11-pin SIO (machine to PC and PC to machine), the right-click menu and the new-version notice (reading GitHub's answer, checking a download's SHA-256, choosing how to update; nothing goes to the network). The results go to `smoke-result.txt` in the output folder; with a failure it ends with exit code 1. It needs a PC-G850 series ROM. The output holds the text of screens the ROM drew, so make the output folder a temporary one.

### Taking the manual's pictures

```powershell
app\PC-G850.exe --manual-shots app\rom\PC-G850V.ROM $env:TEMP\pcg850-manual ja
```

Takes the manual's pictures (the main window, the LCD, the right-click menu, Debug, Load BIN and Save BIN, the Machine-code area and 11-pin SIO windows, the new-version notice) in known states and writes them to the output folder. The last argument is the display language (`ja` or `en`). No state file is read or written. At the end it writes `OK` (or why it failed) to `manual-shots.txt` in the output folder.

The pictures hold what the ROM drew (the LCD's screen, RAM the ROM wrote), so `build.ps1` does not take them. Use it to make the manual's pictures again for use on your own PC.

## Picture mode for checking

With `--shot`, the emulator runs without showing its window, follows the steps, writes a picture of the window to a PNG and ends. Settings and RAM are not saved. The output folder is made when it is not there. Errors show no dialog: they go to standard error, with exit code 1.

```powershell
app\PC-G850.exe --shot app\rom\PC-G850V.ROM out.png tap:Y run:1 tap:CLS "type:PRINT 1+2\n" text
```

Besides `out.png` (the window's inside, without the title bar), it writes `out.lcd.png`, the LCD three times as large. The `text` step writes the LCD's text to standard output and to `out.txt`.

| Step | What it does |
|---|---|
| `run:seconds` | Runs the machine for that many seconds |
| `tap:key` | Presses a key once (`tap:Y`, `tap:CLS`, `tap:BASIC` and so on) |
| `type:text` | Types text on the keys (`\n` is Enter) |
| `press:key` | Draws the key pressed |
| `model:case` | Changes the case (`model:PC-G850VS`, `model:PC-E220`, `model:PC-G820` and so on) |
| `real` | Makes the LCD the real look |
| `afterimage` | Turns on the LCD's afterimage (frame interpolation); `afterimage:real` the one like the real LCD |
| `view:view` | Changes the window's view (`view:Normal`, `view:Body` (Case only), `view:Screen` (Screen only)) |
| `save:file` / `load:file` | Saves / loads the state |
| `reset` | Resets the CPU |
| `resetpin` | Resets as a click on the RESET hole in the picture does |
| `program:file` | Load program (a BIN as `program:file@address`) |
| `programrun:file` | Loads it and runs it |
| `export:file` | Save BASIC |
| `ram:file` | Writes the RAM (32KB) to a file |
| `sound:seconds` | Checks the sound (writes the number of samples made to `out.txt`) |
| `text` | Puts out the LCD's text |
| `flush` | Paints once as the screen would (to check the pictures of pressed keys) |

The picture mode always draws with the Japanese display and the light theme.

## What it covers and the licence

The Z80, the switching of ROM banks, the 32KB of RAM, the keys, the timer, the buzzer and the LCD (with its symbols) are emulated. On the 11-pin connector, it can be the other end of the ROM's software SIO (`COM:`, TEXT's `Sio`, the monitor's `R` and `W`; [Chapter 15](15_SIO.md); with PC-E200 family, PC-G813 and PC-G815 ROMs too). The cassette works with WAV files ([Chapter 7](07_PROGRAMS.md#cassette-bsave-bload)). So does the CE-126P printer ([Chapter 16](16_CE-126P.md)). The UART SIO (`COM1:`) is not supported yet.

The licence is GPL-2.0-or-later (`app\LICENSE`). ROM images are not included.

---

[Contents](README.md) ｜ [2. Getting the ROM →](02_ROM.md)
