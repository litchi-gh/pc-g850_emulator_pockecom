// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/ui/ProgramLoader.cs (2026-12-02): the PC-G850 emulator's "Load
// program", taken out of src/desktop/Program.cs so that every window (Windows, Linux, macOS) loads the same
// way; questions go through ask and askText, which each window answers with its own dialogs.
namespace PokeCom;

/// <summary>
/// 「プログラム読込」：BASIC・機械語（BIN・Intel HEX）・テキストのファイルを本体に読み込む。機械語の領域の確保も行う。
/// </summary>
/// <param name="getCore">今の本体（なければ null）</param>
/// <param name="input">キー入力</param>
/// <param name="paused">一時停止中か</param>
/// <param name="releaseKeys">押しているキーと打つ途中のキーをやめる（書き込む前）</param>
/// <param name="notify">メッセージを知らせる</param>
/// <param name="refreshed">メモリを書き換えたあと、画面を更新する</param>
/// <param name="ask">はい・いいえを聞く（題、質問、取り消しも選べるか）</param>
/// <param name="askText">1 行を聞く（題、質問、初めの値。やめたら null）</param>
/// <param name="cassette">本体のカセット（WAV をテープとして入れる）</param>
/// <param name="tapeAuto">WAV を入れたら、読み込む命令も打つか（設定の「カセット」）</param>
internal sealed class ProgramLoader(Func<Core?> getCore,IKeyInput input,Func<bool> paused,Action releaseKeys,Action<string> notify,Action refreshed,
    Func<string,string,bool,Task<ProgramLoader.Answer>> ask,Func<string,string,string,Task<string?>> askText,Cassette cassette,Func<bool> tapeAuto)
{
    /// <summary>質問の答え。</summary>
    internal enum Answer {Yes,No,Cancel}
    // What "Run after loading" does for each kind of file (the Settings window): BASIC is RUN, machine code
    // CALLed (asking first when the address is only a guess, unless told not to), the machine's C compiled and
    // run and its assembler source assembled.
    // 「読み込んだら実行する」の種類ごとの決まり（設定のウィンドウ）：BASIC は RUN、機械語は CALL（番地が推定なら、聞かない設定でなければ先に聞く）、
    // 本体の C はコンパイルして実行、アセンブラのソースはアセンブル。
    /// <summary>読み込んだら実行するときの、種類ごとの決まり。</summary>
    internal readonly record struct RunKinds(bool Basic=true,bool Code=true,bool AskGuessedCall=true,bool Source=true);
    /// <summary>今の種類ごとの決まり（読み込む前にウィンドウが設定から入れる）。</summary>
    // (new() alone would be the struct's all-false default, not the parameters' defaults.)
    // （new() だけでは構造体の既定値＝全部 false になり、引数の既定値にならない。）
    internal RunKinds Kinds {get;set;}=new(Basic:true);
    /// <summary>機械語の領域についての質問の題。</summary>
    internal static string MachineCodeTitle=>L.T("機械語の領域","Machine-code area");
    /// <summary>実行アドレスについての質問の題。</summary>
    internal static string RunAddressTitle=>L.T("実行アドレス","Run address");
    /// <summary>機械語の書き込みについての質問の題。</summary>
    internal static string LoadCodeTitle=>L.T("機械語の読込","Load machine code");
    const uint RunSymbol=1,ProSymbol=2,BusySymbol=1u<<15;
    /// <summary>確保が終わるのを待って書き込む機械語（名前、塊、書く範囲、書いたあと打つ命令：CALL &amp;H… か RUN）。</summary>
    (Core Core,int Generation,string Name,List<(int Address,byte[] Data)> Blocks,int At,int Last,string? Command)? pendingCode;
    // A question is answered while the machine may change (a ROM dropped on the window meanwhile): what was
    // asked about that machine is not done to the next one.
    // 質問に答えるあいだに本体が替わることがある（その間にウィンドウへ ROM を落とすなど）。前の本体について質問で決めたことは、次の本体にはしない。
    // The same Core can be another machine after a state is loaded (Core.Generation), noted when a load starts.
    // 状態を読み込むと、同じ Core でも別の本体になる（Core.Generation）。読み込みを始めたときの値を覚えておく。
    int generation;
    bool Gone(Core core)=>!ReferenceEquals(getCore(),core) || core.Generation!=generation;
    static string Changed=>L.T("本体が替わった（ROM の切り替え、状態の読み込み、リセット）ので、読み込みをやめました。","The machine changed (another ROM, a state loaded, a reset), so loading was cancelled.");
    /// <summary>確保を待っている機械語があるか。</summary>
    internal bool Pending=>pendingCode is not null;

    // BASIC's prompt: RUN or PRO lit and BUSY dark (BUSY is lit while a program runs).
    // BASIC の入力待ち：RUN か PRO が点き、BUSY が消えている（プログラムの実行中は BUSY が点く）。
    /// <summary>BASIC の RUN か PRO の入力待ちか（プログラムが動いていない）。</summary>
    internal bool AtBasicPrompt(Core core){uint s=core.Symbols;return (s&(RunSymbol|ProSymbol))!=0 && (s&BusySymbol)==0 && !paused() && !BasicImage.WaitingInProgram(core);}
    // RUN and CALL are typed in RUN mode: from PRO, the BASIC key goes there first.
    // CLS first, so that what is on the line is not run with the command.
    // RUN や CALL は RUN モードで打つ（PRO なら先に BASIC キーで RUN モードへ）。行に残っているものと混ざらないよう、先に CLS。
    /// <summary>BASIC の入力待ちで、命令を1行打つ。</summary>
    internal void TypeCommand(Core core,string command) {
        if((core.Symbols&RunSymbol)==0)input.Tap(Keyboard.Codes[core.BasicKey]);
        input.Tap(Keyboard.Codes["CLS"]);
        input.Paste(command+"\n");
    }
    /// <summary>確保を待っている機械語があれば、やめる。</summary>
    /// <returns>やめた機械語の名前（なければ null）</returns>
    internal string? Drop(){string? name=pendingCode?.Name;pendingCode=null;return name;}

    /// <summary>ファイルをテキストとして読む（UTF-8 か Shift_JIS か：TextSource.Decode）。</summary>
    /// <param name="kb">読める大きさ（KB）。Intel HEX は 1 バイトが約 2.8 文字なので、32KB の機械語には 256KB を渡す</param>
    /// <param name="note">Shift_JIS と決めかねたときの知らせ（TextSource.GuessNote。なければ null）</param>
    internal static string ReadText(string path,out string? note,int kb=64) {
        if(new FileInfo(path).Length>kb*1024)throw new InvalidDataException(L.T($"{kb}KB より大きいファイルは読み込めません。",$"A file over {kb}KB cannot be loaded."));
        string text=TextSource.Decode(File.ReadAllBytes(path),out bool guessed);
        note=guessed?TextSource.GuessNote(path):null;
        // 1Ah ends the file, as the machine's SIO save ends it (TEXT's Sio Save, then Save... in the SIO window):
        // left in, its line had no number and the program was typed in as keys.
        // 1Ah はファイルの終わり（本体の SIO の Save が最後に付ける）。残すと行番号のない行になり、BASIC がキー入力として打たれた。
        int eof=text.IndexOf('\x1a');
        return eof<0?text:text[..eof];
    }
    /// <summary>中身がテキストか（NUL や、改行・タブ・1Ah 以外の制御文字がない）。</summary>
    internal static bool LooksLikeText(string path) {
        var bytes=File.ReadAllBytes(path);
        foreach(byte b in bytes)if(b<0x20 && b is not (0x09 or 0x0a or 0x0d or 0x1a))return false;
        return true;
    }
    /// <summary>テキストが BASIC のプログラムか（空でない行がどれも行番号で始まる）。</summary>
    internal static bool IsBasic(string text) {
        var lines=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n').Where(l=>l.Trim().Length>0).ToArray();
        return lines.Length>0 && lines.All(l=>char.IsAsciiDigit(l.TrimStart()[0]));
    }

    // A BASIC program (every line numbered) goes straight into RAM in the machine's form
    // (BasicImage), at BASIC's RUN or PRO prompt; machine code (BIN, Intel HEX) goes into RAM;
    // any other text is typed in as it is.
    // BASIC のプログラム（どの行も行番号つき）は、BASIC の RUN・PRO の表示のときに本体の形で RAM へ直接入れる（BasicImage）。
    // 機械語（BIN・Intel HEX）は RAM へ書く。ほかのテキストは、そのままキー入力として送る。
    /// <summary>ファイルを本体に読み込む：BASIC なら RAM へ直接、機械語なら RAM へ、ほかはキー入力として送る。</summary>
    /// <param name="path">読み込むファイル</param>
    /// <param name="run">読み込んだあと実行する（BASIC は RUN、機械語は CALL）</param>
    /// <param name="address">BIN を書く番地（null なら聞く）</param>
    /// <returns>知らせるメッセージ</returns>
    internal async Task<string> Load(string path,bool run,int? address=null) {
        if(getCore() is not {} core)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(paused())throw new InvalidOperationException(L.T("一時停止を解除してから読み込んでください。","Resume the machine before loading."));
        // One load at a time: the last one may still be typing.
        // 読み込みは1つずつ（前の読み込みが、まだキーを打っていることがある）。
        if(!input.Idle || pendingCode is not null)throw new InvalidOperationException(L.T("前の読み込み（キー入力）が終わってから読み込んでください。","Wait for the last load (keys still being typed) to finish."));
        generation=core.Generation;
        if(!File.Exists(path))throw new FileNotFoundException(L.T("ファイルが見つかりません。","The file was not found."),path);
        string extension=Path.GetExtension(path).ToLowerInvariant();
        if(extension==".bin")return await LoadBin(core,path,run,address);
        if(extension is ".hex" or ".ihx")return await LoadHex(core,path,run);
        if(extension is ".c" or ".asm")return LoadSource(core,path,run,extension==".c");
        if(extension==".wav")return LoadTape(core,path);
        if(extension==".g850")return await LoadPackage(core,path,run);
        // Only text files from here (BASIC, or text typed in as keys): another kind, or bytes that are not text,
        // would be typed in as keys (an image, a state file).
        // ここからはテキストのファイルだけ（BASIC か、キー入力として打つテキスト）。ほかの種類やテキストでない中身は、キー入力として打ってしまう。
        if(extension is not (".bas" or ".txt"))
            throw new InvalidDataException(L.T($"{Path.GetFileName(path)} は読み込めない種類のファイルです。読み込めるのは BASIC・テキスト（.bas・.txt）、機械語（.bin・.hex・.ihx）、機械語と BASIC（.g850）、本体の C・アセンブラ（.c・.asm）、テープ（.wav）です（状態は .g850state、ROM は .rom を、ウィンドウに落とすか、それぞれのボタンで）。",
                $"{Path.GetFileName(path)} is not a kind of file that can be loaded: BASIC and text (.bas, .txt), machine code (.bin, .hex, .ihx), machine code and BASIC (.g850), the machine's C and assembler (.c, .asm), or a tape (.wav). (A .g850state state or a .rom ROM can be dropped on the window, or opened with their buttons.)"));
        if(!LooksLikeText(path))throw new InvalidDataException(L.T($"{Path.GetFileName(path)} の中身はテキストではありません。","The contents of "+Path.GetFileName(path)+" are not text."));
        var text=ReadText(path,out string? note);
        string Noted(string said)=>note is null?said:said+" "+note;
        if(IsBasic(text)) {
            if((core.Symbols&(RunSymbol|ProSymbol))==0)throw new InvalidOperationException(L.T("BASIC の RUN か PRO モード（「>」が出ている状態）にしてから読み込んでください。","Switch to BASIC's RUN or PRO mode (the '>' prompt) before loading."));
            if((core.Symbols&BusySymbol)!=0)throw new InvalidOperationException(L.T("プログラムの実行中です。BREAK（Esc）で止めてから読み込んでください。","A program is running. Stop it with BREAK (Esc) first."));
            releaseKeys();
            string done=core.Basic.Load(core,text);
            // CLS puts the ROM's editor back on the new program (in PRO mode it still pointed into the old bytes,
            // so UP/DOWN showed lines that were gone, and editing one wrote them back).
            // CLS で ROM のエディタを新しいプログラムに戻す（PRO モードでは古いバイトを指したままで、↑↓で消えた行が出て、直すと書き戻された）。
            input.Tap(Keyboard.Codes["CLS"]);
            refreshed();
            if(!run || !Kinds.Basic)return Noted(done);
            TypeCommand(core,"RUN");
            return Noted(done+L.T(" RUN で実行します。"," Running it with RUN."));
        }
        if(!text.EndsWith('\n'))text+="\n";
        return Noted(input.Paste(text));
    }
    // A WAV goes into the cassette deck and is read by the ROM's BLOAD (CLOAD on the PC-E200 series, G813 and G815),
    // as on the real machine. The command typed follows the first header: BSAVE M is read by BLOAD M only, BSAVE
    // by BLOAD only (each passes over the other kind).
    // WAV はカセットに入れ、ROM の BLOAD（PC-E200 系、G813、G815 は CLOAD）が読む（実物と同じ）。打つ命令は最初のヘッダで決める：
    // BSAVE M は BLOAD M だけ、BSAVE は BLOAD だけが読む（ほかの種類は読み飛ばす）。
    /// <summary>WAV をカセットのテープとして入れ、BASIC の入力待ちなら読み込む命令を打つ（設定で打たないようにもできる）。</summary>
    /// <exception cref="InvalidDataException">WAV として読めないとき</exception>
    string LoadTape(Core core,string path) {
        var wave=TapeWav.Read(File.ReadAllBytes(path),core.ClockHz);
        string name=Path.GetFileName(path);
        cassette.Insert(core,wave,name);
        string load=core.Family==PocketLayout.Family.G850?"BLOAD":"CLOAD";
        string? command=TapeReader.FirstHeader(wave,core.ClockHz) switch{{Kind:1}=>load+" M",{Kind:2}=>load,_=>null};
        string inserted=L.T($"{name} をテープとして入れました。",$"Put {name} in as a tape.");
        if(command is null)return inserted+L.T($" {load} などで読み込んでください。",$" Read it with {load} or the like.");
        if(!tapeAuto())return inserted+L.T($" {command} で読み込めます。",$" {command} reads it.");
        if(!AtBasicPrompt(core))return inserted+L.T($" BASIC の RUN か PRO の表示で {command} を打ってください。",$" Type {command} at BASIC's RUN or PRO prompt.");
        TypeCommand(core,command);
        return L.T($"{name} をテープとして入れ、{command} で読み込んでいます。",$"Put {name} in as a tape; reading it with {command}.");
    }
    // A source for the machine's own C (.c) or assembler (.asm) goes into TEXT (TextSource), with the files a C
    // program #includes on the RAM disk. On the PC-G850 series, "Run after loading" then does what the
    // VS Code extension does (pc-g850_tools docs/tools/32_BUILTIN_C.md, 33_BUILTIN_ASM.md): 2ndF TEXT, G compiles
    // and runs C; 2ndF BASIC, A (the Assembler of Assembler/Casl/Pic), A assembles. On the other models their keys
    // have not been tried, so the steps are told.
    // 本体の C（.c）やアセンブラ（.asm）のソースは TEXT に入れる（TextSource）。C の #include のファイルは RAM ディスクへ。
    // PC-G850 系なら「読み込んだら実行」で、VS Code 拡張と同じく、C は 2ndF TEXT・G でコンパイルして実行、
    // アセンブラは 2ndF BASIC・A（Assembler・Casl・Pic の Assembler）・A でアセンブルする。ほかの機種はキーを試していないので、手順を知らせる。
    /// <summary>本体の C・アセンブラのソースを TEXT に入れ、望まれれば動かす。</summary>
    string LoadSource(Core core,string path,bool run,bool c) {
        if(c?!core.HasBuiltinC:!core.HasAssembler)
            throw new InvalidOperationException(c?L.T("この ROM には C がありません（PC-G850 系・G813・G815 の ROM で使えます）。","This ROM has no C (the PC-G850 series, G813 and G815 have it).")
                :L.T("この ROM にはアセンブラがありません（PC-G850 系・G802・G813・G815 の ROM で使えます）。","This ROM has no assembler (the PC-G850 series, G802, G813 and G815 have it)."));
        if((core.Symbols&(RunSymbol|ProSymbol))==0)throw new InvalidOperationException(L.T("BASIC の RUN か PRO モード（「>」が出ている状態）にしてから読み込んでください。","Switch to BASIC's RUN or PRO mode (the '>' prompt) before loading."));
        if((core.Symbols&BusySymbol)!=0 || BasicImage.WaitingInProgram(core))throw new InvalidOperationException(L.T("プログラムの実行中です。BREAK（Esc）で止めてから読み込んでください。","A program is running. Stop it with BREAK (Esc) first."));
        releaseKeys();
        string done=TextSource.Load(core,path);
        input.Tap(Keyboard.Codes["CLS"]);
        refreshed();
        bool area=MachineCodeArea.End(core)>0x100;
        string steps=c?L.T(" 本体で 2ndF → TEXT → G でコンパイルして実行します。"," On the machine, 2ndF, TEXT, G compiles and runs it.")
            :L.T(" 本体で 2ndF → BASIC →（Assembler・Casl・Pic なら A）→ A でアセンブルします。complete ! のあと CLS でモニタへ、G100 のように打って実行します。",
                " On the machine, 2ndF, BASIC, (A for Assembler if it asks), A assembles it; after complete ! CLS goes to the monitor, where G100 or the like runs it.");
        if(!c && !area)steps+=L.T(" 機械語の領域（モニタの USER）がまだないので、先に取ってください（右クリックの「機械語の領域...」）。"," There is no machine-code area yet (the monitor's USER): reserve one first (Machine-code area... in the right-click menu).");
        if(!run || !Kinds.Source || core.Family!=PocketLayout.Family.G850 || !c && !area)return done+steps;
        // The keys, each given time to bring its screen (the menus are drawn a line at a time).
        // キーを押し、それぞれの画面が出るまで待つ（メニューは 1 行ずつ描かれる）。
        void Tap(string name,int waitCycles) {
            int code=Keyboard.Codes[name];input.Tap(code);
            if(waitCycles>0)input.Queue.Enqueue((code,false,waitCycles));
        }
        int half=core.ClockHz/2;
        if(c){Tap("2ndF",0);Tap("TEXT",half);Tap("G",0);return done+L.T(" 2ndF → TEXT → G でコンパイルして実行します。"," Compiling and running it with 2ndF, TEXT, G.");}
        Tap("2ndF",0);Tap("BASIC",half);Tap("A",half);Tap("A",0);
        return done+L.T(" 2ndF → BASIC → A → A でアセンブルします。complete ! のあと CLS でモニタへ、G100 のように打って実行します。"," Assembling it with 2ndF, BASIC, A, A; after complete ! CLS goes to the monitor, where G100 or the like runs it.");
    }
    /// <summary>機械語を RAM の at から書く範囲が、使用中の所に重なるときは確かめる。</summary>
    /// <returns>書いてよいか</returns>
    async Task<bool> MayWrite(Core core,int at,int last) {
        var (start,end,bottom)=BasicImage.Area(core);
        string? clash=at<=end && last>=start?L.T($"BASIC のプログラム（{start:X4}〜{end:X4}）","the BASIC program ("+$"{start:X4}-{end:X4})")
            :last>=bottom?L.T($"変数・システムの領域（{bottom:X4}〜）",$"the variables and system area ({bottom:X4}-)")
            :at<0x100?L.T("システムの領域（0000〜00FF）","the system area (0000-00FF)"):null;
        if(clash is null)return true;
        return await ask(LoadCodeTitle,L.T($"{at:X4}〜{last:X4} は {clash} に重なります。書き込むと壊れることがあります。書き込みますか？",$"{at:X4}-{last:X4} overlaps {clash}; writing may break it. Write anyway?"),false)==Answer.Yes;
    }
    // Where to CALL it (EntryFinder): the start address an Intel HEX gives, or the one CALL &H... into it
    // in the BASIC program, which are sure; otherwise a guess from its bytes, asked about before it is run.
    // CALL する番地（EntryFinder）：Intel HEX の開始番地か、BASIC のプログラムにあるこの範囲への CALL &H…（1つのとき）なら確か。
    // なければ中身からの推定（実行する前に聞く）。
    /// <summary>機械語を書いたあとに CALL する番地（しなければ null）と、知らせる言葉を決める。</summary>
    /// <param name="later">機械語の領域を確保している途中（CALL は確保のあとで打つ。そのとき BASIC の表示かを確かめ直す）</param>
    async Task<(int? Call,string Note)> RunPlan(Core core,string name,List<(int Address,byte[] Data)> blocks,int? start,bool run,bool later=false) {
        var e=EntryFinder.Locate(core,blocks,start);
        string where=e.Sure?L.T($" 実行は CALL &H{e.Address:X4}（{e.Source}）。",$" To run it: CALL &H{e.Address:X4} ({e.Source}).")
            :L.T($" CALL する番地は {e.Address:X4}h のようです（{e.Source}{EntryFinder.Others(e)}）。",$" The address to CALL looks like {e.Address:X4}h ({e.Source}{EntryFinder.Others(e)}).");
        if(!run || !Kinds.Code)return (null,where);
        if(!e.Sure && Kinds.AskGuessedCall && await ask(RunAddressTitle,L.T($"{name} の実行アドレスは分かりません。\n\nCALL する番地は {e.Address:X4}h のようです（{e.Source}{EntryFinder.Others(e)}）。\n\nCALL &H{e.Address:X4} で実行しますか？",
                $"Where to run {name} is not known.\n\nThe address to CALL looks like {e.Address:X4}h ({e.Source}{EntryFinder.Others(e)}).\n\nRun it with CALL &H{e.Address:X4}?"),false)!=Answer.Yes)return (null,where);
        // While the area is being reserved the screen is the monitor's: whether BASIC's prompt is back is seen after it.
        // 領域の確保中はモニタの画面なので、BASIC の表示に戻ったかは確保のあとで確かめる。
        if(Gone(core))return (null,where);
        if(!later && !AtBasicPrompt(core))return (null,where+L.T(" BASIC の RUN か PRO の表示で打ってください。"," Type it at BASIC's RUN or PRO prompt."));
        return (e.Address,L.T($" CALL &H{e.Address:X4} で実行します（{e.Source}）。",$" Running it with CALL &H{e.Address:X4} ({e.Source})."));
    }
    // The machine-code area is 0100h up to [7FFEh]-1, taken with the monitor's USER; above it
    // are the files, TEXT and the BASIC program. Machine code that reaches past the area is
    // offered the area first: MON, USERxxxx and the BASIC key are typed (the ROM moves the files
    // and the program up), and the bytes go in once that has gone through.
    // 機械語の領域は 0100h〜[7FFEh]-1 で、モニタの USER で確保する。その上はファイル・TEXT・BASIC のプログラム。
    // 領域の外にかかる機械語は、先に領域を確保するかを聞く：MON・USERxxxx・BASIC キーを打ち（ROM がファイルとプログラムを上へずらす）、
    // それが終わってから書き込む。
    enum Reserving {AsItIs,Started,Cancelled}
    /// <summary>機械語の領域の外にかかる機械語なら、確保してから読み込むかを聞き、確保するならその打ち込みを始める。</summary>
    async Task<Reserving> OfferUserArea(Core core,string name,int at,int last) {
        int userEnd=MachineCodeArea.End(core);
        if(at<0x100 || last<userEnd || userEnd<0x100)return Reserving.AsItIs;
        var (_,end,bottom)=BasicImage.Area(core);
        int need=last+1-userEnd,free=bottom-end-1-MachineCodeArea.Margin;
        bool room=need<=free,prompt=AtBasicPrompt(core);
        string area=userEnd>0x100?L.T($"機械語の領域（0100〜{userEnd-1:X4}）",$"the machine-code area (0100-{userEnd-1:X4})"):L.T("機械語の領域（まだ確保していない）","the machine-code area (not reserved yet)");
        string where=L.T($"{name} は {at:X4}〜{last:X4} に入りますが、{area}の外です。ここはファイル・BASIC のプログラムの場所で、書くとそれらが壊れたり、あとで上書きされたりします。",
            $"{name} goes to {at:X4}-{last:X4}, outside {area}. The files and the BASIC program live there: writing it may break them, or they may overwrite it later.");
        if(room && prompt) {
            var answer=await ask(MachineCodeTitle,where+L.T($"\n\n機械語の領域を 0100〜{last:X4} に確保してから読み込みますか？\n「いいえ」はこのまま読み込みます。",$"\n\nReserve 0100-{last:X4} for machine code first, then load?\nNo loads it as it is."),true);
            if(Gone(core))return Reserving.Cancelled;
            if(answer==Answer.Yes){StartReserve(core,last+1-0x100);return Reserving.Started;}
            return answer==Answer.No?Reserving.AsItIs:Reserving.Cancelled;
        }
        string why=!room?L.T($"空きが足りないため、ここまでは確保できません（{need} バイト必要、空き {Math.Max(0,free)} バイト）。",$"There is not enough free RAM to reserve that far ({need} bytes needed, {Math.Max(0,free)} free).")
            :L.T("確保は BASIC の RUN か PRO の表示でできます。","Reserving needs BASIC's RUN or PRO prompt.");
        return await ask(MachineCodeTitle,where+"\n\n"+why+L.T("このまま読み込みますか？"," Load it as it is?"),false)==Answer.Yes?Reserving.AsItIs:Reserving.Cancelled;
    }
    /// <summary>機械語の領域を 0100h から size バイトにする打ち込みを始める（CLS、MON、USER、BASIC キー）。</summary>
    void StartReserve(Core core,int size) {
        input.Tap(Keyboard.Codes["CLS"]);
        input.Paste(MachineCodeArea.Command(size));
        input.Tap(Keyboard.Codes[core.BasicKey]);
    }
    // The "Machine-code area" window: the size it is to be, at BASIC's prompt; the ROM moves the
    // files, TEXT and the program, and refuses (MEMORY ERROR) what does not fit.
    // 「機械語の領域」のウィンドウから：BASIC の表示で大きさを決める。ROM がファイル・TEXT・プログラムをずらし、入らなければ MEMORY ERROR。
    /// <summary>機械語の領域を 0100h から size バイトにする（モニタの USER を打ち込み、BASIC キーで戻る）。</summary>
    /// <returns>結果のメッセージ</returns>
    internal string Reserve(int size) {
        if(getCore() is not {} core)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(paused())throw new InvalidOperationException(L.T("一時停止を解除してください。","Resume the machine first."));
        if(!input.Idle || pendingCode is not null)throw new InvalidOperationException(L.T("前の読み込み（キー入力）が終わってから行ってください。","Wait for the last load (keys still being typed) to finish."));
        var area=MachineCodeArea.Read(core);int free=MachineCodeArea.FreeBytes(core);
        if(area is not {} a || free<0)throw new InvalidOperationException(L.T("今の RAM からは機械語の領域を読めません。","The machine-code area cannot be read from the RAM now."));
        int largest=MachineCodeArea.Largest(a.Size,free);
        if(size<0 || size>largest)throw new InvalidOperationException(L.T($"大きすぎます。いちばん大きくて {largest:X}h バイトです。",$"Too large: the most is {largest:X}h bytes."));
        if(size==a.Size)return L.T("機械語の領域の大きさは変わりません。","The machine-code area stays the size it is.");
        if((core.Symbols&BusySymbol)!=0)throw new InvalidOperationException(L.T("プログラムの実行中です。BREAK（Esc）で止めてから行ってください。","A program is running. Stop it with BREAK (Esc) first."));
        if(!AtBasicPrompt(core))throw new InvalidOperationException(L.T("BASIC の RUN モードか PRO モードにしてから行ってください（BASIC キー、PC の F1）。","Switch to BASIC's RUN or PRO mode first (the BASIC key, F1 on the PC)."));
        StartReserve(core,size);
        return size==0?L.T("機械語の領域を返しています（MON、USER00FF）。","Giving the machine-code area back (MON, USER00FF).")
            :L.T($"機械語の領域を 0100〜{0x100+size-1:X4}（{size} バイト）にしています（MON、USER{0x100+size-1:X4}）。",$"Making the machine-code area 0100-{0x100+size-1:X4} ({size} bytes) (MON, USER{0x100+size-1:X4}).");
    }
    // Once the typed reservation has gone through (nothing left to type), the bytes go in if
    // the area came out as asked; otherwise nothing is written.
    // 打ち込んだ確保が終わったら（打つものが残っていなければ）、領域が足りていれば書き込む。足りなければ書かない。
    /// <summary>確保を待っている機械語があれば、確保が終わったところで書き込む。</summary>
    internal void Finish() {
        if(pendingCode is not {} job || getCore() is not {} core || !input.Idle)return;
        pendingCode=null;
        if(!ReferenceEquals(job.Core,core) || core.Generation!=job.Generation){notify(Changed);return;}
        int userEnd=MachineCodeArea.End(core);
        if(userEnd<=job.Last){notify(L.T($"機械語の領域を確保できなかったため、{job.Name} は読み込みませんでした。",$"The machine-code area was not reserved, so {job.Name} was not loaded."));return;}
        foreach(var (address,data) in job.Blocks)core.Write(address,data);
        refreshed();
        string done=L.T($"機械語の領域を 0100〜{userEnd-1:X4} に確保し、{job.Name} を {job.At:X4}〜{job.Last:X4} に書き込みました。",$"Reserved 0100-{userEnd-1:X4} for machine code and wrote {job.Name} to {job.At:X4}-{job.Last:X4}.");
        if(job.Command is string command) {
            if(AtBasicPrompt(core)){TypeCommand(core,command);done+=L.T($" {command} で実行します。",$" Running it with {command}.");}
            else done+=L.T($" 実行は {command}（BASIC の RUN か PRO の表示で）。",$" To run it: {command} (at BASIC's RUN or PRO prompt).");
        }
        notify(done);
    }
    /// <summary>機械語の塊を RAM に書く（機械語の領域の外なら、先に確保するかを聞く）。</summary>
    async Task<string> WriteCode(Core core,string name,List<(int Address,byte[] Data)> blocks,int? start,bool run) {
        int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1),bytes=blocks.Sum(b=>b.Data.Length);
        if(Gone(core))return Changed;
        if(last>=0x8000)throw new InvalidDataException(L.T($"{name} は {at:X4}〜{last:X4} に入るファイルですが、書けるのは RAM（0000〜7FFF）だけです。",$"{name} goes to {at:X4}-{last:X4}, but only RAM (0000-7FFF) can be written."));
        var reserve=await OfferUserArea(core,name,at,last);
        if(Gone(core))return Changed;
        if(reserve==Reserving.Cancelled)return L.T("読み込みをやめました。","Loading was cancelled.");
        // Where to CALL it is settled now, while the BASIC program is as it was.
        // CALL する番地はここで決める（BASIC のプログラムがまだそのままのうちに）。
        var (call,note)=await RunPlan(core,name,blocks,start,run,reserve==Reserving.Started);
        if(Gone(core))return Changed;
        if(reserve==Reserving.Started) {
            pendingCode=(core,generation,name,blocks,at,last,call is int to?$"CALL &H{to:X4}":null);
            return L.T($"機械語の領域を 0100〜{last:X4} に確保してから、{name} を読み込みます。",$"Reserving 0100-{last:X4} for machine code, then loading {name}.")+(call is null?note:"");
        }
        if(!await MayWrite(core,at,last))return L.T("読み込みをやめました。","Loading was cancelled.");
        if(Gone(core))return Changed;
        releaseKeys();
        foreach(var (address,data) in blocks)core.Write(address,data);
        refreshed();
        if(call is int c)TypeCommand(core,$"CALL &H{c:X4}");
        return L.T($"{name} を {at:X4}〜{last:X4} に書き込みました（{bytes} バイト）。",$"Wrote {name} to {at:X4}-{last:X4} ({bytes} bytes).")+note;
    }
    // A .g850 (ProgramPackage) is loaded without questions: its BASIC lines take the place of the program (none in
    // it: the program stays), the machine-code area is made as big as it was when saved (typed with the monitor's
    // USER, the ROM moving the program up) unless it already is, and the machine code goes in from 0100h. Whether
    // it is run is the emulator's setting, as for any file: RUN when it has BASIC, else CALL as for machine code.
    // .g850（ProgramPackage）は聞かずに読み込む：BASIC の行は今のプログラムと置き換える（入っていなければプログラムはそのまま）。機械語の領域は、
    // 保存したときの大きさに足りなければ広げ（モニタの USER を打つ。ROM がプログラムを上へずらす）、機械語を 0100h から書く。
    // 実行するかはほかのファイルと同じくエミュレータの設定で決める：BASIC があれば RUN、なければ機械語と同じく CALL。
    /// <summary>.g850 ファイル（機械語の領域と BASIC のプログラム）を読み込む。</summary>
    async Task<string> LoadPackage(Core core,string path,bool run) {
        string name=Path.GetFileName(path);
        if(new FileInfo(path).Length>0x10000)throw new InvalidDataException(L.T($"{name} は .g850 ファイルとしては大きすぎます。",$"{name} is too large for a .g850 file."));
        var p=ProgramPackage.Parse(File.ReadAllBytes(path));
        static string Of(PocketLayout.Family f)=>f switch{PocketLayout.Family.E200=>L.T("PC-E200 系","the PC-E200 series"),PocketLayout.Family.G813=>"PC-G813",PocketLayout.Family.G815=>"PC-G815",_=>L.T("PC-G850 系","the PC-G850 series")};
        if(p.Family!=core.Family)throw new InvalidDataException(L.T($"{name} は {Of(p.Family)} の ROM で作られたものです（今の ROM は {Of(core.Family)}）。",$"{name} was made on a ROM of {Of(p.Family)} (this ROM is {Of(core.Family)})."));
        if(!AtBasicPrompt(core))throw new InvalidOperationException(L.T("BASIC の RUN か PRO モード（「>」が出ている状態）にしてから読み込んでください。プログラムの実行中なら BREAK（Esc）で止めてください。","Switch to BASIC's RUN or PRO mode (the '>' prompt) before loading; stop a running program with BREAK (Esc)."));
        if(MachineCodeArea.Read(core) is not {} area)throw new InvalidDataException(L.T("機械語の領域を読めません（メモリが初期化されていない可能性があります）。","The machine-code area cannot be read (the memory may not be set up yet)."));
        var (start,end,bottom)=BasicImage.Area(core);
        int grow=Math.Max(0,p.AreaSize-area.Size),longer=p.Basic.Length==0?0:p.Basic.Length-(end-start),free=bottom-end-1-MachineCodeArea.Margin;
        if(grow+longer>free)throw new InvalidDataException(L.T($"空きが足りません（{grow+longer} バイト必要、空き {Math.Max(0,free)} バイト）。",$"Not enough free memory ({grow+longer} bytes needed, {Math.Max(0,free)} free)."));
        releaseKeys();
        string done=L.T($"{name} を読み込みました（",$"Loaded {name} (");
        if(p.Basic.Length>0) {
            BasicImage.Place(core,[..p.Basic,0xff],p.Lines);
            // CLS puts the ROM's editor back on the new program, as for a .bas.
            // .bas と同じく、CLS で ROM のエディタを新しいプログラムに戻す。
            input.Tap(Keyboard.Codes["CLS"]);
            done+=L.T($"BASIC {p.Lines} 行",$"BASIC {p.Lines} lines");
        }
        List<(int Address,byte[] Data)> blocks=p.Code.Length>0?[(0x100,p.Code)]:[];
        if(p.AreaSize>0)done+=(p.Basic.Length>0?L.T("、",", "):"")+L.T($"機械語の領域 0100〜{0xff+p.AreaSize:X4}",$"machine-code area 0100-{0xff+p.AreaSize:X4}");
        done+=L.T("）。",").");
        string? command=null,note="";
        if(p.Basic.Length>0){if(run && Kinds.Basic)command="RUN";}
        else if(blocks.Count>0) {
            var (call,said)=await RunPlan(core,name,blocks,null,run,grow>0);
            if(Gone(core))return Changed;
            if(call is int c)command=$"CALL &H{c:X4}";else note=said;
        }
        // The whole area is written, its last 00h bytes (left out of the file) too: what was there before (the
        // program the ROM moved up, another program) would stay in it.
        // 領域は全部書く（ファイルで省いた終わりの 00h も）。前の中身（ROM が上へずらしたプログラム、ほかのプログラム）を残さない。
        List<(int Address,byte[] Data)> whole=p.AreaSize>0?[(0x100,[..p.Code,..new byte[p.AreaSize-p.Code.Length]])]:[];
        if(grow>0) {
            StartReserve(core,p.AreaSize);
            pendingCode=(core,generation,name,whole,0x100,0x100+p.AreaSize-1,command);
            return done+L.T($" 機械語の領域を 0100〜{0xff+p.AreaSize:X4} に広げてから機械語を書き込みます。",$" Widening the machine-code area to 0100-{0xff+p.AreaSize:X4}, then writing the machine code.")+note;
        }
        foreach(var (address,data) in whole)core.Write(address,data);
        refreshed();
        if(command is null)return done+note;
        TypeCommand(core,command);
        return done+L.T($" {command} で実行します。",$" Running it with {command}.");
    }
    /// <summary>機械語（BIN）を、聞いた番地から RAM へ書く。</summary>
    async Task<string> LoadBin(Core core,string path,bool run,int? address) {
        var data=File.ReadAllBytes(path);
        string file=Path.GetFileName(path);
        if(data.Length==0 || data.Length>0x8000)throw new InvalidDataException(L.T("1 バイト〜32KB のファイルを選んでください。","Choose a file of 1 byte to 32KB."));
        int at;
        if(address is int given)at=given;
        else {
            // A name such as 7000.bin (as the debugger saves) gives the address; with none, the
            // first byte of the machine-code area.
            // 7000.bin のような名前（デバッグの書き出しの名前）なら、それを番地にする。なければ機械語の領域の先頭（0100）。
            string name=Path.GetFileNameWithoutExtension(path);
            string guess=name.Length==4 && int.TryParse(name,System.Globalization.NumberStyles.HexNumber,null,out _)?name.ToUpperInvariant():"0100";
            string? answer=await askText(LoadCodeTitle,L.T($"{file}（{data.Length} バイト）を書き込む番地（16進）",$"Address to write {file} ({data.Length} bytes) at (hex)"),guess);
            if(answer is null)return L.T("読み込みをやめました。","Loading was cancelled.");
            if(!IntelHex.TryParseAddress(answer,out at))at=-1;
        }
        if(at<0 || at+data.Length>0x8000)throw new InvalidDataException(L.T("番地は 0000〜7FFF の RAM の中にしてください。","The address must keep the file within RAM (0000-7FFF)."));
        return await WriteCode(core,file,[(at,data)],null,run);
    }
    // Intel HEX, as the assembler (g850asm -f hex) and the monitor's W put it out: the
    // records give the addresses, so nothing is asked. A line may end in CR alone, and a
    // 1Ah may close the file.
    // Intel HEX（アセンブラの g850asm -f hex や、モニタの W が出す形）：番地はレコードにあるので聞かない。
    // 行の終わりが CR だけでも、最後に 1Ah があってもよい。
    /// <summary>機械語（Intel HEX）を、レコードの番地へ RAM に書く。</summary>
    async Task<string> LoadHex(Core core,string path,bool run) {
        string file=Path.GetFileName(path);
        var blocks=IntelHex.Read(ReadText(path,out _,256),out int? start);
        if(blocks.Count==0)throw new InvalidDataException(L.T($"{file} に書き込むデータがありません。",$"{file} has no data to write."));
        return await WriteCode(core,file,blocks,start,run);
    }
}
