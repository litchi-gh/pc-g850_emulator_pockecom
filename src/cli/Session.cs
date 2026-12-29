// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/cli/Session.cs (2026-12-01, commit d6cb152) and made over for the
// PC-G850 series: no CE-140F or RAM card; programs go straight into RAM (BasicImage); the
// machine-code area is the monitor's USER.
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
namespace PokeCom;

/// <summary>本体の構成。</summary>
/// <param name="Rom">ROM のファイル</param>
/// <param name="Printer">CE-126P をつなぐか</param>
/// <param name="AutoPowerOff">自動電源 OFF を働かせるか</param>
internal sealed record Setup(string Rom,bool Printer=true,bool AutoPowerOff=false);

// A machine with no window, run as fast as the PC goes: what the command line and the MCP
// server work on. It is a machine of its own: the RAM files and settings of the emulator with
// a window are never touched.
/// <summary>画面のない本体1台。普段のエミュレータの RAM・設定には触れず、PC の速さいっぱいで動かす。</summary>
internal sealed class Session : IDisposable
{
    // Keys are held for as many cycles as the emulator with a window holds them: the ROM looks at
    // the keys by instructions, so a 4 MHz machine needs the same cycles as an 8 MHz one.
    // キーは画面のあるエミュレータと同じサイクル数だけ押す（4 MHz の機種でも、時間でなくサイクルで同じにする）。
    const int KeyDownCycles=270000,KeyUpCycles=270000,ShiftCycles=180000,ModeSettleCycles=1800000;
    // After ENTER the ROM files the line (in PRO mode it makes room in the program); a key pressed
    // meanwhile is missed on the 4 MHz machines (the first figure of the next line, on the PC-G815).
    // ENTER のあとは、ROM が行をしまう間（PRO モードではプログラムの中に場所を空ける）待つ。4 MHz の機種では、その間のキーが抜ける。
    const int EnterSettleCycles=900000;
    const double SliceTime=1.0/64;
    double KeyDown=>KeyDownCycles/(double)Hz;
    double KeyUp=>KeyUpCycles/(double)Hz;
    double ShiftTime=>ShiftCycles/(double)Hz;
    internal Core Core {get;private set;}
    internal Setup Setup {get;private set;}
    /// <summary>エミュレータの1秒のサイクル数（G850 系は 8MHz、ほかは 4MHz）。</summary>
    internal int Hz=>Core.ClockHz;
    readonly short[] sound=new short[48000];
    /// <summary>録音中の音（録音していなければ null）。</summary>
    internal List<short>? Recording {get;set;}

    /// <summary>CE-126P の紙。</summary>
    internal PrinterPaper Paper {get;}=new();
    internal Session(Setup setup){Setup=setup;Core=new Core(setup.Rom){Paper=Paper,PrinterConnected=setup.Printer};}
    public void Dispose()=>Core.Dispose();
    /// <summary>構成を変える（電源は入れ直さない）。</summary>
    internal void Configure(Setup next) {if(next.Printer!=Setup.Printer)Core.PrinterConnected=next.Printer;if(next.AutoPowerOff)Core.AutoPowerOff=true;Setup=next;}
    /// <summary>CE-126P の紙の文字（印字の全部。最後の改行は除く）。</summary>
    internal string Printed()=>Paper.Text().Replace("\r\n","\n").TrimEnd('\n');

