; Moves a mark with the keys until a key; its place is kept before the code.
; キーで印を動かす。位置はコードの前に置く。
P07X:   DB      10
P07Y:   DB      2
P07ENTRY:
        CALL    P07DRAW
P07WAIT:
        CALL    GETCHR
        CP      30H
        RET     Z
        CP      0CH
        JR      NZ,P07R
        LD      HL,P07X
        DEC     (HL)
        JR      P07MOVE
P07R:   CP      0EH
        JR      NZ,P07WAIT
        LD      HL,P07X
        INC     (HL)
P07MOVE:
        CALL    P07DRAW
        JR      P07WAIT
P07DRAW:
        LD      A,(P07X)
        LD      E,A
        LD      A,(P07Y)
        LD      D,A
        LD      A,'@'
        JP      PUTCHR
