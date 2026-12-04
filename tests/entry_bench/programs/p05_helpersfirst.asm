; Helper routines first, the main part at the end.
; 補助のルーチンが先、本体は最後。
P05HEX: PUSH    AF
        RRCA
        RRCA
        RRCA
        RRCA
        CALL    P05NIB
        POP     AF
P05NIB: AND     0FH
        ADD     A,'0'
        CP      '9'+1
        JR      C,P05OUT
        ADD     A,7
P05OUT: PUSH    DE
        CALL    PUTCHR
        POP     DE
        INC     E
        RET
P05ENTRY:
        LD      HL,P05DATA
        LD      DE,0000H
        LD      B,4
P05LP:  LD      A,(HL)
        PUSH    BC
        PUSH    HL
        CALL    P05HEX
        POP     HL
        POP     BC
        INC     HL
        DJNZ    P05LP
        RET
P05DATA:
        DB      12H,34H,0ABH,0CDH
