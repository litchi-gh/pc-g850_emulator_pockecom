; Copies a block with LDIR and clears another with LDIR from itself.
; LDIR で塊を写し、別の所を LDIR で 0 にする。
P15ENTRY:
        LD      HL,P15SRC
        LD      DE,P15DST
        LD      BC,P15LEN
        LDIR
        LD      HL,P15CLR
        LD      (HL),0
        LD      DE,P15CLR+1
        LD      BC,31
        LDIR
        RET
P15SRC: DB      "COPY THIS LINE OF TEXT"
P15LEN  EQU     $-P15SRC
P15DST: DS      P15LEN
P15CLR: DS      32
