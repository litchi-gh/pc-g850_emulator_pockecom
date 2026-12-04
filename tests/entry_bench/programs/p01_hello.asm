; Prints a message with the ROM's PRINT and returns. The entry is the first byte.
; ROM の PRINT で文字列を出して戻る。入口は先頭。
P01ENTRY:
        LD      HL,P01MSG
        LD      B,P01END-P01MSG
        LD      DE,0000H
        CALL    PRINT
        RET
P01MSG: DB      "HELLO, G850"
P01END:
