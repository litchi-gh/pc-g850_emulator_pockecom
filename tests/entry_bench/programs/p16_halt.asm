; Waits for the timer with EI and HALT, counting in the other registers.
; EI と HALT でタイマを待ち、裏のレジスタで数える。
P16ENTRY:
        EXX
        PUSH    BC
        LD      B,30
P16W:   EI
        HALT
        DI
        DJNZ    P16W
        POP     BC
        EXX
        LD      A,'.'
        LD      DE,0517H
        CALL    PUTCHR
        RET
