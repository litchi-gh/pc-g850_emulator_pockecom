// SPDX-License-Identifier: GPL-2.0-or-later
// Made after pc-g850_tools VSCodeExtensions/pc-g850-devtools/src/c/builtin.ts and src/emu/textArea.ts (MIT,
// 2026-12-03): the same TEXT lines, the same numbering and the same moving of the RAM as the ROM does it.
using System.Text;
using System.Text.RegularExpressions;
namespace PokeCom;

// A source for the machine's own assembler or C, put straight into the TEXT area (and the files it #includes on
// the RAM disk), as TEXT's Sio Load would leave them (pc-g850_tools docs/tools/32_BUILTIN_C.md, docs/analysis/
// 20_FILES.md, tried on the PC-G850V ROM):
// - TEXT and a file are lines of: the number (2 bytes, high first), the length of the rest with 0Dh, the text, 0Dh.
// - A source whose every line starts with a number, rising, keeps its numbers; the others are numbered as SIO
//   numbers them, [78E3h], 2 x [78E3h] ... (10 unless changed). Empty lines are left out, a TAB is kept, a line
//   holds 254 characters.
// - #include "name" reads a program file (FBh) of the RAM disk named so (8 + 3 characters).
// - Room is made as MEMINS and MEMDEL make it: everything up to the end of BASIC moves, and the pointers with it.
// 本体のアセンブラや C のソースを、TEXT（と #include するファイルを RAM ディスク）へ直接入れる。TEXT の Sio の Load と同じ形にする
// （行番号 2 バイト、長さ、本文、0Dh。行番号のない行は [78E3h] ずつ番号を付ける。空の行は入れない。1 行 254 文字まで）。
// 場所は MEMINS・MEMDEL と同じく、BASIC の終わりまでをずらし、ポインタも直す。
/// <summary>本体のアセンブラ・C のソースを TEXT と RAM ディスクに入れる。</summary>
internal static class TextSource
{
    /// <summary>TEXT・RAM ディスク・BASIC の場所を指すポインタ（解析資料 20 章 §20.1）。</summary>
    const int FileTop=0x7ffe,DataTop=0x77b9,TextTop=0x7973,TextEnd=0x7975,BasicStart=0x79e1,BasicEnd=0x79e3,VariableBottom=0x79fc,Step=0x78e3;
    static readonly int[] Moved=[FileTop,DataTop,TextTop,TextEnd,BasicStart,BasicEnd];
    // Only the PC-G850 family has the RAM disk and the data-file pointer at 77B9h: on the E200, G802, G813 and
    // G815 TEXT starts right at the user area's end, and 77B9h holds something else.
    // RAM ディスクと 77B9h のポインタは PC-G850 系だけ。ほかの機種では TEXT がユーザー領域の終わりのすぐ上から始まり、77B9h は別のもの。
    static int[] MovedOf(Core core)=>core.Family==PocketLayout.Family.G850?Moved:[FileTop,TextTop,TextEnd,BasicStart,BasicEnd];
    const byte ProgramFile=0xfb;
    const int Header=34,MaxLineNumber=65279,MaxLineLength=254;

    /// <summary>ソースの 1 行：元の行（0 から）、書いてあった行番号、本体の文字のバイト、#include の名前。</summary>
    internal sealed record Line(int Index,int? Number,byte[] Bytes,string? Include);
    /// <summary>ソースのファイル：パス、RAM ディスクの名前（TEXT に入れるものは null）、行、行番号が書いてあるか。</summary>
    internal sealed record Source(string Path,byte[]? Name,List<Line> Lines,bool Numbered){internal bool Guessed {get;init;}}

