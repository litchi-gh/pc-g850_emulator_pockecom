; Writes the address it calls into its own CALL instruction.
; 呼ぶ先の番地を、自分の CALL 命令に書き込む。
P09ENTRY:
        LD      A,(P09MODE)
        OR      A
        LD      HL,P09ONE
        JR      Z,P09SET
        LD      HL,P09TWO
P09SET: LD      (P09CALL+1),HL
P09CALL:
        CALL    0000H
        RET
P09ONE: LD      A,'1'
        LD      DE,0000H
        JP      PUTCHR
P09TWO: LD      A,'2'
        LD      DE,0000H
        JP      PUTCHR
P09MODE:
        DB      0
