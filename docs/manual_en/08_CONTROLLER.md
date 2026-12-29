# 8. Controller

The machine's keys can be mapped to a gamepad's buttons to play games and the like. Set it up from the controller field in the status bar, or Controller... in the right-click menu.

- On Windows it is read with Windows' own functions alone: no driver needs installing. Xbox pads (XInput) work, and so do pads that Windows sees as game controllers (PlayStation, Switch, generic USB pads and so on: DirectInput).
- On Linux, pads seen as joysticks (`/dev/input/js*`) are read (not checked yet; [Chapter 1 (Linux)](01_LINUX.md#not-checked)). There is no macOS version with a window.
- While a button is held, the machine's key mapped to it is held.
- The controller works only while the main window is in front.
- The mapping is saved in `state\controller.json`.

## The window

| Group | What it holds |
|---|---|
| Controller and test | Choose the pad with "Use" ("Automatic (the first one found)" is one of the choices). "Search again" looks for pads again. The picture of the pad and "Pressed:" show the buttons pressed |
| Presets | Choose "Preset in use". "Add..." copies the preset shown into a new one. "Rename..." and "Delete" are here too (the last one cannot be deleted) |
| Buttons | For each control of the pad, choose "With" (none, SHIFT, 2ndF) and "Machine key". Pressing a button on the pad lights its row |

Unchecking "Use a controller" in the bar at the bottom stops reading the controller. Apply saves the changes.

The status bar has a field "Pad connected" or "Pad not connected" ("Pad off" when "Use a controller" is off). When a pad is plugged in or out, it is looked for again by itself.

## The presets there at first

| Preset | D-pad, left stick | Others |
|---|---|---|
| Number keys 2/4/6/8 (default) | Up 8, down 2, left 4, right 6 | A is SPACE, B ENTER, X 5, Y 0, Start ENTER, Back ON/BRK |
| Cursor keys | The cursor keys | A is SPACE, B ENTER, X SHIFT, Y 2ndF, Start ENTER, Back ON/BRK |

On DirectInput pads, button 1 is SPACE and button 2 ENTER (with the number-key preset, button 3 is 5 and button 4 is 0).

## Matching button places

DirectInput pads have no rule for which number is where. The picture and the list show the Xbox layout. When the numbers sit elsewhere on your pad, press "Match button places..." and press the buttons at the places asked for, in turn ("Skip" when there is none). When done, Apply saves it.

---

[← 7. Programs and text](07_PROGRAMS.md) ｜ [Contents](README.md) ｜ [9. Debug →](09_DEBUGGER.md)
