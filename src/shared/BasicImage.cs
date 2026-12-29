// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
namespace PokeCom;

// A BASIC program in text goes straight into RAM in the machine's own form, as if every
// line had been typed in PRO mode, with nothing typed.
//
// Found by typing lines on the ROMs (PC-G850V, PC-E220) and reading RAM back:
//   - The program runs up from the byte after the one 79E1h points at (011Ch after a
//     memory clear); 79E3h points at the FFh that ends it. The variables that are not
//     A-Z (arrays, two-letter names) run down from 7700h, their bottom at 79FCh.
//   - A line is its number (2 bytes, high first), the length of the rest, the rest, 0Dh.
//   - A keyword is FEh and its code, from the ROM's own table (a length, the name, the
//     code; a 00h between initials). Keywords are found anywhere outside strings, even
//     inside a name (PIX is PI and X), the longest first.
//   - One space after the line number goes, and one space before and one after a keyword,
//     but none at the start of a statement (": PRINT" keeps its space); the others are kept,
//     also those before a line number after GOTO and the like. (Checked against 38 lines typed
//     on the PC-G850V by the pc-g850-devtools tests.)
//   - After GOTO, GOSUB, THEN, ELSE and RESTORE a line number is 1Fh and two bytes (high
//     first), and after a comma that follows one (ON ... GOTO 10,20).
//   - ELSE and ' get a colon in front of them, unless one is there.
//   - Strings, the rest of a line after REM or ', and DATA up to a colon, are kept as typed.
// Checked byte for byte against the same lines typed on the keys (tests/probe_basic.cpp).
// テキストの BASIC を、本体の形（中間コード）で RAM に直接入れる（PRO モードで全部の行を打ったのと同じ）。
// PC-G850V・PC-E220 の ROM で行を打ち込み、RAM を読んで調べた：
//   - プログラムは 79E1h が指す番地の次から（メモリクリアのあとは 011Ch）。79E3h が終わりの FFh を指す。
//     A〜Z 以外の変数（配列・2文字の名前）は 7700h から下へ置かれ、その下端は 79FCh。
//   - 1行は、行番号（2バイト、上位が先）、残りの長さ、残り、0Dh。
//   - 命令は FEh と番号（ROM の中の表：長さ・名前・番号の並び、頭文字ごとに 00h で区切る）。文字列の外なら名前の中でも
//     置き換える（PIX は PI と X）。長いほうを先に。
//   - 行番号のあとの空白を 1 つ、命令の前と後の空白を 1 つずつ省く（文の頭、「:」のすぐあとの空白は省かない）。
//     ほかの空白は残す（GOTO などのあとの行番号の前も）。PC-G850V で打った 38 行と照らした（pc-g850-devtools のテスト）。
//   - GOTO・GOSUB・THEN・ELSE・RESTORE のあとの行番号は 1Fh と2バイト（上位が先）。そのあとのコンマのあとも。
//   - ELSE と ' の前には「:」を入れる（すでにあれば入れない）。
//   - 文字列、REM と ' のあとの残り、DATA のあとのコロンまでは、打ったまま。
// 同じ行をキーで打ち込んだ結果と、バイトごとに比べて確かめた（tests/probe_basic.cpp）。
/// <summary>テキストの BASIC のプログラムを本体の形にして、RAM に直接入れる。</summary>
internal sealed class BasicImage
{
    const int StartPointer=0x79e1,EndPointer=0x79e3,VariableBottom=0x79fc;
    /// <summary>プログラムの終わりと変数の間に残しておく大きさ（ROM が使う作業の分）。</summary>
    const int Margin=0x100;
    /// <summary>命令の名前と番号（長いものが先）。</summary>
    readonly (string Word,byte Code)[] words;
    static readonly string[] LineWords=["GOTO","GOSUB","THEN","ELSE","RESTORE"];
    /// <summary>ROM の中に命令の表が見つかったか。</summary>
    internal bool Found=>words.Length>0;
    /// <summary>ROM から命令の表を読む。</summary>
    internal BasicImage(byte[] rom) {
        var list=new List<(string,byte)>();
        int at=rom.AsSpan().IndexOf("\u0003ABS"u8);
        if(at>=0) {
            for(int i=at;i<rom.Length;) {
                int n=rom[i];
                if(n==0){i++;continue;}
                if(n>12 || i+n+1>=rom.Length)break;
                var name=rom.AsSpan(i+1,n);
                bool word=true;foreach(byte c in name)if(!(c is >=(byte)'A' and <=(byte)'Z' || c is (byte)'$' or (byte)'#'))word=false;
                if(!word)break;
                byte code=rom[i+1+n];
                if(code!=0)list.Add((Encoding.ASCII.GetString(name),code));
                i+=n+2;
            }
        }
        words=list.DistinctBy(w=>w.Item1).OrderByDescending(w=>w.Item1.Length).ToArray();
    }
    /// <summary>1文字を本体の文字コードにする（TextSource.MachineByte。BASIC の行に TAB は入れない。ないものは null）。</summary>
    static byte? Code(char c)=>c=='\t'?null:TextSource.MachineByte(c);
    /// <summary>行の中身（行番号のあと）を本体の形にする。</summary>
    /// <exception cref="InvalidDataException">本体にない文字がある</exception>
    internal byte[] Tokens(string text,int number) {
        var o=new List<byte>();
        void Put(char c){if(Code(c) is byte b)o.Add(b);else throw new InvalidDataException(L.T($"行 {number}: 本体にない文字「{c}」があります。",$"Line {number}: the character '{c}' is not on the machine."));}
        // How many of the bytes at the end are plain characters: one space among them right before a
        // keyword goes, but none at the start of a statement.
        // 末尾のうち、ふつうの文字のバイトの数（命令のすぐ前の空白を 1 つ省く。文の頭のものは省かない）。
        int plain=0;
        void Verbatim(string rest){foreach(char c in rest)Put(c);}
        void DropSpace() {
            int run=0;while(run<plain && o[o.Count-1-run]==(byte)' ')run++;
            // The byte before the spaces is a typed colon only when it is a plain character (a line
            // number's low byte after GOTO can be 3Ah too).
            // 空白の前が打った「:」なのは、それがふつうの文字のときだけ（GOTO のあとの行番号の下の桁も 3Ah になりうる）。
            if(run==0 || o.Count==run || (run<plain && o[o.Count-1-run]==(byte)':'))return;
            o.RemoveAt(o.Count-1);plain--;
        }
        int i=text.Length>0 && text[0]==' '?1:0;
        bool lineNumbers=false;
        // A label (*NAME) is kept as typed, keywords in it and all (*TOTAL is not * TO TAL): at the head of the
        // line, and after GOTO, GOSUB, THEN, ELSE, RESTORE (and the commas of ON ...). Its name is the letters and
        // digits after the *. Elsewhere * is a sign and the ROM makes keywords of what follows (A=1:*PRINTER).
        // ラベル（*名前）は打ったまま残す（*TOTAL を * TO TAL にしない）。行の頭と、GOTO・GOSUB・THEN・ELSE・RESTORE のあと
        // （ON … の「,」のあとも）。名前は * のあとの英字と数字。ほかの場所の * は記号で、ROM はあとを命令にする（A=1:*PRINTER）。
        void Label(){Put('*');i++;while(i<text.Length && char.IsAsciiLetterOrDigit(text[i])){Put(char.ToUpperInvariant(text[i]));i++;}plain=0;}
        while(i<text.Length) {
            char c=text[i];
            if(c=='*' && o.All(b=>b==(byte)' ')){Label();continue;}
            if(c=='"') {
                int end=text.IndexOf('"',i+1);end=end<0?text.Length:end+1;
                Verbatim(text[i..end]);i=end;lineNumbers=false;plain=0;continue;
            }
            // The ROM puts a colon before ' and ELSE even after one (A=1:'X keeps 3A 3A), and List takes
            // one away again; checking the last byte took a line number's low byte (GOSUB 58) for a colon.
            // ROM は ' と ELSE の前に、「:」があっても「:」を入れる（A=1:'X は 3A 3A）。List は 1 つ外す。
            // 最後のバイトで調べると、行番号の下の桁（GOSUB 58 の 3Ah）を「:」と取り違えた。
            if(c=='\'') {
                o.Add((byte)':');
                Verbatim(text[i..]);break;
            }
            if(lineNumbers) {
                if(char.IsAsciiDigit(c)) {
                    int j=i;while(j<text.Length && char.IsAsciiDigit(text[j]))j++;
                    if(int.TryParse(text[i..j],out int line) && line<=0xffff){o.Add(0x1f);o.Add((byte)(line>>8));o.Add((byte)line);i=j;plain=0;continue;}
                }
                else if(c==','){o.Add((byte)',');i++;plain=0;continue;}
                else if(c=='*'){Label();continue;}
                else if(c==' '){o.Add((byte)' ');i++;plain++;continue;}
                else lineNumbers=false;
            }
            if(char.IsAsciiLetter(c)) {
                var found=words.FirstOrDefault(w=>string.Compare(text,i,w.Word,0,w.Word.Length,StringComparison.OrdinalIgnoreCase)==0);
                if(found.Word is not null) {
                    DropSpace();
                    if(found.Word=="ELSE")o.Add((byte)':');
                    o.Add(0xfe);o.Add(found.Code);i+=found.Word.Length;plain=0;
                    if(i<text.Length && text[i]==' ')i++;
                    if(found.Word=="REM"){Verbatim(text[i..]);break;}
                    if(found.Word=="DATA") {
                        // DATA runs to a colon outside a string.
                        // DATA は文字列の外のコロンまで。
                        int j=i;bool quoted=false;
                        while(j<text.Length && (quoted || text[j]!=':')){if(text[j]=='"')quoted=!quoted;j++;}
                        Verbatim(text[i..j]);i=j;continue;
                    }
                    lineNumbers=LineWords.Contains(found.Word);
                    continue;
                }
                Put(char.ToUpperInvariant(c));i++;plain++;continue;
            }
            Put(c);i++;plain++;
        }
        return o.ToArray();
    }
    /// <summary>プログラムのテキストを、本体の形の行の並び（終わりの FFh を含む）にする。</summary>
    /// <returns>本体の形と、行の数</returns>
    /// <exception cref="InvalidDataException">行番号のない行、長すぎる行、本体にない文字</exception>
    internal (byte[] Image,int Lines) Build(string text) {
        var lines=new SortedDictionary<int,byte[]>();
        // CR LF, LF or CR alone (the machine's SIO can end lines with CR only; a terminal saves them so).
        // 行の終わりは CR LF、LF、CR だけのどれでもよい（本体の SIO は CR だけにでき、端末ソフトはそのまま保存する）。
        foreach(var raw in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')) {
            string line=raw.TrimEnd(' ','\t');
            if(line.Trim().Length==0)continue;
            int i=0;while(i<line.Length && line[i]==' ')i++;
            int j=i;while(j<line.Length && char.IsAsciiDigit(line[j]))j++;
            if(j==i || !int.TryParse(line[i..j],out int number) || number<1 || number>65279)
                throw new InvalidDataException(L.T($"行番号のない行があります: {line}",$"A line has no line number: {line}"));
            // A line number alone deletes that line, as typing it does (an empty line would stop RUN with ERROR 10).
            // 行番号だけの行は、本体で打ったときと同じくその行を消す（中身のない行は、RUN で ERROR 10 になる）。
            if(line[j..].Trim().Length==0){lines.Remove(number);continue;}
            var body=Tokens(line[j..],number);
            if(body.Length+1>255)throw new InvalidDataException(L.T($"行 {number} が長すぎます。",$"Line {number} is too long."));
            lines[number]=body;
        }
        var image=new List<byte>();
        foreach(var (number,body) in lines){image.Add((byte)(number>>8));image.Add((byte)number);image.Add((byte)(body.Length+1));image.AddRange(body);image.Add(0x0d);}
        image.Add(0xff);
        return (image.ToArray(),lines.Count);
    }
    /// <summary>プログラムを RAM に入れる（今のプログラムと置き換える。変数はそのまま）。</summary>
    /// <returns>知らせるメッセージ</returns>
    /// <exception cref="InvalidDataException">形が違う、空きが足りない</exception>
    // 7F35h holds the program's state, at the same place on every ROM family (found by dumping RAM on the
    // G850, G850V, E200, G802, G813 and G815 ROMs): 00h at the prompt, 11h stopped by STOP or BREAK
    // (CONT goes on), 12h waiting in INPUT. Editing a line on the machine sets it to 00h, so CONT then
    // gives ERROR 13; a load does the same, or CONT and the FOR loops would carry on in the new text.
    // 7F35h はプログラムの状態（どの系統の ROM でも同じ所。G850・G850V・E200・G802・G813・G815 の RAM を見て確かめた）。
    // 入力待ちで 00h、STOP や BREAK で止まると 11h（CONT で続く）、INPUT で待っていると 12h。
    // 本体で行を書き換えると 00h になり、CONT は ERROR 13 になる。読み込みも同じにする（しないと CONT や FOR が新しいプログラムの中で続いてしまう）。
    const int ProgramState=0x7f35;
    /// <summary>プログラムが INPUT などで入力を待っているか（止まってはいない）。このときの入力は、プログラムへの答えになる。</summary>
    internal static bool WaitingInProgram(Core core){byte s=core.Dump(ProgramState,1)[0];return (s&0x10)!=0 && (s&0x01)==0;}
    internal string Load(Core core,string text) {
        if(!Found)throw new InvalidDataException(L.T("この ROM の BASIC の命令の表が見つかりません。","The BASIC keyword table of this ROM was not found."));
        var (image,count)=Build(text);
        return Place(core,image,count);
    }
    /// <summary>本体の形の行の並び（終わりの FFh を含む）を、今のプログラムと置き換えて RAM に入れる（変数はそのまま）。</summary>
    /// <returns>知らせるメッセージ</returns>
    /// <exception cref="InvalidDataException">プログラムの領域が見つからない、空きが足りない</exception>
    internal static string Place(Core core,byte[] image,int count) {
        if(WaitingInProgram(core))throw new InvalidOperationException(L.T("プログラムが INPUT などで入力を待っています。BREAK（Esc）で止めてから読み込んでください。","A program is waiting for input (INPUT or the like). Stop it with BREAK (Esc) first."));
        var pointers=core.Dump(StartPointer,4);var bottom=core.Dump(VariableBottom,2);
        int start=(pointers[0]|pointers[1]<<8)+1,end=start+image.Length-1,limit=bottom[0]|bottom[1]<<8;
        if(start<0x100 || start>=0x8000 || limit<=start || limit>0x8000)throw new InvalidDataException(L.T("BASIC のプログラム領域が見つかりません（メモリが初期化されていない可能性があります）。","The BASIC program area was not found (the memory may not be set up yet)."));
        if(end+Margin>=limit)throw new InvalidDataException(L.T($"空きが足りません（{image.Length} バイト必要、空き {limit-Margin-start} バイト）。",$"Not enough free memory ({image.Length} bytes needed, {limit-Margin-start} free)."));
        core.Write(start,image);
        core.Write(EndPointer,[(byte)end,(byte)(end>>8)]);
        core.Write(ProgramState,[0]);
        return L.T($"{count} 行（{image.Length} バイト）を BASIC のプログラムとして読み込みました（{start:X4}〜{end:X4}）。",$"Loaded {count} lines ({image.Length} bytes) as the BASIC program ({start:X4}-{end:X4}).");
    }
    // Back to text, the other way from Build: a keyword gets a space where it would run into a
    // name or a number, or next to a space kept in RAM (Build drops one space on each side of a
    // keyword, so that one comes back as it was), a line number after GOTO and the like is written out, and the colon put in front
    // of ELSE and ' is left out again. Codes with no character in the PC's text (the graphic
    // ones) come out as '?'.
    // Build の逆向きでテキストに戻す：命令が名前や数とつながる所と、RAM に残った空白の隣に空白を 1 つ入れる（Build は命令の両側の空白を 1 つずつ省くので、読み直すと同じになる）。
    // GOTO などのあとの行番号は数字に戻し、ELSE と ' の前に入れた「:」は外す。PC のテキストにない文字（グラフィックの文字など）は「?」にする。
    /// <summary>今の BASIC のプログラムをテキストにする。</summary>
    /// <returns>テキスト（行の終わりは CR LF）、行の数、「?」にした文字の数</returns>
    /// <exception cref="InvalidDataException">命令の表がない、プログラムの領域が読めない</exception>
    internal (string Text,int Lines,int Unknown) List(Core core) {
        if(!Found)throw new InvalidDataException(L.T("この ROM の BASIC の命令の表が見つかりません。","The BASIC keyword table of this ROM was not found."));
        var (start,end,_)=Area(core);
        if(start<0x100 || end<start || end>=0x8000)throw new InvalidDataException(L.T("BASIC のプログラム領域が見つかりません（メモリが初期化されていない可能性があります）。","The BASIC program area was not found (the memory may not be set up yet)."));
        var bytes=core.Dump(start,end-start+1);
        var names=new Dictionary<byte,string>();foreach(var (word,code) in words)names.TryAdd(code,word);
        var text=new StringBuilder();int lines=0,unknown=0;
        for(int i=0;i+2<bytes.Length && bytes[i]!=0xff;i+=3+bytes[i+2]) {
            int last=Math.Min(bytes.Length,i+3+bytes[i+2]);
            if(last>i+3 && bytes[last-1]==0x0d)last--;
            var line=new StringBuilder();
            line.Append(bytes[i]<<8|bytes[i+1]).Append(' ');
            int head=line.Length;
            // Inside a string, and after REM or ', the bytes are characters as typed.
            // 文字列の中と、REM や ' のあとは、打ったままの文字。
            bool quoted=false,rest=false;
            for(int k=i+3;k<last;k++) {
                byte b=bytes[k];
                if(!quoted && !rest) {
                    if(b==0x1f && k+2<last){line.Append(bytes[k+1]<<8|bytes[k+2]);k+=2;continue;}
                    if(b==0xfe && k+1<last) {
                        string name=names.TryGetValue(bytes[k+1],out var n)?n:$"?{bytes[k+1]:X2}";
                        if(name=="ELSE" && line.Length>head && line[^1]==':')line.Length--;
                        // A space only where the keyword would run into a name or a number (X=SIN(PI/4), PRINT A).
                        // 空白は、命令が名前や数とつながってしまう所だけに入れる（X=SIN(PI/4)、PRINT A）。
                        // Build drops one space before a keyword (not at the start of a statement) and one
                        // after it, so one is added wherever a space is there or the words would join.
                        // Build は命令の前（文の頭を除く）と後の空白を 1 つずつ省くので、空白があるか語がつながる所に 1 つ足す。
                        int word=line.Length;while(word>head && line[word-1]==' ')word--;
                        if(word>head && line[word-1]!=':' && (Joins(line[^1]) || line[^1]==' '))line.Append(' ');
                        line.Append(name);k++;
                        rest=name=="REM";
                        // Not before another keyword (FEh, which Joins counts as a kana): that one puts its own space in front.
                        // 次が命令（FEh。Joins はかなとして数える）なら付けない（次の命令が前に付ける）。
                        if(k+1<last && (bytes[k+1]!=0xfe && (bytes[k+1] is 0x1f or 0x20 || Joins((char)bytes[k+1])) || rest))line.Append(' ');
                        continue;
                    }
                    if(b==(byte)':' && k+1<last && bytes[k+1]==(byte)'\'')continue;
                    if(b==(byte)'\'')rest=true;
                }
                if(b==(byte)'"' && !rest)quoted=!quoted;
                if(TextSource.MachineChar(b) is char ch)line.Append(ch);else {line.Append('?');unknown++;}
            }
            text.Append(line.ToString().TrimEnd(' ')).Append("\r\n");lines++;
        }
        return (text.ToString(),lines,unknown);
    }
    /// <summary>命令のすぐ隣にあると、命令とつながって読める文字か（名前・数・文字列・閉じ括弧）。</summary>
    static bool Joins(char c)=>char.IsAsciiLetterOrDigit(c) || c is '"' or ')' or '$' or '.' or '#' or '&' || c>=0x80;
    // The number after CALL is kept as typed (CALL &H100 is FEh, the code of CALL, "&H100"),
    // so the program in RAM tells where its machine code is entered.
    // CALL のあとの数は打ったまま残る（CALL &H100 は FEh・CALL の番号・"&H100"）ので、RAM のプログラムから機械語の入口が分かる。
    /// <summary>今の BASIC のプログラムにある「CALL &amp;H…」の番地（出てくる順、重なりなし）。</summary>
    internal int[] CallTargets(Core core) {
        var call=words.FirstOrDefault(w=>w.Word=="CALL");
        var (start,end,_)=Area(core);
        if(call.Word is null || start<0x100 || end<start || end>=0x8000)return [];
        var bytes=core.Dump(start,end-start+1);
        var found=new List<int>();
        for(int i=0;i+2<bytes.Length && bytes[i]!=0xff;i+=3+bytes[i+2]) {
            int last=Math.Min(bytes.Length,i+3+bytes[i+2]);
            for(int k=i+3;k+1<last;k++) {
                // A line number after GOTO and the like is 1Fh and two bytes, which may be anything.
                if(bytes[k]==0x1f){k+=2;continue;}
                if(bytes[k]!=0xfe)continue;
                if(bytes[k+1]!=call.Code){k++;continue;}
                int j=k+2;while(j<last && bytes[j]==(byte)' ')j++;
                if(j+2<last && bytes[j]==(byte)'&' && (bytes[j+1]|0x20)==(byte)'h') {
                    int value=0,digits=0;
                    for(j+=2;j<last && Uri.IsHexDigit((char)bytes[j]) && digits<4;j++,digits++)value=value*16+Convert.ToInt32(((char)bytes[j]).ToString(),16);
                    if(digits>0 && !found.Contains(value))found.Add(value);
                }
                k++;
            }
        }
        return found.ToArray();
    }
    /// <summary>BASIC のプログラムの範囲（先頭と、終わりの FFh の番地）と、変数の下端。</summary>
    internal static (int Start,int End,int VariableBottom) Area(Core core) {
        var p=core.Dump(StartPointer,4);var v=core.Dump(VariableBottom,2);
        return ((p[0]|p[1]<<8)+1,p[2]|p[3]<<8,v[0]|v[1]<<8);
    }
}
