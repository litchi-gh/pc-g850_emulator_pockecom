; Start-up code first (a CALL, a word of data read), then it runs on into a main loop that picks
; routines from a table. The data words happen to point into the start-up routine (P26INIT+4 is the
; C9h of LD (HL),0C9H and reads RET), so a guess that follows them as a table from the start goes
; wrong there, and the main loop alone covers more: the start is still the way in.
; 初めの処理（CALL、データの読み出し）のあと、本体の繰り返しへそのまま進み、番地の表でルーチンを選ぶ。
; データの語がたまたま初めのルーチンの中（P26INIT+4 は LD (HL),0C9H の C9h で、RET と読める）を指すので、先頭から表として
; 追うと重なっておかしくなり、本体の繰り返しのほうが多く通る。それでも入口は先頭。
P26ENTRY:
        CALL    P26INIT
        LD      HL,P26DAT
        LD      A,(HL)
        LD      (P26SPD),A
P26MAIN:
        CALL    INKEY
        CP      2
        RET     Z
        AND     1
        ADD     A,A
        LD      E,A
        LD      D,0
        LD      HL,P26JMP
        ADD     HL,DE
        LD      A,(HL)
        INC     HL
        LD      H,(HL)
        LD      L,A
        CALL    P26GO
        JR      P26MAIN
P26GO:  JP      (HL)
P26JMP: DW      P26LEFT,P26RIGHT
P26LEFT:
        LD      A,(P26POS)
        OR      A
        RET     Z
        DEC     A
        LD      (P26POS),A
        LD      E,A
        LD      D,1
        LD      A,'<'
        JP      PUTCHR
P26RIGHT:
        LD      A,(P26POS)
        CP      23
        RET     NC
        INC     A
        LD      (P26POS),A
        LD      E,A
        LD      D,1
        LD      A,'>'
        JP      PUTCHR
P26INIT:
        LD      HL,P26POS
        LD      (HL),0C9H
        RET
P26DAT: DW      P26INIT+4,P26INIT+4
P26SPD: DB      0
P26POS: DB      0,0