    /// <summary>CPU を動かし、音を取り出す（録音中ならためる）。SIO をつないでいれば、本体が送ったバイトもためる。</summary>
    void Step(int cycles) {
        Core.Run(cycles);
        int n;while((n=Native.g850_audio(Core.Handle,sound,sound.Length))>0)Recording?.AddRange(sound.AsSpan(0,n));
        if(sioConnected)SioOut.AddRange(Core.SioReceive());
    }
    bool sioConnected;
    /// <summary>本体が 11 ピンの SIO で送ったバイト（sio_received が取り出すまで）。</summary>
    internal List<byte> SioOut {get;}=new();
    /// <summary>11 ピンの SIO に PC をつなぐ（つないだあとは、本体が送ったバイトを SioOut にためる）。</summary>
    internal void ConnectSio(){if(!sioConnected){Core.SioConnected=true;sioConnected=true;}}
    int Cycles(double seconds)=>(int)(seconds*Hz);
    /// <summary>本体を seconds 秒（エミュレータの時間）動かす。</summary>
    internal void Run(double seconds) {
        int slice=Cycles(SliceTime);
        for(long left=(long)(seconds*Hz);left>0;left-=slice) {
            Step((int)Math.Min(left,slice));
            if(!Setup.AutoPowerOff && Core.Cycles-powerAt>=(ulong)Hz){powerAt=Core.Cycles;Core.AutoPowerOff=false;}
        }
    }
    /// <summary>自動電源 OFF を止めるビットを本体に入れた時刻（1 秒ごと。メモリの消去と状態の読み込みで戻るため）。</summary>
    ulong powerAt;
    const uint RunBit=1,ProBit=2,BusyBit=1u<<15;
    /// <summary>表示シンボル BUSY・RUN・PRO。</summary>
    internal (bool Busy,bool Run,bool Pro) Mode() {uint s=Core.Symbols;return ((s&BusyBit)!=0,(s&RunBit)!=0,(s&ProBit)!=0);}
    internal bool PowerOff=>Core.Off;
    static string[]? symbolNames;
    /// <summary>点いている表示シンボルの名前（DE・G・RAD は DEG・GRAD・RAD と読む）。</summary>
    internal List<string> Symbols() {
        var names=symbolNames??=Enumerable.Range(0,Native.g850_symbol_count()).Select(i=>Marshal.PtrToStringAnsi(Native.g850_symbol_name(i)) ?? "").ToArray();
        uint s=Core.Symbols;
        var on=new List<string>();
        for(int i=0;i<names.Length;i++)if((s>>i&1)!=0 && names[i] is not ("DE" or "G" or "RAD"))on.Add(names[i]);
        bool Lit(string name)=>Array.IndexOf(names,name) is int i && i>=0 && (s>>i&1)!=0;
        string? angle=(Lit("DE"),Lit("G"),Lit("RAD")) switch{(true,true,_)=>"DEG",(_,true,true)=>"GRAD",(_,_,true)=>"RAD",_=>null};
        if(angle is not null)on.Add(angle);
        return on;
    }
    internal string Screen()=>Core.ScreenText().Replace("\r\n","\n");
    /// <summary>液晶のドットの行数（G850 系は 48、ほかは 32）。</summary>
    internal int Rows=>Native.g850_lcd_height(Core.Handle);
    internal byte[] Picture(int scale=4){Core.Refresh();return Png.Lcd(Core.Pixels,LcdSize.W,Rows,scale);}

