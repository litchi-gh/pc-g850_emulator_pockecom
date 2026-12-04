; ROM entries the bench programs call (pc-g850_tools Assembler/include/g850.inc).
; ベンチのプログラムが呼ぶ ROM の呼び出し口（pc-g850_tools の g850.inc と同じ番地）。
GETCHR  EQU     $BCFD
REGOUT  EQU     $BD03
AOUT    EQU     $BD09
HLOUT   EQU     $BD0F
INKEY   EQU     $BE53
PUTCHR  EQU     $BE62
PUTCHRS EQU     $BFEE
PRINT   EQU     $BFF1
