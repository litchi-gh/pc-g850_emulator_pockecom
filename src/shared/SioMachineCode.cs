// SPDX-License-Identifier: GPL-2.0-or-later
// Made after pc-g850_tools Transfer/src/G850Transfer.Core/MachineCode.cs and PocketModel.cs (MIT, 2026-12-03):
// the same Intel HEX for the monitor's R and the same rule for its end.
using System.Text;
namespace PokeCom;

// Machine code sent over the 11-pin SIO to the monitor's R: a BIN (placed at an address the user gives) or an
// Intel HEX, made again as R takes it - capitals, 16 bytes a line, data and end records only (a start-address
// record makes R stop with I/O DEVICE ERROR), the machine's own line end. The PC-G850 series' R then waits for
// the end-of-file code before it shows INFO:; the other models' R ends at the end record and leaves a code sent
// after it to the next TEXT Load (pc-g850_tools docs/tools/29_TRANSFER_APP.md §29.4, experiment).
// 11 ピンの SIO でモニタの R へ送る機械語。BIN（置く番地は利用者が決める）か Intel HEX を、R が受ける形の Intel HEX に作り直す
// （英字は大文字、1 行 16 バイト、データと終わりのレコードだけ。開始番地のレコードを送ると R は I/O DEVICE ERROR で止まる。行の終わりは本体の設定）。
// PC-G850 系の R は終わりのレコードのあともファイルの終わりのコードを待ってから INFO: を出す。ほかの機種の R は終わりのレコードで終わり、
// そのあとに送ったコードは次の TEXT の Load に残る（pc-g850_tools の 29 章 §29.4、実験）。
/// <summary>モニタの R へ送る機械語。</summary>
internal sealed class SioMachineCode
{
    /// <summary>USER で取る機械語の領域の始まり。</summary>
    internal const int AreaStart=0x0100;
    /// <summary>送る塊（番地の順、隣り合うものは 1 つにまとめる）。</summary>
    internal IReadOnlyList<(int Address,byte[] Data)> Blocks {get;}
    /// <summary>ファイルの名前と、どう読んだか（BIN なら置いた番地）。</summary>
    internal string Origin {get;}
    /// <summary>実行する番地と、どこから分かったか（EntryFinder）。</summary>
    internal EntryFinder.Entry Entry {get;}

    SioMachineCode(IEnumerable<(int Address,byte[] Data)> blocks,int? start,string origin) {
        var merged=new List<(int Address,List<byte> Data)>();
        foreach(var (address,data) in blocks.Where(b=>b.Data.Length>0).OrderBy(b=>b.Address)) {
            if(merged.Count>0 && merged[^1].Address+merged[^1].Data.Count==address)merged[^1].Data.AddRange(data);
            else if(merged.Count>0 && address<merged[^1].Address+merged[^1].Data.Count)throw new InvalidDataException(L.T($"{address:X4}h のバイトが重なっています。",$"The bytes at {address:X4}h overlap."));
            else merged.Add((address,[..data]));
        }
        if(merged.Count==0)throw new InvalidDataException(L.T("送る機械語のバイトがありません。","There are no bytes of machine code to send."));
        Blocks=merged.Select(b=>(b.Address,b.Data.ToArray())).ToList();
        if(High>0xffff)throw new InvalidDataException(L.T($"{Low:X4}h からのバイトが FFFFh を超えます。",$"The bytes from {Low:X4}h go past FFFFh."));
        Origin=origin;
        Entry=EntryFinder.Locate(null,Blocks,start);
    }
    /// <summary>いちばん低い番地。</summary>
    internal int Low=>Blocks[0].Address;
    /// <summary>いちばん高い番地（最後のバイト）。</summary>
    internal int High=>Blocks.Max(b=>b.Address+b.Data.Length-1);
    /// <summary>バイトの数。</summary>
    internal int Size=>Blocks.Sum(b=>b.Data.Length);
    /// <summary>機械語の領域が全部を含むよう USER に渡す終わりの番地（0100h より前で終わるなら 0100h）。</summary>
    internal string UserCommand=>$"USER{Math.Max(High,AreaStart):X}";
    /// <summary>R が受け終わって出す表示（塊が 1 つのとき。エミュレータで見た）。</summary>
    internal string InfoText=>$"INFO:{Low:X4}-{High:X4}";
    internal string RunCommand=>$"G{Entry.Address:X}";
    internal string CallCommand=>$"CALL &H{Entry.Address:X}";