    // ---- keys ----
    static readonly Dictionary<string,int> codes=new(Keyboard.Codes,StringComparer.OrdinalIgnoreCase) {
        ["BRK"]=Keyboard.Codes["ON/BRK"],["BREAK"]=Keyboard.Codes["ON/BRK"],["ON"]=Keyboard.Codes["ON/BRK"],["RETURN"]=Keyboard.Codes["ENTER"]
    };
    static int Code(string name)=>codes.TryGetValue(name.Trim(),out int code)?code:throw new ArgumentException(L.T($"キー {name} はありません。使える名前: ",$"There is no key {name}. The names are: ")+string.Join(" ",Keyboard.Codes.Keys));
    // "+" itself is a key too.
    static int[] Codes(string names,Core? core=null) {
        // DEL is two keys on most models and one on the E220 (Keyboard.Delete).
        // DEL は多くの機種で 2 つのキー、E220 では 1 つ（Keyboard.Delete）。
        if(names.Trim().Equals("DEL",StringComparison.OrdinalIgnoreCase)) {
            var (key,with)=Keyboard.Delete(core?.PowerOnSqrt==true);
            return with<0?[key]:[with,key];
        }
        string[] parts=codes.ContainsKey(names)?[names]:names.Split('+',StringSplitOptions.RemoveEmptyEntries);
        return parts.Length==0?throw new ArgumentException(L.T("キーの名前がありません。","No key was named.")):parts.Select(Code).ToArray();
    }
    /// <summary>キーの名前が正しいかだけを確かめる。</summary>
    internal static void CheckKey(string names)=>Codes(names);
    /// <summary>キーを1つ押して離す（names を + でつなぐと、前のものを押したまま。例：SHIFT+Q）。</summary>
    internal void Key(string names,double hold=0) {
        var keys=Codes(names,Core);
        for(int i=0;i<keys.Length;i++){Core.Key(keys[i],true);Run(i==keys.Length-1?KeyDown:ShiftTime);}
        if(hold>0)Run(hold);
        foreach(int code in keys.Reverse()){Core.Key(code,false);Run(KeyUp);}
        // A mode key (BASIC, TEXT) takes the ROM a moment to change its screen.
        if(keys[^1]==Keyboard.Codes["BASIC"] || keys[^1]==Keyboard.Codes["TEXT"])Run(ModeSettleCycles/(double)Hz);
    }
    /// <summary>キーを押したままにする、または離す。</summary>
    internal void Hold(string names,bool down){foreach(int code in Codes(names,Core)){Core.Key(code,down);Run(KeyDown);}}
    /// <summary>文字をキー入力として打つ（改行は ENTER）。打てない文字があれば、何も打たずに例外。</summary>
    internal void Type(string text) {
        text=text.Replace("\r\n","\n").Replace("\t","    ");
        var bad=text.Where(c=>c!='\n' && !Typable(c)).Distinct().ToArray();
        if(bad.Length>0)throw new ArgumentException(L.T($"本体のキーにない文字です: {new string(bad)}",$"No key types: {new string(bad)}"));
        foreach(char c in text) {
            if(c=='\n'){Key("ENTER");Run(EnterSettleCycles/(double)Hz);continue;}
            if(c==' '){Key("SPACE");continue;}
            // The PC-E200 and E220 have = over L (SHIFT+L); the E220 has y^x where the PC-G850 has its square root.
            // PC-E200・E220 の = は L の上（SHIFT+L）。E220 の y^x は G850 の √ の位置のキー。
            if(c=='=' && Core.EqualsOnL){Key("SHIFT+L");continue;}
            if(c=='^' && Core.PowerOnSqrt){Key("SQRT");continue;}
            string name=char.ToUpperInvariant(c).ToString();
            if(Keyboard.Codes.ContainsKey(name))Key(name);
            else Key("SHIFT+"+Keyboard.Shifted[c]);
        }
    }
    static bool Typable(char c)=>c==' ' || Keyboard.Codes.ContainsKey(char.ToUpperInvariant(c).ToString()) || Keyboard.Shifted.ContainsKey(c);

