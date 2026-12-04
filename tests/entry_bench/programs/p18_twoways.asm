; Two ways in: the first byte sets up, the second (P18AGAIN) is CALLed again later.
; 入口が 2 つ。先頭は準備をし、P18AGAIN はあとで何度も呼ぶ。
P18ENTRY:
        XOR     A
        LD      (P18N),A
P18AGAIN:
        LD      A,(P18N)
        INC     A
        LD      (P18N),A
        ADD     A,'0'
        LD      DE,0000H
        JP      PUTCHR
P18N:   DB      0
