; Counts in BCD with DAA and shows the four digits.
; DAA で BCD の数を数え、4 桁を出す。
P17ENTRY:
        LD      HL,(P17CNT)
        LD      A,L
        ADD     A,1
        DAA
        LD      L,A
        LD      A,H
        ADC     A,0
        DAA
        LD      H,A
        LD      (P17CNT),HL
        LD      DE,0014H
        LD      A,H
        CALL    P17TWO
        LD      A,L
P17TWO: PUSH    AF
        RRCA
        RRCA
        RRCA
        RRCA
        CALL    P17ONE
        POP     AF
P17ONE: AND     0FH
        OR      '0'
        PUSH    HL
        PUSH    DE
        CALL    PUTCHR
        POP     DE
        POP     HL
        INC     E
        RET
P17CNT: DW      0