    // The one table between the PC's characters and the machine's codes (BasicImage, SioText use it too).
    // PC の文字と本体の文字コードの対応はここだけ（BasicImage・SioText も使う）。
    /// <summary>1 文字を本体の文字コードにする（ないものは null）：ASCII、¥、‾、半角カナ、TAB。</summary>
    internal static byte? MachineByte(char c)=>c switch{'\t'=>0x09,'‾'=>0x7e,'¥'=>0x5c,>=' ' and <='~'=>(byte)c,>='｡' and <='ﾟ'=>(byte)(0xa1+c-'｡'),_=>null};
    // 1Ah may end the file (the machine's SIO save puts it last); the callers cut the text there.
    // 1Ah はファイルの終わり（本体の SIO の Save が最後に付ける）。読む側がそこで切る。
    /// <summary>本体の文字コードを PC の文字にする（ASCII と半角カナ。ほかは null）。</summary>
    internal static char? MachineChar(byte b)=>b switch{>=0x20 and <=0x7e=>(char)b,>=0xa1 and <=0xdf=>(char)('｡'+b-0xa1),_=>null};
    static bool OnMachine(string text)=>text.All(c=>c is '\r' or '\n' or '\x1a' || MachineByte(c) is not null);
    // The same bytes may be both: Shift_JIS "ﾃｷ" is UTF-8 "÷", and UTF-8 "é" is Shift_JIS "ﾃｩ". Then the reading that
    // gives the machine's characters is taken, and the caller tells it (GuessNote), as it may be the wrong one.
    // 同じバイトが両方に読めることがある（Shift_JIS の「ﾃｷ」は UTF-8 の「÷」、UTF-8 の「é」は Shift_JIS の「ﾃｩ」）。
    // そのときは本体の文字になるほうを取り、違うかもしれないので呼ぶ側が知らせる（GuessNote）。
    /// <summary>ファイルを読む：UTF-8 で本体の文字だけならそれ、だめなら Shift_JIS（半角カナのあるソースが多い）。</summary>
    /// <param name="guessed">UTF-8 としても読めた（本体にない文字になる）のに、Shift_JIS として読んだか</param>
    internal static string Decode(byte[] bytes,out bool guessed) {
        guessed=false;
        string? utf8=null;
        try {utf8=new UTF8Encoding(false,true).GetString(bytes).TrimStart('﻿');} catch(DecoderFallbackException) {}
        if(utf8 is not null && OnMachine(utf8))return utf8;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string sjis=Encoding.GetEncoding(932).GetString(bytes);
        if(utf8 is null)return sjis;
        if(!OnMachine(sjis))return utf8;
        guessed=true;return sjis;
    }
    /// <summary>Decode が UTF-8 としても読めるファイルを Shift_JIS として読んだことの知らせ。</summary>
    internal static string GuessNote(string path)=>L.T($"{Path.GetFileName(path)} は UTF-8 としても読めますが、本体の文字になる Shift_JIS として読みました（UTF-8 で書いたのなら、本体にない文字があります）。",
        $"{Path.GetFileName(path)} also reads as UTF-8, but was read as Shift_JIS, which gives the machine's characters (if it was written in UTF-8, it has characters not on the machine).");

