# 14. Troubleshooting

## The emulator

| Symptom | What to do |
|---|---|
| "The PC-G850 emulator is already running." shows | Only one emulator runs for a data folder (two would save their RAM and state over each other). Use the one that is running |
| `MEMORY CLEAR O.K.? (Y/N)` shows at start-up | That is normal: the ROM asks when the RAM is empty. Y initialises it ([Chapter 3](03_FIRST_STEPS.md)) |
| On the PC-E200 series, the PC-G813 or the PC-G815, `ALL RESET` stays after Y | CLS brings `RUN MODE` |
| The LCD says "Open a ROM" | There is no ROM in the data folder's `rom`. Put one there, or choose one with Open ROM ([Chapter 2](02_ROM.md)) |
| Open ROM says "Choose a PC-G850, PC-E200 series, PC-G813 or PC-G815 ROM image …" | Check that the size is a multiple of 16KB (64 bytes may come in front) |
| "This looks like a ROM of the PC-E500 series (…)" shows | It is a PC-E500 series ROM. Use it with the PC-E500 emulator |
| Nothing happens when a key is pressed | When the status bar says "Power OFF (Esc turns ON)", press Esc (ON). When it says "Paused", click the field at the left or Resume |
| A numbered line gives `ERROR 10` | BASIC is still in RUN mode. Switch to PRO mode with the BASIC key (F1) |
| "Unsupported PC character: …" shows | The character has no key on the machine. Type it with the on-screen SHIFT and the machine's keys |
| No sound | Check that the sound field of the status bar is not "Muted", and the volume in Settings. Set the speed to 1x |
| The title bar and buttons are gone | That is the Case only or Screen only view. "Window" → "Normal (title and buttons)" in the right-click menu brings them back. A double-click on the machine where there is no key switches too |
| The memory was cleared by mistake | The state before All Reset is kept in `state\before-reset-<date and time>.g850state`. Load state brings it back ([Chapter 10](10_SAVE.md)) |
| Load state says "The state file is invalid or belongs to another ROM." | The file was saved with another ROM. Open the ROM it was saved with, then load it |
| "The settings file could not be read, so the emulator starts with the default settings." shows | `state\settings.json` was broken. The file is kept as `settings.json.bad-<date and time>` |
| The controller does not work | Check that the main window is in front. Check also "Use a controller" in Controller, and "Pad connected" in the status bar ([Chapter 8](08_CONTROLLER.md)) |
| Where to put ROMs and data | In `rom` of the folder "Open the data folder" in the right-click menu opens ([Chapter 1](01_WINDOWS.md#folders)) |
| Opening the installer says "Windows protected your PC" | The installer is not signed. Choose "More info", then "Run anyway". To be sure, first check that the SHA-256 in the release notes matches what PowerShell's `Get-FileHash` prints |
| The installer or the emulator does not start, or Windows says Smart App Control blocked it | Windows 11's Smart App Control is on. The files are not signed, so they cannot start until it is turned off ([Chapter 1](01_WINDOWS.md#when-smart-app-control-is-on)) |
| "Could not check for a new version." | GitHub could not be asked. Check the network. The automatic check says nothing |
| "The downloaded … does not match the release (its SHA-256 or size differs). It was deleted, not used." | The download broke on the way, or is another file. Press "Install" again, or install from "Open the download page" |
| The notice has no "Install" button | A zip copy and a build from the source do not get one. Update the zip by hand ([Chapter 1](01_WINDOWS.md#updating)) |

## Load program

| Message | What to do |
|---|---|
| "Switch to BASIC's RUN or PRO mode (the '>' prompt) before loading." | The machine is in another mode such as TEXT. Switch to RUN or PRO mode with the BASIC key |
| "A program is running. Stop it with BREAK (Esc) first." | Stop it with Esc, then load |
| "Resume the machine before loading." | Press Resume, then load |
| "Wait for the last load (keys still being typed) to finish." | Wait until the keys of the last file, or the reserving of the machine-code area, are done |
| "The BASIC program area was not found (the memory may not be set up yet)." | Answer Y to `MEMORY CLEAR O.K.?` to initialise the memory |
| "Line n: the character '…' is not on the machine." | Change that character to one the machine has |
| "… goes to …, but only RAM (0000-7FFF) can be written." | Machine code can be written to RAM only. Check the address |
| "A file over 64KB cannot be loaded." | Text files can be up to 64KB |
| "… is not a kind of file that can be loaded: …" | Load program takes `.bas`, `.txt`, `.bin`, `.hex`, `.ihx`, `.c`, `.asm`, `.wav` and `.g850`. A state (`.g850state`) or a ROM (`.rom`) is dropped on the window, or opened with Load state or Open ROM ([Chapter 7](07_PROGRAMS.md#drag-and-drop)) |
| "The contents of … are not text." | The `.bas` or `.txt` holds NUL or control characters. Check that it is a text file |

## The command line and MCP

| Symptom | What to do |
|---|---|
| "No ROM was found. …" (exit code 1) | Give it with `--rom` or the environment variable `POKECOM_G850_ROM`, or put it in a `rom` folder. The message lists where it looked ([Chapter 11](11_CLI.md#finding-the-rom)) |
| "start is for script and mcp." (exit code 2) | `start`, `key-down` and `key-up` can be used only in `script` and MCP |
| "It did not end in time (running, or waiting for input)." (exit code 3) | Answer `INPUT` with `--input`. For a program that runs long, lengthen `--seconds` |
| "A BIN needs address, the place to write it …" | A BIN needs `--address`. An Intel HEX carries its own addresses |
| "There is no key FOO. The names are: …" | Choose the key's name from the list in the message |
| MCP does not connect | See [Chapter 13](13_MCP.md#when-it-does-not-connect) |

---

[← 13. The MCP server (from AI tools)](13_MCP.md) ｜ [Contents](README.md) ｜ [15. The 11-pin SIO →](15_SIO.md)