    // ---- BASIC ----
    // A fresh machine asks "MEMORY CLEAR O.K.?", answered Y; then its BASIC key (where the
    // PC-E220 has it) brings the RUN prompt.
    /// <summary>電源を入れたばかりの本体を、BASIC の RUN の表示まで進める。</summary>
    internal void Boot() {
        Run(1.5);
        for(int i=0;i<3 && Screen().Contains("MEMORY CLEAR",StringComparison.Ordinal);i++){Key("Y");Run(1);}
        Prompt("RUN");
    }
    /// <summary>BASIC の RUN か PRO の入力待ちにする（電源が切れていれば入れ、動いているプログラムは止める）。</summary>
    internal void Prompt(string mode) {
        if(PowerOff){Key("ON/BRK");Run(1);}
        for(int i=0;i<3 && Mode().Busy;i++){Key("ON/BRK");Run(0.3);}
        // BREAK also leaves an INPUT (RUN is lit and BUSY is not while one waits), and CLS clears the line.
        // BREAK は INPUT も抜ける（INPUT で待つ間は RUN が点き、BUSY は消えている）。CLS で行を消す。
        for(int i=0;i<3 && BasicImage.WaitingInProgram(Core);i++){Key("ON/BRK");Run(0.2);}
        if(!Mode().Run && !Mode().Pro){Key("ON/BRK");Run(0.2);}
        Key("CLS");Run(0.1);
        for(int i=0;i<4;i++) {
            var m=Mode();
            if(mode=="PRO"?m.Pro:m.Run)return;
            Key(Core.BasicKey);Run(0.3);
        }
        throw new InvalidOperationException(L.T($"BASIC の {mode} の表示にできません。",$"BASIC's {mode} prompt did not come up.")+"\n"+Screen());
    }
    /// <summary>BUSY が消えるまで動かす（seconds 秒まで）。</summary>
    /// <returns>終わったか（false なら、まだ実行中か入力待ち）</returns>
    internal bool Finish(double seconds) {
        // BUSY comes on a moment after ENTER and goes out now and then while a program prints, so
        // the end is BUSY out with the prompt (>) or an error on the last line.
        // BUSY は ENTER の少しあとに点き、PRINT の間にも消えることがあるので、BUSY が消え、最後の行がプロンプト（>）かエラーのときを終わりとする。
        Run(Math.Min(0.15,seconds));
        for(double t=0.15;t<seconds;t+=0.05) {
            string before=Screen();
            if(Ended(before)){Run(0.1);string after=Screen();if(Ended(after) && (Prompted(after) || after==before))return true;}
            Run(0.05);
        }
        return Ended(Screen());
    }
    // A line typed at the RUN prompt that leaves a value (A=5, 1+2) shows it on the right and
    // waits with no ">"; such an end is taken only once the screen stays as it is.
    // RUN の表示で打った行が値を残すとき（A=5、1+2）は、値を右に寄せて出し、「>」を出さずに待つ。画面が変わらないときだけ終わりとみる。
    static readonly Regex ValueLine=new(@"^\s{2,}-?[0-9.]+(E[-+]?[0-9]+)?\s*$");
    static string Last(string screen)=>screen.Split('\n').LastOrDefault(l=>l.Trim().Length>0) ?? "";
    static bool Prompted(string screen){string last=Last(screen).Trim();return last.StartsWith('>') || ErrorLine.IsMatch(last);}
    // Machine code may write below the prompt (the ROM's PRINT puts text on any row), so a ">"
    // alone on any row also ends it, once the screen stays as it is.
    // 機械語はプロンプトより下にも書ける（ROM の PRINT はどの行にも出す）ので、どこかの行が「>」だけなら、画面が変わらないときに終わりとみる。
    static bool PromptAnywhere(string screen)=>screen.Split('\n').Any(l=>l.Trim()==">");
    bool Ended(string screen)=>!Mode().Busy && (Prompted(screen) || ValueLine.IsMatch(Last(screen)) || PromptAnywhere(screen));
    /// <summary>BASIC の命令を1行、RUN の表示で実行する。</summary>
    internal bool Exec(string line,double seconds){Prompt("RUN");Type(line.TrimEnd('\r','\n')+"\n");return Finish(seconds);}
    // The ROM tells an error as "ERROR 10" or "ERROR 10 IN 20" on a line of its own.
    static readonly Regex ErrorLine=new(@"^ERROR\s+\d+(\s+IN\s+\d+)?$");
    /// <summary>BASIC がエラーで止まっているなら、その文（なければ null）。</summary>
    internal string? BasicError()=>Screen().Split('\n').Select(l=>l.Trim()).LastOrDefault(l=>ErrorLine.IsMatch(l));

