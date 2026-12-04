; Walks records of 4 bytes with IX and adds up their third bytes.
; 4 バイトの記録を IX でたどり、3 バイト目を足す。
P14ENTRY:
        LD      IX,P14REC
        LD      B,5
        LD      HL,0
P14L:   LD      E,(IX+2)
        LD      D,0
        ADD     HL,DE
        LD      DE,4
        ADD     IX,DE
        DJNZ    P14L
        LD      (P14TOTAL),HL
        RET
P14TOTAL:
        DW      0
P14REC: DB      1,0,10,0
        DB      2,0,20,0
        DB      3,0,30,0
        DB      4,0,40,0
        DB      5,0,50,0
