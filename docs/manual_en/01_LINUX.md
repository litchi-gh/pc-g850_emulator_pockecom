# 1. On Linux (Ubuntu)

On Linux, the emulator with the same window and the same operation as the Windows one (`PC-G850`) runs, and so do the command line and MCP server (`pokecom-g850`, [Chapter 11](11_CLI.md)). ROMs, the data folder and the formats of the files saved are the same as on Windows.

What this chapter says was checked on Ubuntu 26.04 under WSL (x86-64, with WSLg for the window). It has not been checked yet on a PC with Ubuntu installed directly.

## Requirements

| Item | Requirement |
|---|---|
| OS | Ubuntu 24.04 or later (x86-64). On older ones (22.04 and so on) the glibc the emulator's core needs is missing, and no ROM opens. Checked on Ubuntu 26.04 under WSL |
| .NET | Comes in the package; nothing to install |
| Libraries | X11's `libICE.so.6` and `libSM.so.6` are needed. Ubuntu 26.04 under WSL lacks them, and without them `PC-G850` does not start. Install them with `sudo apt install libice6 libsm6` (`pokecom-g850` does not need them) |
| Fonts | Japanese text uses a Japanese font (Noto Sans CJK JP or IPA Gothic). Without one, Japanese shows as "□" |
| Recording | Record on the toolbar uses ffmpeg. Install it with `sudo apt install ffmpeg` ([Chapter 5](05_WINDOW.md#recording); nothing else needs it) |

## The packages

[Releases](https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases) has these two. Neither holds a ROM.

| File | What it holds |
|---|---|
| `PC-G850-Emulator-<version>-linux-x64.tar.gz` | `PC-G850`, `pokecom-g850`, the core and the window's libraries, the licences, `README.txt`, `manual` and an empty `rom` |
| `pc-g850-emulator_<version>_amd64.deb` | A .deb that puts the same in `/opt/pc-g850`. Making it was checked; installing it with `apt` and running it has not been yet |

They can also be made from the source, with g++ and the .NET 10 SDK ([Building and testing](../BUILD.md)); the same two appear in `dist/`.

```sh
cd Emulator
sh tools/package-linux.sh
```

## Installing

Open a terminal and paste this line. It takes the newest version from GitHub and installs it, with no administrator rights. To update, run the same line again (ROMs, settings, RAM and state stay).

```sh
wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
```

`wget -qO- address` fetches the install script `install.sh` from GitHub, and `| sh` runs it. Options go after `| sh -s --`. To copy your own ROM (say `~/PC-G850V.ROM`) into the `rom` folder too:

```sh
wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh -s -- --rom ~/PC-G850V.ROM
```

| Option | What it does |
|---|---|
| `--rom FILE` | Copies a ROM of yours into the `rom` folder |
| `--deb` | Installs the `.deb` (asks for the administrator's password; the missing libraries come with it) |
| `--emulator FILE` | Uses this `.tar.gz` (or `.deb`, with `--deb`) instead of fetching the latest one |

A package you made yourself is given with `--emulator`:

```sh
sh install.sh --emulator dist/PC-G850-Emulator-0.3.2-linux-x64.tar.gz --rom ~/PC-G850V.ROM
```

| What goes in | Where |
|---|---|
| The programs, ROMs, settings, RAM and state | `~/pockecom/Emulator-G850` (`POCKECOM_HOME=folder` changes `~/pockecom`) |
| The terminal commands `pc-g850` and `pokecom-g850` | `~/.local/bin` |
| "PC-G850 Emulator" in the list of applications | `~/.local/share/applications/pc-g850.desktop` |

- When `~/.local/bin` is not on the PATH, a line is added to `~/.bashrc`. In a new terminal, `pc-g850` and `pokecom-g850` can be typed.
- Libraries that are missing are named at the end.
- Run again, it updates the programs only. ROMs, settings, RAM and state stay.

Without installing, you can also unpack the `.tar.gz` in any folder and run `./PC-G850`. The data then is in `rom` and `state` in the folder unpacked.

## Starting

```sh
pc-g850                      # starts with the ROM last opened with Open ROM, else a ROM in the rom folder
pc-g850 ~/PC-G850V.ROM       # starts with that ROM
pokecom-g850 version         # shows the command line's version
```

The data folder (`rom` and `state`) is the programs' folder. One installed from the `.deb` uses `~/.local/share/PockeComG850`, for each user (the rule when the marker file `PockeComG850.installed` is there, made as the Windows installer is).

Using it is as described from [Chapter 3](03_FIRST_STEPS.md) on.

## Updating and uninstalling

When a new version is out, a "New version" button appears on the toolbar (GitHub is asked once a day at most; "Check for a new version at start-up (once a day)" in Settings stops it, and "Check for a new version..." in the right-click menu checks at any time). ROMs, settings, RAM and state stay through an update.

Put in with `install.sh` of [Installing](#installing) (without `--deb`), it updates from "Install" in the notice that button opens: the new `PC-G850-Emulator-<version>-linux-x64.tar.gz` is downloaded, checked to be the release's own (SHA-256) and put over this folder by that release's `install.sh`, and the emulator starts again.

Put in with `--deb`, the notice shows the update command, with "Copy the command". A `.tar.gz` you unpacked yourself only gets the release page from the notice. To update by hand:

1. Quit the emulator.
2. Run the line of [Installing](#installing) again. It gets the newest version and puts it over the one there.

   ```sh
   wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh
   ```

   Installed with `--deb`, add `--deb`:

   ```sh
   wget -qO- https://raw.githubusercontent.com/litchi-gh/pc-g850_emulator_pockecom/main/install.sh | sh -s -- --deb
   ```

3. Check with `pokecom-g850 version` that the new version is in.

To take it out, installed without `--deb` (the data goes too, so move ROMs and the like first):

```sh
rm -r ~/pockecom/Emulator-G850
rm ~/.local/bin/pc-g850 ~/.local/bin/pokecom-g850 ~/.local/share/applications/pc-g850.desktop
```

Installed with `--deb` (the data in `~/.local/share/PockeComG850` stays):

```sh
sudo apt remove pc-g850-emulator
```

## What was checked

On Ubuntu 26.04 under WSL, these were checked:

- It starts, answering Y to the memory clear, and `PRINT 1+2` shows `3.`.
- It starts with ROMs of the PC-G850 series, the E200 series, the G813 and the G815, and the cases (PC-G850, G850S, G850V, G850VS, PC-E200, E220, G801, G802, G803, G805, G811, G813, G820, G830, PC-G815) are drawn as on Windows.
- The Screen only and Case only views, and the real look of the LCD.
- The Settings, Display, Text I/O, Controller, Debug, Machine-code area, 11-pin SIO, Load BIN and Save BIN windows open.
- Loading a BASIC program and RUN, and Save BASIC (the file written ends its lines in CR LF, as on Windows).
- The `--smoke-test` test passes in full, with the same items as on Windows: loading machine code (reserving the machine-code area, guessing the address to CALL and CALLing it), the Machine-code area window, the debugger's memory map and loading and saving BIN and Intel HEX, the 11-pin SIO (`PRINT #1` from the machine to the PC, the monitor's `R` from the PC to the machine), "Machine-code area..." and "11-pin SIO..." in the right-click menu, and the ML and SIO fields of the status bar.
- Autosave: the RAM and state of each ROM appear in `state`.
- Under WSL, which has no sound output, the status bar says "Could not open the audio output" and it runs on.
- With `pokecom-g850`, `exec 'PRINT 1+2'` answers `3.`.

## Not checked

These have not been checked yet:

- That sound comes out (sound goes to ALSA's default output)
- Working it with the PC's keyboard and mouse, the file choosers, moving and sizing the window
- Controllers (read from Linux's joysticks `/dev/input/js*`)
- The 11-pin SIO's COM port (a USB serial cable, say; [Chapter 15](15_SIO.md#connecting-a-com-port-to-a-real-machine))
- The "As the system" theme, and the restart after changing the language or theme
- Installing the `.deb` with `apt`
- Fetching and installing from Releases (the line of [Installing](#installing)), and updating with "Install" in the notice

---

[Contents](README.md) ｜ [2. Getting the ROM →](02_ROM.md)
