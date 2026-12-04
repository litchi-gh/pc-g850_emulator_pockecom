; A JP over the routines to the main part, as some programs begin.
; 先頭の JP でルーチンを飛び越えて本体へ行く。
P12ENTRY:
        JP      P12MAIN
P12CLR: LD      DE,0000H
        LD      B,24*6
        LD      A,' '
        JP      PUTCHRS
P12LINE:
        LD      DE,0300H
        LD      B,24
        LD      A,'-'
        JP      PUTCHRS
P12MAIN:
        CALL    P12CLR
        CALL    P12LINE
        LD      HL,P12TXT
        LD      DE,0000H
        LD      B,6
        CALL    PRINT
        RET
P12TXT: DB      "G850  "
