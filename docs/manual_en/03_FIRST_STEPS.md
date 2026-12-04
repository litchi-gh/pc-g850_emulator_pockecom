# 3. First steps

This chapter uses a PC-G850 series ROM. The PC keys are in [Chapter 4](04_KEYS.md).

## Initialising the memory

![MEMORY CLEAR O.K.? (Y/N)](../../app/manual/images/lcd-memory-clear.png)

At the first start the RAM is empty, so the ROM asks `MEMORY CLEAR O.K.? (Y/N)`. **Y** initialises the memory: `RUN MODE` shows and BASIC is in RUN mode (**RUN** lights at the right of the LCD).

## A sum

![The result of PRINT 1+2](../../app/manual/images/lcd-run.png)

In RUN mode, type `1+2` and press **Enter**: `3.` shows at the right. `PRINT 1+2` does the same.

## Typing in a program and running it

1. Press **BASIC** (**F1** on the PC). `PROGRAM MODE` shows and **PRO** lights.
2. Type `10 PRINT 123` and press **Enter**. The line is stored, shown as `10:PRINT 123`.

   ![Typed in PRO mode](../../app/manual/images/lcd-pro.png)

3. Press **BASIC** again to go back to RUN mode, type `RUN` and press **Enter**. `123.` shows.

   ![The result of RUN](../../app/manual/images/lcd-program.png)

A numbered line typed in RUN mode gives `ERROR 10`. Switch to PRO mode with the BASIC key before typing in a program.

To show text, type `PRINT "HELLO"` in RUN mode and press Enter.

## PC-E200 series, PC-G813 and PC-G815 ROMs

Answering **Y** to `MEMORY CLEAR O.K.? (Y/N)` shows `ALL RESET` on the LCD. **CLS** brings `RUN MODE`. From there on it works as on the PC-G850 series.

The PC keys reach the machine's keys in the places of the PC-G850's. The PC-E220 has its BASIC key where the PC-G850 has TEXT, so **F2** on the PC switches between RUN and PRO (F1 is CAL).

---

[← 2. Getting the ROM](02_ROM.md) ｜ [Contents](README.md) ｜ [4. Keys and resetting →](04_KEYS.md)
