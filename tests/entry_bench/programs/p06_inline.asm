; Messages follow the CALL that prints them; the routine takes them off the stack.
; 文字列は表示する CALL の直後に置き、ルーチンが戻り番地から読む。
P06ENTRY:
        LD      DE,0000H
        CALL    P06SAY
        DB      "READY",0
        LD      DE,0100H
        CALL    P06SAY
        DB      "PRESS A KEY",0
        CALL    GETCHR
        RET
P06SAY: EX      (SP),HL
P06S1:  LD      A,(HL)
        INC     HL
        OR      A
        JR      Z,P06S2
        PUSH    HL
        PUSH    DE
        CALL    PUTCHR
        POP     DE
        POP     HL
        INC     E
        JR      P06S1
P06S2:  EX      (SP),HL
        RET
