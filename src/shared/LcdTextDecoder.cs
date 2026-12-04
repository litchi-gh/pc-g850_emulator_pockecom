// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
namespace PokeCom;

// Decodes the 24 x 6 character layout by matching LCD cells against the ROM's 5 x 7 font in 6 x 8 cells.
/// <summary>
/// LCD のドットを、ROM の文字フォントと照らし合わせて文字に読み取る。
/// ROM の中からフォントを探し（数字 0〜3 の形を目印にする。1文字5バイト）、20h〜7Eh と A1h〜DFh の文字を候補にする。
/// </summary>
internal sealed class LcdTextDecoder
{
    const ulong Mask48=(1UL<<48)-1;
    readonly Dictionary<ulong,char> exact=[];
    readonly List<(ulong Pattern,char Character)> candidates=[];
    /// <summary>ROM の中にフォントが見つかったか。</summary>
    internal bool FontFound {get;}
    /// <summary>ROM のフォント（20h から、1文字5バイト、各バイトが縦8ドット）。見つからなければ空。</summary>
    internal byte[] Font {get;} = [];

    /// <summary>ROM からフォントを探し、読み取りの候補を作る。</summary>
    /// <param name="rom">ROM イメージ（先頭に 64 バイトの RAM 初期値が付いていてもよい）</param>
    /// <param name="rows">字の行数（G850 系は 6、E200 系は 4）</param>
    internal LcdTextDecoder(byte[] rom,int rows=6)
    {
        Rows=rows;
        int fontAt=FindFont(rom);
        if(fontAt<0)return;
        Font=rom.AsSpan(fontAt,Math.Min(rom.Length-fontAt,(0x100-0x20)*5)).ToArray();
        for(int code=0x20;code<=0xdf;code++)if(code!=0xa0 && Unicode((byte)code) is char c)Add(rom,fontAt,code,c);
        FontFound=exact.Count>=95;
    }
    /// <summary>PC-G850 の文字コードを Unicode の文字にする（対応がなければ null）。</summary>
    internal static char? Unicode(byte code)=>code switch {
        >=0x20 and <=0x7e=>(char)code,
        0xa0=>' ',
        >=0xa1 and <=0xdf=>(char)(0xff61+code-0xa1),
        _=>null
    };
    // The 5 x 7 font from 20h, five column bytes a code, found by the glyphs of 0-3.
    /// <summary>ROM の中のフォント（20h の位置）を探す。見つからなければ -1。</summary>
    static int FindFont(byte[] rom)
    {
        byte[] digits=[0x3e,0x51,0x49,0x45,0x3e, 0x00,0x42,0x7f,0x40,0x00, 0x42,0x61,0x51,0x49,0x46, 0x41,0x49,0x4d,0x4b,0x31];
        int digitAt=rom.AsSpan().IndexOf(digits);
        if(digitAt<0)digitAt=rom.AsSpan().IndexOf(digits.AsSpan(0,5));
        int fontAt=digitAt-(0x30-0x20)*5;
        return digitAt<0 || fontAt<0 || fontAt+(0xe0-0x20)*5>rom.Length?-1:fontAt;
    }
    /// <summary>文字コード code の形（5列と、字の間の空きの1列）を、読み取りの候補に加える。</summary>
    void Add(byte[] rom,int fontAt,int code,char character)
    {
        int at=fontAt+(code-0x20)*5;if(at<0||at+5>rom.Length)return;
        ulong pattern=0;for(int x=0;x<5;x++)pattern|=(ulong)rom[at+x]<<(x*8);
        if(exact.TryAdd(pattern,character))candidates.Add((pattern,character));
    }
    /// <summary>LCD のドットを 24桁×Rows行の文字列に読み取る。</summary>
    /// <param name="pixels">144×48 のドット</param>
    internal string Decode(byte[] pixels)
    {
        if(!FontFound)return L.T("（このROMの文字フォントを検出できません）","(The character font of this ROM was not found)");
        string[] lines=new string[Rows];
        for(int row=0;row<Rows;row++) {
            char[] text=new char[Columns];
            for(int col=0;col<Columns;col++)text[col]=DecodeCell(pixels,row,col);
            lines[row]=new string(text).TrimEnd();
        }
        return string.Join(Environment.NewLine,lines).TrimEnd('\r','\n');
    }
    internal const int Columns=24;
    /// <summary>字の行数（G850 系は 6、E200 系は 4）。</summary>
    internal int Rows {get;}
    /// <summary>1文字分（6×8ドット）を読み取る。完全に一致（反転も可）しなければ、差が2ドット以内の最も近い文字。なければ □。</summary>
    char DecodeCell(byte[] pixels,int row,int col)
    {
        ulong pattern=0;
        for(int x=0;x<6;x++) {
            byte bits=0;for(int y=0;y<8;y++)if(pixels[(row*8+y)*LcdSize.W+col*6+x]!=0)bits|=(byte)(1<<y);
            pattern|=(ulong)bits<<(x*8);
        }
        if(exact.TryGetValue(pattern,out char value))return value;
        ulong inverse=(~pattern)&Mask48;if(exact.TryGetValue(inverse,out value))return value;
        int best=49;char nearest='□';
        foreach(var glyph in candidates) {
            int distance=Math.Min(BitOperations.PopCount(pattern^glyph.Pattern),BitOperations.PopCount(inverse^glyph.Pattern));
            if(distance<best){best=distance;nearest=glyph.Character;}
        }
        return best<=2?nearest:'□';
    }
}
