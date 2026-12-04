; Messages first, the code after them.
; 文字列が先、コードはその後ろ。
P03TITLE:
        DB      "SCORE TABLE",0
P03NAMES:
        DB      "ALPHA",0,"BRAVO",0,"CHARLIE",0
P03ENTRY:
        LD      HL,P03TITLE
        LD      DE,0000H
        CALL    P03PUTS
        LD      HL,P03NAMES
        LD      DE,0100H
        LD      C,3
P03NEXT:
        PUSH    BC
        CALL    P03PUTS
        INC     HL
        INC     D
        LD      E,0
        POP     BC
        DEC     C
        JR      NZ,P03NEXT
        RET
; HL: a string ending in 0, at row D, column E.
P03PUTS:
        LD      A,(HL)
        OR      A
        RET     Z
        PUSH    HL
        PUSH    DE
        CALL    PUTCHR
        POP     DE
        POP     HL
        INC     E
        INC     HL
        JR      P03PUTS
