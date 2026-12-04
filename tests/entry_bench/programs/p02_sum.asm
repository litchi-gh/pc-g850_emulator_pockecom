; Sums 1 to 10 into a byte after the code.
; 1 から 10 までの和を、コードの後ろの 1 バイトに置く。
P02ENTRY:
        LD      B,10
        XOR     A
P02LOOP:
        ADD     A,B
        DJNZ    P02LOOP
        LD      (P02RES),A
        RET
P02RES: DB      0
