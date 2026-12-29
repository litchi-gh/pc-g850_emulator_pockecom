# 5. The window

![Main window](../../app/manual/images-en/main-g850v.png)

The toolbar is at the top, the machine in the middle and the status bar at the bottom.

## Toolbar

| Button | What it does |
|---|---|
| Open ROM | Chooses a ROM and opens it ([Chapter 2](02_ROM.md)) |
| Load program | Loads a BASIC, machine-code, text file or a source for the machine's C or assembler into the machine. A WAV is put in the cassette deck as a tape, and a .g850 brings back the machine-code area and BASIC ([Chapter 7](07_PROGRAMS.md)) |
| Save BASIC | Saves the BASIC program in RAM as text ([Chapter 7](07_PROGRAMS.md)) |
| Pause | Stops the machine. While it is stopped the button is Resume |
| Record | Records the machine's picture and sound as an MP4 video. While recording, the button is Stop with the time so far (Recording below) |
| Save state | Saves the machine-code area and the BASIC program to a .g850 file (the type at first); as .g850state, the whole state of the machine ([Chapter 10](10_SAVE.md)) |
| Load state | Goes back to a saved state ([Chapter 10](10_SAVE.md)) |
| Settings | Case, language, theme, running after Load program, volume and the check for new versions ([Chapter 6](06_SETTINGS.md)) |
| Display | The LCD's look, contrast and afterimage, and the window's view ([Chapter 6](06_SETTINGS.md#display-settings)) |
| Text I/O | Copying the LCD's text, typing from the clipboard ([Chapter 7](07_PROGRAMS.md#text-io)) |
| All Reset | Resets and brings up the ROM's `MEMORY CLEAR O.K.?` ([Chapter 4](04_KEYS.md#reset)) |
| Debug | The Z80's registers and memory ([Chapter 9](09_DEBUGGER.md)) |
| Help | Opens this manual (`app\manual\index.html`, or `index_en.html` with the English display) in the browser. Without the file, a short help is shown |
| New version vX.Y.Z | Shown only when a new version is out. Opens the new-version notice ([Chapter 1](01_WINDOWS.md#new-versions)) |

## Status bar

The status bar along the bottom of the window is divided into fields.

- At the left: the machine's state. Green is "Running", yellow "Paused", grey "Power OFF (Esc turns ON)". A click pauses or resumes.
- Beside it: messages, such as those of Load program, for five seconds. When autosaving fails it says "Autosave failed: …".
- At the right: the ROM's family and its number of banks (hover for the size and the file's place), `RAM 32KB`, the machine-code area, the SIO, the CE-126P, the sound, the controller and the speed.
  - A click on the machine-code area field (`ML 512B`, `ML none` and so on) opens the Machine-code area window ([Chapter 7](07_PROGRAMS.md#the-machine-code-area-window)).
  - A click on the SIO field (`SIO plugged in`, `SIO unplugged`; with a COM port open, the port's name, as in `SIO COM3`) opens the 11-pin SIO window ([Chapter 15](15_SIO.md)).
  - A click on the CE-126P field (`CE-126P on`, `CE-126P none`; `CE-126P SIO in use` while a PC is on the SIO) opens the CE-126P window ([Chapter 16](16_CE-126P.md)).
  - A click on the sound field switches between Muted and "Sound on".
  - A click on the controller field ("Pad connected", "Pad not connected"; "Pad off" when it is not in use) opens the Controller window ([Chapter 8](08_CONTROLLER.md)).
  - A click on the speed field goes through 0.5x → 1x → 2x → 4x.

When the window is narrow, the fields at the right are shortened (`1x`, `32KB` and so on).

## Right-click menu

A right-click anywhere on the machine, the toolbar or the status bar opens a menu. Besides the toolbar's commands it has these:

| Item | What it does |
|---|---|
| New version vX.Y.Z | Shown at the top of the menu only when a new version is out. Opens the new-version notice |
| Check for a new version... | Asks GitHub Releases now whether a new version is out. With none, it says "This is the latest version" ([Chapter 1](01_WINDOWS.md#new-versions)) |
| Machine-code area... | Opens the window that sets the size of the machine-code area (the monitor's `USER`) ([Chapter 7](07_PROGRAMS.md#the-machine-code-area-window)) |
| 11-pin SIO... | Opens the window that plugs a PC into the 11 pins and sends and receives ([Chapter 15](15_SIO.md)) |
| CE-126P... | Opens the window with the printer's paper ([Chapter 16](16_CE-126P.md)) |
| Controller... | Opens the window that maps a gamepad ([Chapter 8](08_CONTROLLER.md)) |
| Take out the tape (name) | Shown only while a tape (WAV) is in the cassette deck. Takes it out, even while it plays ([Chapter 7](07_PROGRAMS.md#cassette-bsave-bload)) |
| Open the data folder | Opens the folder holding `rom` and `state` in Explorer |
| Speed | 0.5x, 1x, 2x, 4x |
| Window | Normal (title and buttons), Case only, Screen only |
| Always on top | Keeps the main window in front of other windows |
| Minimize, Exit | Work in the views without a title bar too |

## Window views (switched by double-clicking)

Double-clicking the machine where there is no key switches **Normal → Case only → Screen only → Normal**. "Window" in the right-click menu and the Display window choose them too.

| View | What it shows |
|---|---|
| Normal (title and buttons) | The view with the title bar, toolbar and status bar |
| Case only | No title bar or buttons: only the picture of the machine (outside it is see-through) |
| Screen only | Only the LCD |

- Switching keeps the place and size of the LCD on the screen. Back in Normal, the window has its old place and size.
- In Case only and Screen only, dragging the picture moves the window and dragging its edge sizes it, keeping its proportions.
- The view, size and place are kept for the next start.
- A double-click on a key is two key presses.

## Recording

Record on the toolbar records the machine's picture and sound as an MP4 video. The video is 1280×720 at 60 frames a second, the same whatever the window's size. It shows the view you see (the case or the screen alone) and the keys held down. While recording, the button turns into Stop with the time so far; pressing it stops the recording and asks where to save it. A recording lasts up to 10 minutes and stops there. Closing the window while recording also stops it and asks where to save it before the window closes.

- The video's time is the machine's time. Nothing is recorded while paused, and at a speed other than 1x the video moves at that speed.
- The name offered is in the Videos folder, as `PC-G850V_date_time.mp4` (the name of the case).
- On Windows the system makes the video. On Linux and macOS ffmpeg does; if it is missing, run `sudo apt install ffmpeg` in a terminal on Ubuntu, or `brew install ffmpeg` on macOS.

## Sub-windows

Settings, Display, Text I/O, Controller, Debug, Machine-code area, 11-pin SIO and CE-126P stay open while you use the main window. Pressing the same button (the status bar field, the right-click menu item) again brings the open window to the front instead of opening another. Closing the main window closes the sub-windows with it.

## When execution stops

If an error happens while the machine runs, an "Execution stopped" message shows and the machine pauses. Go on with Resume, or reset.

---

[← 4. Keys and resetting](04_KEYS.md) ｜ [Contents](README.md) ｜ [6. Settings and display →](06_SETTINGS.md)
