# 13. The MCP server (from AI tools)

`pokecom-g850 mcp` is an MCP server through which AI tools (Claude Code, Claude Desktop, VS Code and others) work the emulator. The AI can write a BASIC program, actually run it, look at the LCD and put it right.

[MCP](https://modelcontextprotocol.io/) (Model Context Protocol) is a common agreement for connecting outside tools to AI tools.

```mermaid
flowchart LR
  U["You"] --> C["AI tool<br/>(MCP client)"]
  C -- "standard input/output<br/>JSON-RPC" --> P["pokecom-g850 mcp<br/>(MCP server)"]
  P --> E["The emulated machine<br/>(the real ROM)"]
```

- It talks over standard input and output only, reading and writing one JSON-RPC message to a line. It opens no network port.
- Every operation of [Chapter 12](12_CLI_REFERENCE.md) is an MCP tool (29 of them, all but `script` and `mcp`).
- There is one machine. It starts when first used, and the same machine is used until the AI tool closes.
- The RAM and settings of the emulator with a window are not touched. It does not work a window that is open.

## What you need

1. `pokecom-g850.exe` ([Chapter 11](11_CLI.md#what-you-need))
2. A ROM ([Finding the ROM](11_CLI.md#finding-the-rom)). AI tools may start the server in an unexpected folder, so **giving the place plainly with the environment variable `POKECOM_G850_ROM` or `--rom`** is the sure way

First, check that it works in a terminal.

```console
> C:\Tools\PockeComG850\app\pokecom-g850.exe exec "PRINT 1+2" --rom C:\Tools\PockeComG850\app\rom\PC-G850V.ROM
PRINT 1+2
                      3.
>
```

The examples in this chapter take the `app` folder built to be at `C:\Tools\PockeComG850\app`. Read it as your own place.

## Connecting

Whatever the tool, there are only three things to set.

| Item | Value |
|---|---|
| Command | The full path of `pokecom-g850.exe` (in JSON, write `\` twice) |
| Arguments | `mcp` and the options needed (`--rom` and so on) |
| Type | stdio (standard input and output) |

### Claude Code

```powershell
claude mcp add pokecom-g850 -- C:\Tools\PockeComG850\app\pokecom-g850.exe mcp --rom C:\Tools\PockeComG850\app\rom\PC-G850V.ROM
```

To share it in a project, put `.mcp.json` in its folder.

```json
{
  "mcpServers": {
    "pokecom-g850": {
      "command": "C:\\Tools\\PockeComG850\\app\\pokecom-g850.exe",
      "args": ["mcp"],
      "env": { "POKECOM_G850_ROM": "C:\\Tools\\PockeComG850\\app\\rom\\PC-G850V.ROM" }
    }
  }
}
```

`/mcp` shows whether it is connected.

### Claude Desktop

Open the configuration file (`%APPDATA%\Claude\claude_desktop_config.json`) from Developer in the settings, add it to `mcpServers`, and start Claude Desktop again.

```json
{
  "mcpServers": {
    "pokecom-g850": {
      "command": "C:\\Tools\\PockeComG850\\app\\pokecom-g850.exe",
      "args": ["mcp"],
      "env": { "POKECOM_G850_ROM": "C:\\Tools\\PockeComG850\\app\\rom\\PC-G850V.ROM" }
    }
  }
}
```

### VS Code (GitHub Copilot and others)

Write it in `.vscode/mcp.json`.

```json
{
  "servers": {
    "pokecom-g850": {
      "type": "stdio",
      "command": "C:\\Tools\\PockeComG850\\app\\pokecom-g850.exe",
      "args": ["mcp"],
      "env": { "POKECOM_G850_ROM": "C:\\Tools\\PockeComG850\\app\\rom\\PC-G850V.ROM" }
    }
  }
}
```

### Other tools

Any tool that can register an MCP server over standard input and output (stdio) works with the same three settings. The MCP protocol versions `2025-06-18`, `2025-03-26` and `2024-11-05` are supported.

## Trying it

Once connected, ask in plain words.

| What you ask | Tools the AI uses |
|---|---|
| "Write a PC-G850 BASIC program that finds primes, and run it" | `run` |
| "Load this game.bas and show me the screen after holding the right key for 2 seconds" | `load`, `type`, `key_down`, `wait`, `key_up`, `screen` |
| "Show me 64 bytes from 0100" | `memory` |
| "Load this HEX and show me the registers after CALLing it" | `load`, `exec`, `registers` |

### Tips for asking

- **The LCD has only six lines (four on the PC-E200 series, the PC-G813 and the PC-G815).** The same machine is kept, so results can be put in variables and `PRINT`ed later with `exec`.
- **For a program with `INPUT`, give the answers too.** They go in `input` of `run`.
- **Show graphics as a picture.** `screen` with `picture` returns the LCD's dots as a PNG.
- **Waiting for input, or an endless loop, comes back when the time runs out.** Lengthen `seconds`, or have it press `ON` (BREAK) with `key`.
- **Keep the state before trying again.** With `save_state` and `load_state` you can try from the same point as often as you like.

## The tools

The arguments are as in [Chapter 12](12_CLI_REFERENCE.md). In MCP, `-` in the names becomes `_` (`wait-text` is `wait_text`).

| Group | Tools |
|---|---|
| The machine | `start` `info` `configure` `reset` `all_reset` `save_state` `load_state` `roms` |
| Programs | `run` `load` `program` `exec` `reserve` |
| Keys and screen | `type` `key` `key_down` `key_up` `wait` `wait_text` `screen` |
| Sound | `record` |
| The CE-126P | `printed` `paper_cut` |
| The 11-pin SIO | `sio_send` `sio_received` |
| Debugging | `registers` `set_register` `memory` `poke` `ram_map` `load_bin` `save_bin` |

### What comes back

```
Screen:
RUN
                     25.
>
Symbols: RUN CAPS DEG
```

- Tools that show the screen return the LCD's text and the symbols lit.
- `screen` with `picture: true` adds a PNG picture.
- On failure, `isError` is set and the reason comes back as text. The server does not stop.
- Standard input carries the protocol, so `-` cannot be used for `file`. Write the program directly in `program`.

### Writing addresses and bytes

Addresses are written as hex text (`"100"`, `"&H100"`, `"0x100"`). Bytes are written as in `"3E 41 C9"`.

## Files

The server runs with the rights of the user who started it. A file name in a tool's arguments reads or writes any file that user can (the files of `run`, `load` and `load_bin`, `to` of `save_state`, `save_bin`, `record` and `program`, `png` of `screen` and so on).

Many AI tools ask before using a tool. At first, using it with those confirmations on is recommended.

## When it does not connect

| Symptom | Where to look |
|---|---|
| The server does not start | Whether the command's path runs in a terminal |
| "No ROM was found" | Whether `POKECOM_G850_ROM` or `--rom` gives the full path |
| The tools do not show | Whether the tool's settings were read again (most need a restart) |
| The screen does not change | Whether the last program is still running. Press `ON` (BREAK) with `key`, or start afresh with `start` |
| You want to see the talk yourself | One-line JSON can be fed in, as below |

```powershell
@'
{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18"}}
{"jsonrpc":"2.0","method":"notifications/initialized"}
{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"run","arguments":{"program":"10 PRINT 5*5"}}}
'@ | pokecom-g850 mcp
```

The answer to `run` is:

```json
{"jsonrpc":"2.0","id":2,"result":{"content":[{"type":"text","text":"Screen:\nRUN\n                     25.\n>\nSymbols: RUN CAPS DEG"}]}}
```

---

[← 12. pokecom-g850 commands](12_CLI_REFERENCE.md) ｜ [Contents](README.md) ｜ [14. Troubleshooting →](14_TROUBLESHOOTING.md)
