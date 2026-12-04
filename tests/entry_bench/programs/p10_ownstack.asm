; Switches to a stack of its own for a deep recursion, and back before RET.
; 深い再帰のために自分のスタックに切り替え、RET の前に戻す。
P10ENTRY:
        LD      (P10SAVE),SP
        LD      SP,P10TOP
        LD      B,20
        CALL    P10DEEP
        LD      SP,(P10SAVE)
        RET
P10DEEP:
        DEC     B
        RET     Z
        PUSH    BC
        CALL    P10DEEP
        POP     BC
        RET
P10SAVE:
        DW      0
        DS      80H
P10TOP:
