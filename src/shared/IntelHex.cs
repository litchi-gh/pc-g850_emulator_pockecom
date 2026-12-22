// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

// Intel HEX as the PC-G850 series uses it: 16-bit addresses, data records (00) and the
// end record (01). Lines may end in CR, LF or both; a 1Ah ends the file (the monitor's W
// sends one). The start-address records (03 CS:IP, 05 a linear address), which g850asm and
// the monitor's W do not write, give where to run it; the address records (02, 04) are
// refused rather than read wrong.
// PC-G850 系の Intel HEX：16 ビットの番地、データ（00）と終わり（01）のレコード。行の終わりは CR・LF のどちらでも、
// 1Ah で終わってもよい（モニタの W が送る）。開始番地のレコード（03、05。g850asm とモニタの W は書かない）は実行する番地として読む。
// 番地の上位を変えるレコード（02、04）は、読み違えないよう断る。
/// <summary>Intel HEX を読む。</summary>
internal static class IntelHex
{
    /// <summary>Intel HEX のテキストを、番地とデータの塊（レコードごと）にする。</summary>
    /// <exception cref="InvalidDataException">形が違う、チェックサムが合わない</exception>
    internal static List<(int Address,byte[] Data)> Read(string text)=>Read(text,out _);
    /// <summary>Intel HEX のテキストを、番地とデータの塊と、開始番地のレコードの番地（なければ null）にする。</summary>
    /// <exception cref="InvalidDataException">形が違う、チェックサムが合わない</exception>
    internal static List<(int Address,byte[] Data)> Read(string text,out int? start) {
        start=null;
        int end=text.IndexOf('\u001a');
        if(end>=0)text=text[..end];
        var blocks=new List<(int,byte[])>();
        int number=0;
        foreach(var raw in text.Split('\r','\n')) {
            number++;
            string line=raw.Trim();
            if(line.Length==0)continue;
            if(line[0]!=':' || line.Length<11 || line.Length%2==0)throw new InvalidDataException(L.T($"Intel HEX の {number} 行目の形が違います。",$"Line {number} is not an Intel HEX record."));
            byte[] record;
            try {record=Convert.FromHexString(line.AsSpan(1));} catch(FormatException) {throw new InvalidDataException(L.T($"Intel HEX の {number} 行目に 16 進でない文字があります。",$"Line {number} of the Intel HEX has a character that is not hex."));}
            int length=record[0];
            if(record.Length!=length+5)throw new InvalidDataException(L.T($"Intel HEX の {number} 行目の長さが合いません。",$"The length of line {number} of the Intel HEX does not match."));
            byte sum=0;foreach(byte b in record)sum+=b;
            if(sum!=0)throw new InvalidDataException(L.T($"Intel HEX の {number} 行目のチェックサムが合いません。",$"The checksum of line {number} of the Intel HEX does not match."));
            int address=record[1]<<8|record[2],type=record[3];
            if(type==1)break;
            // 03: CS (2 bytes) and IP (2 bytes), at CS*16+IP; 05: a 32-bit address. Only an address in the
            // Z80's 64KB is a place to run. 03 は CS と IP（CS×16+IP）、05 は 32 ビットの番地。64KB の中のときだけ使う。
            if(type is 3 or 5 && length==4) {
                long at=type==3?(record[4]<<8|record[5])*16L+(record[6]<<8|record[7]):(long)record[4]<<24|(long)record[5]<<16|(long)record[6]<<8|record[7];
                if(at>0xffff)throw new InvalidDataException(L.T($"Intel HEX の {number} 行目の開始番地（{at:X}）が 64KB の外です。",$"The start address on line {number} of the Intel HEX ({at:X}) is outside the 64KB."));
                start=(int)at;continue;
            }
            if(type!=0)throw new InvalidDataException(L.T($"Intel HEX の {number} 行目は、読めない種類（{type:X2}）のレコードです。",$"Line {number} of the Intel HEX is a record of a type that cannot be read ({type:X2})."));
            if(length>0)blocks.Add((address,record.AsSpan(4,length).ToArray()));
        }
        return blocks;
    }
    /// <summary>at からのバイト列を Intel HEX にする（1 行 16 バイト、行の終わりは CR LF、最後に終わりのレコード）。</summary>
    internal static string Write(int at,byte[] data)=>Write([(at,data)],"\r\n");
    /// <summary>塊を Intel HEX にする（1 行 16 バイト、最後に終わりのレコード）。</summary>
    /// <param name="eol">行の終わり</param>
    internal static string Write(IEnumerable<(int Address,byte[] Data)> blocks,string eol) {
        var text=new System.Text.StringBuilder();
        foreach(var (at,data) in blocks)
            for(int i=0;i<data.Length;i+=16) {
                int n=Math.Min(16,data.Length-i),address=at+i;
                var record=new byte[n+4];
                record[0]=(byte)n;record[1]=(byte)(address>>8);record[2]=(byte)address;record[3]=0;
                Array.Copy(data,i,record,4,n);
                byte sum=0;foreach(byte b in record)sum+=b;
                text.Append(':').Append(Convert.ToHexString(record)).Append(((byte)-sum).ToString("X2")).Append(eol);
            }
        return text.Append(":00000001FF").Append(eol).ToString();
    }
    /// <summary>16 進の番地や長さを読む（&amp;H・0x・$・&amp; を付けても、終わりに H を付けてもよい）。</summary>
    internal static bool TryParseAddress(string text,out int value) {
        text=text.Trim();
        if(text.StartsWith("&H",StringComparison.OrdinalIgnoreCase) || text.StartsWith("0x",StringComparison.OrdinalIgnoreCase))text=text[2..];
        else if(text.StartsWith('$') || text.StartsWith('&'))text=text[1..];
        if(text.EndsWith('h') || text.EndsWith('H'))text=text[..^1];
        return int.TryParse(text,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out value);
    }
}