    // A line number at the start: digits, then anything but a digit ("10 ORG 100H", "20START: LD A,1", "10main()").
    // 行の頭の行番号：数字のあとに数字でないもの。
    static readonly Regex Number=new(@"^(\d{1,5})(?=\D|$)");
    /// <summary>ソースを本体の文字の行にする。</summary>
    /// <exception cref="InvalidDataException">本体にない文字、長すぎる行</exception>
    internal static Source Read(string path,byte[]? name=null) {
        if(new FileInfo(path).Length>64*1024)throw new InvalidDataException(L.T("64KB より大きいファイルは読み込めません。","A file over 64KB cannot be loaded."));
        string text=Decode(File.ReadAllBytes(path),out bool guessed);
        int eof=text.IndexOf('\x1a');if(eof>=0)text=text[..eof];
        var all=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
        var present=all.Select((t,i)=>(t,i)).Where(l=>l.t.Length>0).ToList();
        // Numbered only when every line is, rising.
        // どの行も行番号で始まり、増えていくときだけ、行番号つきとみなす。
        var numbers=new List<(int Number,int Width)>();
        foreach(var (t,_) in present) {
            var m=Number.Match(t);
            if(!m.Success || !int.TryParse(m.Groups[1].Value,out int n) || n<1 || n>MaxLineNumber || numbers.Count>0 && n<=numbers[^1].Number){numbers=null;break;}
            numbers.Add((n,m.Groups[1].Length));
        }
        var lines=new List<Line>();bool comment=false;
        for(int k=0;k<present.Count;k++) {
            var (t,index)=present[k];
            string body=numbers is null?t:t[numbers[k].Width..];
            var bytes=new List<byte>();
            foreach(char c in body) {
                if(MachineByte(c) is byte b){bytes.Add(b);continue;}
                throw new InvalidDataException(L.T($"{Path.GetFileName(path)} の {index+1} 行目に、本体にない文字「{c}」があります。",$"Line {index+1} of {Path.GetFileName(path)} has \"{c}\", which is not a character of the machine."));
            }
            if(bytes.Count>MaxLineLength)throw new InvalidDataException(L.T($"{Path.GetFileName(path)} の {index+1} 行目が長すぎます（{bytes.Count} 文字。1 行 {MaxLineLength} 文字まで）。",$"Line {index+1} of {Path.GetFileName(path)} is too long ({bytes.Count} characters; {MaxLineLength} at most)."));
            var (plain,open)=StripComment(body,comment);comment=open;
            var inc=Regex.Match(plain,@"^\s*#\s*include\s*""([^""]*)""");
            lines.Add(new(index,numbers?[k].Number,bytes.ToArray(),inc.Success?inc.Groups[1].Value:null));
        }
        return new(path,name,lines,numbers is not null){Guessed=guessed};
    }
    /// <summary>1 行のコメントを空白にしたものと、行の終わりでコメントが開いたままか。</summary>
    static (string Text,bool Open) StripComment(string line,bool open) {
        var o=new StringBuilder();int i=0;bool inComment=open;char quote='\0';
        while(i<line.Length) {
            if(inComment){int end=line.IndexOf("*/",i,StringComparison.Ordinal);if(end<0)return (o.ToString(),true);o.Append(' ',end+2-i);i=end+2;inComment=false;continue;}
            char c=line[i];
            if(quote!='\0'){o.Append(c);if(c=='\\' && i+1<line.Length){o.Append(line[i+1]);i+=2;continue;}if(c==quote)quote='\0';i++;continue;}
            if(c is '"' or '\''){quote=c;o.Append(c);i++;continue;}
            if(string.CompareOrdinal(line,i,"/*",0,2)==0){inComment=true;o.Append("  ");i+=2;continue;}
            o.Append(c);i++;
        }
        return (o.ToString(),inComment);
    }
    /// <summary>行を TEXT の形にする（行番号は書いてあったもの、なければ step ずつ）。</summary>
    static byte[] Image(Source s,int step) {
        var o=new List<byte>();
        for(int k=0;k<s.Lines.Count;k++) {
            var l=s.Lines[k];int n=s.Numbered?l.Number!.Value:(k+1)*step;
            if(n>MaxLineNumber)throw new InvalidDataException(L.T($"{Path.GetFileName(s.Path)} の行が多すぎます（行番号の増分 {step} で {MaxLineNumber} を超えます）。",$"{Path.GetFileName(s.Path)} has too many lines (numbered by {step} they pass {MaxLineNumber})."));
            o.Add((byte)(n>>8));o.Add((byte)n);o.Add((byte)(l.Bytes.Length+1));o.AddRange(l.Bytes);o.Add(0x0d);
        }
        return o.ToArray();
    }

    /// <summary>RAM ディスクの名前（8 文字と拡張子 3 文字、空白で埋める）。なれないときは null。</summary>
    internal static byte[]? RamDiskName(string name) {
        int dot=name.LastIndexOf('.');
        string stem=dot<0?name:name[..dot],ext=dot<0?"":name[(dot+1)..];
        if(stem.Length is <1 or >8 || ext.Length>3)return null;
        bool Ok(char c)=>char.IsAsciiLetterOrDigit(c) || "#$%&'()-@^_{}".Contains(c) || c is >='｡' and <='ﾟ';
        if(!stem.All(Ok) || !ext.All(Ok))return null;
        var o=Enumerable.Repeat((byte)0x20,11).ToArray();
        for(int i=0;i<stem.Length;i++)o[i]=MachineByte(stem[i])!.Value;
        for(int i=0;i<ext.Length;i++)o[8+i]=MachineByte(ext[i])!.Value;
        return o;
    }
    static string NameText(byte[] name) {
        string stem=Encoding.Latin1.GetString(name,0,8).TrimEnd(),ext=Encoding.Latin1.GetString(name,8,3).TrimEnd();
        return ext.Length>0?stem+"."+ext:stem;
    }

