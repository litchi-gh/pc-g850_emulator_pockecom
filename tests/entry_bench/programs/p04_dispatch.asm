; A command number in P04CMD picks a routine from a table of addresses.
; P04CMD の番号で、番地の表からルーチンを選ぶ。
P04ENTRY:
        LD      A,(P04CMD)
        CP      3
        RET     NC
        ADD     A,A
        LD      E,A
        LD      D,0
        LD      HL,P04TABLE
        ADD     HL,DE
        LD      E,(HL)
        INC     HL
        LD      D,(HL)
        EX      DE,HL
        JP      (HL)
P04TABLE:
        DW      P04CLEAR,P04FILL,P04SHOW
P04CMD: DB      1
P04CLEAR:
        LD      HL,P04BUF
        LD      B,16
P04C1:  LD      (HL),0
        INC     HL
        DJNZ    P04C1
        RET
P04FILL:
        LD      HL,P04BUF
        LD      B,16
        LD      A,'*'
P04F1:  LD      (HL),A
        INC     HL
        DJNZ    P04F1
        RET
P04SHOW:
        LD      HL,P04BUF
        LD      B,16
        LD      DE,0200H
        JP      PRINT
P04BUF: DS      16