    // A program goes into RAM as the emulator's "Load program" puts it: in the machine's own
    // form, as if every line had been typed in PRO mode.
    /// <summary>BASIC のプログラム（テキスト）を RAM に入れる（今のプログラムと置き換える）。</summary>
    /// <param name="file">ファイルの名前（UTF-8 か Shift_JIS かを見分ける）。null なら、渡された文字（UTF-8）のまま</param>
    internal string LoadBasic(byte[] data,string? file) {
        Prompt("RUN");
        bool guessed=false;
        string text=(file is null?Encoding.UTF8.GetString(data):TextSource.Decode(data,out guessed)).TrimEnd('\x1a');
        if(text.Trim().Length==0)throw new ArgumentException(L.T("プログラムが空です。","The program is empty."));
        string done=Core.Basic.Load(Core,text);
        return guessed?done+"\n"+TextSource.GuessNote(file!):done;
    }
    // The machine's own C (.c) and assembler (.asm) sources go into TEXT, as the emulator's "Load program" puts them
    // (TextSource; a C file's #include files on the RAM disk).
    // 本体の C（.c）・アセンブラ（.asm）のソースは、エミュレータの「プログラム読込」と同じく TEXT に入れる（C の #include は RAM ディスクへ）。
    /// <summary>ソースを TEXT に入れる。</summary>
    /// <exception cref="InvalidOperationException">この ROM に C・アセンブラがない</exception>
    internal string LoadSource(string path,bool c) {
        if(c?!Core.HasBuiltinC:!Core.HasAssembler)
            throw new InvalidOperationException(c?L.T("この ROM には C がありません（PC-G850 系・G813・G815 の ROM で使えます）。","This ROM has no C (the PC-G850 series, G813 and G815 have it).")
                :L.T("この ROM にはアセンブラがありません（PC-G850 系・G802・G813・G815 の ROM で使えます）。","This ROM has no assembler (the PC-G850 series, G802, G813 and G815 have it)."));
        Prompt("RUN");
        string said=TextSource.Load(Core,path);
        Key("CLS");
        return said;
    }
    // The keys were tried on the PC-G850 series' ROMs only: 2ndF TEXT brings the C menu, G compiles and runs
    // (*EXIT at the end); 2ndF BASIC brings Assembler/Casl/Pic, A A assembles (complete ! at the end).
    // キーは PC-G850 系の ROM でだけ試した：2ndF TEXT で C のメニュー、G でコンパイルして実行（終わると *EXIT）。
    // 2ndF BASIC で Assembler・Casl・Pic、A・A でアセンブル（終わると complete !）。
    /// <summary>TEXT のソースを、C ならコンパイルして実行し、アセンブラならアセンブルする。</summary>
    /// <returns>終わったか（false なら、まだ動いているか入力待ち）</returns>
    internal bool BuildSource(bool c,double seconds) {
        if(Core.Family!=PocketLayout.Family.G850)throw new InvalidOperationException(L.T("C の実行とアセンブルのキーは PC-G850 系でだけ試しています。load で TEXT に入れ、本体のキーで動かしてください。",
            "The keys to run C and to assemble were tried on the PC-G850 series only: load it into TEXT, and use the machine's keys."));
        Key("2ndF");Key(c?"TEXT":"BASIC");Run(0.5);
        if(!c){Key("A");Run(0.5);}
        Key(c?"G":"A");
        string end=c?"*EXIT":"complete";
        for(double t=0;t<seconds;t+=0.1){if(Screen().Contains(end,StringComparison.Ordinal))return true;Run(0.1);}
        return Screen().Contains(end,StringComparison.Ordinal);
    }
    /// <summary>今の BASIC のプログラムのテキスト（なければ空）。</summary>
    /// <returns>テキストと、PC の文字にないため「?」にした文字の数</returns>
    internal (string Text,int Unknown) SaveBasic() {var listing=Core.Basic.List(Core);return (listing.Text.Replace("\r\n","\n").TrimEnd('\n'),listing.Unknown);}
    /// <summary>読み込んだプログラムを実行する。input は、実行中に打つ文字（INPUT への答えなど）。</summary>
    /// <returns>終わったか（false なら、seconds 秒たってもまだ実行中か入力待ち）</returns>
    internal bool RunBasic(string? input,double seconds) {
        Prompt("RUN");Type("RUN\n");
        if(!string.IsNullOrEmpty(input)){Run(0.5);foreach(string line in input.Replace("\r\n","\n").TrimEnd('\n').Split('\n')){Type(line+"\n");Run(0.5);}}
        return Finish(seconds);
    }

