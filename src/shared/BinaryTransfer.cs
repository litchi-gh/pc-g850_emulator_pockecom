// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/shared/BinaryTransfer.cs (2026-12-02): the PC-G850 series has no
// SAVE M header; its files that carry their own addresses are Intel HEX (g850asm -f hex, the monitor's W).
using System.Text;
namespace PokeCom;

// Reads a file straight into RAM, or writes a range of memory out to one: the bytes as they are
// (BIN, which says nothing of where it goes), or Intel HEX, whose records name their addresses so
// that it can go back where it came from.
// ファイルをそのまま RAM に書く、またはメモリの範囲をファイルに書く。BIN（置く番地の情報はない）か、
// Intel HEX（レコードに番地があり、元の場所へ戻せる）。
/// <summary>メモリとファイルのやり取り（デバッグの BIN 書込み・書出し）。</summary>
internal static class BinaryTransfer
{
    /// <summary>ファイルの名前が Intel HEX か（.hex、.ihx）。</summary>
    internal static bool IsHex(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".hex" or ".ihx";
    /// <summary>ファイルを RAM に書く。</summary>
    /// <param name="core">書き込み先のコア</param>
    /// <param name="file">ファイルの中身</param>
    /// <param name="hex">Intel HEX か</param>
    /// <param name="address">書き込み先（Intel HEX で atFile なら無視して、レコードの番地）</param>
    /// <param name="atFile">Intel HEX をレコードの番地に書くか（false ならいちばん低い番地を address に合わせてずらす）</param>
    /// <returns>書いた範囲の先頭とバイト数（Intel HEX の塊の間は数えない）</returns>
    internal static (int Address,int Length) Load(Core core,byte[] file,bool hex,int address,bool atFile) {
        List<(int Address,byte[] Data)> blocks;
        if(hex) {
            blocks=IntelHex.Read(Encoding.ASCII.GetString(file));
            if(blocks.Count==0)throw new InvalidDataException(L.T("Intel HEX に書き込むデータがありません。","The Intel HEX has no data."));
            if(!atFile){int low=blocks.Min(b=>b.Address);blocks=blocks.Select(b=>(b.Address-low+address,b.Data)).ToList();}
        }
        else {
            if(file.Length==0)throw new InvalidDataException(L.T("ファイルが空です。","The file is empty."));
            blocks=[(address,file)];
        }
        int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1);
        if(at<0 || last>0x7fff)throw new ArgumentOutOfRangeException(nameof(address),L.T($"{Math.Max(0,at):X4}〜{last:X4} は RAM（0000〜7FFF）の外にかかります。",$"{Math.Max(0,at):X4}-{last:X4} goes past RAM (0000-7FFF)."));
        foreach(var (a,d) in blocks)core.Write(a,d);
        return (at,blocks.Sum(b=>b.Data.Length));
    }
    /// <summary>メモリを読み、ファイルの中身にする。</summary>
    /// <param name="core">読み出し元のコア</param>
    /// <param name="address">先頭アドレス</param>
    /// <param name="length">バイト数</param>
    /// <param name="hex">Intel HEX にするか</param>
    internal static byte[] Save(Core core,int address,int length,bool hex) {
        if(length<=0 || address<0 || address>0xffff || length>0x10000-address)throw new ArgumentOutOfRangeException(nameof(length),L.T("アドレスまたは長さが範囲外です（0000〜FFFF）。","Address or length out of range (0000-FFFF)."));
        byte[] data=core.Dump(address,length);
        return hex?Encoding.ASCII.GetBytes(IntelHex.Write(address,data)):data;
    }
}
