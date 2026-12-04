; A game laid out as PokeRacer is: a JP to the main part first, tables and routines before it, a main
; loop that never ends, and the way back to BASIC deep inside (BREAK restores the saved SP and RETs).
; PokeRacer と同じ並べ方のゲーム：先頭の JP で本体へ、その前に表とルーチン、終わらない本体の繰り返し、
; BASIC へ戻るのは奥から（BREAK で控えた SP に戻して RET）。
P25ENTRY:
        JP      P25MAIN
P25SND: DB      1,5,0,0,2,13,0,0
P25TTL: LD      HL,P25TXT
        LD      DE,0000H
        LD      B,6
        CALL    PRINT
        RET
P25FRM: CALL    INKEY
        CP      2
        JP      Z,P25QUIT
        LD      A,(P25SND)
        LD      DE,0100H
        CALL    PUTCHR
        RET
P25QUIT:
        LD      SP,(P25SAVE)
        RET
P25MAIN:
        LD      (P25SAVE),SP
P25LOOP:
        CALL    P25TTL
        CALL    P25FRM
        JR      P25LOOP
P25SAVE:
        DW      0
P25TXT: DB      "RACER "
