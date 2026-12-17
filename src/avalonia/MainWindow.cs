// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/avalonia/MainWindow.cs (2026-12-02, commit c1f356e). What it does is the
// PC-G850 Windows program's (src/desktop/Program.cs, MainForm): the same commands, menu, status bar, keys, saving
// and settings. Loading a program is in MainWindow.Load.cs. The new-version check is made after the E500's
// (PockeCom_PC-E500/Emulator/src/avalonia/MainWindow.cs, 2026-12-04).
// 動きは PC-G850 の Windows 版（src/desktop/Program.cs の MainForm）に合わせた：同じコマンド・メニュー・ステータスバー・キー・保存・設定。
// プログラムの読み込みは MainWindow.Load.cs。新しい版の確認は PC-E500 のものに合わせた（2026-12-04）。
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using PcKey=Avalonia.Input.Key;
namespace PokeCom;

/// <summary>
/// Avalonia 版のメインウィンドウ。本体の絵、ツールバー、ステータスバーを持ち、画面の書き換えごとに
/// エミュレーションを進める。データのフォルダと設定ファイルは Windows 版と同じ。
/// </summary>
internal sealed partial class MainWindow : Window
{
    protected override Type StyleKeyOverride=>typeof(Window);
    /// <summary>このアプリの版（ウィンドウのタイトルに出す）。</summary>
    internal static string Version=>UpdateCheck.Current.ToString();
    Core? core;
    readonly PocketView surface=new();
    /// <summary>キーを押したままにしている元：PC のキーか、コントローラーの割り当て。</summary>
    readonly record struct HoldBy(PcKey Key,string? Binding=null);
    readonly KeyInput<HoldBy> input;
    /// <summary>「プログラム読込」（src/ui/ProgramLoader.cs。Windows 版と共通）。</summary>
    readonly ProgramLoader loader;
    readonly ISound audio;
    readonly PersistentWriter writer=new();
    readonly short[] soundBuffer=new short[48000];
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(8)};
    readonly string root,programRoot;
    /// <summary>試験用（--shot・--script・--smoke-test・--manual-shots）。設定と自動保存を書かない。</summary>
    readonly bool testing;
    /// <summary>試験が本体を動かす（--smoke-test・--manual-shots。タイマーで動かさない）。</summary>
    readonly bool driven;
    HardwareSettings settings=new();
    bool paused,settling,lastOff,saveOwed,fault;
    double previous,lastSaved,frameAt;
    int speedIndex=1,frames;
    static readonly string[] Speeds=["0.5x","1x","2x","4x"];
    static readonly double[] Rates=[0.5,1,2,4];
    WindowView view=WindowView.Normal;
    Size normalSize;
    PixelPoint normalPosition;
    bool normalMaximized;
    readonly DockPanel frame=new();
    readonly WrapPanel bar=new(){Margin=new Thickness(10,6,10,4)};
    readonly StatusStrip status=new(){ShortOrder=[1,2,0,3]};
    readonly Dictionary<string,Window> windows=[];
    TextBlock? pauseText;
    Viewbox? pauseIcon;
    string? notice;
    double noticeUntil;
    /// <summary>新しい版があるときだけ出す、ツールバーのボタンと、見つかった新しい版。</summary>
    Button? updateNotice;
    Release? available;

    /// <summary>設定ファイルのテーマ（読めなければシステムに合わせる）。</summary>
    internal static string SavedTheme() {
        try {return HardwareSettings.Load(Path.Combine(AppFolders.Data(AppFolders.Program()),"state","settings.json")).Theme;}
        catch(Exception) {return "System";}
    }
    internal MainWindow(string[] args) {
        programRoot=AppFolders.Program();root=AppFolders.Data(programRoot);
        string? Option(string name){int i=Array.IndexOf(args,name);return i>=0 && i+1<args.Length?args[i+1]:null;}
        // --shot ROM out.png [steps...]: the Windows program's form (Shot.cs), driven as the tests are. --shot out.png with
        // the ROM anywhere, and --script file: the older form, run in real time (RunScript).
        // --shot ROM 出力.png [手順...] は Windows 版と同じ形（Shot.cs）。--shot 出力.png（ROM はどこでも）と --script は前からの形（RunScript）。
        bool steps=args.Length>2 && args[0]=="--shot" && !args[1].EndsWith(".png",StringComparison.OrdinalIgnoreCase) && !args.Contains("--script");
        string? shot=steps?null:Option("--shot"),script=Option("--script");
        // --smoke-test ROM folder, --manual-shots ROM folder [ja|en] [Light|Dark]: as the Windows program's (SmokeTest.cs, ManualShots.cs).
        // --smoke-test・--manual-shots は Windows 版と同じ使い方（このフォルダの SmokeTest.cs・ManualShots.cs）。
        string? job=steps || args.Length>2 && args[0] is "--smoke-test" or "--manual-shots"?args[0]:null;
        driven=job is not null;
        testing=shot is not null || script is not null || driven;
        input=new(()=>core,()=>paused,surface.SetPressed);
        loader=new ProgramLoader(()=>core,input,()=>paused,()=>ReleaseKeys(),Notify,Draw,AskLoader,AskLoaderText);
        string? problem=null,kept=null;
        if(!testing) {
            AppFolders.Prepare(root);
            settings=HardwareSettings.LoadOrReset(Path.Combine(root,"state","settings.json"),out problem,out kept);
            padConfig=PadConfig.Load(PadConfigPath);
        }
        L.Set(job=="--manual-shots" && args.Length>3?args[3]:job is not null?"ja":settings.Language.Length>0?settings.Language:L.Default);
        padConfig.NameBuiltins();
        audio=ISound.Open();audio.Muted=settings.Muted;audio.Volume=settings.Volume/100f;
        surface.SetModel(settings.Appearance);surface.SetLcd(settings.LcdDotLines,settings.LcdContrast);surface.SetAfterimage(settings.LcdAfterimage && !testing,settings.LcdAfterimageReal);
        Title=TitleOf(settings.Appearance);FontFamily=Paint.Ui;FontSize=13;
        Background=Paint.Solid(Ui.Window);
        if(AppWindow.AppIcon is {} icon)Icon=icon;
        Width=1180;Height=725;MinWidth=640;MinHeight=420;
        // GNOME maximises a window that opens over most of the screen.
        // GNOME は、画面の大半を占めて開くウィンドウを最大化してしまう。
        if(Screens.Primary is {} screen) {
            Width=Math.Min(Width,Math.Floor(screen.WorkingArea.Width/screen.Scaling*0.86));
            Height=Math.Min(Height,Math.Floor(screen.WorkingArea.Height/screen.Scaling*0.86));
        }
        commands=Commands();
        BuildToolbar(commands);
        DockPanel.SetDock(bar,Dock.Top);DockPanel.SetDock(status,Dock.Bottom);
        frame.Children.AddRange([bar,status,surface]);
        Content=frame;
        // Built afresh each time, so its checks and its pause item say what is so now.
        // On the toolbar and the status bar too, as the Windows program's menu was on the whole window.
        // ツールバーとステータスバーでも出す（WinForms 版はウィンドウ全体で出していた）。
        foreach(var on in (Control[])[surface,bar,status]) {
            var menu=new ContextMenu();menu.Opening+=(_,_)=>FillMenu(menu,commands);on.ContextMenu=menu;
        }
        // 画面のキーのクリック：RESET 穴はリセット、SHIFT は押したままにする、ほかはキー入力の待ち行列へ。
        surface.KeyClicked+=(name,_)=>{
            if(core is null || paused)return;
            if(name=="RESET"){Try(ResetPin);return;}
            input.Click(name,false);
        };
        surface.BackgroundDoubleClicked+=CycleView;
        surface.BackgroundDragged+=e=>{if(view!=WindowView.Normal)BeginMoveDrag(e);};
        // A frameless view is kept where it was moved to (the Windows program saved it at the end of every move).
        // 枠のない表示は、動かした先を覚える（WinForms 版は移動のたびに保存していた）。
        moved.Tick+=(_,_)=>{moved.Stop();if(view!=WindowView.Normal){RememberView();SaveSettings();}};
        PositionChanged+=(_,_)=>{if(view==WindowView.Normal)return;moved.Stop();moved.Start();};
        surface.EdgeDragged+=StartSizing;
        // A file dropped on the window loads as "Load program" does.
        DragDrop.SetAllowDrop(this,true);
        AddHandler(DragDrop.DragOverEvent,(_,e)=>e.DragEffects=e.DataTransfer.TryGetFiles() is not null?DragDropEffects.Copy:DragDropEffects.None);
        AddHandler(DragDrop.DropEvent,(_,e)=>{if(e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath() is string path){Activate();_=Drop(path);}});
        // Before the window's own handling: Tab would move the focus off the case.
        // ウィンドウ自身の処理より先に受ける（Tab はフォーカスを本体の絵から動かしてしまう）。
        AddHandler(KeyDownEvent,OnPcKeyDown,RoutingStrategies.Tunnel);
        KeyUp+=(_,e)=>{downKeys.Remove(e.Key);input.Unhold(new(e.Key));};TextInput+=OnPcText;
        Deactivated+=(_,_)=>{input.UnholdAll();downKeys.Clear();};
        Closing+=OnClosing;
        // Windows' own messages:
        // - a device plugged in or pulled out: the pads are looked for again, so that the chosen one is found even
        //   while another is in use, as the Windows program did on WM_DEVICECHANGE;
        // - the session ending (log off, shut down) or the installer's Restart Manager closing the program: Avalonia
        //   neither closes the window nor saves on these, so the RAM, state and settings are saved when asked, and
        //   the window is closed (saving again) once the end is sure, as the Windows program's FormClosing did.
        // Windows のメッセージ：機器の抜き差しではコントローラーを探し直す（WinForms 版の WM_DEVICECHANGE と同じ）。
        // セッションが終わるとき（ログオフ・シャットダウン）や、インストーラー（Restart Manager）がこのプログラムを閉じるときは、Avalonia はウィンドウを閉じず
        // 保存もしないので、聞かれた時点で RAM・状態・設定を保存し、終わりが決まったらウィンドウを閉じる（WinForms 版の FormClosing と同じ）。
        if(OperatingSystem.IsWindows())Win32Properties.AddWndProcHookCallback(this,(IntPtr _,uint message,IntPtr wParam,IntPtr _,ref bool _)=>{
            const uint WM_DEVICECHANGE=0x219,WM_QUERYENDSESSION=0x11,WM_ENDSESSION=0x16;
            if(message==WM_DEVICECHANGE)padRescanAt=clock.Elapsed.TotalSeconds+0.5;
            else if(message==WM_QUERYENDSESSION)SaveAtEnd();
            // Saved once more, without the question a failed save asks at Close: nobody may be there to answer it.
            // もう一度保存し、閉じるときの保存の失敗の質問は出さない（答える人がいないかもしれない）。
            else if(message==WM_ENDSESSION && wParam!=IntPtr.Zero){SaveAtEnd();closing=true;Close();}
            return IntPtr.Zero;
        });
        Closed+=(_,_)=>{
            timer.Stop();foreach(var w in windows.Values.ToArray())w.Close();CloseCom();audio.Dispose();core?.Dispose();
            // The new one starts once this one has saved and let go of the machine's files.
            // Started with the same arguments (a ROM given on the command line, say), as the Windows program's Application.Restart did.
            // 同じ引数で起動し直す（コマンドラインで渡した ROM など。WinForms 版の Application.Restart と同じ）。
            if(startAfterClose is string program)try{var start=new ProcessStartInfo(program){UseShellExecute=false};foreach(var a in Program.Args)start.ArgumentList.Add(a);start.Environment[Program.Restarted]="1";Process.Start(start);}catch(Exception){}
        };
        // The machine runs between frames too, for the keys and the sound.
        timer.Tick+=(_,_)=>{Advance();if(clock.Elapsed.TotalSeconds-frameAt>0.1)Draw();};
        Opened+=async (_,_)=>{
            surface.Focus();
            string? rom=job is not null?args[1]:args.FirstOrDefault(a=>!a.StartsWith('-') && a!=shot && a!=script);
            string? splitProblem=null;
            if(rom is null)await Try(()=>{rom=StartRom(root,settings,out splitProblem);return Task.CompletedTask;});
            if(problem is not null)await Ask.Message(this,HardwareSettings.StartNote(problem,kept,settings.Unread));
            if(rom is not null)await Try(()=>{SwitchRom(rom,!testing);return Task.CompletedTask;});else Notify(L.T($"ROM を {Path.Combine(root,"rom")} に置くか、「ROMを開く」で選んでください。",$"Put a ROM in {Path.Combine(root,"rom")}, or choose one with Open ROM."));
            if(splitProblem is not null)Notify(L.T("分割された ROM をつなげません: ","Cannot join the split ROM: ")+splitProblem);
            Topmost=settings.TopMost && !testing;
            if(job is not null){_=job switch{"--smoke-test"=>SmokeTest.Run(this,args[2]),"--shot"=>Shot.Run(this,args[2],args[3..]),_=>ManualShots.Run(this,args[2])};return;}
            timer.Start();NextFrame();
            if(!testing)await RestoreView();
            // Once a day at most, in the background; nothing is said if it fails.
            // 1日に1回まで、裏で新しい版を確認する（失敗しても何も言わない）。
            if(!testing && settings.CheckUpdates && DateTime.UtcNow-settings.UpdateCheckedAt>=TimeSpan.FromDays(1))_=CheckForUpdate(false);
            if(testing)_=RunScript(shot,script);
        };
    }
    /// <summary>ウィンドウのタイトル：外観の機種名と、このアプリの版。</summary>
    static string TitleOf(string model)=>$"{model} Emulator v{Version} | PokeComG850";

    // --- Commands ----------------------------------------------------------------
    // One list for the toolbar and the right-click menu, so the two cannot differ.
    // ツールバーと右クリックのメニューは同じ一覧から作る（食い違わないように）。
    sealed record Command(string Text,string Icon,Action Action,bool Pause=false);
    readonly Command[] commands;
    Command[] Commands()=>[
        new(L.T("ROMを開く","Open ROM"),Icons.OpenFolder,()=>_=OpenRom()),new(L.T("プログラム読込","Load program"),Icons.Import,()=>_=LoadFile()),
        new(L.T("プログラム書出","Save program"),Icons.Export,()=>_=SaveProgram()),new(L.T("一時停止","Pause"),Icons.Pause,TogglePause,true),
        new(L.T("ステータス保存","Save state"),Icons.Save,()=>_=SaveState()),new(L.T("ステータス読込","Load state"),Icons.Load,()=>_=LoadState()),
        new(L.T("設定","Settings"),Icons.Settings,ShowSettings),new(L.T("画面","Display"),Icons.Display,ShowDisplay),
        new(L.T("文字入出力","Text I/O"),Icons.Text,ShowText),new(L.T("コントローラー","Controller"),Icons.Game,ShowPad),new(L.T("オールリセット","All Reset"),Icons.Reset,()=>Try(AllReset)),
        new(L.T("デバッグ","Debug"),Icons.Bug,ShowDebugger),new(L.T("使い方","Help"),Icons.Help,()=>_=Try(Help))];
    Button Tool(string text,string icon,Action action,out TextBlock label,out Viewbox picture) {
        label=new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center};picture=(Viewbox)Ui.Icon(icon,16,Ui.Accent);
        var button=new Button{Content=Ui.Row(picture,label),Focusable=false,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(9,6),Margin=new Thickness(0,0,2,0)};
        button.Click+=(_,_)=>{ReleaseKeys(true);action();};return button;
    }
    void BuildToolbar(Command[] commands) {
        foreach(var c in commands) {
            bar.Children.Add(Tool(c.Text,c.Icon,c.Action,out var label,out var picture));
            if(c.Pause){pauseText=label;pauseIcon=picture;}
        }
        updateNotice=Tool("",Icons.Download,()=>_=OpenUpdate(),out _,out _);updateNotice.IsVisible=false;bar.Children.Add(updateNotice);
    }
    void ShowPause() {
        if(pauseText is null || pauseIcon is null)return;
        pauseText.Text=paused?L.T("再開","Resume"):L.T("一時停止","Pause");
        var now=(Viewbox)Ui.Icon(paused?Icons.Play:Icons.Pause,16,Ui.Accent);var child=now.Child;now.Child=null;pauseIcon.Child=child;
    }
    /// <summary>右クリックのメニューを作る：ツールバーと同じ操作、データフォルダ、速度、ウィンドウの表示、常に手前、最小化・終了。</summary>
    void FillMenu(ContextMenu menu,Command[] commands) {
        MenuItem Item(string text,string? icon,Action action,bool? isChecked=null) {
            var item=new MenuItem{Header=text};
            if(icon is not null)item.Icon=Ui.Icon(icon,15);
            if(isChecked is bool on){item.ToggleType=MenuItemToggleType.CheckBox;item.IsChecked=on;}
            item.Click+=(_,_)=>{ReleaseKeys(true);action();};return item;
        }
        MenuItem Sub(string text,string icon,IEnumerable<MenuItem> items){var m=new MenuItem{Header=text,Icon=Ui.Icon(icon,15)};foreach(var i in items)m.Items.Add(i);return m;}
        menu.Items.Clear();
        if(available is not null)menu.Items.Add(Item(L.T($"新しいバージョン {available.Tag}",$"New version {available.Tag}"),Icons.Download,()=>_=OpenUpdate()));
        foreach(var c in commands)menu.Items.Add(c.Pause?Item(paused?L.T("再開","Resume"):c.Text,paused?Icons.Play:c.Icon,c.Action):Item(c.Text,c.Icon,c.Action));
        menu.Items.Add(Item(L.T("新しいバージョンを確認...","Check for a new version..."),Icons.Download,()=>_=CheckForUpdate(true)));
        menu.Items.Add(Item(L.T("機械語の領域...","Machine-code area..."),Icons.Code,()=>Try(ShowMachineCode)));
        menu.Items.Add(Item(L.T("11ピン通信（SIO）...","11-pin SIO..."),Icons.Serial,()=>Try(ShowSio)));
        menu.Items.Add(Item(L.T("データフォルダを開く","Open the data folder"),Icons.Folder,()=>Try(()=>Ui.Launch(AppFolders.Prepare(root)))));
        menu.Items.Add(Sub(L.T("速度","Speed"),Icons.Speed,Speeds.Select((s,i)=>Item(s,null,()=>SetSpeed(i),speedIndex==i))));
        menu.Items.Add(new Separator());
        menu.Items.Add(Sub(L.T("ウィンドウの表示","Window"),Icons.View,((WindowView[])[WindowView.Normal,WindowView.Body,WindowView.Screen]).Select(v=>Item(v switch{WindowView.Normal=>L.T("通常（タイトル・ボタンを表示）","Normal (title and buttons)"),WindowView.Body=>L.T("本体だけ","Case only"),_=>L.T("画面だけ","Screen only")},null,()=>SetView(v),view==v))));
        menu.Items.Add(Item(L.T("常に手前に表示","Always on top"),null,()=>{settings=settings with{TopMost=!settings.TopMost};Topmost=settings.TopMost;SaveSettings();},settings.TopMost));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.T("最小化","Minimize"),Icons.Minimize,()=>WindowState=WindowState.Minimized));
        menu.Items.Add(Item(L.T("終了","Exit"),Icons.Close,Close));
    }
    // An error is said in a message; on a test run (--shot, --script), on the standard error instead, with exit code 1.
    // エラーはメッセージで知らせる。試験の起動（--shot・--script）では、標準エラーに書いて終了コードを 1 にする。
    async void Try(Action action)=>await Try(()=>{action();return Task.CompletedTask;});
    async Task Try(Func<Task> action) {
        try{await action();}
        catch(OperationCanceledException ex){Notify(ex.Message);}
        catch(Exception ex){if(testing){Console.Error.WriteLine("PC-G850: "+ex.Message);Environment.ExitCode=1;return;}await Ask.Message(this,ex.Message);}
    }
    void SaveSettings(){if(testing)return;try{settings.Save(Path.Combine(root,"state","settings.json"));}catch(Exception ex){Notify(ex.Message);}}
    /// <summary>メッセージをステータスバーに5秒間出す。</summary>
    void Notify(string text){notice=text;noticeUntil=clock.Elapsed.TotalSeconds+5;statusKey=default;ShowStatus();}
    void SetSpeed(int index){speedIndex=index;audio.Flush();statusKey=default;ShowStatus();}
    void TogglePause(){paused=!paused;ShowPause();ReleaseKeys();audio.Flush();Draw();}
    /// <summary>キーを離す。keepQueue なら PC のキーの記録だけを消し、待ち行列（貼り付けの残り）は続ける。</summary>
    void ReleaseKeys(bool keepQueue=false) {
        if(keepQueue){input.UnholdAll();downKeys.Clear();charRepeats=false;return;}
        downKeys.Clear();charRepeats=false;
        if(input.Queue.Count>0)Notify(L.T("入力の残り（貼り付けの途中など）を取り消しました。","The keys still to be typed (a paste) were dropped."));
        // Machine code waiting for its typed reservation goes too: the machine may be another one by the time the queue is empty.
        // 確保の打ち込みを待っている機械語もやめる（待ち行列が空になる頃には、別の本体になっていることがある）。
        if(loader.Drop() is {} name)Notify(L.T($"機械語の領域の確保が途中で止まったため、{name} は読み込みませんでした。",$"Reserving the machine-code area was interrupted, so {name} was not loaded."));
        input.Clear();surface.ReleaseKeys();
    }
    /// <summary>RESET 穴：RAM を保存してから CPU を再起動する（RAM は消さない。ROM が初期化するかを聞くことがある）。</summary>
    void ResetPin() {
        if(core is null)return;
        ReleaseKeys();SavePersistent();core.Reset();audio.Flush();
        core.Run(core.ClockHz/2);fault=false;Draw();
    }
    /// <summary>オールリセット：状態を別のファイルに残してからリセットし、ROM の確認画面（MEMORY CLEAR O.K.?）を出す。</summary>
    void AllReset() {
        if(core is null)return;
        ReleaseKeys();SavePersistent();
        if(!testing)core.Save(Path.Combine(root,"state","before-reset-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".g850state"));
        core.Reset();audio.Flush();core.Run(core.ClockHz);paused=false;ShowPause();Draw();
        Notify(L.T("オールリセット: 画面の Y／N で、メモリを消去するか選んでください。","All reset: answer Y/N on the screen to choose whether to clear the memory."));
    }
    // A Task, not async void: Try catches what Ui.Launch throws (no xdg-open on the system), which an
    // async void would hand to the dispatcher and end the program with.
    // async void でなく Task にする（xdg-open がないときの Ui.Launch の例外を Try が受ける。async void だとプログラムごと落ちる）。
    async Task Help() {
        string manual=Path.Combine(programRoot,"manual",L.En?"index_en.html":"index.html");
        if(File.Exists(manual)){Ui.Launch(manual);return;}
        await Ask.Message(this,L.En?HelpEnglish:HelpJapanese,L.T($"使い方 / PC-G850系・PC-E200系・PC-G813・PC-G815 v{Version}",$"Help / PC-G850, PC-E200 series, PC-G813 and PC-G815 v{Version}"));
    }
    // The Windows program's help (src/desktop/Program.cs), for a copy without its manual folder.
    // manual フォルダのないときの使い方（Windows 版と同じ文）。
    const string HelpJapanese="初回：「MEMORY CLEAR O.K.?」が出たら Y\nRUNモード：1+2 → Enter\nBASIC キー（PCのF1）で RUN ⇔ PRO\nプログラム：PROで 10 PRINT 123 → Enter、RUNで RUN → Enter\n\nPCのキー：Esc=ON/BREAK、F1=BASIC、F2=TEXT、F3/Home=CLS、F4=2ndF、F5=ANS、F6=CONST、F7=MDF、F8=カナ、F9=CAPS、Delete=DEL（SHIFT+INS）\nSHIFTをクリックすると次のキーまで保持します。\n\n文字入出力：LCD文字のコピー／クリップボードからキー入力\nCtrl+C：文字入出力 / Ctrl+V：直接貼り付け / Ctrl+D：デバッグ\nプログラム読込：BASIC（どの行も行番号つきのテキスト）は RAM へ直接入れます（RUN か PRO モードで。今のプログラムと置き換え）。機械語は、.bin は番地を聞いて、.hex（Intel HEX）はファイルの番地へ書き込みます。.c と .asm（本体の C・アセンブラのソース）は TEXT に入れます。ほかのテキストはキー入力として送ります。ウィンドウへのドラッグ＆ドロップでも読み込めます。\n機械語が機械語の領域（0100〜、モニタの USER）の外にかかるときは、先に確保するかを聞きます。右クリックのメニューの「機械語の領域...」でも大きさを決められます。\n「読み込んだら実行する」に印を付けると、BASIC は RUN、機械語は CALL を打ちます（CALL する番地は、分からなければ中身から推定して聞きます）。種類ごとにするかどうかは「設定」で選べます。\n11ピン通信：右クリックのメニューの「11ピン通信（SIO）...」で、TEXT の Sio、モニタの R・W、OPEN \"COM:\" の相手になります。\nプログラム書出：RAM の BASIC のプログラムをテキストで保存します。\nRAM（32KB）と状態は ROM ごとに、5秒ごと・電源OFF・終了時に保存します。\nRESET穴とオールリセットは ROM の「MEMORY CLEAR O.K.?」を出します。N でメモリを残せます。\n\nPC-E200系（E200・E220・G802）、PC-G813、PC-G815 の ROM も開けます。外観は「設定」で、ROM が動かす液晶の作りに合うものから選び、ROM ごとに覚えます（ROM のない機種の外観は写真から描いたもの）。\nPCのキーは、G850 と同じ位置のキーに当たります（例：E220 では F1 が CAL、F2 が BASIC）。";
    const string HelpEnglish="First run: answer Y to \"MEMORY CLEAR O.K.?\"\nRUN mode: 1+2 → Enter\nThe BASIC key (F1 on the PC) switches RUN / PRO\nProgram: in PRO, 10 PRINT 123 → Enter; in RUN, RUN → Enter\n\nPC keys: Esc=ON/BREAK, F1=BASIC, F2=TEXT, F3/Home=CLS, F4=2ndF, F5=ANS, F6=CONST, F7=MDF, F8=KANA, F9=CAPS, Delete=DEL (SHIFT+INS)\nClicking SHIFT holds it for the next key.\n\nText I/O: copy LCD text / type from the clipboard\nCtrl+C: Text I/O / Ctrl+V: paste directly / Ctrl+D: Debug\nLoad program: a BASIC program (text, every line numbered) goes straight into RAM (at the RUN or PRO prompt; it replaces the program). Machine code is written to RAM: a .bin at the address you give, a .hex (Intel HEX) at the addresses in the file. A .c or .asm (a source for the machine's C or assembler) goes into TEXT. Other text is typed in as keys. A file dropped on the window loads too.\nMachine code that reaches past the machine-code area (0100-, the monitor's USER) is offered the area first. \"Machine-code area...\" in the right-click menu sets its size too.\nWith \"Run after loading\" checked, RUN is typed for BASIC and CALL for machine code (where to CALL, when not known, is guessed from its bytes and asked). Settings chooses this for each kind.\n11-pin SIO: \"11-pin SIO...\" in the right-click menu plugs a PC into TEXT's Sio, the monitor's R and W, and OPEN \"COM:\".\nSave program: the BASIC program in RAM is saved as text.\nThe RAM (32KB) and the state are saved for each ROM every 5 s, at power off and at exit.\nThe RESET hole and All Reset bring up the ROM's \"MEMORY CLEAR O.K.?\"; N keeps the memory.\n\nPC-E200 series (E200, E220, G802), PC-G813 and PC-G815 ROMs open too. In Settings, choose a case made for the glass the ROM drives; the choice is kept for each ROM (the looks of models with no ROM here are drawn from photos).\nThe PC keys reach the keys in the G850 places (on the E220, F1 is CAL and F2 is BASIC).";
    static FilePickerFileType RomType=>Ui.Type(L.T("PC-G850系・PC-E200系・PC-G813・PC-G815 の ROM","PC-G850, PC-E200 series, PC-G813 or PC-G815 ROM"),"*.rom","*.bin");
    static FilePickerFileType SplitRomType=>Ui.Type(L.T("頁ごとに分かれた ROM の1枚（rom00.txt など）","One bank of a split ROM (rom00.txt ...)"),"rom*.txt","rom*.ihx","rom*.hex","rom*.bin","bank*.bin");
    Task OpenRom()=>Try(async ()=>{
        if(await Ui.OpenFile(this,Path.Combine(root,"rom"),RomType,SplitRomType) is not string path)return;
        OpenRomFile(path);
    });
    // A file dropped on the window, as the Windows version: a state (.g850state) is loaded, a ROM (.rom) opened,
    // anything else goes to "Load program" (which refuses the kinds it does not know).
    // ウィンドウに落としたファイル（Windows 版と同じ）：状態（.g850state）は読み込み、ROM（.rom）は開く。ほかは「プログラム読込」へ。
    internal Task Drop(string path) {
        string extension=Path.GetExtension(path).ToLowerInvariant();
        if(extension==".g850state")return Try(()=>{LoadStateFile(path);Notify(L.T($"状態を読み込みました: {Path.GetFileName(path)}",$"Loaded the state {Path.GetFileName(path)}."));return Task.CompletedTask;});
        if(extension==".rom")return Try(()=>{OpenRomFile(path);Notify(L.T($"ROM を開きました: {Path.GetFileName(path)}",$"Opened the ROM {Path.GetFileName(path)}."));return Task.CompletedTask;});
        return Load(path,settings.LoadRun);
    }
    void OpenRomFile(string path){SwitchRom(path,!testing);settings=settings with{RomFile=core!.RomPath};SaveSettings();}
    void LoadStateFile(string path) {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        ReleaseKeys();SavePersistent();core.Load(path);
        audio.Flush();surface.Redraw();Draw();
    }
    static FilePickerFileType StateType=>Ui.Type(L.T("PC-G850系・PC-E200系 state","PC-G850 or PC-E200 series state"),"*.g850state");
    Task SaveState()=>Try(async ()=>{
        if(core is null)return;
        ReleaseKeys();
        if(await Ui.SaveFile(this,null,CurrentLook+".g850state","g850state",StateType) is string path){core.Save(path);Notify(L.T("保存しました: ","Saved: ")+path);}
    });
    Task LoadState()=>Try(async ()=>{
        if(core is null)return;
        ReleaseKeys();
        if(await Ui.OpenFile(this,null,StateType) is not string path)return;
        LoadStateFile(path);
    });

    // --- Windows -------------------------------------------------------------------
    // Modeless, one of each: opened again, it comes to the front.
    T ShowWindow<T>(string key,Func<T> create) where T : Window {
        if(windows.TryGetValue(key,out var open)){if(open.WindowState==WindowState.Minimized)open.WindowState=WindowState.Normal;open.Activate();return (T)open;}
        var window=create();windows[key]=window;window.Closed+=(_,_)=>windows.Remove(key);
        // Not owned by the case-only and screen-only windows, or they would hide with it.
        window.Show(this);return window;
    }
    void ShowSettings() {
        var w=ShowWindow("settings",()=>new SettingsWindow(settings,core?.Family??PocketLayout.Family.G850,CurrentLook));
        w.Apply=async edit=>{try{ReleaseKeys();ApplySettings(edit(settings));return true;}catch(Exception ex){await Ask.Message(w,ex.Message);return false;}};
    }
    void ShowDisplay() {
        var w=ShowWindow("display",()=>new DisplayWindow());
        w.LcdChanged=SetLcd;w.ViewChanged=SetView;
        w.AfterimageChanged=(on,real)=>{settings=settings with{LcdAfterimage=on,LcdAfterimageReal=on?real:settings.LcdAfterimageReal};surface.SetAfterimage(on && !testing,real);SaveSettings();};
        w.Closed+=(_,_)=>SaveSettings();
        w.Sync(surface.RealLcd,surface.Contrast,view,settings.LcdAfterimage,settings.LcdAfterimageReal);
    }
    void SetLcd(bool real,int contrast){surface.SetLcd(real,contrast);settings=settings with{LcdDotLines=surface.RealLcd,LcdContrast=surface.Contrast};if(!windows.ContainsKey("display"))SaveSettings();}
    void ShowText()=>ShowWindow("text",()=>new TextWindow(()=>core?.ScreenText()??"",input.Paste));
    void ShowDebugger()=>ShowWindow("debug",()=>new DebugWindow(()=>core));
    /// <summary>設定を適用する。言語・テーマが変われば再起動する。</summary>
    void ApplySettings(HardwareSettings next) {
        bool restart=next.Language!=settings.Language || next.Theme!=settings.Theme;
        settings=next;
        // The look chosen is kept for the open ROM.
        // 選んだ外観は、開いている ROM の外観として覚える。
        if(core is not null)settings=settings.WithLook(core.Hash,settings.AppearanceOf(core.Family));
        if(restart && !testing) {
            SaveSettings();
            // One flag, not a handler per request: a close called off (the state could
            // not be saved) must not leave starts behind for a later close.
            // 再起動は旗1つで持つ（閉じるのを取り消したあと、あとで閉じたときに起動しないように）。
            startAfterClose=Environment.ProcessPath;
            Close();return;
        }
        SaveSettings();
        SetAppearance(CurrentLook);
        surface.SetLcd(settings.LcdDotLines,settings.LcdContrast);
        Topmost=settings.TopMost;audio.Muted=settings.Muted;audio.Volume=settings.Volume/100f;
        statusKey=default;previous=clock.Elapsed.TotalSeconds;Draw();
    }
    /// <summary>開いている ROM の外観（HardwareSettings.LookFor）。</summary>
    string CurrentLook=>core is null?settings.Appearance:settings.LookFor(core.Hash,core.Family,core.SuggestedAppearance);
    void SetAppearance(string model) {
        double zoom=surface.Zoom;
        surface.SetModel(model);Title=TitleOf(model);
        if(view!=WindowView.Normal)_=Settle(zoom,null);
    }

    // --- A new version ---------------------------------------------------------------
    // As the Windows program: the automatic check is quiet and passes over a skipped version; one asked for from the menu always answers.
    // Windows 版と同じ：自動の確認は黙って行い、通知しないことにした版は知らせない。メニューからの確認は、いつも答えを出す。
    /// <summary>新しい版を確認する。新しければツールバーとメニューに知らせる（手動の確認なら、お知らせも開く）。</summary>
    /// <param name="manual">メニューから確認したか（結果やエラーも表示する）</param>
    async Task CheckForUpdate(bool manual) {
        Release? release;
        try{release=await UpdateCheck.FetchAsync();}
        catch(Exception ex){if(manual)await Ask.Message(this,L.T("新しいバージョンを確認できませんでした。\n","Could not check for a new version.\n")+ex.Message);return;}
        settings=settings with{UpdateCheckedAt=DateTime.UtcNow};SaveSettings();
        if(release is null || !UpdateCheck.IsNewer(release)) {
            if(manual)await Ask.Message(this,L.T($"最新のバージョンです（{UpdateCheck.Current}）。",$"This is the latest version ({UpdateCheck.Current})."));
            return;
        }
        if(!manual && release.Tag==settings.SkippedUpdate)return;
        available=release;
        if(updateNotice?.Content is StackPanel row && row.Children[1] is TextBlock label){label.Text=L.T($"新しいバージョン {release.Tag}",$"New version {release.Tag}");updateNotice.IsVisible=true;}
        if(manual)await OpenUpdate();
    }
    /// <summary>新しい版のお知らせを開く。入れ終えたら新しいものを起動し直し、「通知しない」なら次から知らせない。</summary>
    async Task OpenUpdate() {
        if(available is null)return;
        var w=new UpdateWindow(available,UpdateCheck.Way(available,programRoot),programRoot);await w.ShowDialog(this);
        // The new installer is up (Windows): this copy saves its state and gets out of its way.
        // 新しいインストーラーが動いた（Windows）ので、このエミュレータは状態を保存して終わる。
        if(w.Started){Close();return;}
        if(w.Updated) {
            // The new program is in place: this one saves its state, then starts it.
            // 新しいプログラムが入ったので、状態を保存して終わってから、それを起動する。
            startAfterClose=Path.Combine(programRoot,"PC-G850");
            Close();return;
        }
        if(!w.Skip)return;
        settings=settings with{SkippedUpdate=available.Tag};SaveSettings();available=null;updateNotice!.IsVisible=false;
    }

    // --- The machine ---------------------------------------------------------------
    /// <summary>自動保存の状態ファイル（ROM ごと）。</summary>
    string AutoSavePath(Core of)=>Path.Combine(root,"state",$"{of.Hash}.g850state");
    /// <summary>内蔵 RAM を保存するフォルダ（ROM ごと）。</summary>
    string MemoryDirectory(Core of)=>Path.Combine(root,"state","memory",of.Hash);
    /// <summary>閉じ終わったら起動するプログラム（言語・テーマの変更や更新のあと。なければ null）。</summary>
    string? startAfterClose;
    /// <summary>ROM ファイルらしい大きさか（16KB の頁を並べたもの。先頭に 64 バイトが付いていてもよい）。</summary>
    static bool RomSized(string path) {long n=new FileInfo(path).Length;return n>=0x4000 && n<=64*0x4000+64 && n%0x4000 is 0 or 64;}
    /// <summary>起動時に開く ROM：「ROMを開く」で最後に開いたもの、なければ rom フォルダの ROM（Windows 版の StartRom と同じ）。</summary>
    /// <param name="splitProblem">rom フォルダの分割された ROM をつなげなかったわけ（なければ null。ほかの ROM は探す）</param>
    static string? StartRom(string root,HardwareSettings s,out string? splitProblem) {
        splitProblem=null;
        if(s.RomFile.Length>0 && File.Exists(s.RomFile))return s.RomFile;
        string directory=Path.Combine(root,"rom");
        // Pages dumped one by one (g800's rom00.bin ...) are joined into joined.rom beside them; the pages are not ROMs.
        // 頁ごとの ROM（g800 の rom00.bin …）は、横に joined.rom としてつなぐ。頁のファイルは候補にしない。
        if(SplitRom.TryJoin(directory,out string? problem) is null)splitProblem=problem;
        var candidates=Directory.Exists(directory)?Directory.GetFiles(directory).Where(x=>x.EndsWith(".rom",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)).Where(x=>!SplitRom.IsPart(x)).Where(RomSized).ToArray():[];
        // The newest model first (PC-G850VS.ROM, PC-G850V.ROM, PC-G850S.ROM, PC-G850.ROM), else the first by name in
        // character-code order: as pokecom-g850 and the VS Code extension's g850 pick.
        // 新しい機種から（PC-G850VS.ROM、PC-G850V.ROM、PC-G850S.ROM、PC-G850.ROM）、なければ名前の文字コードの順で最初（pokecom-g850、VS Code 拡張の g850 と同じ）。
        string[] preferred=["PC-G850VS.ROM","PC-G850V.ROM","PC-G850S.ROM","PC-G850.ROM"];
        int Rank(string x){int i=Array.FindIndex(preferred,p=>p.Equals(Path.GetFileName(x),StringComparison.OrdinalIgnoreCase));return i<0?preferred.Length:i;}
        return candidates.OrderBy(Rank).ThenBy(x=>Path.GetFileName(x),StringComparer.Ordinal).FirstOrDefault();
    }
    /// <summary>保存するもの：内蔵 RAM と、自動保存の状態。</summary>
    List<PersistentWriter.Item> PersistentItems()=>[core!.InternalItem(MemoryDirectory(core)),core.StateItem(AutoSavePath(core))];
    /// <summary>内蔵 RAM と状態を保存する（その場で書く。失敗は例外）。</summary>
    void SavePersistent(){if(core is not null && !testing)writer.WriteNow(PersistentItems());}
    /// <summary>ROM を開き直す（今のコアは RAM などを保存してから破棄する）。</summary>
    /// <param name="restore">保存してある RAM と状態を復元するか</param>
    void SwitchRom(string path,bool restore) {
        var next=new Core(path);
        // The saved RAM goes into the new machine before it takes over; then the
        // machine starts from the reset, as the real one does with its RAM kept.
        // 保存した RAM は、差し替える前に新しいコアへ読む。読めなければ、それまでのコアのまま。
        // A RAM file that cannot be read is kept under another name (.bad-date) and the machine starts without it:
        // left in place, it would stop this ROM from opening at every start. If it cannot be moved, nothing changes
        // (the autosave would write over it).
        // 読めない RAM のファイルは別名（.bad-日時）で残し、それなしで起動する（そのままだと、この ROM が毎回開けない）。
        // 別名にできなければ、それまでのとおり（自動保存が上書きするため）。
        string ramProblem="";
        try {
            if(core is not null){ReleaseKeys();SavePersistent();loader.Drop();}
            if(restore && !testing) {
                try {next.LoadMemory(MemoryDirectory(next));}
                catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException) {
                    string ram=Core.InternalFile(MemoryDirectory(next)),aside=ram+".bad-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    bool moved;
                    try {File.Move(ram,aside,true);moved=true;} catch(Exception) {moved=false;}
                    if(!moved)throw;
                    ramProblem=L.T("保存RAMを読めなかったため、RAMを初期化して起動します。\n","Could not read the saved RAM, starting with a cleared RAM.\n")+ex.Message
                        +L.T($"\n元のファイルは {Path.GetFileName(aside)} として残しました。",$"\nThe file was kept as {Path.GetFileName(aside)}.");
                }
                next.Reset();
            }
        } catch {next.Dispose();throw;}
        core?.Dispose();core=next;surface.Core=core;audio.Flush();Keyboard.EqualsOnL=core.EqualsOnL;Keyboard.PowerOnSqrt=core.PowerOnSqrt;
        // The PC stays plugged into the new machine. PC はつないだまま。
        if(sioWanted)core.SioConnected=true;
        // The look follows the ROM's family (PC-G850 or PC-E200 series).
        // 外観は ROM の系統（PC-G850 系か PC-E200 系）に合わせる。
        SetAppearance(CurrentLook);
        paused=fault=false;ShowPause();statusKey=default;
        if(ramProblem.Length>0)_=Ask.Message(this,ramProblem);
        if(restore && !testing) {
            // The snapshot resumes where the machine was, when it is at least as new as the RAM file.
            // 自動保存の状態は、RAM のファイル以上に新しいときだけ復元する（続きから動く）。
            string snapshot=AutoSavePath(core),ram=Core.InternalFile(MemoryDirectory(core));
            if(File.Exists(snapshot) && (!File.Exists(ram) || File.GetLastWriteTimeUtc(snapshot)>=File.GetLastWriteTimeUtc(ram))) {
                try {core.Load(snapshot);}
                catch(Exception ex) {
                    // The file is kept under another name (.bad-date) first: the autosave would write over it within seconds.
                    // 先にファイルを別名（.bad-日時）で残す（自動保存が数秒で上書きする）。
                    string aside=snapshot+".bad-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    try {File.Move(snapshot,aside,true);} catch(Exception) {aside="";}
                    _=Ask.Message(this,L.T("状態を復元できなかったため、保存RAMから起動します。\n","Could not restore the snapshot, starting from the saved RAM.\n")+ex.Message
                        +(aside.Length>0?L.T($"\n元のファイルは {Path.GetFileName(aside)} として残しました。",$"\nThe file was kept as {Path.GetFileName(aside)}."):""));
                }
            }
        }
        core.Run(core.ClockHz/2);
        Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);previous=clock.Elapsed.TotalSeconds;
        surface.Redraw();Draw();
    }
    void NextFrame()=>RequestAnimationFrame(_=>{if(!IsVisible)return;Advance();Draw();NextFrame();});
    /// <summary>経過時間の分だけ本体を進め、音声と自動保存を行う。</summary>
    void Advance() {
        double now=clock.Elapsed.TotalSeconds,elapsed=Math.Clamp(now-previous,0,0.1);previous=now;
        if(core is null || paused)return;
        try {
            PollPad(now);
            // At 1x the pace follows the sound, so nothing buffered for it is ever cut (AudioPace).
            double rate=Rates[speedIndex];if(rate==1)rate=audio.Pace();
            RunCycles((int)(elapsed*core.ClockHz*rate));
            audio.Submit(soundBuffer,Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length));
            bool off=core.Off;
            // A round that finds the last write still going is owed, and tried again on the next tick.
            if(!testing && (saveOwed || now-lastSaved>=5 || (off && !lastOff))){saveOwed=writer.Busy || !writer.Start(PersistentItems());if(!saveOwed)lastSaved=now;}
            lastOff=off;
        } catch(Exception ex) {
            // A fault stops the machine with one message, not one a frame.
            paused=true;ShowPause();ReleaseKeys();
            if(!fault){fault=true;_=Ask.Message(this,ex.Message,L.T("実行停止","Execution stopped"));}
        }
    }
    /// <summary>本体を cycles サイクル進め、確保を待つ機械語を書き込み、SIO で本体が送ったものをためる。</summary>
    void RunCycles(int cycles) {
        if(core is null)return;
        input.Run(cycles);if(loader.Pending)loader.Finish();
        if(sioWanted) {
            var got=core.SioReceive();sioReceived.AddRange(got);
            // A COM port in place of the PC (SioComBridge): what the machine sent goes out, what came in goes to it.
            // PC の代わりの COM ポート（SioComBridge）：本体が送ったものを出し、入ってきたものを本体へ渡す。
            if(com is not null){com.Send(got);var came=com.Take();if(came.Length>0)core.SioSend(came);}
        }
    }
    // The 11-pin SIO's PC end (SioWindow): plugged in by the user, not kept in the settings (CTS up
    // would also answer the printer's ACK). What the machine sends is kept here until cleared.
    // 11 ピンの SIO の PC の側（SioWindow）。設定には残さない（CTS を上げたままだと、プリンタの ACK にも答えてしまう）。本体が送ったものはここにためる。
    bool sioWanted;
    readonly List<byte> sioReceived=[];
    void SetSio(bool on){if(core is null)return;core.SioConnected=on;sioWanted=on;if(!on)CloseCom();statusKey=default;ShowStatus();}
    void ShowSio()=>ShowWindow("sio",()=>new SioWindow(()=>core,()=>core?.SioConnected??false,SetSio,()=>sioReceived,()=>com,OpenCom,CloseCom));
    // The COM port that stands for the PC on the 11 pins (a real machine on the far end, say); it takes the
    // machine's Format when opened.
    // 11 ピンに PC の代わりにつなぐ COM ポート（先に実機など）。開いたときの本体の Format に合わせる。
    SioComBridge? com;
    SioComBridge OpenCom(string name,int? speed) {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        CloseCom();
        if(!sioWanted)SetSio(true);
        com=new SioComBridge(name,core,speed);
        statusKey=default;ShowStatus();
        return com;
    }
    void CloseCom(){var c=com;com=null;c?.Dispose();statusKey=default;}
    /// <summary>「機械語の領域」のウィンドウ：今の並びと大きさを見せ、適用でモニタの USER を打ち込む。</summary>
    void ShowMachineCode() {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        var area=core.Off?null:MachineCodeArea.Read(core);int free=MachineCodeArea.FreeBytes(core);
        if(area is not {} a || free<0)throw new InvalidOperationException(L.T("今の RAM からは機械語の領域を読めません。電源を入れ、BASIC の表示にしてから開いてください。","The machine-code area cannot be read from the RAM now. Turn the machine on and go to BASIC first."));
        var w=ShowWindow("machine-code",()=>new MachineCodeWindow(RamLayout.Read(core),a.Size,MachineCodeArea.Largest(a.Size,free)));
        w.Apply=async size=>{try{Notify(ReserveMachineCode(size));return true;}catch(Exception ex){await Ask.Message(w,ex.Message,ProgramLoader.MachineCodeTitle);return false;}};
    }
    /// <summary>LCD とステータスバーを、変わっていれば描き直す。</summary>
    void Draw() {
        frameAt=clock.Elapsed.TotalSeconds;frames++;
        if(core is not null){core.Refresh();settling=surface.UpdateLcd();}
        ShowStatus();
    }
    readonly record struct StatusKey(Core? Core,bool Off,int Speed,bool Paused,string? Audio,bool Muted,Exception? Saving,string? Notice,string? Pad,int MachineCode,bool Sio);
    StatusKey statusKey;
    /// <summary>ステータスバーを、表示する内容が変わったときだけ書き直す。</summary>
    void ShowStatus() {
        if(notice is not null && clock.Elapsed.TotalSeconds>=noticeUntil)notice=null;
        string? pad=!padConfig.Enabled?null:padDevice is not null?L.T("コントローラー 接続中","Pad connected"):L.T("コントローラー 未接続","Pad not connected");
        // The machine-code area is read while the machine is on: switched off, the ROM may keep the RAM otherwise.
        // 機械語の領域は電源が入っているときだけ読む。
        var ml=core is null || core.Off?null:MachineCodeArea.Read(core);
        var key=new StatusKey(core,core?.Off??false,speedIndex,paused,audio.Error,settings.Muted,writer.Failure,notice,pad,ml?.Size??-1,sioWanted);
        if(key==statusKey)return;
        statusKey=key;
        var state=core is null?new StatusStrip.Part("",L.T("ROMなし","No ROM"))
            :key.Off?new StatusStrip.Part("",L.T("電源OFF（EscでON）","Power OFF (Esc turns ON)"),Color.FromRgb(140,140,140))
            :paused?new StatusStrip.Part("",L.T("一時停止","Paused"),Color.FromRgb(232,160,0),TogglePause,L.T("押すと再開します","Click to resume"))
            :new StatusStrip.Part("",L.T("実行中","Running"),Color.FromRgb(16,160,60),TogglePause,L.T("押すと一時停止します","Click to pause"));
        // The whole message on hover, for one cut short by the width of the bar.
        // 欄に収まらず切れた知らせも、マウスを乗せれば全部読める。
        string? saveFailure=writer.Failure is {} failed?L.T("自動保存できません: ","Autosave failed: ")+failed.Message:null;
        var message=notice is not null?new StatusStrip.Part(Icons.Info,notice,Tip:notice):saveFailure is not null?new StatusStrip.Part(Icons.Warning,saveFailure,Tip:saveFailure,Warn:true):null;
        if(core is null){status.SetParts(state,message,[]);return;}
        var fields=new List<StatusStrip.Part> {
            new(Icons.Chip,$"ROM {core.RomFamily} ({core.RomBanks}{L.T("頁"," banks")})",Tip:$"{core.RomBanks*16}KB\n{core.RomPath}",Short:core.RomFamily),
            new(Icons.Memory,"RAM 32KB",Short:"32KB"),
            new(Icons.Code,ml is not {Size:>0} m?L.T("機械語 なし","ML none"):L.T($"機械語 {RamLayout.Size(m.Size)}",$"ML {RamLayout.Size(m.Size)}"),Click:()=>Try(ShowMachineCode),
                Tip:(ml is {Size:>0} a?L.T($"機械語の領域 0100〜{0x100+a.Size-1:X4}（{a.Size} バイト）",$"Machine-code area 0100-{0x100+a.Size-1:X4} ({a.Size} bytes)"):L.T("機械語の領域は確保していません","No machine-code area is reserved"))
                    +L.T("\n押すと「機械語の領域」を開きます","\nClick to open the Machine-code area window"),Short:ml is {Size:>0} b?RamLayout.Size(b.Size):"-")};
        // Every family has the SIO (the PC-E200 series, G813 and G815 too, with the same ports; sio.h).
        // SIO はどの系統にもある（PC-E200 系・G813・G815 も同じポート。sio.h）。
        fields.Add(new(Icons.Serial,key.Sio?(com is not null?$"SIO {com.Name}":L.T("SIO 接続中","SIO plugged in")):L.T("SIO 未接続","SIO unplugged"),Click:()=>Try(ShowSio),
            Tip:(key.Sio?L.T("11 ピンに PC をつないでいます","A PC is on the 11 pins"):L.T("11 ピンには何もつないでいません","Nothing is on the 11 pins"))+L.T("\n押すと「11ピン通信」を開きます","\nClick to open the 11-pin SIO window"),
            Short:key.Sio?L.T("接続","on"):L.T("未接続","off")));
        fields.Add(
            new(settings.Muted || audio.Error is not null?Icons.Mute:Icons.Volume,audio.Error??(settings.Muted?L.T("消音","Muted"):L.T("音声ON","Sound on")),Click:()=>{settings=settings with{Muted=!settings.Muted};audio.Muted=settings.Muted;SaveSettings();ShowStatus();},
                Tip:settings.Muted?L.T("押すと音を出します","Click to unmute"):L.T("押すと消音します","Click to mute"),Warn:audio.Error is not null,Short:audio.Error is null && !settings.Muted?"ON":null));
        if(pad is not null)fields.Add(new(Icons.Game,pad,Click:ShowPad,Tip:(padDevice is not null?padDevice.Name+L.T($"\nプリセット: {padConfig.Current.Name}",$"\nPreset: {padConfig.Current.Name}"):L.T("コントローラーが見つかりません","No controller found"))+L.T("\n押すと「コントローラー」を開きます","\nClick to open the Controller window"),Short:padDevice is not null?L.T("接続中","on"):L.T("未接続","off")));
        fields.Add(new(Icons.Speed,L.T("速度 ","Speed ")+Speeds[speedIndex],Click:()=>SetSpeed((speedIndex+1)%Speeds.Length),Tip:L.T("押すと速度を切り替えます（0.5x → 1x → 2x → 4x）","Click for the next speed (0.5x → 1x → 2x → 4x)"),Short:Speeds[speedIndex]));
        // Shortened first: everything between the ROM and the speed, then the ROM, then the speed.
        // 短くする順：ROM と速度の間の欄、ROM、速度。
        status.ShortOrder=[..Enumerable.Range(1,fields.Count-2),0,fields.Count-1];
        status.SetParts(state,message,fields);
    }
    bool closing;
    /// <summary>終わる前の保存：RAM・状態・ウィンドウの表示・設定。</summary>
    void SaveForExit(){ReleaseKeys();SavePersistent();if(view!=WindowView.Normal)RememberView();settings.Save(Path.Combine(root,"state","settings.json"));}
    /// <summary>セッションの終わりを聞かれたときの保存（失敗しても止めない。終わりは Windows が決める）。</summary>
    void SaveAtEnd(){if(core is null || testing)return;try{SaveForExit();}catch(Exception){}}
    async void OnClosing(object? sender,WindowClosingEventArgs e) {
        if(core is null || testing || closing)return;
        try {
            SaveForExit();
        } catch(Exception ex) {
            e.Cancel=true;
            if(await Ask.YesNo(this,L.T("状態を保存できませんでした。終了しますか？\n","Could not save the state. Quit anyway?\n")+ex.Message,"PC-G850")){closing=true;Close();}
            // Staying: no new copy is to start when the window closes later.
            // 閉じないなら、あとで閉じたときに起動し直す予定も取り消す。
            else startAfterClose=null;
        }
    }

    // --- The controller --------------------------------------------------------------
    PadConfig padConfig=PadConfig.Defaults();
    PadDevice? padDevice;
    double padScanAt;
    /// <summary>機器がつながった・外れたあとに探し直す時刻（Windows。0 なら予定なし）。</summary>
    double padRescanAt;
    Task<List<PadDevice>>? padScan;
    readonly HashSet<string> padPressed=[],padWanted=[];
    string PadConfigPath=>Path.Combine(root,"state","controller.json");
    void ShowPad() {
        var w=ShowWindow("controller",()=>new PadWindow(padConfig));
        w.Apply=async next=>{
            try {
                if(padConfig.Unread && File.Exists(PadConfigPath)){await Ask.Message(w,L.T("起動時に controller.json を読めなかったため、上書きせずに残しています。読めるようになってからエミュレータを起動し直してください。","controller.json could not be read at start, so it is kept as it is. Start the emulator again once it can be read."),w.Title!);return false;}
                if(!testing)next.Save(PadConfigPath);
                ReleasePad();padConfig=next;padDevice=null;padScanAt=0;statusKey=default;return true;
            } catch(Exception ex) {await Ask.Message(w,ex.Message,w.Title!);return false;}
        };
    }
    // Looked for every three seconds while none is found, off this thread; read on every tick while the window has the focus.
    void PollPad(double now) {
        if(testing)return;
        if(!padConfig.Enabled){ReleasePad();return;}
        if(padScan is {IsCompleted:true}) {
            var found=GamePad.Pick(padScan.IsCompletedSuccessfully?padScan.Result:[],padConfig.Device);padScan=null;padScanAt=now+3;
            if(found?.Id!=padDevice?.Id || found?.Index!=padDevice?.Index){ReleasePad();padDevice=found;statusKey=default;}
        }
        if(padScan is null && (padRescanAt>0 && now>=padRescanAt || padDevice is null && now>=padScanAt)){padRescanAt=0;padScan=Task.Run(GamePad.Scan);}
        if(padDevice is null)return;
        if(!GamePad.Read(padDevice,padPressed)){padDevice=null;padScanAt=now+1;ReleasePad();statusKey=default;return;}
        if(!IsActive){ReleasePad();return;}
        padWanted.Clear();
        foreach(var c in padPressed)if(padConfig.Current.Map.TryGetValue(c,out string? b))padWanted.Add(b);
        foreach(var by in input.Holding.Keys.Where(h=>h.Binding is not null && !padWanted.Contains(h.Binding)).ToArray())input.Unhold(by);
        foreach(var b in padWanted)if(PadConfig.Parse(b,out int code,out int modifier))input.Hold(new(PcKey.None,b),code,modifier);
    }
    void ReleasePad(){foreach(var by in input.Holding.Keys.Where(h=>h.Binding is not null).ToArray())input.Unhold(by);}

    // --- The PC's keyboard -----------------------------------------------------------
    // The PC-G850's keys (src/desktop/Keyboard.cs): Delete is DEL, SHIFT+INS (Keyboard.Delete).
    // PC-G850 のキー（src/desktop/Keyboard.cs と同じ）。Delete は DEL（SHIFT+INS。Keyboard.Delete）。
    static readonly Dictionary<PcKey,string> Special=new() {
        [PcKey.Enter]="ENTER",[PcKey.Back]="BS",[PcKey.Insert]="INS",[PcKey.Tab]="TAB",
        [PcKey.Left]="LEFT",[PcKey.Right]="RIGHT",[PcKey.Up]="UP",[PcKey.Down]="DOWN",
        [PcKey.Escape]="ON/BRK",[PcKey.F1]="BASIC",[PcKey.F2]="TEXT",[PcKey.F3]="CLS",[PcKey.F4]="2ndF",[PcKey.F5]="ANS",
        [PcKey.F6]="CONST",[PcKey.F7]="MDF",[PcKey.F8]="KANA",[PcKey.F9]="CAPS",[PcKey.Home]="CLS"
    };
    readonly HashSet<PcKey> downKeys=[];
    PcKey lastDown;
    bool charRepeats;
    void OnPcKeyDown(object? sender,KeyEventArgs e) {
        // On macOS the shortcuts are Command's (Cmd+C, Cmd+V, Cmd+D); elsewhere Ctrl's, and the Windows or Super key is left to the system.
        // macOS ではショートカットは Command キー（Cmd+C・Cmd+V・Cmd+D）。ほかでは Ctrl で、Windows・Super キーはシステムに任せる。
        bool mac=OperatingSystem.IsMacOS();
        if(e.KeyModifiers.HasFlag(KeyModifiers.Alt) || !mac && e.KeyModifiers.HasFlag(KeyModifiers.Meta))return;
        charRepeats=!downKeys.Add(e.Key);
        if(!charRepeats)lastDown=e.Key;
        bool ctrl=e.KeyModifiers.HasFlag(mac?KeyModifiers.Meta:KeyModifiers.Control);
        if(ctrl) {
            // Ctrl+C, Ctrl+V and Ctrl+D; the machine has no CTRL key, so Ctrl with another key does nothing.
            // Ctrl+C・Ctrl+V・Ctrl+D。本体に CTRL キーはないので、ほかのキーとの Ctrl は何もしない。
            if(e.Key is PcKey.V or PcKey.C or PcKey.D) {
                e.Handled=true;if(charRepeats)return;
                ReleaseKeys(true);
                if(e.Key==PcKey.V)_=PasteClipboard();else if(e.Key==PcKey.C)ShowText();else ShowDebugger();
            }
            return;
        }
        if(e.Key==PcKey.Delete){e.Handled=true;if(!charRepeats){var (key,with)=Keyboard.Delete(Keyboard.PowerOnSqrt);input.Hold(new(e.Key),key,with);}return;}
        if(Special.TryGetValue(e.Key,out string? name)) {
            e.Handled=true;
            if(!charRepeats)input.Hold(new(e.Key),Keyboard.Codes[name],e.KeyModifiers.HasFlag(KeyModifiers.Shift)?Keyboard.Codes["SHIFT"]:-1);
        }
    }
    void OnPcText(object? sender,TextInputEventArgs e) {
        if(e.Text is not {Length:>0} text)return;
        e.Handled=true;
        if(text.Length==1 && downKeys.Contains(lastDown)) {
            // The key last pressed holds its character until it comes up; its repeats are not used.
            if(charRepeats || char.IsControl(text[0]))return;
            if(KeyInput<HoldBy>.CharacterKey(text[0],out int code,out int modifier))input.Hold(new(lastDown),code,modifier);
            else Unsupported(text);
            return;
        }
        foreach(char c in text)if(!char.IsControl(c) && !input.Character(c))Unsupported(c.ToString());
    }
    void Unsupported(string text)=>Notify(L.T($"未対応のPC文字: {text}（画面のSHIFTとポケコンのキーで入力してください）",$"Unsupported PC character: {text} (use the on-screen SHIFT and pocket computer keys)"));
    async Task PasteClipboard() {
        try {
            string? text=Clipboard is null?null:await Clipboard.TryGetTextAsync();
            Notify(string.IsNullOrEmpty(text)?L.T("クリップボードに文字列がありません。","The clipboard has no text."):input.Paste(text));
        } catch(Exception ex) {Notify(ex.Message);}
    }

    // --- The views -------------------------------------------------------------------
    const double MinZoom=0.75,MaxZoom=8;
    Size ViewSize(double zoom){zoom=Math.Clamp(zoom,MinZoom,MaxZoom);var s=surface.ShownSize;return new Size(Math.Ceiling(s.Width*zoom)+surface.Border,Math.Ceiling(s.Height*zoom)+surface.Border);}
    void CycleView()=>SetView(view switch{WindowView.Normal=>WindowView.Body,WindowView.Body=>WindowView.Screen,_=>WindowView.Normal});
    /// <summary>ウィンドウの表示を変える。絵の大きさと、画面上の LCD の位置は変えず、ウィンドウがそれを囲む。</summary>
    void SetView(WindowView next) {
        if(next==view)return;
        var anchor=surface.PointToScreen(surface.LcdArea.TopLeft);double zoom=surface.Zoom;
        if(view==WindowView.Normal) {
            normalMaximized=WindowState==WindowState.Maximized;
            if(normalMaximized)WindowState=WindowState.Normal;
            normalSize=ClientSize;normalPosition=Position;
        }
        view=next;
        bool normal=next==WindowView.Normal;
        surface.SetScreenOnly(next==WindowView.Screen);surface.Resizable=!normal;
        bar.IsVisible=status.IsVisible=normal;
        // The case's corners are see-through, by the compositor rather than a colour.
        TransparencyLevelHint=next==WindowView.Body?[WindowTransparencyLevel.Transparent]:[];
        Background=next==WindowView.Body?Brushes.Transparent:Paint.Solid(Ui.Window);
        WindowDecorations=normal?WindowDecorations.Full:WindowDecorations.None;
        MinWidth=normal?640:0;MinHeight=normal?420:0;
        if(normal) {
            Width=normalSize.Width;Height=normalSize.Height;Position=normalPosition;
            if(normalMaximized)WindowState=WindowState.Maximized;
            RememberView();SaveSettings();
        } else _=Settle(zoom,anchor);
        if(windows.TryGetValue("display",out var open) && open is DisplayWindow d)d.Sync(surface.RealLcd,surface.Contrast,view,settings.LcdAfterimage,settings.LcdAfterimageReal);
        // Without or with its frame the window is a new one to the window manager, which may put it behind.
        Activate();surface.Focus();
    }
    // The window manager takes the frame off and moves the window in its own
    // time, so where the LCD came out is looked at again until it stays.
    /// <summary>枠のない表示の大きさにして、LCD を画面の元の位置に置く（ウィンドウの変更が落ち着くまで、何度か合わせ直す）。</summary>
    /// <param name="anchor">LCD の左上を置く画面の位置（null なら位置は変えない）</param>
    async Task Settle(double zoom,PixelPoint? anchor) {
        int mine=++settleNumber;
        foreach(int wait in (int[])[0,60,120,200,300]) {
            if(wait>0)await Task.Delay(wait);
            if(mine!=settleNumber || view==WindowView.Normal)return;
            if(WindowState!=WindowState.Normal)WindowState=WindowState.Normal;
            var size=ViewSize(zoom);
            if(ClientSize!=size){Width=size.Width;Height=size.Height;continue;}
            var now=surface.PointToScreen(surface.LcdArea.TopLeft);
            if(anchor is {} to && now!=to)Position=new PixelPoint(Position.X+to.X-now.X,Position.Y+to.Y-now.Y);
        }
        RememberView();SaveSettings();
    }
    int settleNumber;
    /// <summary>枠のない表示を動かし終えてから位置を保存するまでの間。</summary>
    readonly DispatcherTimer moved=new(){Interval=TimeSpan.FromMilliseconds(500)};
    void RememberView() {
        settings=view==WindowView.Normal?settings with{View=view}:settings with{View=view,ViewZoom=(float)surface.Zoom,ViewLeft=Position.X,ViewTop=Position.Y};
    }
    /// <summary>保存してあるウィンドウの表示に戻す（位置がどの画面にも入らなければ、位置だけは戻さない）。</summary>
    async Task RestoreView() {
        var s=settings;
        if(s.View==WindowView.Normal)return;
        // The window is on the screen, and where the window manager puts it, only a while after it opens.
        await Task.Delay(200);
        SetView(s.View);
        await Settle(s.ViewZoom>0?s.ViewZoom:surface.Zoom,null);
        var at=new PixelPoint(s.ViewLeft,s.ViewTop);
        if(view==s.View && Screens.All.Any(screen=>screen.WorkingArea.Contains(new PixelPoint(at.X+40,at.Y+40)))){Position=at;settings=settings with{ViewLeft=at.X,ViewTop=at.Y};SaveSettings();}
    }
    // The system's own sizing would stretch the window to any shape; here the
    // edge dragged sets the zoom and the other side stays where it is.
    /// <summary>枠のない表示で、絵の端をつかんで大きさを変える（縦横の比を保つ）。</summary>
    void StartSizing(WindowEdge edge,PointerPressedEventArgs e) {
        var from=surface.PointToScreen(e.GetPosition(surface));var startSize=ClientSize;var startAt=Position;double scaling=RenderScaling;
        e.Pointer.Capture(surface);
        void Move(object? sender,PointerEventArgs m) {
            var now=surface.PointToScreen(m.GetPosition(surface));
            double dx=(now.X-from.X)/scaling,dy=(now.Y-from.Y)/scaling;
            bool west=edge is WindowEdge.West or WindowEdge.NorthWest or WindowEdge.SouthWest,north=edge is WindowEdge.North or WindowEdge.NorthWest or WindowEdge.NorthEast;
            var shown=surface.ShownSize;double border=surface.Border;
            double zoom=edge is WindowEdge.North or WindowEdge.South?(startSize.Height+(north?-dy:dy)-border)/shown.Height:(startSize.Width+(west?-dx:dx)-border)/shown.Width;
            var size=ViewSize(zoom);
            Width=size.Width;Height=size.Height;
            Position=new PixelPoint(west?startAt.X+(int)Math.Round((startSize.Width-size.Width)*scaling):startAt.X,north?startAt.Y+(int)Math.Round((startSize.Height-size.Height)*scaling):startAt.Y);
        }
        void End(object? sender,PointerReleasedEventArgs r) {
            surface.PointerMoved-=Move;surface.PointerReleased-=End;e.Pointer.Capture(null);RememberView();SaveSettings();
        }
        surface.PointerMoved+=Move;surface.PointerReleased+=End;
    }

    // --- Trying it out -----------------------------------------------------------------
    // One command a line: wait 秒, key NAME, type text, enter, view normal|body|screen, real, model 外観, top, press KEY,
    // open 窓, shot file [窓], info, load file, run file, export file, reset, pause, save file, restore file.
    // Used to look at the program on a machine with no hands at it.
    // For SmokeTest and ManualShots (this folder): the machine run in tenths of a second with no timer, the keys, the windows, the menu.
    // SmokeTest・ManualShots 用：タイマーなしで 0.1 秒ずつ本体を進める、キー、ウィンドウ、メニュー。
    internal Core TestCore=>core??throw new InvalidOperationException("ROM not loaded");
    internal PocketView TestSurface=>surface;
    internal void TestSettle(double seconds){for(double t=0;t<seconds;t+=0.1)RunCycles(KeyInput<HoldBy>.CpuHz/10);Draw();}
    internal void TestTap(string key){input.Tap(Keyboard.Codes[key]);while(!input.Idle)RunCycles(KeyInput<HoldBy>.CpuHz/10);core!.Run(KeyInput<HoldBy>.CpuHz/2);Draw();}
    internal string TestPaste(string text){string result=input.Paste(text);while(!input.Idle)RunCycles(KeyInput<HoldBy>.CpuHz/10);core!.Run(KeyInput<HoldBy>.CpuHz/2);Draw();return result;}
    internal Task<string> TestLoad(string path,bool run=false,int? address=null){loader.Kinds=settings.LoadKinds;return loader.Load(path,run,address);}
    internal void TestSio(bool on)=>SetSio(on);
    internal List<byte> TestSioReceived=>sioReceived;
    internal string TestStatus=>status.Text;
    internal void TestClearNotice(){notice=null;statusKey=default;ShowStatus();}
    /// <summary>テスト用：右クリックのメニューの項目の名前。</summary>
    internal List<string> TestMenu(){var menu=new ContextMenu();FillMenu(menu,commands);return [..menu.Items.OfType<MenuItem>().Select(i=>i.Header as string??"")];}
    /// <summary>テスト用：ウィンドウを開いて返す。</summary>
    internal Window TestWindow(string key) {
        (key switch{"debug"=>(Action)ShowDebugger,"machine-code"=>ShowMachineCode,"sio"=>ShowSio,"text"=>ShowText,"display"=>ShowDisplay,"settings"=>ShowSettings,"controller"=>ShowPad,_=>throw new ArgumentException(key)})();
        return windows[key];
    }
    /// <summary>試験用：スクリプトを1行ずつ実行して終わる（スクリプトがなければ3秒後の絵を保存する）。</summary>
    async Task RunScript(string? shot,string? script) {
        string[] lines=script is null?["wait 3",$"shot {shot}"]:File.ReadAllLines(script);
        try {
            foreach(string line in lines) {
                string[] part=line.Trim().Split(' ',2);string rest=part.Length>1?part[1]:"";
                switch(part[0]) {
                case "wait":await Task.Delay(TimeSpan.FromSeconds(double.Parse(rest,CultureInfo.InvariantCulture)));break;
                case "key":input.Tap(Keyboard.Codes[rest]);break;
                case "type":input.Paste(rest);break;
                case "enter":input.Tap(Keyboard.Codes["ENTER"]);break;
                case "view":SetView(Enum.Parse<WindowView>(rest,true));break;
                case "real":SetLcd(!surface.RealLcd,surface.Contrast);break;
                // "afterimage off|smooth|real": the LCD's afterimage (a test run starts without it).
                // 液晶の残像（試験の起動では残像なしで始まる）。
                case "afterimage":surface.SetAfterimage(rest!="off",rest=="real");break;
                case "model":SetAppearance(rest);break;
                case "top":Topmost=!Topmost;break;
                case "press":surface.SetPressed(rest,true);break;
                case "load":Console.WriteLine(await loader.Load(rest,false));break;
                case "run":Console.WriteLine(await loader.Load(rest,true));break;
                case "reserve":Console.WriteLine(ReserveMachineCode(int.Parse(rest,NumberStyles.HexNumber)));break;
                case "sio":SetSio(rest=="on");break;
                case "export":Console.WriteLine(WriteProgram(rest,core!.Basic.List(core)));break;
                case "reset":AllReset();break;
                case "pause":TogglePause();break;
                case "save":core?.Save(rest);break;
                case "restore":core?.Load(rest);break;
                case "open":switch(rest){case "settings":ShowSettings();break;case "display":ShowDisplay();break;case "text":ShowText();break;case "pad":ShowPad();break;case "debug":ShowDebugger();break;case "code":ShowMachineCode();break;case "sio":ShowSio();break;
                    case "update":windows["update"]=new UpdateWindow(new Release(new Version(9,9),"v9.9","Test",UpdateCheck.Releases,"- A\n- B"));windows["update"].Show(this);break;}break;
                case "shot": {
                    // "shot file [window]": the main window, or one opened, as drawn.
                    var parts=rest.Split(' ');Window w=parts.Length>1?windows[parts[1]]:this;
                    var size=new PixelSize((int)(w.ClientSize.Width*w.RenderScaling),(int)(w.ClientSize.Height*w.RenderScaling));
                    using var bitmap=new RenderTargetBitmap(size,new Vector(96*w.RenderScaling,96*w.RenderScaling));
                    bitmap.Render(w);
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(parts[0]))!);
                    bitmap.Save(parts[0],PngBitmapEncoderOptions.Default);break;
                }
                case "info":
                    Console.WriteLine($"view={view} position={Position} size={ClientSize} scaling={RenderScaling} topmost={Topmost} transparency={ActualTransparencyLevel} frames={frames} at {clock.Elapsed.TotalSeconds:F1}s lcd={surface.LcdRepaints} sound={audio.Error??"ok"} {(audio is AlsaSound a?$"delivered={a.Delivered} underruns={a.Underruns}":"")}");
                    Console.WriteLine("status: "+status.Text);
                    break;
                case "pads":foreach(var d in GamePad.Scan()){GamePad.Read(d,padPressed);Console.WriteLine($"{d.Id} {d.Name} {d.Kind} pressed={string.Join(",",padPressed)}");}break;
                }
            }
            if(core is not null)Console.WriteLine(core.ScreenText());
        } catch(Exception ex) {Console.Error.WriteLine(ex);Environment.ExitCode=1;}
        Close();
    }
}
