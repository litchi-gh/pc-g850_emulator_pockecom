; Sorts the bytes of an array before the code (bubble sort).
; コードの前の配列のバイトを並べ替える（バブルソート）。
P21ARR: DB      9,3,7,1,8,2,6,4,5,0
P21N    EQU     $-P21ARR
P21ENTRY:
        LD      C,P21N-1
P21PASS:
        LD      HL,P21ARR
        LD      B,C
        LD      D,0
P21IN:  LD      A,(HL)
        INC     HL
        CP      (HL)
        JR      C,P21OK
        JR      Z,P21OK
        LD      E,(HL)
        LD      (HL),A
        DEC     HL
        LD      (HL),E
        INC     HL
        LD      D,1
P21OK:  DJNZ    P21IN
        LD      A,D
        OR      A
        RET     Z
        DEC     C
        JR      NZ,P21PASS
        RET