    /// <summary>
    /// 本体に入れるもの：TEXT に入れるファイルと、#include "…" で読むファイル（そのファイルの #include も。ソースの隣にあるもの）。
    /// 見つからない #include は、RAM ディスクにあるものとして進める（知らせる文に入れる）。
    /// </summary>
    internal static (Source Main,List<Source> Includes,List<string> Notes) Program(string path) {
        var main=Read(path);
        var includes=new List<Source>();var notes=new List<string>();
        if(main.Guessed)notes.Add(GuessNote(path));
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string folder=Path.GetDirectoryName(Path.GetFullPath(path))!;
        void Walk(Source s,int depth) {
            foreach(var l in s.Lines) {
                if(l.Include is not string inc || !seen.Add(inc))continue;
                var name=RamDiskName(inc)??throw new InvalidDataException(L.T($"本体のファイル名にできません: \"{inc}\"（8 文字と拡張子 3 文字まで、フォルダは書けない）。",$"Not a file name of the machine: \"{inc}\" (8 characters and 3 of extension at most, no folders)."));
                string? file=Directory.Exists(folder)?Directory.EnumerateFiles(folder).FirstOrDefault(f=>Path.GetFileName(f).Equals(inc,StringComparison.OrdinalIgnoreCase)):null;
                if(file is null){notes.Add(L.T($"#include \"{inc}\" のファイルが隣にないので、本体の RAM ディスクにあるものを使います。",$"#include \"{inc}\" is not beside it: the one on the machine's RAM disk is used."));continue;}
                if(depth>16)throw new InvalidDataException(L.T("#include の入れ子が深すぎます。","#include is nested too deep."));
                var inner=Read(file,name);includes.Add(inner);if(inner.Guessed)notes.Add(GuessNote(file));Walk(inner,depth+1);
            }
        }
        Walk(main,0);
        return (main,includes,notes);
    }

    // ---- RAM ----
    static int Word(Core core,int at){var b=core.Dump(at,2);return b[0]|b[1]<<8;}
    sealed record Layout(int FileTop,int DataTop,int TextTop,int TextEnd,int BasicStart,int BasicEnd,int Variables) {
        internal bool Sane=>FileTop>=0x100 && FileTop<=DataTop && DataTop<=TextTop && TextTop<TextEnd && TextEnd<BasicStart && BasicStart<BasicEnd && BasicEnd<Variables && Variables<=0x7800;
        internal int Free=>Variables-BasicEnd-1;
    }
    static Layout Read(Core core)=>new(Word(core,FileTop),core.Family==PocketLayout.Family.G850?Word(core,DataTop):Word(core,TextTop),Word(core,TextTop),Word(core,TextEnd),Word(core,BasicStart),Word(core,BasicEnd),Word(core,VariableBottom));
    /// <summary>RAM ディスクのプログラムファイル（番地、名前、長さ）。</summary>
    static List<(int Address,byte[] Name,int Length)> Files(Core core) {
        var r=Read(core);var files=new List<(int,byte[],int)>();
        if(core.Family!=PocketLayout.Family.G850)return files;
        int at=r.FileTop+Word(core,r.FileTop+0x12);
        while(at<r.DataTop && files.Count<255) {
            var head=core.Dump(at,0x13);int length=head[0x11]|head[0x12]<<8;
            if(head[0]!=ProgramFile || length<Header)break;
            files.Add((at,head[1..12],length));at+=length;
        }
        return files;
    }
    // MEMINS and MEMDEL: room of delta bytes at at (a negative delta takes them away), moving everything up to
    // the end of BASIC and the pointers at or after it.
    // MEMINS・MEMDEL と同じ：at に delta バイトの場所を作る（負なら取り除く）。BASIC の終わりまでとポインタをずらす。
    static void Shift(Core core,int at,int delta) {
        if(delta==0)return;
        var r=Read(core);
        int from=delta>0?at:at-delta;
        if(delta>0 && r.BasicEnd+delta>=r.Variables)throw new InvalidDataException(L.T($"空きが足りません（{delta} バイト必要、空き {r.Free} バイト）。",$"Not enough free memory ({delta} bytes needed, {r.Free} free)."));
        var moving=core.Dump(from,r.BasicEnd-from+1);
        core.Write(from+delta,moving);
        foreach(int p in MovedOf(core)) {
            int v=Word(core,p);
            int now=delta>0?(v>=at?v+delta:v):(v>=from?v+delta:v>=at?at:v);
            if(now!=v)core.Write(p,[(byte)now,(byte)(now>>8)]);
        }
    }
    static void PutFile(Core core,byte[] name,byte[] lines) {
        int length=Header+lines.Length;
        var old=Files(core).FirstOrDefault(f=>f.Name.AsSpan().SequenceEqual(name));
        int address;
        if(old.Name is not null){address=old.Address;Shift(core,address+Math.Min(old.Length,length),length-old.Length);}
        else{address=Read(core).DataTop;Shift(core,address,length);}
        var head=new byte[Header];head[0]=ProgramFile;name.CopyTo(head,1);head[0x11]=(byte)length;head[0x12]=(byte)(length>>8);
        core.Write(address,head);
        if(lines.Length>0)core.Write(address+Header,lines);
    }
    static void PutText(Core core,byte[] lines) {
        var r=Read(core);int start=r.TextTop+1,old=r.TextEnd-start;
        Shift(core,start+Math.Min(old,lines.Length),lines.Length-old);
        if(lines.Length>0)core.Write(start,lines);
    }

