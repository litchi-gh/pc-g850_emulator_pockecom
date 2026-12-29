# Manual

The manual of the PC-G850 Series Emulator (PokeComG850). [日本語](../manual/README.md) · [README (overview)](../../README_en.md)

The same is also in HTML with pictures (`app\manual\index.html`, in English `index_en.html`). Help on the emulator's toolbar opens it.

| To... | Read |
|---|---|
| start | [1](01_WINDOWS.md) → [2](02_ROM.md) → [3](03_FIRST_STEPS.md) |
| load a BASIC program or machine code | [7](07_PROGRAMS.md) |
| exchange with a PC over the machine's 11 pins (SIO) | [15](15_SIO.md) |
| work it from a terminal or script | [11](11_CLI.md), [12](12_CLI_REFERENCE.md) |
| use it from AI tools | [13](13_MCP.md) |
| update to a new version | [Windows](01_WINDOWS.md#updating), [Linux](01_LINUX.md#updating-and-uninstalling), [macOS](01_MACOS.md#updating) |
| put something right | [14](14_TROUBLESHOOTING.md) |

## Starting

| Chapter | |
|---|---|
| [1. On Windows](01_WINDOWS.md) | Installer and zip, starting, folders, new versions and updating, building from the source |
| [1. On Linux (Ubuntu)](01_LINUX.md) | Requirements, the packages, installing, updating and uninstalling, what was checked |
| [1. On macOS (command line)](01_MACOS.md) | Installing `pokecom-g850`, updating, where the ROM goes (not checked on a real Mac) |
| [2. Getting the ROM](02_ROM.md) | ROMs supported, the format, where they go |
| [3. First steps](03_FIRST_STEPS.md) | Initialising the memory, the first sum and program |

## Using it

| Chapter | |
|---|---|
| [4. Keys and resetting](04_KEYS.md) | The PC keys, the RESET hole and All Reset |
| [5. The window](05_WINDOW.md) | Toolbar, status bar, right-click menu, recording, Case only and Screen only views |
| [6. Settings and display](06_SETTINGS.md) | Settings (case, language, theme, running after Load program, volume, the check for new versions), Display (the LCD's look, contrast, afterimage) |
| [7. Programs and text](07_PROGRAMS.md) | Load program and Save BASIC, guessing where to CALL machine code, the machine-code area and its window, the cassette (BSAVE, BLOAD), Text I/O, drag and drop |
| [8. Controller](08_CONTROLLER.md) | Mapping a gamepad |
| [9. Debug](09_DEBUGGER.md) | The Z80's registers, the memory map of the RAM, viewing and changing memory, loading and saving BIN and Intel HEX |
| [10. Saving and resetting](10_SAVE.md) | Autosave for each ROM, Save state and Load state, .g850 (machine code and BASIC only), the RESET hole and All Reset |
| [15. The 11-pin SIO](15_SIO.md) | Plugging a PC into the 11 pins; exchanging with TEXT's Sio, the monitor's R and W, OPEN "COM:" |
| [16. The CE-126P (printer)](16_CE-126P.md) | Printing with LPRINT and LLIST, saving the paper, printing on a printer of the PC |

## The command line and AI

| Chapter | |
|---|---|
| [11. The command line (pokecom-g850)](11_CLI.md) | Running with no window, scripts, taking the results |
| [12. pokecom-g850 commands](12_CLI_REFERENCE.md) | Every command and its arguments |
| [13. The MCP server (from AI tools)](13_MCP.md) | Connecting Claude Code, Claude Desktop and VS Code; the tools |

## Reference

| Chapter | |
|---|---|
| [14. Troubleshooting](14_TROUBLESHOOTING.md) | What to do, symptom by symptom |
