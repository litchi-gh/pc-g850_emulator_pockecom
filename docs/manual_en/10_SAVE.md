# 10. Saving and resetting

## Autosave (for each ROM)

The RAM (32KB) and the machine's state are saved for each ROM:

- every 5 seconds
- when the machine's power goes off
- when the emulator is closed, and when another ROM is opened

The next time the same ROM is opened, the RAM saved is read, and when the state is as new as the RAM or newer, the machine goes on from that state. When the state cannot be read, "Could not restore the snapshot, starting from the saved RAM." is shown, and the RAM is read and the machine starts from a reset. The state file that could not be read is kept as `<SHA-256 of the ROM>.g850state.bad-<date and time>`.

| File | What it holds |
|---|---|
| `state\memory\<SHA-256 of the ROM>\internal-32KB.ram` | The RAM |
| `state\<SHA-256 of the ROM>.g850state` | The machine's state |

When autosaving fails, the status bar says "Autosave failed: …". When saving fails at closing, you are asked whether to quit anyway.

## The data folder

The data folder, holding `state` and `rom`, depends on how it was installed. "Open the data folder" in the right-click menu opens it.

| Installed by | Where |
|---|---|
| Windows: installer | `%LocalAppData%\PockeComG850\` |
| Windows: zip | The folder of `PC-G850.exe` |
| Windows: source build | `app\` |
| Linux: `--deb` | `~/.local/share/PockeComG850/` |
| Linux and macOS: `install.sh` (without `--deb`) | `~/pockecom/Emulator-G850/` |

Updating or uninstalling an installed copy leaves the data folder as it is.

## Save state, Load state

Save state on the toolbar, with the file type "State (.g850state)", saves the machine's state (the CPU, the RAM and so on) to a `.g850state` file. The type at first is "Machine code and BASIC (.g850)" (Saving as .g850 below), and the name at first is the case's name (`PC-G850V.g850` and so on).

Load state goes back to a saved state. Dropping a `.g850state` file on the window does the same. Before loading, the RAM and state now are saved to the autosave files. A file saved with another ROM cannot be loaded ("The state file is invalid or belongs to another ROM.").

The state file has the same format as `--state`, `save-state` and `load-state` of the command line's `pokecom-g850` ([Chapter 11](11_CLI.md)).

### Saving as .g850 (machine code and BASIC only)

With the file type "Machine code and BASIC (.g850)" in Save state (the type at first; a name ending in `.g850`), only the machine-code area (the monitor's `USER`) and the BASIC program are saved, to hand a program made of machine code and BASIC to another PC or to the browser version of the emulator.

- It holds only the size and contents of the machine-code area (from 0100h; the 00h bytes at the end of the area are left out) and the BASIC program (in the machine's own form). No ROM, files on the RAM disk, TEXT, variables or command to run it.
- A `.g850` chosen with Load state or Load program (or dropped on the window) takes the place of the BASIC program (with no BASIC in the file, the program there stays), widens the machine-code area by typing the monitor's `USER` when it is smaller than when saved, and writes the area at its saved size from 0100h (the 00h bytes left out are written too, so nothing that was there stays). The rest of the machine's state is left as it is. Load it in BASIC's RUN or PRO mode.
- With "Run after loading" ([Chapter 7](07_PROGRAMS.md)) checked, `RUN` is typed when it has BASIC (with RUN BASIC on in Settings; [Chapter 6](06_SETTINGS.md)), else `CALL` as for machine code.
- It loads only on a ROM of the same family (one made on the PC-G850 series, on the PC-G850 series).
- The file (bytes): `G850`, the format version (1), the family (0 the PC-G850 series, 1 the PC-E200 series, 2 G813, 3 G815), the size of the machine-code area, the bytes of machine code and the bytes of BASIC (2 bytes each, low first), the machine code, and the BASIC lines (without the FFh that ends them).

## The RESET hole and All Reset

| Action | What happens |
|---|---|
| Clicking the RESET hole in the picture | Saves the RAM and then resets the CPU. The ROM asks `MEMORY CLEAR O.K.? (Y/N)`: N keeps the memory, Y clears it |
| All Reset on the toolbar | Keeps the state now in `state\before-reset-<date and time>.g850state`, then resets the same way |

If you cleared the memory by mistake, loading `state\before-reset-<date and time>.g850state` with Load state takes you back to before All Reset.

## Saved settings

| File | What it holds |
|---|---|
| `state\settings.json` | The settings, the case (for each ROM), the window's view, the ROM last opened, the check box and folder of Load program, the check for new versions (when it was last made, and the version skipped) |
| `state\controller.json` | The controller mapping |

When `controller.json` cannot be read, the emulator starts with the default preset and says so. The file that could not be read is kept as `controller.json.bad-<date and time>`.

---

[← 9. Debug](09_DEBUGGER.md) ｜ [Contents](README.md) ｜ [11. The command line (pokecom-g850) →](11_CLI.md)
