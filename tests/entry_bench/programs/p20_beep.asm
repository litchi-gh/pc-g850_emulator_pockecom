; A tone on the buzzer bit, its length and pitch in two bytes before the code.
; ブザーのビットで音を出す。長さと高さはコードの前の 2 バイト。
P20LEN: DB      200
P20PITCH:
        DB      40
P20ENTRY:
        DI
        LD      A,(P20LEN)
        LD      C,A
P20CYC: LD      A,(P20PITCH)
        LD      B,A
        IN      A,(18H)
        XOR     80H
        OUT     (18H),A
P20D:   DJNZ    P20D
        DEC     C
        JR      NZ,P20CYC
        RET
