; A small font of 8 bytes a letter first; the code draws one letter through the LCD ports.
; 1 文字 8 バイトの小さな字形が先。コードは液晶のポートで 1 文字を描く。
P11FONT:
        DB      00H,7EH,11H,11H,11H,7EH,00H,00H
        DB      00H,7FH,49H,49H,49H,36H,00H,00H
        DB      00H,3EH,41H,41H,41H,22H,00H,00H
P11ENTRY:
        LD      A,(P11CHAR)
        ADD     A,A
        ADD     A,A
        ADD     A,A
        LD      E,A
        LD      D,0
        LD      HL,P11FONT
        ADD     HL,DE
        LD      A,0B0H
        OUT     (40H),A
        LD      A,10H
        OUT     (40H),A
        XOR     A
        OUT     (40H),A
        LD      B,8
P11L:   LD      A,(HL)
        OUT     (41H),A
        INC     HL
        DJNZ    P11L
        RET
P11CHAR:
        DB      1
