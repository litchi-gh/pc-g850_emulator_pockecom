; 8 by 8 multiply and 16 by 8 divide routines first, then a main part that uses them.
; 8×8 の掛け算と 16÷8 の割り算が先、それを使う本体が後ろ。
P24MUL: LD      HL,0
        LD      D,0
        LD      B,8
P24M1:  ADD     HL,HL
        RLA
        JR      NC,P24M2
        ADD     HL,DE
P24M2:  DJNZ    P24M1
        RET
P24DIV: XOR     A
        LD      B,16
P24D1:  ADD     HL,HL
        RLA
        CP      C
        JR      C,P24D2
        SUB     C
        INC     L
P24D2:  DJNZ    P24D1
        RET
P24ENTRY:
        LD      A,(P24X)
        LD      E,A
        LD      A,(P24Y)
        CALL    P24MUL
        LD      C,7
        CALL    P24DIV
        LD      (P24Q),HL
        LD      (P24R),A
        RET
P24X:   DB      200
P24Y:   DB      150
P24Q:   DW      0
P24R:   DB      0
