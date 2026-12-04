; Messages, then the main part, then a routine to compare strings, then more data.
; 文字列、本体、文字列を比べるルーチン、さらにデータの順。
P19YES: DB      "SAME",0
P19NO:  DB      "DIFFERENT",0
P19ENTRY:
        LD      HL,P19A
        LD      DE,P19B
        CALL    P19CMP
        LD      HL,P19YES
        JR      Z,P19SHOW
        LD      HL,P19NO
P19SHOW:
        LD      DE,0000H
P19P:   LD      A,(HL)
        OR      A
        RET     Z
        PUSH    HL
        PUSH    DE
        CALL    PUTCHR
        POP     DE
        POP     HL
        INC     HL
        INC     E
        JR      P19P
; Z when the strings at HL and DE are the same.
P19CMP: LD      A,(DE)
        CP      (HL)
        RET     NZ
        OR      A
        RET     Z
        INC     HL
        INC     DE
        JR      P19CMP
P19A:   DB      "PC-G850",0
P19B:   DB      "PC-G850",0