    /// <summary>ソースを TEXT に、#include するファイルを RAM ディスクに入れる（TEXT の今の文と、同じ名前のファイルは置き換える）。</summary>
    /// <returns>知らせる文</returns>
    /// <exception cref="InvalidDataException">形が違う、空きが足りない、RAM が初期化されていない</exception>
    internal static string Load(Core core,string path) {
        var (main,includes,notes)=Program(path);
        if(includes.Count>0 && core.Family!=PocketLayout.Family.G850)throw new InvalidDataException(L.T($"この機種には RAM ディスクがないので、#include のファイル（{string.Join("、",includes.Select(s=>Path.GetFileName(s.Path)))}）は入れられません。",
            $"This model has no RAM disk: the #include files ({string.Join(", ",includes.Select(s=>Path.GetFileName(s.Path)))}) cannot be put on it."));
        var r=Read(core);
        if(!r.Sane)throw new InvalidDataException(L.T("RAM の中の TEXT や RAM ディスクの場所が分かりません（RAM が初期化されていないようです）。","The TEXT area and the RAM disk were not found (RAM does not seem to be set up)."));
        int step=Word(core,Step);if(step==0)step=10;
        var text=Image(main,step);
        var images=includes.Select(s=>(s,Bytes:Image(s,step))).ToList();
        var there=Files(core);
        // Each write is checked against the room free at that time, so the ones that shrink go first: then no
        // write fails while the total fits (a smaller TEXT makes the room for a new #include file, or the other way).
        // 書くたびにその時の空きで確かめるので、小さくなるものから書く（合計が入れば途中で足りなくならない）。
        var puts=images.Select(x=>(Delta:Header+x.Bytes.Length-there.FirstOrDefault(f=>f.Name.AsSpan().SequenceEqual(x.s.Name)).Length,Put:(Action)(()=>PutFile(core,x.s.Name!,x.Bytes))))
            .Append((Delta:text.Length-(r.TextEnd-r.TextTop-1),Put:()=>PutText(core,text))).OrderBy(p=>p.Delta).ToList();
        int need=puts.Sum(p=>p.Delta);
        if(need>r.Free)throw new InvalidDataException(L.T($"空きが足りません（{need} バイト必要、空き {r.Free} バイト）。ほかのファイルを消すか、機械語の領域（モニタの USER）を小さくしてください。",
            $"Not enough free memory ({need} bytes needed, {r.Free} free). Delete other files, or make the machine-code area (the monitor's USER) smaller."));
        foreach(var p in puts)p.Put();
        int first=main.Numbered?main.Lines.FirstOrDefault()?.Number??0:step,last=main.Numbered?main.Lines.LastOrDefault()?.Number??0:main.Lines.Count*step;
        string done=L.T($"{Path.GetFileName(path)} を TEXT に入れました（{main.Lines.Count} 行、行番号 {first}〜{last}{(main.Numbered?"、ソースのまま":$"、{step} ずつ")}）。",
            $"Put {Path.GetFileName(path)} into TEXT ({main.Lines.Count} lines, numbered {first}-{last}{(main.Numbered?" as in the source":$" by {step}")}).");
        if(includes.Count>0)done+=L.T($" RAM ディスクに {string.Join("、",includes.Select(s=>NameText(s.Name!)))} を置きました。",$" Put {string.Join(", ",includes.Select(s=>NameText(s.Name!)))} on the RAM disk.");
        foreach(var n in notes)done+=" "+n;
        return done;
    }
}
