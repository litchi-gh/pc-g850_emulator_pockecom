// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
namespace PokeCom;

// Text over the 11-pin SIO, as the machine's TEXT Sio, monitor and OPEN "COM:" take and send it
// (pc-g850_tools docs/analysis/23_SIO.md §23.2.2): its own character codes (ASCII, ¥ at 5Ch, the
// half-width katakana at A1h-DFh), a line ending as 78EEh sets (bit 2 CR, bit 1 CR LF, bit 0 LF),
// and a file closed by the code at 78EFh (1Ah at first).
// 11 ピンの SIO でやり取りする文字（解析資料 23 章 §23.2.2）：本体の文字コード（ASCII、¥ は 5Ch、半角カナは A1h〜DFh）、
// 78EEh で決まる行の終わり（bit 2 CR、bit 1 CR LF、bit 0 LF）、78EFh のファイルの終わりのコード（初めは 1Ah）。
/// <summary>SIO で送受信する文字の変換。</summary>
internal static class SioText
{
    const int Form=0x78ee,EndOfFile=0x78ef;
    /// <summary>本体の設定の行の終わり（CR、LF、CR LF）。</summary>
    internal static byte[] LineEnd(Core core) {
        byte form=core.Dump(Form,1)[0];
        return (form&4)!=0?[0x0d]:(form&1)!=0?[0x0a]:[0x0d,0x0a];
    }
    /// <summary>本体の設定のファイルの終わりのコード。</summary>
    internal static byte EndOfFileCode(Core core)=>core.Dump(EndOfFile,1)[0];
    /// <summary>本体の設定の速さ、データのビット数、パリティ（0 なし、1 奇数、2 偶数）、ストップビット（78EDh・78EEh）。</summary>
    internal static (int Baud,int DataBits,int Parity,int StopBits) PortForm(Core core) {
        var b=core.Dump(0x78ed,2);
        int[] bauds=[300,600,1200,2400,4800,9600];
        int baud=Enumerable.Range(0,6).Reverse().Where(i=>(b[0]>>i&1)!=0).Select(i=>bauds[i]).FirstOrDefault(1200);
        return (baud,(b[1]&0x80)!=0?8:7,(b[1]&0x40)==0?0:(b[1]&0x20)!=0?2:1,(b[1]&0x10)!=0?2:1);
    }
    /// <summary>本体の設定（速さ、形、行の終わり、ファイルの終わり）を読みやすく。</summary>
    internal static string Settings(Core core) {
        var b=core.Dump(0x78ed,3);
        int[] bauds=[300,600,1200,2400,4800,9600];
        int baud=Enumerable.Range(0,6).Reverse().Where(i=>(b[0]>>i&1)!=0).Select(i=>bauds[i]).FirstOrDefault();
        string parity=(b[1]&0x40)==0?"none":(b[1]&0x20)!=0?"even":"odd";
        string eol=(b[1]&4)!=0?"CR":(b[1]&1)!=0?"LF":"CR LF";
        return $"{(baud>0?baud.ToString():"?")} bps, {((b[1]&0x80)!=0?8:7)} bit, stop {((b[1]&0x10)!=0?2:1)}, parity {parity}, end of line {eol}, end of file {b[2]:X2}h";
    }
    /// <summary>1 文字を本体の文字コードにする（ないものは null）。</summary>
    static byte? Code(char c)=>c switch{>=' ' and <='~'=>(byte)c,'¥'=>0x5c,>='｡' and <='ﾟ'=>(byte)(0xa1+c-'｡'),'\t'=>0x09,_=>null};
    /// <summary>テキストを本体の文字コードにする。改行は本体の設定の行の終わりにする。</summary>
    /// <exception cref="InvalidDataException">本体にない文字がある</exception>
    internal static byte[] ToMachine(string text,byte[] lineEnd) {
        var o=new List<byte>();var bad=new HashSet<char>();
        foreach(var line in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n').Select((l,i)=>(l,i))) {
            if(line.i>0)o.AddRange(lineEnd);
            foreach(char c in line.l){if(Code(c) is byte b)o.Add(b);else bad.Add(c);}
        }
        if(bad.Count>0)throw new InvalidDataException(L.T($"本体にない文字があります: {new string(bad.Take(20).ToArray())}",$"Characters not on the machine: {new string(bad.Take(20).ToArray())}"));
        return o.ToArray();
    }
    /// <summary>本体が送ったバイトをテキストにする（CR LF・CR・LF は改行、表せないバイトは「?」）。</summary>
    /// <returns>テキストと、「?」にしたバイトの数</returns>
    internal static (string Text,int Unknown) FromMachine(ReadOnlySpan<byte> data) {
        // The end-of-file code the machine sends last (1Ah, as CLOSE and the monitor's W send it) is not text.
        // 最後の 1Ah（CLOSE やモニタの W が最後に送るファイルの終わり）は文字にしない。
        while(data.Length>0 && data[^1]==0x1a)data=data[..^1];
        var b=new StringBuilder();int unknown=0;
        for(int i=0;i<data.Length;i++) {
            byte x=data[i];
            if(x==0x0d){b.Append('\n');if(i+1<data.Length && data[i+1]==0x0a)i++;}
            else if(x==0x0a)b.Append('\n');
            else if(x==0x09)b.Append('\t');
            else if(x is >=0x20 and <=0x7e)b.Append((char)x);
            else if(x is >=0xa1 and <=0xdf)b.Append((char)('｡'+x-0xa1));
            else{b.Append('?');unknown++;}
        }
        return (b.ToString(),unknown);
    }
}
