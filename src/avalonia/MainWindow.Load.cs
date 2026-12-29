// SPDX-License-Identifier: GPL-2.0-or-later
// "Load program" and "Save BASIC", as the PC-G850 Windows program does them: the loading itself is
// src/ui/ProgramLoader.cs, shared with the Windows program; its questions are answered here with this
// program's windows. Off Windows the system's file window has no room for the check box "Run after loading",
// so it is asked after.
// 「プログラム読込」と「BASIC保存」。読み込みそのものは共通の src/ui/ProgramLoader.cs で、その質問にこのプログラムの窓で答える。
// Windows 以外のシステムでは、ファイルを選ぶ窓に「読み込んだら実行する」のチェックを置けないので、選んだあとで聞く。
using Avalonia.Platform.Storage;
namespace PokeCom;

internal sealed partial class MainWindow
{
    static FilePickerFileType ProgramType=>Ui.Type(L.T("BASIC・機械語・C・アセンブラ・テキスト・テープ・.g850","BASIC, machine code, C, assembler, text, tapes and .g850"),"*.bas","*.txt","*.bin","*.hex","*.ihx","*.c","*.asm","*.wav","*.g850");
    /// <summary>「プログラム読込」：ファイルを選び、読み込んだあと実行するかを聞いて、本体に読み込む。</summary>
    // The answer is remembered, and a file dropped on the window goes the same way.
    // 答えは設定に残し、ウィンドウに落としたファイルも同じにする。
    Task LoadFile()=>Try(async ()=>{
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        // On Windows the check box sits in the system's own file window, next to Open (src/ui/FileDialogs.cs), as before.
        // Windows では、チェックをシステムのファイルの窓の「開く」の横に置く（src/ui/FileDialogs.cs。WinForms 版と同じ）。
        if(OperatingSystem.IsWindows() && TryGetPlatformHandle() is {} handle) {
            bool check=settings.LoadRun;
            string? picked=FileDialogs.OpenWithCheck(handle.Handle,[(L.T("BASIC・機械語・C・アセンブラ・テキスト・テープ・.g850 (*.bas;*.txt;*.bin;*.ihx;*.hex;*.c;*.asm;*.wav;*.g850)","BASIC, machine code, C, assembler, text, tapes and .g850 (*.bas;*.txt;*.bin;*.ihx;*.hex;*.c;*.asm;*.wav;*.g850)"),"*.bas;*.txt;*.bin;*.hex;*.ihx;*.c;*.asm;*.wav;*.g850"),(L.T("すべてのファイル","All files"),"*.*")],
                settings.LoadFolder,L.T("読み込んだら実行する（BASIC は RUN、機械語は CALL）","Run after loading (RUN for BASIC, CALL for machine code)"),ref check);
            string kept=picked is null?settings.LoadFolder:Path.GetDirectoryName(picked)??"";
            if(check!=settings.LoadRun || kept!=settings.LoadFolder){if(check!=settings.LoadRun)CloseSettings();settings=settings with{LoadRun=check,LoadFolder=kept};SaveSettings();}
            if(picked is not null)await Load(picked,check);
            return;
        }
        string? folder=Directory.Exists(settings.LoadFolder)?settings.LoadFolder:null;
        if(await Ui.OpenFile(this,folder,ProgramType) is not string path)return;
        bool run=await Ask.YesNo(this,L.T($"{Path.GetFileName(path)} を読み込んだあと、実行しますか？（BASIC は RUN、機械語は CALL）",$"Run {Path.GetFileName(path)} after loading it? (RUN for BASIC, CALL for machine code)"),L.T("プログラム読込","Load program"));
        string chosen=Path.GetDirectoryName(path)??"";
        if(run!=settings.LoadRun || chosen!=settings.LoadFolder){if(run!=settings.LoadRun)CloseSettings();settings=settings with{LoadRun=run,LoadFolder=chosen};SaveSettings();}
        await Load(path,run);
    });
    Task Load(string path,bool run)=>Try(async ()=>{loader.Kinds=settings.LoadKinds;Notify(await loader.Load(path,run));});
    /// <summary>「BASIC保存」：今の BASIC のプログラムを、テキストのファイルに書く。</summary>
    Task SaveProgram()=>Try(async ()=>{
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        var listing=core.Basic.List(core);
        if(listing.Lines==0)throw new InvalidOperationException(L.T("BASIC のプログラムがありません。","There is no BASIC program."));
        string? folder=Directory.Exists(settings.LoadFolder)?settings.LoadFolder:null;
        if(await Ui.SaveFile(this,folder,"PROGRAM.bas","bas",Ui.Type("BASIC","*.bas"),Ui.Type(L.T("テキスト","Text"),"*.txt")) is not string path)return;
        Notify(WriteProgram(path,listing));
    });
    // UTF-8 without a mark, lines ending in CR LF: "Load program" reads it back to the same bytes.
    // UTF-8（BOM なし）、行の終わりは CR LF。「プログラム読込」で読み直すと同じバイトになる。
    /// <summary>BASIC のプログラムのテキストをファイルに書き、知らせるメッセージを返す。</summary>
    static string WriteProgram(string path,(string Text,int Lines,int Unknown) listing) {
        AtomicFile.Write(path,new System.Text.UTF8Encoding(false).GetBytes(listing.Text));
        string done=L.T($"BASIC のプログラム {listing.Lines} 行を {Path.GetFileName(path)} に書き出しました。",$"Saved {listing.Lines} lines of the BASIC program to {Path.GetFileName(path)}.");
        return listing.Unknown==0?done:done+L.T($" PC の文字にない {listing.Unknown} 文字は「?」にしました。",$" {listing.Unknown} characters with no PC character became '?'.");
    }
    // ProgramLoader's questions: in a window of this program; on a test run, "Yes" and the value offered, as the Windows program answers them.
    // ProgramLoader の質問：このプログラムの窓で聞く。試験の起動では、Windows 版と同じく「はい」と、示された値で答える。
    /// <summary>はい・いいえ（・キャンセル）を聞く。</summary>
    async Task<ProgramLoader.Answer> AskLoader(string title,string question,bool cancel) {
        if(testing)return ProgramLoader.Answer.Yes;
        if(cancel)return await Ask.YesNoCancel(this,question,title) switch{Ask.Answer.Yes=>ProgramLoader.Answer.Yes,Ask.Answer.No=>ProgramLoader.Answer.No,_=>ProgramLoader.Answer.Cancel};
        return await Ask.YesNo(this,question,title)?ProgramLoader.Answer.Yes:ProgramLoader.Answer.No;
    }
    /// <summary>1行を聞く（BIN を書く番地）。</summary>
    async Task<string?> AskLoaderText(string title,string question,string value)=>testing?value:await Ask.Line(this,title,question,value,true);
    /// <summary>機械語の領域を 0100h から size バイトにする（ProgramLoader.Reserve）。</summary>
    internal string ReserveMachineCode(int size){ReleaseKeys(true);return loader.Reserve(size);}
}