    /// <summary>送る前に知らせること：領域の外、ROM の範囲、実行の番地が送るバイトの外。</summary>
    internal List<string> Warnings() {
        var list=new List<string>();
        if(Low<AreaStart)list.Add(L.T($"{Low:X4}h は機械語の領域（0100h〜）の外です。本体のシステムが使う所を書き換えます。",$"{Low:X4}h is below the machine-code area (0100h-): it overwrites what the system uses."));
        if(High>=0x8000)list.Add(L.T($"{High:X4}h は ROM の範囲（8000h〜）です。R はそこに書きません。",$"{High:X4}h is in the ROM (8000h-): R does not write there."));
        else if(High>=0x7000)list.Add(L.T($"{High:X4}h まで使います。USER で取れる大きさを超えるかもしれません（本体の RAM の残りしだい）。",$"It reaches {High:X4}h, which USER may not be able to reserve (it depends on the RAM left)."));
        if(!Blocks.Any(b=>Entry.Address>=b.Address && Entry.Address<b.Address+b.Data.Length))
            list.Add(L.T($"実行の番地 {Entry.Address:X4}h は送るバイトの外です。",$"The run address {Entry.Address:X4}h is outside the bytes sent."));
        return list;
    }

    /// <summary>R へ送るバイト：Intel HEX（本体の行の終わり）と、PC-G850 系ならファイルの終わりのコード。</summary>
    /// <param name="lineEnd">本体の設定の行の終わり</param>
    /// <param name="endOfFile">ファイルの終わりのコードを付けるか（PC-G850 系の R だけが待つ）</param>
    /// <param name="eof">ファイルの終わりのコード</param>
    internal byte[] ForMonitor(byte[] lineEnd,bool endOfFile,byte eof) {
        string eol=Encoding.Latin1.GetString(lineEnd);
        var text=new StringBuilder();
        foreach(var (address,data) in Blocks)
            for(int i=0;i<data.Length;i+=16) {
                int n=Math.Min(16,data.Length-i),at=address+i;
                var record=new byte[n+4];
                record[0]=(byte)n;record[1]=(byte)(at>>8);record[2]=(byte)at;record[3]=0;
                Array.Copy(data,i,record,4,n);
                byte sum=0;foreach(byte b in record)sum+=b;
                text.Append(':').Append(Convert.ToHexString(record)).Append(((byte)-sum).ToString("X2")).Append(eol);
            }
        text.Append(":00000001FF").Append(eol);
        var bytes=Encoding.Latin1.GetBytes(text.ToString());
        return endOfFile?[..bytes,eof]:bytes;
    }

    /// <summary>ファイルが機械語として送るものか（.bin、.hex、.ihx、Intel HEX の行だけの .txt）。</summary>
    internal static bool IsMachineCode(string path) {
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext is ".bin" or ".hex" or ".ihx")return true;
        if(ext!=".txt")return false;
        try {return LooksLikeHex(File.ReadAllBytes(path));} catch(Exception e) when (e is IOException or UnauthorizedAccessException) {return false;}
    }
    /// <summary>BIN として読むファイルか（置く番地が要る）。</summary>
    internal static bool IsBin(string path)=>IsMachineCode(path) && Path.GetExtension(path).ToLowerInvariant()==".bin";
    /// <summary>空でない行がどれも「:」で始まるか（最後にファイルの終わりのコードがあってもよい）。</summary>
    internal static bool LooksLikeHex(byte[] bytes) {
        var lines=Encoding.Latin1.GetString(bytes).Split('\n').Select(l=>l.Trim('\r',' ','\t','\x1a','\0')).Where(l=>l.Length!=0).ToList();
        return lines.Count!=0 && lines.All(l=>l[0]==':');
    }
    /// <summary>ファイルを読む：BIN は address に置く、Intel HEX はレコードの番地（開始番地のレコードは実行の番地）。</summary>
    internal static SioMachineCode FromFile(string path,int address) {
        var bytes=File.ReadAllBytes(path);
        string name=Path.GetFileName(path);
        if(!IsBin(path)) {
            var blocks=IntelHex.Read(Encoding.Latin1.GetString(bytes),out int? start);
            return new(blocks,start,name);
        }
        if(bytes.Length==0)throw new InvalidDataException(L.T("ファイルが空です。","The file is empty."));
        if(address is <0 or >0xffff)throw new InvalidDataException(L.T("置く番地は 0000h〜FFFFh です。","The address is 0000h-FFFFh."));
        return new([(address,bytes)],null,L.T($"{name}（{address:X4}h から）",$"{name} (from {address:X4}h)"));
    }

    /// <summary>本体が W で送った Intel HEX を、いちばん低い番地からの BIN にする（塊の間は 00h）。</summary>
    /// <returns>先頭の番地と BIN</returns>
    internal static (int Address,byte[] Data) ToBin(byte[] received) {
        var blocks=IntelHex.Read(Encoding.Latin1.GetString(received));
        if(blocks.Count==0)throw new InvalidDataException(L.T("受け取ったものに Intel HEX のデータがありません（モニタの W の出力を受けてください）。","What was received has no Intel HEX data (take the monitor's W output)."));
        int low=blocks.Min(b=>b.Address),high=blocks.Max(b=>b.Address+b.Data.Length);
        var data=new byte[high-low];
        foreach(var (a,d) in blocks)d.CopyTo(data,a-low);
        return (low,data);
    }
}
