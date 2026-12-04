; Writes a stripe pattern to the LCD through its ports.
; 液晶のポートに縞の模様を書く。
P08ENTRY:
        DI
        LD      C,0
P08ROW: LD      A,C
        OR      0B0H
        OUT     (40H),A
        LD      A,10H
        OUT     (40H),A
        XOR     A
        OUT     (40H),A
        LD      B,144
        LD      A,55H
P08COL: OUT     (41H),A
        CPL
        DJNZ    P08COL
        INC     C
        LD      A,C
        CP      6
        JR      C,P08ROW
        EI
        RET
