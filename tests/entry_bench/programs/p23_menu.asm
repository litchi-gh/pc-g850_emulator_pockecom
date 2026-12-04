; A menu: a table of texts and a table of routines, then the main loop at the end.
; メニュー：文字列の表とルーチンの表、最後に本体のループ。
P23TEXTS:
        DB      "1:NEW ",0
        DB      "2:LOAD",0
        DB      "3:QUIT",0
P23JUMPS:
        DW      P23NEW,P23LOAD
P23NEW: LD      HL,0
        LD      (P23SCORE),HL
        RET
P23LOAD:
        LD      HL,100
        LD      (P23SCORE),HL
        RET
P23SCORE:
        DW      0
P23ENTRY:
        LD      HL,P23TEXTS
        LD      DE,0000H
        LD      B,3
P23SHOW:
        PUSH    BC
        LD      B,6
        PUSH    DE
        CALL    PRINT
        POP     DE
        INC     HL
        INC     HL
        INC     D
        POP     BC
        DJNZ    P23SHOW
P23KEY: CALL    GETCHR
        SUB     11H
        JR      C,P23KEY
        CP      2
        RET     Z
        JR      NC,P23KEY
        ADD     A,A
        LD      E,A
        LD      D,0
        LD      HL,P23JUMPS
        ADD     HL,DE
        LD      A,(HL)
        INC     HL
        LD      H,(HL)
        LD      L,A
        LD      DE,P23KEY
        PUSH    DE
        JP      (HL)
