// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

// A .g850 file: a program made of machine code and BASIC together, taken out of RAM to be handed
// to another emulator (this one, or the browser version with or without a ROM). It holds only the
// machine-code area and the BASIC program, in the machine's own form: no ROM, no hash of it, no
// other RAM (files, TEXT, variables), and no command to run it (the emulator that loads it decides).
// Small and binary, so that it fits in a URL or a QR code.
//
//   0  "G850"                       4 bytes
//   4  version (1)                  1 byte
//   5  family (PocketLayout.Family: 0 PC-G850 series, 1 PC-E200 series, 2 G813, 3 G815)
//   6  machine-code area size       2 bytes, low first (the monitor's USER: 0100h up to 0100h + size - 1; 0 = none)
//   8  machine-code bytes           2 bytes (written from 0100h; the 00h bytes at the end of the area are left out)
//  10  BASIC bytes                  2 bytes (the lines as in RAM - number high first, length, codes, 0Dh - without the FFh that ends them)
//  12  the machine code, then the BASIC lines
// .g850 ファイル：機械語と BASIC を合わせたプログラムを RAM から取り出し、ほかのエミュレータ（この版や、ROM あり・なしのブラウザ版）へ渡すもの。
// 入れるのは機械語の領域と BASIC のプログラムだけ（本体の形のまま）。ROM もそのハッシュも、ほかの RAM（ファイル、TEXT、変数）も、実行の命令も入れない
// （実行の仕方は読み込むエミュレータが決める）。URL や QR コードに入るよう、小さなバイナリにする。
/// <summary>.g850 ファイル（機械語の領域と BASIC のプログラム）を作る・読む。</summary>
internal sealed record ProgramPackage(PocketLayout.Family Family,int AreaSize,byte[] Code,byte[] Basic)
{
    const byte Version=1;
    const int Header=12,CodeStart=0x100;
    /// <summary>BASIC の行の数。</summary>
    internal int Lines=>CountLines(Basic);

    /// <summary>今の RAM から取り出す。</summary>
    /// <exception cref="InvalidOperationException">機械語の領域も BASIC のプログラムもないとき、RAM が読めないとき</exception>
    internal static ProgramPackage Take(Core core) {
        if(MachineCodeArea.Read(core) is not {} area)throw new InvalidOperationException(L.T("機械語の領域を読めません（メモリが初期化されていない可能性があります）。","The machine-code area cannot be read (the memory may not be set up yet)."));
        var (start,end,_)=BasicImage.Area(core);
        if(start<0x100 || end<start-1 || end>=0x8000)throw new InvalidOperationException(L.T("BASIC のプログラム領域が見つかりません（メモリが初期化されていない可能性があります）。","The BASIC program area was not found (the memory may not be set up yet)."));
        byte[] code=area.Size==0?[]:core.Dump(CodeStart,area.Size);
        int used=code.Length;while(used>0 && code[used-1]==0)used--;
        var package=new ProgramPackage(core.Family,area.Size,code[..used],end>start?core.Dump(start,end-start):[]);
        if(package.AreaSize==0 && package.Basic.Length==0)throw new InvalidOperationException(L.T("機械語の領域も BASIC のプログラムもありません。","There is no machine-code area and no BASIC program."));
        return package;
    }

    /// <summary>ファイルの中身にする。</summary>
    internal byte[] ToBytes() {
        var o=new byte[Header+Code.Length+Basic.Length];
        "G850"u8.CopyTo(o);o[4]=Version;o[5]=(byte)Family;
        Put(o,6,AreaSize);Put(o,8,Code.Length);Put(o,10,Basic.Length);
        Code.CopyTo(o,Header);Basic.CopyTo(o,Header+Code.Length);
        return o;
        static void Put(byte[] o,int at,int v){o[at]=(byte)v;o[at+1]=(byte)(v>>8);}
    }

    /// <summary>ファイルの中身を読む。</summary>
    /// <exception cref="InvalidDataException">.g850 の形でないとき</exception>
    internal static ProgramPackage Parse(byte[] data) {
        static InvalidDataException Bad(string why)=>new(L.T(".g850 ファイルとして読めません（"+why.Split('|')[0]+"）。","Not a .g850 file ("+why.Split('|')[1]+")."));
        if(data.Length<Header || !data.AsSpan(0,4).SequenceEqual("G850"u8))throw Bad("印がありません|no mark");
        if(data[4]!=Version)throw Bad($"形式の版 {data[4]} は読めません|format version {data[4]} is not known");
        if(data[5]>(byte)PocketLayout.Family.G815)throw Bad("機種の系統が不正です|unknown family");
        int area=Get(6),code=Get(8),basic=Get(10);
        if(Header+code+basic!=data.Length)throw Bad("長さが合いません|the lengths do not add up");
        if(code>area || CodeStart+area>0x7700)throw Bad("機械語の領域の大きさが不正です|bad machine-code area size");
        var package=new ProgramPackage((PocketLayout.Family)data[5],area,data[Header..(Header+code)],data[(Header+code)..]);
        if(CountLines(package.Basic)<0)throw Bad("BASIC の行の形が不正です|bad BASIC lines");
        return package;
        int Get(int at)=>data[at]|data[at+1]<<8;
    }

    /// <summary>BASIC の行を数える（形が不正なら -1）。行は、行番号 2 バイト、残りの長さ（中身 + 0Dh）、中身、0Dh。</summary>
    static int CountLines(byte[] b) {
        int n=0,last=0;
        for(int i=0;i<b.Length;n++) {
            if(i+3>b.Length)return -1;
            int number=b[i]<<8|b[i+1],len=b[i+2];
            if(number<=last || number>65279 || len<1 || i+3+len>b.Length || b[i+2+len]!=0x0d)return -1;
            last=number;i+=3+len;
        }
        return n;
    }
}