    // ---- machine code ----
    // The machine-code area is 0100h up to [7FFEh]-1, taken with the monitor's USER: MON,
    // USERxxxx, and the BASIC key back. The ROM moves the files and the BASIC program up.
    // 機械語の領域は 0100h〜[7FFEh]-1 で、モニタの USER で確保する（MON、USERxxxx、BASIC キーで戻る）。
    const int UserEndPointer=0x7ffe;
    /// <summary>機械語の領域の終わり（この番地の手前まで。確保していなければ 0100h）。</summary>
    internal int UserEnd(){var p=Core.Dump(UserEndPointer,2);return p[0]|p[1]<<8;}
    /// <summary>機械語の領域を 0100h から size バイトにする（0 で返す）。</summary>
    internal void Reserve(int size) {
        if(size<0 || 0x100+size>MachineCodeArea.VariableTop(Core))throw new ArgumentException(L.T("大きすぎます。","Too large."));
        if(0x100+size==UserEnd())return;
        Prompt("RUN");
        Type($"MON\nUSER{0x100+size-1:X4}\n");Run(0.5);
        string said=Screen();
        Key(Core.BasicKey);Run(0.5);Prompt("RUN");
        // On the 4 MHz machines a key pressed straight after misses (the second F of USER00FF, a reserve
        // right after a reserve, on the E200, G802 and G815); 0.05 s was enough.
        // 4 MHz の機種では、すぐあとのキーが抜ける（続けて reserve すると USER00FF の 2 つ目の F。E200・G802・G815）。0.05 秒で足りた。
        Run(0.2);
        if(UserEnd()!=0x100+size)throw new InvalidOperationException(L.T("機械語の領域を確保できませんでした。","The machine-code area was not reserved.")+"\n"+said);
    }
    /// <summary>機械語の塊を書く。領域の外にかかり、reserve なら、先に機械語の領域をそこまで確保する。</summary>
    /// <returns>結果の説明</returns>
    internal string LoadCode(List<(int Address,byte[] Data)> blocks,bool reserve) {
        int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1);
        if(last>=0x8000)throw new InvalidDataException(L.T($"{at:X4}-{last:X4} は RAM（0000〜7FFF）の外にかかります。",$"{at:X4}-{last:X4} goes past RAM (0000-7FFF)."));
        // Machine code from below 0100h up into it cannot sit in the machine-code area, and would be written over the
        // files, TEXT and the BASIC program with nothing moved: refused (load_bin writes it as it is, if wanted).
        // 0100h より下から 0100h 以上にかかる機械語は機械語の領域に入らず、ファイル・TEXT・BASIC をそのまま上書きするので断る（そのまま書くなら load_bin）。
        if(reserve && at<0x100 && last>=0x100)
            throw new InvalidDataException(L.T($"{at:X4}-{last:X4} は 0100h より下から始まるので、機械語の領域（0100h から）に入りません。そのまま書くときは load-bin を使ってください。",
                $"{at:X4}-{last:X4} starts below 0100h, so it does not fit the machine-code area (from 0100h). To write it as it is, use load-bin."));
        string done="";
        if(reserve && at>=0x100 && last>=UserEnd()){Reserve(last+1-0x100);done=L.T($"機械語の領域を 0100-{last:X4} に確保し、",$"Reserved 0100-{last:X4} for machine code and ");}
        foreach(var (address,data) in blocks)Core.Write(address,data);
        return done+L.T($"{at:X4}-{last:X4} に書き込みました。",$"{(done.Length>0?"wrote":"Wrote")} {at:X4}-{last:X4}.");
    }
    // Where to CALL it (EntryFinder, as the emulator's "Load program" does): the start address of an
    // Intel HEX, or the one CALL &H... into it in the BASIC program (sure); else a guess from its bytes.
    // CALL する番地（EntryFinder。エミュレータの「プログラム読込」と同じ）：Intel HEX の開始番地か BASIC の CALL なら確か、なければ中身からの推定。
    /// <summary>機械語を CALL する番地を決める。</summary>
    internal EntryFinder.Entry Entry(List<(int Address,byte[] Data)> blocks,int? start)=>EntryFinder.Locate(Core,blocks,start);

    // ---- resets ----
    // The RESET hole brings the ROM's "MEMORY CLEAR O.K.?": N keeps the data, Y erases it.
    // RESET 穴は ROM の「MEMORY CLEAR O.K.?」を出す。N でデータを残し、Y で消す。
    /// <summary>RESET 穴。answer が true なら Y（全消去）、false なら N（データは残る）、null なら確認の画面で止める。</summary>
    internal void Reset(bool? answer) {
        Core.Release();Core.Reset();Run(1.5);
        if(answer is not bool yes)return;
        if(Screen().Contains("MEMORY CLEAR",StringComparison.Ordinal)){Key(yes?"Y":"N");Run(1.5);}
    }
    // ---- registers ----
    /// <summary>レジスタの名前と、コアの番号。</summary>
    internal static readonly Dictionary<string,int> Registers=new(StringComparer.OrdinalIgnoreCase){["A"]=0,["F"]=1,["BC"]=2,["DE"]=3,["HL"]=4,["IX"]=5,["IY"]=6,["SP"]=7,["PC"]=8,["AF'"]=9,["BC'"]=10,["DE'"]=11,["HL'"]=12,["I"]=13,["R"]=14};
    internal void SetRegister(string name,int value) {
        if(!Registers.TryGetValue(name,out int id))throw new ArgumentException(L.T($"レジスタ {name} はありません。使える名前: ",$"There is no register {name}. The names are: ")+string.Join(" ",Registers.Keys));
        Native.g850_set_reg(Core.Handle,id,(uint)value);
    }
}
