// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/avalonia/Program.cs (2026-12-02, commit c1f356e), for the PC-G850; the lock on
// the data folder is E500's AppFolders.Hold, kept here (the Windows program keeps one with a named mutex instead).
// データのフォルダのロックは E500 の AppFolders.Hold をここに写したもの（Windows 版は名前つきのミューテックスで同じことをする）。
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
namespace PokeCom;

/// <summary>Avalonia 版（Windows・Ubuntu・macOS 向け）の入口。</summary>
internal static class Program
{
    /// <summary>起動の引数（ROM、--shot ROM ファイル [手順...]、--shot ファイル、--script ファイル、--smoke-test ROM フォルダ、--manual-shots ROM フォルダ [ja|en] [Light|Dark]）。</summary>
    internal static string[] Args=[];
    // As the Windows program (src/desktop/Program.cs): the tests and --shot draw in the light theme, the manual's
    // pictures in the one given (light when left out). --script keeps the one saved.
    // Windows 版と同じく、試験と --shot はライト、マニュアルの画像は指定したテーマ（省けばライト）で描く。--script は保存したテーマのまま。
    /// <summary>試験の起動のテーマ（"Light" か "Dark"。試験でなければ null）。</summary>
    internal static string? TestTheme()=>Args.Length>2 && Args[0]=="--manual-shots"?(Args.Length>4 && Args[4].Equals("Dark",StringComparison.OrdinalIgnoreCase)?"Dark":"Light")
        :Args.Length>0 && (Args[0]=="--smoke-test" || Args.Contains("--shot"))?"Light":null;
    /// <summary>データのフォルダを使う権利（もう動いているものがあれば null。テストの起動では取らない）。</summary>
    internal static IDisposable? Hold;
    /// <summary>ほかのものが同じデータのフォルダで動いている。</summary>
    internal static bool Busy;
    /// <summary>言語・テーマを変えて起動し直したもの（前のものが閉じるのを長めに待つ）に付ける環境変数。</summary>
    internal const string Restarted="POCKECOM_G850_RESTARTED";
    [STAThread]
    static int Main(string[] args) {
        Args=args;
        try {
            if(args.Length>0 && args[0]=="--open-folder"){AppFolders.Open(args.Length>1?args[1]:"");return 0;}
            if(OperatingSystem.IsLinux())BindHarfBuzz();
            if(!args.Contains("--shot") && !args.Contains("--script") && !(args.Length>0 && args[0] is "--smoke-test" or "--manual-shots")) {
                Hold=HoldData(AppFolders.Data(AppFolders.Program()));
                Busy=Hold is null;
            }
            return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime([]);
        }
        finally {Hold?.Dispose();}
    }
    // One program per data folder: two would each write their own RAM and state over the
    // other's every few seconds, and the one closed last would win. The lock is a file held
    // open without sharing (on Linux and macOS .NET locks it as well).
    // データのフォルダごとに 1 つだけ動かす（2 つ動くと、RAM と状態の自動保存が数秒ごとに互いを上書きし、最後に閉じたほうが残る）。
    // ロックは、共有せずに開いたままにしたファイル（Linux・macOS でも .NET がロックする）。
    /// <summary>データのフォルダを使う権利を取る（ほかが使っていれば null）。</summary>
    static IDisposable? HoldData(string data) {
        // A copy started again waits for the old one to close; one started by hand says so soon.
        // 起動し直したものは長く待ち、手で起動したものはすぐ知らせる。
        var wait=TimeSpan.FromSeconds(Environment.GetEnvironmentVariable(Restarted) is null?2:20);
        string folder=Path.Combine(data,"state"),path=Path.Combine(folder,"running.lock");
        var until=DateTime.UtcNow+wait;
        while(true) {
            // A folder that cannot be made or written (read-only, a file named state) starts without the lock:
            // AppFolders.Prepare then says why. Only a lock file that is there and held is another copy running.
            // 作れない・書けないフォルダ（読み取り専用、state という名前のファイルがある）のときはロックなしで起動し、わけは
            // AppFolders.Prepare が出す。ほかのコピーが動いているとみなすのは、ロックのファイルがあって開けないときだけ。
            try {Directory.CreateDirectory(folder);}
            catch(Exception e) when (e is IOException or UnauthorizedAccessException) {return new Unlocked();}
            try {return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(UnauthorizedAccessException) {return new Unlocked();}
            catch(IOException) when(!File.Exists(path)) {return new Unlocked();}
            catch(IOException) when(DateTime.UtcNow<until) {Thread.Sleep(200);}
            catch(IOException) {return null;}
        }
    }
    sealed class Unlocked : IDisposable {public void Dispose(){}}
    // Ubuntu 26.04's FreeType loads the system's HarfBuzz by itself once a font is hinted. libHarfBuzzSharp
    // (HarfBuzz 8, which Avalonia shapes text with) carries HarfBuzz's own names, and its calls into itself
    // are bound when first made: made after the system's had come, they went to that other HarfBuzz, and the
    // program stopped at start with "free(): invalid pointer" (seen on WSL's Ubuntu 26.04). Loaded first, with
    // every call bound at once (RTLD_NOW) and its names kept to itself, it calls only itself.
    // Ubuntu 26.04 の FreeType は、フォントのヒンティングで自分からシステムの HarfBuzz を読み込む。libHarfBuzzSharp（Avalonia が
    // 文字の並べに使う HarfBuzz 8）は HarfBuzz と同じ名前を持ち、自分の中の呼び出しを最初に呼んだときに結び付ける。システムのものが
    // 来たあとだとそちらに結び付き、起動したところで「free(): invalid pointer」で止まった（WSL の Ubuntu 26.04 で見た）。
    // 先に、全部の呼び出しをその場で結び付け（RTLD_NOW）、名前を外に出さずに読み込んでおけば、自分だけを呼ぶ。
    [System.Runtime.InteropServices.DllImport("libc",EntryPoint="dlopen")] static extern IntPtr DlOpen(string file,int mode);
    /// <summary>libHarfBuzzSharp を、呼び出しをすべて結び付けて先に読み込む（Linux）。</summary>
    static void BindHarfBuzz() {
        const int RTLD_NOW=2;
        foreach(var path in (string[])[Path.Combine(AppContext.BaseDirectory,"libHarfBuzzSharp.so"),Path.Combine(AppContext.BaseDirectory,"runtimes","linux-x64","native","libHarfBuzzSharp.so")])
            if(File.Exists(path)){try{DlOpen(path,RTLD_NOW);}catch(Exception){}return;}
    }
    internal static string AlreadyRunning=>L.T("PC-G850 エミュレータはすでに起動しています。\n2 つ動かすと RAM と状態の自動保存が互いを上書きするため、2 つ目は起動しません。","The PC-G850 emulator is already running.\nTwo would save their RAM and state over each other, so a second one does not start.");
}

/// <summary>アプリケーション：テーマを決め、メインウィンドウを開く。</summary>
internal sealed class App : Application
{
    public override void Initialize() {
        // The name macOS shows in its menu bar (Avalonia's own otherwise). macOS のメニューバーに出る名前。
        Name="PC-G850";
        Styles.Add(new FluentTheme());
        // Menus and dialogs too: their own default has no Japanese face on Ubuntu.
        Resources["ContentControlThemeFontFamily"]=Paint.Ui;
        RequestedThemeVariant=(Program.TestTheme()??MainWindow.SavedTheme()) switch{"Light"=>ThemeVariant.Light,"Dark"=>ThemeVariant.Dark,_=>SystemTheme.Read()};
    }
    public override void OnFrameworkInitializationCompleted() {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            if(Program.Busy)L.Set(L.Default);
            // A data folder that cannot be made or written says so in a window, instead of ending with nothing shown.
            // データのフォルダを作れない・書けないときは、何も出さずに終わらず、ウィンドウで知らせる。
            string? notice=Program.Busy?Program.AlreadyRunning:null;
            Avalonia.Controls.Window? main=null;
            if(notice is null)
                try {main=new MainWindow(Program.Args);}
                catch(AppFolders.Unwritable ex) {L.Set(L.Default);notice=ex.Message;Environment.ExitCode=1;}
                // Anything else that stops the start is shown too: a program built as a window has no console to print it on.
                // ほかの理由で起動できないときも見せる（ウィンドウのプログラムには、書き出すコンソールがない）。
                catch(Exception ex) {L.Set(L.Default);notice=L.T("起動できませんでした。\n","The emulator could not start.\n")+ex.Message;Console.Error.WriteLine(ex);Environment.ExitCode=1;}
            // The lifetime sets Environment.ExitCode to its own code (0) on the way out: a test's failure is passed on.
            // ライフタイムは終わるときに Environment.ExitCode を自分のコード（0）にする。試験の失敗はここで引き継ぐ。
            desktop.Exit+=(_,e)=>{if(e.ApplicationExitCode==0)e.ApplicationExitCode=Environment.ExitCode;};
            desktop.MainWindow=main ?? new Avalonia.Controls.Window{Title="PC-G850",SizeToContent=Avalonia.Controls.SizeToContent.WidthAndHeight,CanResize=false,
                    Content=new Avalonia.Controls.TextBlock{Text=notice,Margin=new Thickness(24),MaxWidth=460,TextWrapping=Avalonia.Media.TextWrapping.Wrap}};
        }
        base.OnFrameworkInitializationCompleted();
    }
}
