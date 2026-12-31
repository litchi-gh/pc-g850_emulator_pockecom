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
    /// <summary>CE-126P の紙（ウィンドウを閉じても、ROM を替えても残る）と、印字を PC のプリンターへ送るもの。</summary>
    readonly PrinterPaper paper=new();
    readonly IPrintOut printOut=PrintOut.Open();
    /// <summary>自動電源 OFF の設定を、まだ本体に入れていないか（ROM・状態・設定が替わったとき）と、前に見た時刻（本体のサイクル）。</summary>
    bool powerOwed=true;ulong powerAt;
    readonly short[] soundBuffer=new short[48000];
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(8)};
    readonly string root,programRoot;
    /// <summary>試験用（--shot・--smoke-test・--manual-shots）。試験が本体を動かし（タイマーで動かさない）、設定と自動保存を書かない。</summary>
    readonly bool testing;
    HardwareSettings settings=new();
    bool paused,lastOff,saveOwed,fault;
    double previous,lastSaved,frameAt;
    /// <summary>LCD を最後に読んだ本体と、そのときのサイクル数（Draw）。</summary>
    Core? drawnCore;ulong drawnCycles;
    int speedIndex=1;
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
    TextBlock? pauseText,recordText;
    Viewbox? pauseIcon,recordIcon;
    /// <summary>している録画（なければ null）と、録画を始めたり止めたりしている途中か。</summary>
    Recorder? recorder;
    bool recordBusy;
    /// <summary>11 ピンのカセット（Cassette.cs）。askingTape：録音したファイルの保存先を聞いている途中か。</summary>
    readonly Cassette cassette=new();
    bool askingTape;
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
        // --shot ROM out.png [steps...], --smoke-test ROM folder, --manual-shots ROM folder [ja|en] [Light|Dark]: as the
        // Windows program's (Shot.cs, SmokeTest.cs, ManualShots.cs).
        // --shot・--smoke-test・--manual-shots は Windows 版と同じ使い方（このフォルダの Shot.cs・SmokeTest.cs・ManualShots.cs）。
        string? job=Program.Job;
        testing=job is not null;
        input=new(()=>core,()=>paused,surface.SetPressed);
        loader=new ProgramLoader(()=>core,input,()=>paused,()=>ReleaseKeys(),Notify,Draw,AskLoader,AskLoaderText,cassette,()=>settings.TapeAutoLoad);
        string? problem=null,kept=null,padProblem=null,padKept=null;
        if(!testing) {
            AppFolders.Prepare(root);
            settings=HardwareSettings.LoadOrReset(Path.Combine(root,"state","settings.json"),out problem,out kept);
            padConfig=PadConfig.Load(PadConfigPath,out padProblem,out padKept);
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
        surface.KeyReleased+=(name,ms)=>{if(name=="SHIFT")input.ClickUp(name,ms>=LongPressMs);};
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
            timer.Stop();foreach(var w in windows.Values.ToArray())w.Close();CloseCom();audio.Dispose();printOut.Dispose();core?.Dispose();
            // The new one starts once this one has saved and let go of the machine's files.
            // Started with the same arguments (a ROM given on the command line, say), as the Windows program's Application.Restart did.
            // 同じ引数で起動し直す（コマンドラインで渡した ROM など。WinForms 版の Application.Restart と同じ）。
            if(startAfterClose is string program)try{var start=new ProcessStartInfo(program){UseShellExecute=false};foreach(var a in Program.Args)start.ArgumentList.Add(a);start.Environment[Program.Restarted]="1";Process.Start(start);}catch(Exception){}
        };
        paper.LineAdded+=line=>printOut.Line(line,core?.PrintFont??[]);
        // A USB printer found on another port keeps its new path in the settings.
        // USB のプリンターが別の差し込み口で見つかったら、新しいパスを設定に残す。
        printOut.Moved+=to=>Dispatcher.UIThread.Post(()=>{settings=settings with{PrintTo=to};SaveSettings();});
        if(!testing && settings.PrintTo is not null)printOut.Select(settings.PrintTo);
        // The machine runs between frames too, for the keys and the sound.
        timer.Tick+=(_,_)=>{Advance();if(clock.Elapsed.TotalSeconds-frameAt>0.1)Draw();};
        Opened+=async (_,_)=>{
            surface.Focus();
            string? rom=job is not null?args[1]:args.FirstOrDefault(a=>!a.StartsWith('-'));
            string? splitProblem=null;
            if(rom is null)await Try(()=>{rom=StartRom(root,settings,out splitProblem);return Task.CompletedTask;});
            if(problem is not null)await Ask.Message(this,HardwareSettings.StartNote(problem,kept,settings.Unread));
            if(padProblem is not null)await Ask.Message(this,L.T("コントローラーの設定（state/controller.json）を読めなかったため、既定のプリセットで起動します。\n","The controller settings (state/controller.json) could not be read, so the emulator starts with the preset defaults.\n")+padProblem+"\n\n"
                +(padKept is not null?L.T("元のファイルは別名で残しました: ","The file was kept under another name: ")+padKept
                    :L.T("元のファイルを別名にできなかったため、上書きしないよう、コントローラーの設定は保存しません。","The file could not be renamed, so the controller settings are not saved, not to write over it.")));
            if(rom is not null)await Try(()=>{SwitchRom(rom,!testing);return Task.CompletedTask;});else Notify(L.T($"ROM を {Path.Combine(root,"rom")} に置くか、「ROMを開く」で選んでください。",$"Put a ROM in {Path.Combine(root,"rom")}, or choose one with Open ROM."));
            if(splitProblem is not null)Notify(L.T("分割された ROM をつなげません: ","Cannot join the split ROM: ")+splitProblem);
            Topmost=settings.TopMost && !testing;
            if(job is not null){_=job switch{"--smoke-test"=>SmokeTest.Run(this,args[2]),"--shot"=>Shot.Run(this,args[2],args[3..]),_=>ManualShots.Run(this,args[2])};return;}
            timer.Start();NextFrame();
            if(!testing)await RestoreView();
            // Once a day at most, in the background; nothing is said if it fails.
            // 1日に1回まで、裏で新しい版を確認する（失敗しても何も言わない）。
            if(!testing && settings.CheckUpdates && DateTime.UtcNow-settings.UpdateCheckedAt>=TimeSpan.FromDays(1))_=CheckForUpdate(false);
        };
    }
    /// <summary>ウィンドウのタイトル：外観の機種名と、このアプリの版。</summary>
    static string TitleOf(string model)=>$"{model} Emulator v{Version} | PokeComG850";

    // --- Commands ----------------------------------------------------------------
    // One list for the toolbar and the right-click menu, so the two cannot differ.
    // ツールバーと右クリックのメニューは同じ一覧から作る（食い違わないように）。
    sealed record Command(string Text,string Icon,Action Action,bool Pause=false,bool Record=false);
    readonly Command[] commands;
    Command[] Commands()=>[
        new(L.T("ROMを開く","Open ROM"),Icons.OpenFolder,()=>_=OpenRom()),new(L.T("プログラム読込","Load program"),Icons.Import,()=>_=LoadFile()),
        new(L.T("BASIC保存","Save BASIC"),Icons.Export,()=>_=SaveProgram()),new(L.T("一時停止","Pause"),Icons.Pause,TogglePause,true),new(L.T("録画","Record"),Icons.Record,()=>_=ToggleRecord(),Record:true),
        new(L.T("ステータス保存","Save state"),Icons.Save,()=>_=SaveState()),new(L.T("ステータス読込","Load state"),Icons.Load,()=>_=LoadState()),
        new(L.T("設定","Settings"),Icons.Settings,ShowSettings),new(L.T("画面","Display"),Icons.Display,ShowDisplay),
        new(L.T("文字入出力","Text I/O"),Icons.Text,ShowText),new(L.T("オールリセット","All Reset"),Icons.Reset,()=>Try(AllReset)),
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
            if(c.Record){recordText=label;recordIcon=picture;}
        }
        updateNotice=Tool("",Icons.Download,()=>_=OpenUpdate(),out _,out _);updateNotice.IsVisible=false;bar.Children.Add(updateNotice);
    }
    void ShowPause() {
        if(pauseText is null || pauseIcon is null)return;
        pauseText.Text=paused?L.T("再開","Resume"):L.T("一時停止","Pause");
        SetIcon(pauseIcon,paused?Icons.Play:Icons.Pause);
    }
    static void SetIcon(Viewbox target,string icon){var now=(Viewbox)Ui.Icon(icon,16,Ui.Accent);var child=now.Child;now.Child=null;target.Child=child;}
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
        if(core is not null && cassette.TapeName is {} tape)menu.Items.Add(Item(L.T($"テープを取り出す（{tape}）",$"Take out the tape ({tape})"),Icons.Close,EjectTape));
        menu.Items.Add(Item(L.T("新しいバージョンを確認...","Check for a new version..."),Icons.Download,()=>_=CheckForUpdate(true)));
        menu.Items.Add(Item(L.T("機械語の領域...","Machine-code area..."),Icons.Code,()=>Try(ShowMachineCode)));
        menu.Items.Add(Item(L.T("11ピン通信（SIO）...","11-pin SIO..."),Icons.Serial,()=>Try(ShowSio)));
        menu.Items.Add(Item("CE-126P...",Icons.Print,ShowPrinter));
        menu.Items.Add(Item(L.T("コントローラー...","Controller..."),Icons.Game,ShowPad));
        menu.Items.Add(Item(L.T("データフォルダを開く","Open the data folder"),Icons.Folder,()=>Try(()=>Ui.Launch(AppFolders.Prepare(root)))));
        menu.Items.Add(Sub(L.T("速度","Speed"),Icons.Speed,Speeds.Select((s,i)=>Item(s,null,()=>SetSpeed(i),speedIndex==i))));
        menu.Items.Add(new Separator());
        menu.Items.Add(Sub(L.T("ウィンドウの表示","Window"),Icons.View,((WindowView[])[WindowView.Normal,WindowView.Body,WindowView.Screen]).Select(v=>Item(v switch{WindowView.Normal=>L.T("通常（タイトル・ボタンを表示）","Normal (title and buttons)"),WindowView.Body=>L.T("本体だけ","Case only"),_=>L.T("画面だけ","Screen only")},null,()=>SetView(v),view==v))));
        menu.Items.Add(Item(L.T("常に手前に表示","Always on top"),null,()=>{CloseSettings();settings=settings with{TopMost=!settings.TopMost};Topmost=settings.TopMost;SaveSettings();},settings.TopMost));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.T("最小化","Minimize"),Icons.Minimize,()=>WindowState=WindowState.Minimized));
        menu.Items.Add(Item(L.T("終了","Exit"),Icons.Close,Close));
    }
    // An error is said in a message; on a test run (--shot and the like), on the standard error instead, with exit code 1.
    // エラーはメッセージで知らせる。試験の起動（--shot など）では、標準エラーに書いて終了コードを 1 にする。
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
        ReleaseKeys();SavePersistent();cassette.Eject(core);core.Reset();audio.Flush();
        core.Run(core.ClockHz/2);fault=false;Draw();
    }
    /// <summary>オールリセット：状態を別のファイルに残してからリセットし、ROM の確認画面（MEMORY CLEAR O.K.?）を出す。</summary>
    void AllReset() {
        if(core is null)return;
        ReleaseKeys();SavePersistent();
        if(!testing)core.Save(Path.Combine(root,"state","before-reset-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".g850state"));
        cassette.Eject(core);core.Reset();audio.Flush();core.Run(core.ClockHz);paused=false;ShowPause();Draw();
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
    const string HelpJapanese="初回：「MEMORY CLEAR O.K.?」が出たら Y\nRUNモード：1+2 → Enter\nBASIC キー（PCのF1）で RUN ⇔ PRO\nプログラム：PROで 10 PRINT 123 → Enter、RUNで RUN → Enter\n\nPCのキー：Esc=ON/BREAK、F1=BASIC、F2=TEXT、F3/Home=CLS、F4=2ndF、F5=ANS、F6=CONST、F7=MDF、F8=カナ、F9=CAPS、Delete=DEL（SHIFT+INS）\nSHIFTを短くクリックすると次のキーまで保持します（長押しは離すまで）。PCのShiftだけを押している間も本体のSHIFTを押します。\n\n文字入出力：LCD文字のコピー／クリップボードからキー入力\nCtrl+C：文字入出力 / Ctrl+V：直接貼り付け / Ctrl+D：デバッグ\nプログラム読込：BASIC（どの行も行番号つきのテキスト）は RAM へ直接入れます（RUN か PRO モードで。今のプログラムと置き換え）。機械語は、.bin は番地を聞いて、.hex（Intel HEX）はファイルの番地へ書き込みます。.c と .asm（本体の C・アセンブラのソース）は TEXT に入れます。ほかのテキストはキー入力として送ります。.wav はカセットのテープとして入れ、BLOAD（PC-E200 系・G813・G815 は CLOAD）を打ちます。BSAVE（CSAVE）の音が終わると、WAV の保存先を聞きます。ウィンドウへのドラッグ＆ドロップでも読み込めます。\n機械語が機械語の領域（0100〜、モニタの USER）の外にかかるときは、先に確保するかを聞きます。右クリックのメニューの「機械語の領域...」でも大きさを決められます。\n「読み込んだら実行する」に印を付けると、BASIC は RUN、機械語は CALL を打ちます（CALL する番地は、分からなければ中身から推定して聞きます）。種類ごとにするかどうかは「設定」で選べます。\n11ピン通信：右クリックのメニューの「11ピン通信（SIO）...」で、TEXT の Sio、モニタの R・W、OPEN \"COM:\" の相手になります。\nBASIC保存：RAM の BASIC のプログラムをテキストで保存します。\nステータス保存で種類を .g850 にすると、機械語の領域と BASIC のプログラムだけを保存します。ステータス読込で読み込むと、領域を広げて両方を戻します。\n録画：本体の絵と音を MP4 の動画にします。\nRAM（32KB）と状態は ROM ごとに、5秒ごと・電源OFF・終了時に保存します。\nRESET穴とオールリセットは ROM の「MEMORY CLEAR O.K.?」を出します。N でメモリを残せます。\n\nPC-E200系（E200・E220・G802）、PC-G813、PC-G815 の ROM も開けます。外観は「設定」で、ROM が動かす液晶の作りに合うものから選び、ROM ごとに覚えます（ROM のない機種の外観は写真から描いたもの）。\nPCのキーは、G850 と同じ位置のキーに当たります（例：E220 では F1 が CAL、F2 が BASIC）。";
    const string HelpEnglish="First run: answer Y to \"MEMORY CLEAR O.K.?\"\nRUN mode: 1+2 → Enter\nThe BASIC key (F1 on the PC) switches RUN / PRO\nProgram: in PRO, 10 PRINT 123 → Enter; in RUN, RUN → Enter\n\nPC keys: Esc=ON/BREAK, F1=BASIC, F2=TEXT, F3/Home=CLS, F4=2ndF, F5=ANS, F6=CONST, F7=MDF, F8=KANA, F9=CAPS, Delete=DEL (SHIFT+INS)\nA short click on SHIFT holds it for the next key (a long press, until you let go). The PC's Shift alone holds the machine's SHIFT too.\n\nText I/O: copy LCD text / type from the clipboard\nCtrl+C: Text I/O / Ctrl+V: paste directly / Ctrl+D: Debug\nLoad program: a BASIC program (text, every line numbered) goes straight into RAM (at the RUN or PRO prompt; it replaces the program). Machine code is written to RAM: a .bin at the address you give, a .hex (Intel HEX) at the addresses in the file. A .c or .asm (a source for the machine's C or assembler) goes into TEXT. Other text is typed in as keys. A .wav is put in the cassette deck as a tape and BLOAD (CLOAD on the PC-E200 series, G813 and G815) is typed; when the sound of BSAVE (CSAVE) ends, you are asked where to save it as a WAV. A file dropped on the window loads too.\nMachine code that reaches past the machine-code area (0100-, the monitor's USER) is offered the area first. \"Machine-code area...\" in the right-click menu sets its size too.\nWith \"Run after loading\" checked, RUN is typed for BASIC and CALL for machine code (where to CALL, when not known, is guessed from its bytes and asked). Settings chooses this for each kind.\n11-pin SIO: \"11-pin SIO...\" in the right-click menu plugs a PC into TEXT's Sio, the monitor's R and W, and OPEN \"COM:\".\nSave BASIC: the BASIC program in RAM is saved as text.\nSave state as .g850 saves only the machine-code area and the BASIC program; Load state brings both back, widening the area.\nRecord: the machine's picture and sound become an MP4 video.\nThe RAM (32KB) and the state are saved for each ROM every 5 s, at power off and at exit.\nThe RESET hole and All Reset bring up the ROM's \"MEMORY CLEAR O.K.?\"; N keeps the memory.\n\nPC-E200 series (E200, E220, G802), PC-G813 and PC-G815 ROMs open too. In Settings, choose a case made for the glass the ROM drives; the choice is kept for each ROM (the looks of models with no ROM here are drawn from photos).\nThe PC keys reach the keys in the G850 places (on the E220, F1 is CAL and F2 is BASIC).";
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
        ReleaseKeys();SavePersistent();cassette.Eject(core);core.Load(path);powerOwed=true;
        audio.Flush();surface.Redraw();Draw();
    }
    static FilePickerFileType StateType=>Ui.Type(L.T("状態 (.g850state)","State (.g850state)"),"*.g850state");
    // .g850 first (the user's choice): the machine-code area and the BASIC program alone (ProgramPackage), to hand to
    // another emulator; a name ending in .g850state saves the whole state. "Load state" reads a .g850 back as "Load
    // program" does (the state stays as it is).
    // 初めは .g850（利用者の希望）：機械語の領域と BASIC のプログラムだけを保存する（ProgramPackage。ほかのエミュレータに渡すもの）。
    // 名前が .g850state なら、本体の状態を全部保存する。
    // 「ステータス読込」は、それを「プログラム読込」と同じく読み込む（本体の状態はそのまま）。
    Task SaveState()=>Try(async ()=>{
        if(core is null)return;
        ReleaseKeys();
        if(await Ui.SaveFile(this,null,CurrentLook+".g850","g850",PackageType,StateType) is not string path)return;
        if(!IsPackage(path)){core.Save(path);Notify(L.T("保存しました: ","Saved: ")+path);return;}
        var package=ProgramPackage.Take(core);
        AtomicFile.Write(path,package.ToBytes());
        Notify(L.T($"{Path.GetFileName(path)} に保存しました（BASIC {package.Lines} 行、機械語の領域 {package.AreaSize} バイト）。",$"Saved {Path.GetFileName(path)} (BASIC {package.Lines} lines, machine-code area {package.AreaSize} bytes)."));
    });
    Task LoadState()=>Try(async ()=>{
        if(core is null)return;
        ReleaseKeys();
        if(await Ui.OpenFile(this,null,Ui.Type(L.T("状態・.g850","States and .g850"),"*.g850state","*.g850"),StateType,PackageType) is not string path)return;
        if(IsPackage(path)){await Load(path,settings.LoadRun);return;}
        LoadStateFile(path);
    });
    static bool IsPackage(string path)=>Path.GetExtension(path).Equals(".g850",StringComparison.OrdinalIgnoreCase);
    static FilePickerFileType PackageType=>Ui.Type(L.T("機械語と BASIC (.g850)","Machine code and BASIC (.g850)"),"*.g850");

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
    // The settings window holds a copy of the settings and of the ROM's looks; "Apply" writes the whole copy back.
    // A setting changed elsewhere (mute, always on top, "Run after loading" in Load program) or another ROM closes it, so a
    // stale copy is never applied.
    // 設定ウィンドウは開いたときの設定と外観の写しを持ち、「適用」で全部を書き戻す。ほかの所で設定を変えたとき（消音、手前表示、プログラム読込の「読み込んだら実行する」）や ROM を変えたときは閉じる（古い写しを適用しない）。
    void CloseSettings(){if(windows.TryGetValue("settings",out var w))w.Close();}
    void ShowDisplay() {
        var w=ShowWindow("display",()=>new DisplayWindow());
        w.LcdChanged=SetLcd;w.ViewChanged=SetView;
        w.AfterimageChanged=(on,real)=>{settings=settings with{LcdAfterimage=on,LcdAfterimageReal=on?real:settings.LcdAfterimageReal};surface.SetAfterimage(on && !testing,real);SaveSettings();};
        w.Closed+=(_,_)=>SaveSettings();
        w.Sync(surface.RealLcd,surface.Contrast,view,settings.LcdAfterimage,settings.LcdAfterimageReal);
    }
    void SetLcd(bool real,int contrast){surface.SetLcd(real,contrast);settings=settings with{LcdDotLines=surface.RealLcd,LcdContrast=surface.Contrast};if(!windows.ContainsKey("display"))SaveSettings();}
    void ShowPrinter()=>ShowWindow("printer",()=>new PrinterWindow(paper,()=>core?.PrintFont??[],settings.PrinterConnected,printOut,ChoosePrinter,ConnectPrinter));
    /// <summary>印刷先を変えて、設定に残す（null なら PC のプリンターへは送らない）。</summary>
    void ChoosePrinter(PrintTarget? to){printOut.Select(to);settings=settings with{PrintTo=to};SaveSettings();}
    /// <summary>CE-126P をつなぐか外して、設定に残す。</summary>
    void ConnectPrinter(bool on){settings=settings with{PrinterConnected=on};if(core is not null)core.PrinterConnected=on;ShowStatus();SaveSettings();}
    void ShowText()=>ShowWindow("text",()=>new TextWindow(()=>core?.ScreenText()??"",input.Paste));
    void ShowDebugger()=>ShowWindow("debug",()=>new DebugWindow(()=>core));
    /// <summary>設定を適用する。言語・テーマが変われば再起動する。</summary>
    void ApplySettings(HardwareSettings next) {
        bool restart=next.Language!=settings.Language || next.Theme!=settings.Theme;
        settings=next;powerOwed=true;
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
        if(Announce(release,manual) && manual)await OpenUpdate();
    }
    /// <summary>新しい版をツールバーとメニューに知らせる（自動の確認では、通知しないことにした版は知らせない）。</summary>
    /// <returns>知らせたか</returns>
    bool Announce(Release release,bool manual) {
        if(!manual && release.Tag==settings.SkippedUpdate)return false;
        available=release;
        if(updateNotice?.Content is StackPanel row && row.Children[1] is TextBlock label){label.Text=L.T($"新しいバージョン {release.Tag}",$"New version {release.Tag}");updateNotice.IsVisible=true;}
        return true;
    }
    /// <summary>知らせている版を、次から知らせない（お知らせの「このバージョンは通知しない」）。</summary>
    void SkipUpdate() {
        if(available is null)return;
        settings=settings with{SkippedUpdate=available.Tag};SaveSettings();available=null;if(updateNotice is not null)updateNotice.IsVisible=false;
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
        if(w.Skip)SkipUpdate();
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
    // Not in the middle of a BSAVE: the state would come back with the tape lost. BSAVE の途中では状態を保存しない（戻すと、テープの続きがない）。
    List<PersistentWriter.Item> PersistentItems()=>cassette.Saving?[core!.InternalItem(MemoryDirectory(core))]:[core!.InternalItem(MemoryDirectory(core)),core.StateItem(AutoSavePath(core))];
    /// <summary>内蔵 RAM と状態を保存する（その場で書く。失敗は例外）。</summary>
    void SavePersistent(){if(core is not null && !testing)writer.WriteNow(PersistentItems());}
    /// <summary>ROM を開き直す（今のコアは RAM などを保存してから破棄する）。</summary>
    /// <param name="restore">保存してある RAM と状態を復元するか</param>
    void SwitchRom(string path,bool restore) {
        CloseSettings();
        var next=new Core(path);
        string problem="";
        try {
            if(core is not null){ReleaseKeys();SavePersistent();loader.Drop();cassette.Eject(core);}
            if(restore && !testing)problem=RestoreSaved(next,MemoryDirectory(next),AutoSavePath(next));
        } catch {next.Dispose();throw;}
        core?.Dispose();core=next;surface.Core=core;audio.Flush();Keyboard.EqualsOnL=core.EqualsOnL;Keyboard.PowerOnSqrt=core.PowerOnSqrt;
        // The PC stays plugged into the new machine. PC はつないだまま。
        if(sioWanted)core.SioConnected=true;
        core.PrinterConnected=settings.PrinterConnected;core.Paper=paper;powerOwed=true;
        // The look follows the ROM's family (PC-G850 or PC-E200 series).
        // 外観は ROM の系統（PC-G850 系か PC-E200 系）に合わせる。
        SetAppearance(CurrentLook);
        paused=fault=false;ShowPause();statusKey=default;
        if(problem.Length>0)_=Ask.Message(this,problem);
        core.Run(core.ClockHz/2);
        Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);previous=clock.Elapsed.TotalSeconds;
        surface.Redraw();Draw();
    }
    // The saved RAM goes into the new machine before it takes over; then the
    // machine starts from the reset, as the real one does with its RAM kept.
    // 保存した RAM は、差し替える前に新しいコアへ読み、RESET から動かす（実機が RAM を残したまま起動するのと同じ）。
    // A RAM file that cannot be read is kept under another name (.bad-date) and the machine starts without it:
    // left in place, it would stop this ROM from opening at every start. If it cannot be moved, nothing changes
    // (the autosave would write over it).
    // 読めない RAM のファイルは別名（.bad-日時）で残し、それなしで起動する（そのままだと、この ROM が毎回開けない）。
    // 別名にできなければ例外（それまでのコアのまま。自動保存が上書きするため）。
    /// <summary>保存した RAM を読んで RESET し、RAM のファイル以上に新しい自動保存の状態があれば読む（続きから動く）。--smoke-test も呼ぶ。</summary>
    /// <param name="next">読み込む先のコア（まだ使っていないもの）</param>
    /// <param name="memory">RAM のファイルのフォルダ</param>
    /// <param name="snapshot">自動保存の状態のファイル</param>
    /// <returns>知らせる文（読めずに別名にしたファイル。なければ空）</returns>
    /// <exception cref="IOException">RAM のファイルが読めず、別名にもできない</exception>
    internal static string RestoreSaved(Core next,string memory,string snapshot) {
        string Aside(string file)=>file+".bad-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string Kept(string aside)=>L.T($"\n元のファイルは {Path.GetFileName(aside)} として残しました。",$"\nThe file was kept as {Path.GetFileName(aside)}.");
        var said=new List<string>();
        string ram=Core.InternalFile(memory);
        try {next.LoadMemory(memory);}
        catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException) {
            string aside=Aside(ram);
            bool moved;
            try {File.Move(ram,aside,true);moved=true;} catch(Exception) {moved=false;}
            if(!moved)throw;
            said.Add(L.T("保存RAMを読めなかったため、RAMを初期化して起動します。\n","Could not read the saved RAM, starting with a cleared RAM.\n")+ex.Message+Kept(aside));
        }
        next.Reset();
        if(File.Exists(snapshot) && (!File.Exists(ram) || File.GetLastWriteTimeUtc(snapshot)>=File.GetLastWriteTimeUtc(ram))) {
            try {next.Load(snapshot);}
            catch(Exception ex) {
                // The file is kept under another name (.bad-date) first: the autosave would write over it within seconds.
                // 先にファイルを別名（.bad-日時）で残す（自動保存が数秒で上書きする）。
                string aside=Aside(snapshot);
                try {File.Move(snapshot,aside,true);} catch(Exception) {aside="";}
                said.Add(L.T("状態を復元できなかったため、保存RAMから起動します。\n","Could not restore the snapshot, starting from the saved RAM.\n")+ex.Message+(aside.Length>0?Kept(aside):""));
            }
        }
        return string.Join("\n\n",said);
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
            TickTape();
            int sound=Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);
            audio.Submit(soundBuffer,sound);recorder?.Audio(soundBuffer,sound);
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
        // Held off, the switch is put back every second (a memory clear resets it); left on, it is written once, so
        // that a program's own choice stands. A machine that is off is written to when it comes on.
        // 自動電源 OFF を止める設定なら 1 秒ごとに入れ直す（メモリの消去で戻るため）。働かせる設定なら 1 回だけ書き、プログラムが選んだ値は残す。
        // 電源 OFF の間は書かず、入ってから書く。
        if((powerOwed || !settings.AutoPowerOff) && core.Cycles-powerAt>=(ulong)core.ClockHz){powerAt=core.Cycles;if(!core.Off){core.AutoPowerOff=settings.AutoPowerOff;powerOwed=false;}}
        if(sioWanted) {
            var got=core.SioReceive();sioReceived.AddRange(got);
            // A COM port in place of the PC (SioComBridge): what the machine sent goes out, what came in goes to it.
            // PC の代わりの COM ポート（SioComBridge）：本体が送ったものを出し、入ってきたものを本体へ渡す。
            if(com is not null){com.Send(got);var came=com.Take();if(came.Length>0)core.SioSend(came);}
        }
    }
    /// <summary>カセットを進める：BSAVE（CSAVE）が終わっていれば保存先を聞き、テープを流し終えたら知らせる。</summary>
    void TickTape() {
        if(core is null)return;
        var file=cassette.Tick(core,name=>Notify(L.T($"テープ {name} を最後まで流しました。",$"Tape {name} played to its end.")));
        if(file is null || testing)return;
        // The file window does not stop the machine: a tape that comes while it is open is told, not lost unseen.
        // ファイルの窓を開いていても本体は動く。その間に来たテープは、黙って捨てずに知らせる。
        if(askingTape)Notify(L.T($"保存先を聞いている間に録音したテープ（{(file.Name.Length>0?file.Name:"TAPE")}）は保存しませんでした。",$"The tape recorded while asking where to save ({(file.Name.Length>0?file.Name:"TAPE")}) was not saved."));
        else _=SaveTape(file);
    }
    /// <summary>BSAVE（CSAVE）で録音したファイルを、保存先を聞いて WAV にする。</summary>
    Task SaveTape(TapeFile file)=>Try(async ()=>{
        askingTape=true;
        try {
            int hz=core?.ClockHz??0;
            string name=file.Name.Length>0?file.Name:"TAPE";
            string? folder=Directory.Exists(settings.LoadFolder)?settings.LoadFolder:null;
            if(await Ui.SaveFile(this,folder,name+".wav","wav",Ui.Type(L.T("テープ (WAV)","Tape (WAV)"),"*.wav")) is not string path){Notify(L.T("テープの音を保存しませんでした。","The tape sound was not saved."));return;}
            AtomicFile.Write(path,TapeWav.Write(file.Pulses,hz));
            Notify(L.T("テープの音を保存しました: ","Saved the tape sound: ")+path);
        } finally{askingTape=false;}
    });
    /// <summary>入れたテープを取り出す（右クリックのメニュー）。</summary>
    void EjectTape() {
        if(core is null || cassette.TapeName is not {} name)return;
        cassette.Eject(core);
        Notify(L.T($"テープ {name} を取り出しました。",$"Took out the tape {name}."));
    }
    // The 11-pin SIO's PC end (SioWindow): plugged in by the user, not kept in the settings (CTS up
    // would also answer the printer's ACK). What the machine sends is kept here until cleared.
    // 11 ピンの SIO の PC の側（SioWindow）。設定には残さない（つないだままだと、同じ端子の CE-126P が使えない）。本体が送ったものはここにためる。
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
    // The LCD is read again only when the machine has run since (paused, or Apply in Settings): with nothing
    // run, a grey made by blinking would read as solid.
    // LCD は、前に読んでから本体が進んだときだけ読み直す（一時停止中や設定の適用では読まない。何も動いていないと、点滅の灰色が点か消になる）。
    /// <summary>LCD とステータスバーを、変わっていれば描き直す。</summary>
    void Draw() {
        frameAt=clock.Elapsed.TotalSeconds;
        if(core is not null && (core!=drawnCore || core.Cycles!=drawnCycles)){drawnCore=core;drawnCycles=core.Cycles;core.Refresh();surface.UpdateLcd();}
        if(recorder is not null && !recordBusy)Record(recorder);
        ShowStatus();
    }

    // --- Recording (as PockeCom_PC-E500/Emulator/src/avalonia/MainWindow.cs, 2026-12-27) --------------------------
    /// <summary>録画の1コマを描き、ボタンの時間を進める。上限の長さか失敗で止める。</summary>
    void Record(Recorder r) {
        r.Capture(surface);ShowRecord();
        if(r.Full || r.Failed)_=ToggleRecord();
    }
    /// <summary>ツールバーの録画のボタンを、録画しているか（しているなら時間）に合わせる。</summary>
    void ShowRecord() {
        if(recordText is null || recordIcon is null)return;
        int s=(int)(recorder?.Seconds??0);
        string text=recorder is null?L.T("録画","Record"):L.T($"停止 {s/60}:{s%60:00}",$"Stop {s/60}:{s%60:00}");
        if(recordText.Text==text)return;
        recordText.Text=text;SetIcon(recordIcon,recorder is null?Icons.Record:Icons.Stop);
    }
    // Windows writes with the system's own Media Foundation, other systems with ffmpeg (VideoEncoder).
    // Windows は OS の Media Foundation、ほかの OS は ffmpeg で書く。
    /// <summary>録画を始める。録画中なら止め、保存先を聞いて MP4 を移す（「録画」）。途中に押しても何もしない。</summary>
    Task ToggleRecord()=>Try(async ()=>{
        // Stopping needs no machine: a closing window must always get the recording out.
        if(recordBusy || (core is null && recorder is null))return;
        recordBusy=true;
        try {
            if(recorder is null) {
                if(!VideoEncoder.Available())throw new InvalidOperationException(L.T(
                    "録画には ffmpeg が要ります。端末で、Ubuntu なら「sudo apt install ffmpeg」、macOS なら「brew install ffmpeg」を実行してから、もう一度押してください。",
                    "Recording needs ffmpeg. In a terminal, run \"sudo apt install ffmpeg\" on Ubuntu or \"brew install ffmpeg\" on macOS, then press Record again."));
                recorder=await Recorder.Start();
                Notify(L.T($"録画を始めました（最長 {Recorder.MaxSeconds/60} 分）。",$"Recording started (up to {Recorder.MaxSeconds/60} minutes)."));
                return;
            }
            var r=recorder;recorder=null;ShowRecord();
            string made=await r.Stop();int s=(int)r.Seconds;
            string folder=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            string name=$"{CurrentLook}_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
            if(await Ui.SaveFile(this,folder.Length>0?folder:null,name,"mp4",Ui.Type(L.T("動画 (MP4)","Video (MP4)"),"*.mp4")) is not string path) {
                File.Delete(made);Notify(L.T("録画を保存しませんでした。","The recording was not saved."));return;
            }
            File.Move(made,path,true);
            Notify(L.T($"録画を保存しました（{s/60}:{s%60:00}）: {path}",$"Saved the recording ({s/60}:{s%60:00}): {path}"));
        }
        finally{recordBusy=false;ShowRecord();}
    });
    readonly record struct StatusKey(Core? Core,bool Off,int Speed,bool Paused,string? Audio,bool Muted,Exception? Saving,string? Notice,string? Pad,int MachineCode,bool Sio,bool Printer);
    StatusKey statusKey;
    /// <summary>ステータスバーを、表示する内容が変わったときだけ書き直す。</summary>
    void ShowStatus() {
        if(notice is not null && clock.Elapsed.TotalSeconds>=noticeUntil)notice=null;
        // Always shown, as the only button for the Controller window besides the right-click menu.
        // 「コントローラー」ウィンドウを開くボタンは、右クリックのメニューのほかはこの欄だけなので、使わない設定でも出す。
        string pad=!padConfig.Enabled?L.T("コントローラー 未使用","Pad off"):padDevice is not null?L.T("コントローラー 接続中","Pad connected"):L.T("コントローラー 未接続","Pad not connected");
        // The machine-code area is read while the machine is on: switched off, the ROM may keep the RAM otherwise.
        // 機械語の領域は電源が入っているときだけ読む。
        var ml=core is null || core.Off?null:MachineCodeArea.Read(core);
        var key=new StatusKey(core,core?.Off??false,speedIndex,paused,audio.Error,settings.Muted,writer.Failure,notice,pad,ml?.Size??-1,sioWanted,settings.PrinterConnected);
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
        // One connector: with a PC on the SIO the printer is off it, and LPRINT prints nothing.
        // 端子は 1 つ：SIO に PC をつないでいる間は、CE-126P は外れていて、LPRINT は印字されない。
        string printer=!key.Printer?L.T("なし","none"):key.Sio?L.T("SIO 使用中","SIO in use"):L.T("接続","on");
        fields.Add(new(Icons.Print,"CE-126P "+printer,Click:ShowPrinter,Tip:(key.Printer && key.Sio?L.T("11 ピンに PC をつないでいる間は、印字されません\n","Nothing prints while a PC is on the 11 pins\n"):"")+L.T("押すと「CE-126P」を開きます","Click to open the CE-126P window"),Short:printer));
        fields.Add(
            new(settings.Muted || audio.Error is not null?Icons.Mute:Icons.Volume,audio.Error??(settings.Muted?L.T("消音","Muted"):L.T("音声ON","Sound on")),Click:()=>{CloseSettings();settings=settings with{Muted=!settings.Muted};audio.Muted=settings.Muted;SaveSettings();ShowStatus();},
                Tip:settings.Muted?L.T("押すと音を出します","Click to unmute"):L.T("押すと消音します","Click to mute"),Warn:audio.Error is not null,Short:audio.Error is null && !settings.Muted?"ON":null));
        fields.Add(new(Icons.Game,pad,Click:ShowPad,Tip:(!padConfig.Enabled?L.T("コントローラーは使わない設定です","The controller is not in use"):padDevice is not null?padDevice.Name+L.T($"\nプリセット: {padConfig.Current.Name}",$"\nPreset: {padConfig.Current.Name}"):L.T("コントローラーが見つかりません","No controller found"))+L.T("\n押すと「コントローラー」を開きます","\nClick to open the Controller window"),
            Short:!padConfig.Enabled?"-":padDevice is not null?L.T("接続中","on"):L.T("未接続","off")));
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
        // A recording still going is stopped and offered for saving first, as the Record button does.
        // 録画中なら、閉じる前に止めて保存先を聞く（「録画」のボタンと同じ）。
        if(recorder is not null){e.Cancel=true;await ToggleRecord();Close();return;}
        if(core is null || testing || closing)return;
        try {
            SaveForExit();printOut.Flush(15000);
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
    /// <summary>画面の SHIFT をこれより長く押したら、ボタンを離したときに離す（ミリ秒）。</summary>
    const long LongPressMs=400;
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
        // The PC's Shift on its own holds the machine's SHIFT, for games that read it
        // as a button; a character typed with it lets it go first (see OnPcText).
        // PC の Shift だけでも本体の SHIFT を押したままにする（ボタンとして読むゲームのため）。文字を打てば先に離す。
        if(e.Key is PcKey.LeftShift or PcKey.RightShift){input.Hold(new(e.Key),Keyboard.Codes["SHIFT"],-1);return;}
        if(e.Key==PcKey.Delete){e.Handled=true;if(!charRepeats){var (key,with)=Keyboard.Delete(Keyboard.PowerOnSqrt);input.Hold(new(e.Key),key,with);}return;}
        if(Special.TryGetValue(e.Key,out string? name)) {
            e.Handled=true;
            if(!charRepeats)input.Hold(new(e.Key),Keyboard.Codes[name],e.KeyModifiers.HasFlag(KeyModifiers.Shift) && !PcShiftHeld?Keyboard.Codes["SHIFT"]:-1);
        }
    }
    /// <summary>PC の Shift だけで本体の SHIFT を押したままにしているか。</summary>
    bool PcShiftHeld=>input.Holding.ContainsKey(new(PcKey.LeftShift)) || input.Holding.ContainsKey(new(PcKey.RightShift));
    /// <summary>PC の Shift だけで押したままにしている本体の SHIFT を離す（文字や貼り付けの前）。</summary>
    void ReleasePcShift(){if(!PcShiftHeld)return;input.Unhold(new(PcKey.LeftShift));input.Unhold(new(PcKey.RightShift));}
    void OnPcText(object? sender,TextInputEventArgs e) {
        if(e.Text is not {Length:>0} text)return;
        e.Handled=true;
        // The character already says whether it is shifted (Shift+Q is Q, not the machine's SHIFT+Q, !).
        ReleasePcShift();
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
    internal PrinterPaper TestPaper=>paper;
    internal void TestConnectPrinter(bool on)=>ConnectPrinter(on);
    /// <summary>テスト用：設定を変える（ウィンドウの「適用」と同じ）。</summary>
    internal void TestApply(Func<HardwareSettings,HardwareSettings> edit)=>ApplySettings(edit(settings));
    internal List<byte> TestSioReceived=>sioReceived;
    internal string TestStatus=>status.Text;
    internal void TestClearNotice(){notice=null;statusKey=default;ShowStatus();}
    /// <summary>テスト用：右クリックのメニューの項目の名前。</summary>
    internal List<string> TestMenu(){var menu=new ContextMenu();FillMenu(menu,commands);return [..menu.Items.OfType<MenuItem>().Select(i=>i.Header as string??"")];}
    /// <summary>テスト用：ウィンドウを開いて返す。</summary>
    internal Window TestWindow(string key) {
        (key switch{"debug"=>(Action)ShowDebugger,"machine-code"=>ShowMachineCode,"sio"=>ShowSio,"text"=>ShowText,"display"=>ShowDisplay,"settings"=>ShowSettings,"controller"=>ShowPad,"printer"=>ShowPrinter,_=>throw new ArgumentException(key)})();
        return windows[key];
    }
}
