# 4. Keys and resetting

Click the keys in the picture, or use the PC's keyboard. While paused, neither is taken.

## PC keys

| PC key | Machine's key |
|---|---|
| Letters, digits, space | That key (letters go to the capital-letter keys) |
| Symbols (`!` `"` `#` `$` `%` `&` `'` `<` `>` `@` `[` `]` `{` `}` `\` `\|` `~` `_` `:` `?` and others) | The key with that symbol printed on the machine, sent with SHIFT |
| Enter, BackSpace, Insert, Tab | ↵ (ENTER), BS, INS, TAB |
| Arrows | Cursor keys |
| Delete | DEL (SHIFT+INS; on the PC-E220 the key at CONST's place) |
| Esc | ON (BREAK) |
| F1 / F2 | BASIC / TEXT |
| F3, Home | CLS |
| F4 | 2ndF |
| F5 / F6 / F7 | ANS / CONST / MDF |
| F8 / F9 | KANA / CAPS |
| Ctrl+C | Opens Text I/O |
| Ctrl+V | Types the clipboard's text on the keys ([Chapter 7](07_PROGRAMS.md#text-io)) |
| Ctrl+D | Opens Debug |

- While a PC key is held, the machine's key is held too, and it is let go when the PC key is.
- Enter, the arrows, F1 and the like pressed with Shift press the machine's SHIFT with them.
- A character with no key on the machine brings "Unsupported PC character: … (use the on-screen SHIFT and pocket computer keys)" to the status bar.
- While the PC's Shift alone is held, the machine's SHIFT is held too (for games that use SHIFT as a button). A character typed with Shift is still that character.
- A short click on **SHIFT** in the picture holds it for the next key. After a long press, or when pressed together with another key, it comes up with the button.

## PC-E200 series, PC-G813 and PC-G815

The PC keys reach the machine's keys in the places of the PC-G850's. Where the machine's keys are printed differently from the PC-G850's, they are other keys than in the table above. On the PC-E220, for example, F1 is CAL and F2 is BASIC. On the PC-E220 the PC's `^` goes to the yˣ key.

## Reset

Clicking the **RESET** hole in the picture saves the RAM and then resets the CPU. The RAM is not cleared. When the ROM asks `MEMORY CLEAR O.K.? (Y/N)`, **N** goes back with the memory kept and **Y** clears it.

All Reset on the toolbar resets the same way and brings up the ROM's `MEMORY CLEAR O.K.? (Y/N)`. It differs in two things:

- The state before the reset is kept in `state\before-reset-<date and time>.g850state` (Load state brings it back).
- The status bar says "All reset: answer Y/N on the screen to choose whether to clear the memory."

Whether the memory is cleared, and clearing it, is the ROM's work. To clear the memory, answer Y.

---

[← 3. First steps](03_FIRST_STEPS.md) ｜ [Contents](README.md) ｜ [5. The window →](05_WINDOW.md)
