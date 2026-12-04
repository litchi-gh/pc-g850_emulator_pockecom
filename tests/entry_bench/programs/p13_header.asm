; A JR over a name and a version at the start.
; 先頭の JR で名前と版を飛び越える。
P13ENTRY:
        JR      P13GO
        DB      "TOOL V1.2",0
P13GO:  LD      HL,P13ENTRY+2
        LD      DE,0000H
        LD      B,9
        CALL    PRINT
        RET
