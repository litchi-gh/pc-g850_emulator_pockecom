# 3. 最初の操作

ここでは PC-G850 系の ROM で説明します。PC のキーとの対応は [4章](04_KEYS.md) にあります。

## メモリを初期化する

![MEMORY CLEAR O.K.? (Y/N)](../../app/manual/images/lcd-memory-clear.png)

初めて起動したときは、RAM が空なので、ROM が `MEMORY CLEAR O.K.? (Y/N)` と聞いてきます。**Y** を押すとメモリを初期化し、`RUN MODE` と出て BASIC の RUN モードになります（液晶の右の **RUN** が点きます）。

## 計算する

![PRINT 1+2 の結果](../../app/manual/images/lcd-run.png)

RUN モードで `1+2` と打って **Enter** を押すと、右端に `3.` が出ます。`PRINT 1+2` でも同じです。

## プログラムを入力して実行する

1. **BASIC**（PC の **F1**）を押します。`PROGRAM MODE` と出て、**PRO** が点きます。
2. `10 PRINT 123` と打って **Enter** を押します。行が `10:PRINT 123` の形で登録されます。

   ![PRO モードで入力したところ](../../app/manual/images/lcd-pro.png)

3. もう一度 **BASIC** を押して RUN モードに戻し、`RUN` と打って **Enter** を押します。`123.` が出ます。

   ![RUN の結果](../../app/manual/images/lcd-program.png)

RUN モードのまま行番号の付いた行を入れると、`ERROR 10` になります。プログラムを入れる前に、BASIC キーで PRO モードにしてください。

文字を出すときは、RUN モードで `PRINT "HELLO"` と打って Enter を押します。

## PC-E200 系・PC-G813・PC-G815 の ROM

`MEMORY CLEAR O.K.? (Y/N)` に **Y** で答えると、液晶に `ALL RESET` と出ます。**CLS** を押すと `RUN MODE` になります。そのあとの操作は PC-G850 系と同じです。

PC のキーは、PC-G850 と同じ位置にある本体のキーに当たります。PC-E220 では BASIC キーが PC-G850 の TEXT の位置にあるので、PC の **F2** で RUN と PRO を切り替えます（F1 は CAL）。

---

[← 2. ROM を用意する](02_ROM.md) ｜ [目次](README.md) ｜ [4. キー操作とリセット →](04_KEYS.md)
