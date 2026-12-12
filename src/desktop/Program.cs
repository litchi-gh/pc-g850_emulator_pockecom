// SPDX-License-Identifier: GPL-2.0-or-later
using System.Diagnostics;

namespace PokeCom;

/// <summary>アプリケーションの入口。</summary>
internal static class Program
{
    [STAThread]
    /// <summary>
    /// 起動する。--shot ROM 出力先.png：画面の絵を撮って終わる（確認用）。
    /// --open-folder [rom]：データのフォルダ（または rom フォルダ）を開く。ROM のパス（省略可）：その ROM で起動する。
    /// </summary>
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // --smoke-test ROM folder: the automatic test; --manual-shots ROM folder [ja|en]: the manual's pictures.
        // Both write into the folder given (a temporary one: what the ROM draws stays out of the repository).
        // --smoke-test は自動テスト、--manual-shots はマニュアルの画像。どちらも指定したフォルダ（一時フォルダ）に書く。
        if(args.Length>2 && args[0]=="--smoke-test") {Theme.Init("Light");SmokeTest.Run(args[1],args[2]);return;}
        if(args.Length>2 && args[0]=="--manual-shots") {Theme.Init(args.Length>4?args[4]:"Light");ManualShots.Run(args[1],args[2],args.Length>3?args[3]:"ja");return;}
        if(args.Length>2 && args[0]=="--shot") {
            // 確認用はダイアログを出さず、エラーを標準エラーに書いて終わる（スクリプトから使うため）
            try {Theme.Init("Light");Shot.Run(args[1],args[2],args.Skip(3).ToArray());}
            catch(Exception ex) {Console.Error.WriteLine("PC-G850 --shot: "+ex.Message);Environment.ExitCode=1;}
            return;
        }
        try {
            if(args.Length>0 && args[0]=="--open-folder") {AppFolders.Open(args.Length>1?args[1]:"");return;}
            // One window per data folder: two would each write their own RAM and state over the
            // other's every few seconds, and the one closed last would win.
            // データのフォルダごとに 1 つだけ起動する（2 つ動くと、RAM と状態の自動保存が数秒ごとに互いを上書きし、最後に閉じたほうが残る）。
            string data=Path.GetFullPath(AppFolders.Data(AppFolders.Program())).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
            string id=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(data)))[..16];
            // A restart (the language setting) starts the new one while the old one is closing, so it waits a little.
            // 再起動（言語の設定）では、前のものが閉じる途中で新しいものが始まるので、少し待つ。
            using var single=new Mutex(false,@"Local\PockeComG850-"+id);
            bool first;
            try {first=single.WaitOne(3000);} catch(AbandonedMutexException) {first=true;}
            if(!first) {
                L.Set(L.Default);
                MessageBox.Show(L.T("PC-G850 エミュレータはすでに起動しています。\n2 つ動かすと RAM と状態の自動保存が互いを上書きするため、2 つ目は起動しません。","The PC-G850 emulator is already running.\nTwo would save their RAM and state over each other, so a second one does not start."),"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            Theme.Init(MainForm.SavedTheme());
            Application.Run(new MainForm(args.FirstOrDefault()));
            single.ReleaseMutex();
        }
        // A data folder that cannot be made or written (a zip put under Program Files) says so plainly.
        // データのフォルダを作れない・書けない（Program Files に zip を展開したなど）ときは、わけを分かる言葉で出す。
        catch(AppFolders.Unwritable ex) {MessageBox.Show(ex.Message,"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Error);Environment.ExitCode=1;}
        catch(Exception ex) {MessageBox.Show(ex.ToString(),"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Error);Environment.ExitCode=1;}
    }
}

/// <summary>
/// メインウィンドウ。本体の絵（PocketSurface）、ツールバー、ステータスバーを持ち、
/// タイマーでエミュレーションを進め、キー入力・音声・自動保存・各ウィンドウを扱う。
/// </summary>
internal sealed class MainForm : Form
{
    /// <summary>今動かしているエミュレーションコア（ROM を開くまでは null）。</summary>
    Core? core;
    /// <summary>本体の絵（キーと LCD）。</summary>
    readonly PocketSurface surface=new();
    /// <summary>音声の出力（テスト中は null）。</summary>
    readonly AudioOutput? audio;
    readonly short[] soundBuffer=new short[48000];
    /// <summary>外観などの設定（state/settings.json）。</summary>
    HardwareSettings settings=new();
    /// <summary>画像の撮影中か（ファイルの保存やタイマーを止める）。</summary>
    readonly bool testing;
    double lastSaved;
    bool lastOff;
    /// <summary>ウィンドウの下のステータスバー（通常の表示のときだけ見せる）。</summary>
    readonly StatusBar status=new(){ShortOrder=[1,2,3,0,4]};
    /// <summary>エミュレーションを進めるタイマー（8ms ごと）。</summary>
    readonly System.Windows.Forms.Timer timer=new(){Interval=8};
    FramePacer? pacer;
    int tick;
    bool lcdSettling;
    bool saveOwed;
    readonly Stopwatch clock=Stopwatch.StartNew();
    /// <summary>キー入力の待ち行列。</summary>
    readonly KeyInput<HoldBy> input;
    /// <summary>「プログラム読込」（src/ui/ProgramLoader.cs）。</summary>
    readonly ProgramLoader loader;
    readonly HashSet<Keys> downKeys=new();
    bool charRepeats;
    Keys lastDown;
    /// <summary>キーを押したままにしている元：PC のキーか、コントローラーの割り当て（Binding）。</summary>
    readonly record struct HoldBy(Keys Key,string? Binding=null);
    PadConfig padConfig=PadConfig.Defaults();
    PadDevice? padDevice;
    double padScanAt;
    readonly HashSet<string> padPressed=new(),padWanted=new();
    /// <summary>開いているサブウィンドウ（種類ごとに1つ）。</summary>
    readonly Dictionary<string,Form> windows=new();
    readonly ToolButton pause=new(){Text=PauseCommand,AutoSize=true,Glyph=Theme.Icons.Pause,Margin=new Padding(0,0,2,0)};
    int speedIndex=1;
    /// <summary>データを置くフォルダ（rom・state がある）と、プログラムのフォルダ。</summary>
    readonly string root,programRoot;
    double previous;
    bool paused;
    readonly TableLayoutPanel main=new(){Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(8,6,12,8)};
    static readonly Size NormalMinimum=new(1040,625);
    readonly ContextMenuStrip menu=new();
    ToolStripMenuItem? pauseItem;
    /// <summary>新しい版があるときだけ出す、ツールバーのボタンとメニューの項目。</summary>
    readonly ToolButton updateNotice=new(){AutoSize=true,Visible=false,Glyph=Theme.Icons.Download,Highlight=Color.FromArgb(238,204,121),Margin=new Padding(8,0,0,0)};
    readonly ToolStripMenuItem updateItem=new(){Available=false};
    /// <summary>見つかった新しい版（なければ null）。</summary>
    Release? available;
    Image? MenuIcon(char glyph)=>glyph=='\0'?null:Theme.Glyph(glyph,(int)Math.Round(16*DeviceDpi/96.0),Theme.Text);
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Theme.SetTitleBar(Handle);}
    WindowView view=WindowView.Normal;
    Rectangle normalBounds;
    bool normalMaximized;
    static string PauseCommand=>L.T("一時停止","Pause");
    /// <summary>ウィンドウを作り、設定を読み、ROM を開いて動かし始める。</summary>
    /// <param name="romPath">開く ROM（null なら rom フォルダから探す）</param>
    /// <param name="testing">画像の撮影用（設定・音声・自動保存・タイマーを使わない）</param>
    internal MainForm(string? romPath=null,bool testing=false)
    {
        programRoot=AppFolders.Program();root=AppFolders.Data(programRoot);
        input=new(()=>core,()=>paused,surface.SetPressed);
        this.testing=testing;
        loader=new ProgramLoader(()=>core,input,()=>paused,()=>ReleaseKeys(),Notify,UpdateDisplay,Ask,AskText);
        if(!testing)AppFolders.Prepare(root);
        if(!testing) {
            settings=HardwareSettings.LoadOrReset(Path.Combine(root,"state","settings.json"),out string? problem,out string? kept);
            L.Set(settings.Language);
            if(problem is not null)MessageBox.Show(HardwareSettings.StartNote(problem,kept,settings.Unread),"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            audio=new AudioOutput();audio.Muted=settings.Muted;audio.Volume=settings.Volume/100f;
            padConfig=PadConfig.Load(PadConfigPath);
        }
        surface.SetModel(settings.Appearance);
        surface.SetLcd(settings.LcdDotLines,settings.LcdContrast);surface.SetAfterimage(settings.LcdAfterimage && !testing);
        if(ThemedForm.AppIcon is {} executableIcon)Icon=executableIcon;
        Text=Title(settings.Appearance);ClientSize=new Size(1180,725);MinimumSize=NormalMinimum;
        AutoScaleMode=AutoScaleMode.Dpi;BackColor=Theme.Window;ForeColor=Theme.Text;surface.BackColor=Theme.Window;
        Font=Fonts.Ui;KeyPreview=true;
        main.RowStyles.Add(new RowStyle(SizeType.AutoSize));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(main);
        Controls.Add(status);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,0,0,4)};main.Controls.Add(bar,0,0);
        pause.Click+=(_,_)=>TogglePause();
        // One list for the toolbar and the right-click menu, so the two cannot differ.
        // ツールバーと右クリックのメニューは同じ一覧から作る（食い違わないように）。
        Command[] commands=[
            new(L.T("ROMを開く","Open ROM"),OpenRom,Glyph:Theme.Icons.OpenFolder),new(L.T("プログラム読込","Load program"),LoadFile,Glyph:Theme.Icons.Import),new(L.T("プログラム書出","Save program"),SaveProgram,Glyph:Theme.Icons.Export),new(PauseCommand,TogglePause,pause,()=>paused,Theme.Icons.Pause),
            new(L.T("ステータス保存","Save state"),SaveState,Glyph:Theme.Icons.Save),new(L.T("ステータス読込","Load state"),LoadState,Glyph:Theme.Icons.Load),
            new(L.T("設定","Settings"),ConfigureHardware,Glyph:Theme.Icons.Settings),new(L.T("画面","Display"),ShowDisplay,Glyph:Theme.Icons.Display),
            new(L.T("文字入出力","Text I/O"),ShowTextTransfer,Glyph:Theme.Icons.Text),new(L.T("コントローラー","Controller"),ShowPad,Glyph:Theme.Icons.Game),new(L.T("オールリセット","All Reset"),AllReset,Glyph:Theme.Icons.Reset),new(L.T("デバッグ","Debug"),ShowDebugger,Glyph:Theme.Icons.Bug),new(L.T("使い方","Help"),Help,Glyph:Theme.Icons.Help)
        ];
        foreach(var command in commands) {
            if(command.Button is not null)bar.Controls.Add(command.Button);else AddAction(bar,command.Text,command.Action,command.Glyph);
        }
        bar.Controls.Add(updateNotice);
        updateNotice.Click+=(_,_)=>TryAction(OpenUpdate);updateItem.Click+=(_,_)=>TryAction(OpenUpdate);
        BuildMenu(commands);
        main.Controls.Add(surface,0,1);
        surface.BackgroundDoubleClicked+=()=>TryAction(CycleView);
        // A text file dropped on the window is typed in as "Load program" does.
        foreach(Control target in new Control[]{this,surface}) {
            target.AllowDrop=true;
            target.DragEnter+=(_,e)=>e.Effect=e.Data?.GetDataPresent(DataFormats.FileDrop)==true?DragDropEffects.Copy:DragDropEffects.None;
            target.DragDrop+=(_,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] {Length:>0} files){Activate();string file=files[0];BeginInvoke(()=>TryAction(()=>Notify(DropFile(file))));}};
        }
        surface.BackgroundDragged+=DragWindow;
        // 画面のキーのクリック：RESET 穴はリセット、SHIFT は押したままにする、ほかはキー入力の待ち行列へ。
        surface.KeyClicked+=name=>{
            if(core is null||paused)return;
            if(name=="RESET") {TryAction(ResetPin);return;}
            input.Click(name,false);
        };
        Deactivate+=(_,_)=>ReleaseKeys(true);
        KeyDown+=OnKeyDown;KeyUp+=OnKeyUp;KeyPress+=OnKeyPress;
        timer.Tick+=(_,_)=>Tick();
        FormClosing+=(_,e)=>{
            if(core is null)return;
            try {ReleaseKeys();SavePersistent();if(!testing)settings.Save(Path.Combine(root,"state","settings.json"));}
            catch(Exception ex) {
                if(MessageBox.Show(L.T("状態を保存できませんでした。終了しますか？\n","Could not save the state. Quit anyway?\n")+ex.Message,"PC-G850",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.No)e.Cancel=true;
            }
        };
        FormClosed+=(_,_)=>{foreach(var window in windows.Values.ToArray())window.Close();CloseCom();pacer?.Dispose();timer.Dispose();audio?.Dispose();core?.Dispose();};
        string? splitProblem=null;
        TryAction(()=>{romPath??=StartRom(root,settings,out splitProblem);if(romPath is not null)SwitchRom(romPath,!testing);});
        // On the status bar with a machine; with none there is no status bar, so a message once the window is up.
        // 本体があればステータスバーに、なければ（ステータスバーがないので）ウィンドウが出てからメッセージで。
        if(splitProblem is not null) {
            string split=L.T("分割された ROM をつなげません: ","Cannot join the split ROM: ")+splitProblem;
            if(core is not null)Notify(split);
            else if(!testing)Shown+=(_,_)=>MessageBox.Show(this,split,"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        if(!testing){timer.Start();pacer=new FramePacer(this,Frame);}
        TopMost=settings.TopMost && !testing;
        if(!testing)Shown+=(_,_)=>TryAction(()=>RestoreView(settings));
        // Once a day at most, in the background; nothing is said if it fails.
        // 1日に1回まで、裏で新しい版を確認する（失敗しても何も言わない）。
        if(!testing)Shown+=(_,_)=>{if(settings.CheckUpdates && DateTime.UtcNow-settings.UpdateCheckedAt>=TimeSpan.FromDays(1))_=CheckForUpdate(false);};
        ResizeEnd+=(_,_)=>{if(view!=WindowView.Normal){RememberView();SaveSettings();}};
    }
    /// <summary>設定ファイルのテーマ（読めなければ Windows に合わせる）。</summary>
    internal static string SavedTheme() {
        try {return HardwareSettings.Load(Path.Combine(AppFolders.Data(AppFolders.Program()),"state","settings.json")).Theme;}
        catch(Exception) {return "System";}
    }
    /// <summary>ROM ファイルらしい大きさか（16KB の頁を並べたもの。先頭に 64 バイトが付いていてもよい）。</summary>
    static bool RomSized(string path) {long n=new FileInfo(path).Length;return n>=0x4000 && n<=64*0x4000+64 && n%0x4000 is 0 or 64;}
    /// <summary>起動時に開く ROM：「ROMを開く」で最後に開いたもの、なければ rom フォルダの G850 の ROM。</summary>
    /// <param name="splitProblem">rom フォルダの分割された ROM をつなげなかったわけ（なければ null。ほかの ROM は探す）</param>
    internal static string? StartRom(string root,HardwareSettings s,out string? splitProblem) {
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
    /// <summary>自動保存の状態ファイル（ROM ごと）。</summary>
    string AutoSavePath(Core? of=null){of??=core!;return Path.Combine(root,"state",$"{of.Hash}.g850state");}
    /// <summary>内蔵 RAM を保存するフォルダ（ROM ごと）。</summary>
    string MemoryDirectory(Core? of=null)=>Path.Combine(root,"state","memory",(of??core!).Hash);
    readonly PersistentWriter writer=new();
    /// <summary>保存するもの：内蔵 RAM と、自動保存の状態。</summary>
    List<PersistentWriter.Item> PersistentItems()=>[core!.InternalItem(MemoryDirectory()),core.StateItem(AutoSavePath())];
    /// <summary>内蔵 RAM と状態を保存する（その場で書く。失敗は例外）。</summary>
    void SavePersistent() {
        if(core is null||testing)return;
        writer.WriteNow(PersistentItems());
    }
    /// <summary>自動保存：中身を取り出し、裏のスレッドで書く。</summary>
    bool AutoSave() {
        if(core is null||testing)return true;
        return !writer.Busy && writer.Start(PersistentItems());
    }
    void TogglePause() {
        paused=!paused;pause.Text=paused?L.T("再開","Resume"):PauseCommand;pause.Glyph=paused?Theme.Icons.Play:Theme.Icons.Pause;ReleaseKeys();audio?.Flush();UpdateDisplay();
    }
    static readonly string[] Speeds=["0.5x","1x","2x","4x"];
    void SetSpeed(int index) {speedIndex=index;audio?.Flush();statusKey=default;UpdateStatus();}
    void NextSpeed()=>SetSpeed((speedIndex+1)%Speeds.Length);
    void ToggleTopMost() {settings=settings with{TopMost=!settings.TopMost};TopMost=settings.TopMost;SaveSettings();}
    /// <summary>ツールバーとメニューの操作1つ。</summary>
    readonly record struct Command(string Text,Action Action,ToolButton? Button=null,Func<bool>? Checked=null,char Glyph='\0');
    /// <summary>右クリックのメニューを作る：ツールバーと同じ操作、速度、ウィンドウの表示、最小化・終了。</summary>
    void BuildMenu(Command[] commands) {
        var checks=new List<(ToolStripMenuItem Item,Func<bool> Checked)>();
        foreach(var command in commands) {
            var action=command.Action;var item=new ToolStripMenuItem(command.Text,MenuIcon(command.Glyph),(_,_)=>TryAction(action));
            if(command.Button==pause)pauseItem=item;
            if(command.Checked is not null)checks.Add((item,command.Checked));
            menu.Items.Add(item);
        }
        menu.Items.Insert(0,updateItem);
        menu.Items.Add(L.T("新しいバージョンを確認...","Check for a new version..."),MenuIcon(Theme.Icons.Download),(_,_)=>_=CheckForUpdate(true));
        menu.Items.Add(L.T("機械語の領域...","Machine-code area..."),MenuIcon(Theme.Icons.Code),(_,_)=>TryAction(ShowMachineCode));
        menu.Items.Add(L.T("11ピン通信（SIO）...","11-pin SIO..."),MenuIcon(Theme.Icons.Serial),(_,_)=>TryAction(ShowSio));
        menu.Items.Add(L.T("データフォルダを開く","Open the data folder"),MenuIcon(Theme.Icons.Folder),(_,_)=>TryAction(()=>Process.Start(new ProcessStartInfo(AppFolders.Prepare(root)){UseShellExecute=true})));
        var speedMenu=new ToolStripMenuItem(L.T("速度","Speed"),MenuIcon(Theme.Icons.Speed));
        for(int i=0;i<Speeds.Length;i++){int index=i;speedMenu.DropDownItems.Add(Speeds[i],null,(_,_)=>SetSpeed(index));}
        menu.Items.Add(speedMenu);
        menu.Items.Add(new ToolStripSeparator());
        var viewMenu=new ToolStripMenuItem(L.T("ウィンドウの表示","Window"),MenuIcon(Theme.Icons.Window));
        string[] views=[L.T("通常（タイトル・ボタンを表示）","Normal (title and buttons)"),L.T("本体だけ","Case only"),L.T("画面だけ","Screen only")];
        for(int i=0;i<views.Length;i++){var v=(WindowView)i;viewMenu.DropDownItems.Add(views[i],null,(_,_)=>TryAction(()=>SetView(v)));}
        menu.Items.Add(viewMenu);
        var topItem=new ToolStripMenuItem(L.T("常に手前に表示","Always on top"),null,(_,_)=>TryAction(ToggleTopMost));
        menu.Items.Add(topItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("最小化","Minimize"),MenuIcon(Theme.Icons.Minimize),(_,_)=>WindowState=FormWindowState.Minimized);
        menu.Items.Add(L.T("終了","Exit"),MenuIcon(Theme.Icons.Close),(_,_)=>Close());
        FluentMenuRenderer.Use(menu);
        menu.Opening+=(_,_)=>{
            foreach(var (item,isChecked) in checks)item.Checked=isChecked();
            if(pauseItem is not null){pauseItem.Text=pause.Text;pauseItem.Image?.Dispose();pauseItem.Image=MenuIcon(pause.Glyph);pauseItem.Checked=false;}
            for(int i=0;i<speedMenu.DropDownItems.Count;i++)((ToolStripMenuItem)speedMenu.DropDownItems[i]).Checked=i==speedIndex;
            for(int i=0;i<viewMenu.DropDownItems.Count;i++)((ToolStripMenuItem)viewMenu.DropDownItems[i]).Checked=i==(int)view;
            topItem.Checked=settings.TopMost;
        };
        surface.ContextMenuStrip=menu;ContextMenuStrip=menu;
    }
    // Notification only: a newer release is announced on the toolbar and in
    // the menu, and the user downloads it. The automatic check is quiet - no
    // dialog, no error - and does not announce a version the user skipped; one
    // asked for from the menu always answers.
    // 知らせるだけ：新しい版はツールバーとメニューに出す。自動の確認は黙って行い（ダイアログもエラーも出さない）、
    // 通知しないことにした版は知らせない。メニューからの確認は、いつも答えを出す。
    /// <summary>新しい版を確認する。新しければツールバーとメニューに知らせる（手動の確認なら、お知らせも開く）。</summary>
    /// <param name="manual">メニューから確認したか（結果やエラーも表示する）</param>
    async Task CheckForUpdate(bool manual) {
        Release? release;
        try {release=await UpdateCheck.FetchAsync();}
        catch(Exception ex) {
            if(manual && !IsDisposed)MessageBox.Show(this,L.T("新しいバージョンを確認できませんでした。\n","Could not check for a new version.\n")+ex.Message,"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }
        if(IsDisposed)return;
        settings=settings with{UpdateCheckedAt=DateTime.UtcNow};SaveSettings();
        if(release is null || !UpdateCheck.IsNewer(release)) {
            if(manual)MessageBox.Show(this,L.T($"最新のバージョンです（{UpdateCheck.Current}）。",$"This is the latest version ({UpdateCheck.Current})."),"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        ShowUpdate(release,manual);
    }
    /// <summary>新しい版をツールバーとメニューに知らせる（自動の確認では、通知しないことにした版は知らせない）。</summary>
    /// <param name="release">新しい版</param>
    /// <param name="manual">メニューから確認したか（お知らせのウィンドウも開く）</param>
    void ShowUpdate(Release release,bool manual) {
        if(!manual && release.Tag==settings.SkippedUpdate)return;
        available=release;
        updateNotice.Text=L.T($"新しいバージョン {release.Tag}",$"New version {release.Tag}");updateNotice.Visible=true;
        updateItem.Text=L.T($"新しいバージョン {release.Tag} があります...",$"Version {release.Tag} is out...");updateItem.Available=true;
        if(manual)OpenUpdate();
    }
    /// <summary>新しい版のお知らせを開く。</summary>
    void OpenUpdate() {
        if(available is null)return;
        using var dialog=new UpdateDialog(available,UpdateCheck.Way(available,programRoot));dialog.ShowDialog(this);
        if(dialog.Skip)SkipUpdate();
        // The new installer is up: this copy saves its state and gets out of its way.
        // 新しいインストーラーが動いたので、このエミュレータは状態を保存して終わる。
        if(dialog.Started)BeginInvoke(Close);
    }
    /// <summary>今知らせている版を、次から通知しないことにする（お知らせも消す）。</summary>
    void SkipUpdate() {
        if(available is null)return;
        settings=settings with{SkippedUpdate=available.Tag};SaveSettings();
        available=null;updateNotice.Visible=false;updateItem.Available=false;
    }
    /// <summary>次のウィンドウの表示へ（通常 → 本体だけ → 画面だけ → 通常）。</summary>
    void CycleView()=>SetView(view switch{WindowView.Normal=>WindowView.Body,WindowView.Body=>WindowView.Screen,_=>WindowView.Normal});
    void SetView(WindowView next)=>SetView(next,true);
    /// <summary>ウィンドウの表示を変える。絵の大きさと、画面上の LCD の位置は変えず、ウィンドウがそれを囲む。</summary>
    void SetView(WindowView next,bool keep) {
        if(next==view)return;
        var anchor=surface.PointToScreen(surface.LcdArea().Location);float zoom=surface.Zoom;
        if(view==WindowView.Normal) {
            normalMaximized=WindowState==FormWindowState.Maximized;
            if(normalMaximized)WindowState=FormWindowState.Normal;
            normalBounds=Bounds;
        }
        view=next;
        SuspendLayout();
        try {
            surface.SetScreenOnly(next==WindowView.Screen);
            if(next==WindowView.Normal) {
                Controls.Remove(surface);main.Controls.Add(surface,0,1);main.Visible=true;status.Visible=true;
                TransparencyKey=Color.Empty;surface.BackColor=Theme.Window;FormBorderStyle=FormBorderStyle.Sizable;MinimumSize=NormalMinimum;
                Bounds=normalBounds;if(normalMaximized)WindowState=FormWindowState.Maximized;
            } else {
                if(surface.Parent==main){main.Controls.Remove(surface);Controls.Add(surface);surface.BringToFront();}
                main.Visible=false;status.Visible=false;
                FormBorderStyle=FormBorderStyle.None;MinimumSize=Size.Empty;
                surface.BackColor=next==WindowView.Body?PocketSurface.SeeThrough:Theme.Window;
                TransparencyKey=next==WindowView.Body?surface.BackColor:Color.Empty;
                ClientSize=ViewSize(zoom);
            }
            surface.Resizable=next!=WindowView.Normal;
        } finally {ResumeLayout(true);}
        if(next!=WindowView.Normal) {
            surface.Arrange();var now=surface.PointToScreen(surface.LcdArea().Location);
            Location=new Point(Location.X+anchor.X-now.X,Location.Y+anchor.Y-now.Y);
        }
        Theme.SetCorners(Handle,next==WindowView.Screen?2:next==WindowView.Body?1:0);
        if(keep){RememberView();SaveSettings();}
        ActiveControl=surface;
        if(windows.TryGetValue("display",out var open) && open is DisplayDialog d)d.Sync(surface.RealLcd,surface.Contrast,view,settings.LcdAfterimage);
    }
    const float MinZoom=0.75f,MaxZoom=8;
    /// <summary>枠のない表示で、拡大率 zoom の絵がちょうど収まるウィンドウの大きさ。</summary>
    Size ViewSize(float zoom) {
        zoom=Math.Clamp(zoom,MinZoom,MaxZoom);var size=surface.ShownSize;
        return new Size((int)Math.Ceiling(size.Width*zoom)+surface.Border,(int)Math.Ceiling(size.Height*zoom)+surface.Border);
    }
    const int WMSZ_LEFT=1,WMSZ_TOP=3,WMSZ_TOPLEFT=4,WMSZ_TOPRIGHT=5,WMSZ_BOTTOM=6,WMSZ_BOTTOMLEFT=7;
    /// <summary>ドラッグ中のウィンドウの範囲を、絵の縦横の比に合わせる（つかんだ辺の反対側は動かさない）。</summary>
    internal Rectangle FitSizing(Rectangle r,int edge) {
        var size=surface.ShownSize;int border=surface.Border;
        float zoom=edge is WMSZ_TOP or WMSZ_BOTTOM?(r.Height-border)/size.Height:(r.Width-border)/size.Width;
        var fit=ViewSize(zoom);
        int left=edge is WMSZ_LEFT or WMSZ_TOPLEFT or WMSZ_BOTTOMLEFT?r.Right-fit.Width:r.Left;
        int top=edge is WMSZ_TOP or WMSZ_TOPLEFT or WMSZ_TOPRIGHT?r.Bottom-fit.Height:r.Top;
        return new Rectangle(left,top,fit.Width,fit.Height);
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct NativeRect {public int Left,Top,Right,Bottom;}
    protected override void WndProc(ref Message m) {
        const int WM_NCHITTEST=0x84,WM_SIZING=0x214,WM_NCLBUTTONDBLCLK=0xA3,WM_DEVICECHANGE=0x219;
        if(m.Msg==WM_DEVICECHANGE){padRescanAt=clock.Elapsed.TotalSeconds+0.5;}
        if(view!=WindowView.Normal) {
            switch(m.Msg) {
            case WM_NCHITTEST: {
                var p=surface.PointToClient(new Point(unchecked((short)(long)m.LParam),unchecked((short)((long)m.LParam>>16))));
                int edge=surface.EdgeAt(p);
                if(edge!=0){m.Result=edge;return;}
                break;
            }
            case WM_SIZING: {
                var r=System.Runtime.InteropServices.Marshal.PtrToStructure<NativeRect>(m.LParam);
                var fit=FitSizing(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),(int)m.WParam);
                System.Runtime.InteropServices.Marshal.StructureToPtr(new NativeRect{Left=fit.Left,Top=fit.Top,Right=fit.Right,Bottom=fit.Bottom},m.LParam,false);
                m.Result=1;return;
            }
            case WM_NCLBUTTONDBLCLK:return;
            }
        }
        base.WndProc(ref m);
    }
    void RememberView() {
        settings=view==WindowView.Normal?settings with{View=view}:settings with{View=view,ViewZoom=surface.Zoom,ViewLeft=Left,ViewTop=Top};
    }
    /// <summary>保存してあるウィンドウの表示に戻す（位置がどの画面にも入らなければ、位置だけは戻さない）。</summary>
    internal void RestoreView(HardwareSettings s) {
        if(s.View==WindowView.Normal)return;
        SetView(s.View,false);
        if(s.ViewZoom>0){ClientSize=ViewSize(s.ViewZoom);surface.Arrange();}
        var at=new Rectangle(new Point(s.ViewLeft,s.ViewTop),Size);
        if(Screen.AllScreens.Any(screen=>{var shown=Rectangle.Intersect(screen.WorkingArea,at);return shown.Width>=40 && shown.Height>=40;}))Location=at.Location;
        RememberView();SaveSettings();
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    void DragWindow() {
        if(view==WindowView.Normal)return;
        const int WM_NCLBUTTONDOWN=0xA1,HTCAPTION=2;
        ReleaseCapture();SendMessage(Handle,WM_NCLBUTTONDOWN,HTCAPTION,IntPtr.Zero);
    }
    void SetLcd(bool real,int contrast) {
        surface.SetLcd(real,contrast);settings=settings with{LcdDotLines=surface.RealLcd,LcdContrast=surface.Contrast};
        if(windows.TryGetValue("display",out var open) && open is DisplayDialog d)d.Sync(surface.RealLcd,surface.Contrast,view,settings.LcdAfterimage);
        if(!windows.ContainsKey("display"))SaveSettings();
    }
    void SetAfterimage(bool on) {
        settings=settings with{LcdAfterimage=on};surface.SetAfterimage(on && !testing);
        if(!windows.ContainsKey("display"))SaveSettings();
    }
    void SaveSettings() {if(!testing)TryAction(()=>settings.Save(Path.Combine(root,"state","settings.json")));}
    void ShowDisplay()=>ShowWindow("display",()=>{
        var dialog=new DisplayDialog(surface.RealLcd,surface.Contrast,view,settings.LcdAfterimage);
        dialog.LcdChanged=SetLcd;dialog.ViewChanged=v=>TryAction(()=>SetView(v));dialog.AfterimageChanged=SetAfterimage;
        dialog.FormClosed+=(_,_)=>SaveSettings();
        return dialog;
    });
    void AddAction(Control parent,string text,Action action,char glyph) {
        var b=new ToolButton{Text=text,AutoSize=true,Glyph=glyph,Margin=new Padding(0,0,2,0)};
        b.Click+=(_,_)=>TryAction(action);parent.Controls.Add(b);
    }
    const int CpuHz=KeyInput<HoldBy>.CpuHz;
    void QueueKey(int code)=>input.Tap(code);
    void QueueWith(int modifier,int code)=>input.TapWith(modifier,code);
    void Hold(Keys pcKey,int code,int modifier)=>input.Hold(new HoldBy(pcKey),code,modifier);
    void Hold(HoldBy pcKey,int code,int modifier)=>input.Hold(pcKey,code,modifier);
    void Unhold(Keys pcKey)=>input.Unhold(new HoldBy(pcKey));
    void Unhold(HoldBy pcKey)=>input.Unhold(pcKey);
    /// <summary>PC のキーが押された：文字キーの自動リピートかを記録する。</summary>
    void OnKeyDown(object? sender,KeyEventArgs e) {
        if(e.Alt)return;
        charRepeats=!downKeys.Add(e.KeyCode);
        if(!charRepeats)lastDown=e.KeyCode;
        if(e.KeyCode==Keys.ControlKey){e.Handled=true;e.SuppressKeyPress=true;}
    }
    /// <summary>ショートカット（Ctrl+C・Ctrl+D・Ctrl+V）と、文字にならないキー（矢印・Enter・F1 など）を処理する。</summary>
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
        if(keyData==(Keys.Control|Keys.C)){TryAction(ShowTextTransfer);return true;}
        if(keyData==(Keys.Control|Keys.D)){TryAction(ShowDebugger);return true;}
        if(keyData==(Keys.Control|Keys.V)){TryAction(()=>{
            if(!Clipboard.ContainsText(TextDataFormat.UnicodeText))throw new InvalidOperationException(L.T("クリップボードに文字列がありません。","The clipboard has no text."));
            Notify(PasteText(Clipboard.GetText(TextDataFormat.UnicodeText)));
        });return true;}
        var code=keyData&Keys.KeyCode;
        if((keyData&(Keys.Alt|Keys.Control))==0 && (code==Keys.Delete || Keyboard.Special.ContainsKey(code))) {
            bool repeat=!downKeys.Add(code);
            if(!repeat) {
                // DEL: SHIFT+INS (the E220: the key at CONST's place). Keyboard.Delete.
                if(code==Keys.Delete){var (key,with)=Keyboard.Delete(Keyboard.PowerOnSqrt);Hold(code,key,with);}
                else Hold(code,Keyboard.Codes[Keyboard.Special[code]],(keyData&Keys.Shift)!=0?Keyboard.Codes["SHIFT"]:-1);
            }
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }
    void OnKeyUp(object? sender,KeyEventArgs e){downKeys.Remove(e.KeyCode);Unhold(e.KeyCode);}
    /// <summary>PC で文字が入力された：対応する本体のキー（必要なら SHIFT 付き）を送る。</summary>
    void OnKeyPress(object? sender,KeyPressEventArgs e) {
        bool hold=downKeys.Contains(lastDown);
        if(char.IsControl(e.KeyChar)){e.Handled=true;return;}
        if(!charRepeats) {
            if(!KeyInput<HoldBy>.CharacterKey(e.KeyChar,out int code,out int modifier))
                Notify(L.T($"未対応のPC文字: {e.KeyChar}（画面のSHIFTとポケコンのキーで入力してください）",$"Unsupported PC character: {e.KeyChar} (use the on-screen SHIFT and pocket computer keys)"));
            else if(hold)Hold(lastDown,code,modifier);
            else if(modifier>=0)QueueWith(modifier,code);else QueueKey(code);
        }
        charRepeats=false;e.Handled=true;
    }
    /// <summary>文字列をキー入力として送る（KeyInput.Paste）。</summary>
    string PasteText(string value)=>input.Paste(value);
    /// <summary>キーを離す。keepQueue なら PC のキーの記録だけを消し、待ち行列（貼り付けの残り）は続ける。</summary>
    void ReleaseKeys(bool keepQueue=false) {
        if(keepQueue){input.UnholdAll();downKeys.Clear();charRepeats=false;return;}
        downKeys.Clear();charRepeats=false;
        if(input.Queue.Count>0)Notify(L.T("入力の残り（貼り付けの途中など）を取り消しました。","The keys still to be typed (a paste) were dropped."));
        // Machine code waiting for its typed reservation goes too: the machine may be another one (a
        // loaded state, a reset) by the time the queue is empty.
        // 確保の打ち込みを待っている機械語もやめる（待ち行列が空になる頃には、状態の読み込みやリセットで別の本体になっていることがある）。
        if(loader.Drop() is {} name)Notify(L.T($"機械語の領域の確保が途中で止まったため、{name} は読み込みませんでした。",$"Reserving the machine-code area was interrupted, so {name} was not loaded."));
        input.Clear();
        surface.ReleaseKeys();
    }
    string? notice;
    double noticeUntil;
    /// <summary>メッセージをステータスバーに5秒間出す。</summary>
    void Notify(string message){notice=message;noticeUntil=clock.Elapsed.TotalSeconds+5;statusKey=default;UpdateStatus();}
    static readonly double[] Rates=Speeds.Select(s=>double.Parse(s.TrimEnd('x'),System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    void Tick()=>Advance(pacer is null);
    /// <summary>画面の書き換えごと：本体を今まで進め、LCD をその場で描く。</summary>
    void Frame() {
        if(core is null)return;
        Advance(false);
        try {if(!paused || lcdSettling){UpdateDisplay();surface.Update();}}
        catch(Exception ex) {if(paused)return;paused=true;pause.Text=L.T("再開","Resume");ReleaseKeys();MessageBox.Show(ex.Message,L.T("実行停止","Execution stopped"));}
    }
    /// <summary>経過時間の分だけ本体を進め、音声・自動保存を行う。</summary>
    void Advance(bool draw) {
        double now=clock.Elapsed.TotalSeconds,elapsed=Math.Clamp(now-previous,0,0.1);previous=now;
        if(core is null)return;
        if(paused){if(draw && lcdSettling)UpdateDisplay();return;}
        try {
            PollPad(now);
            double rate=Rates[speedIndex];
            if(rate==1 && audio is not null)rate=audio.Pace();
            RunCycles((int)(elapsed*core.ClockHz*rate));
            int count=Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);audio?.Submit(soundBuffer,count);
            bool off=core.Off;
            if(!testing && (saveOwed || now-lastSaved>=5 || (off&&!lastOff))) {
                saveOwed=!AutoSave();
                if(!saveOwed)lastSaved=now;
            }
            bool powerChanged=off!=lastOff;lastOff=off;
            if(draw?(++tick&1)==0 || powerChanged:powerChanged)UpdateDisplay();
        } catch(Exception ex) {paused=true;pause.Text=L.T("再開","Resume");ReleaseKeys();MessageBox.Show(ex.Message,L.T("実行停止","Execution stopped"));}
    }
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
    // The 11-pin SIO's PC end (SioDialog): plugged in by the user, not kept in the settings (CTS up
    // would also answer the printer's ACK). What the machine sends is kept here until cleared.
    // 11 ピンの SIO の PC の側（SioDialog）。設定には残さない（CTS を上げたままだと、プリンタの ACK にも答えてしまう）。本体が送ったものはここにためる。
    bool sioWanted;
    readonly List<byte> sioReceived=new();
    void SetSio(bool on){if(core is null)return;core.SioConnected=on;sioWanted=on;if(!on)CloseCom();statusKey=default;UpdateStatus();}
    void ShowSio()=>ShowWindow("sio",()=>new SioDialog(()=>core,()=>core?.SioConnected??false,SetSio,()=>sioReceived,()=>com,OpenCom,CloseCom));
    // The COM port that stands for the PC on the 11 pins (a real machine on the far end, say); it takes the
    // machine's Format when opened.
    // 11 ピンの PC の代わりにつなぐ COM ポート（先に実機など）。開いたときの本体の Format に合わせる。
    SioComBridge? com;
    SioComBridge OpenCom(string name,int? speed) {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        CloseCom();
        if(!sioWanted)SetSio(true);
        com=new SioComBridge(name,core,speed);
        statusKey=default;UpdateStatus();
        return com;
    }
    void CloseCom(){var c=com;com=null;c?.Dispose();statusKey=default;}
    void UpdateDisplay() {
        if(core is null)return;
        core.Refresh();lcdSettling=surface.UpdateLcd();
        UpdateStatus();
    }
    readonly record struct StatusKey(Core Core,bool Off,int Speed,bool Paused,string? Audio,bool Muted,Exception? Saving,string? Notice,string? Pad,int MachineCode,bool Sio);
    StatusKey statusKey;
    /// <summary>ステータスバーを、表示する内容が変わったときだけ書き直す。</summary>
    void UpdateStatus() {
        if(core is null)return;
        if(notice is not null && clock.Elapsed.TotalSeconds>=noticeUntil)notice=null;
        // The machine-code area is read while the machine is on: switched off, the ROM may keep the RAM otherwise.
        // 機械語の領域は電源が入っているときだけ読む。
        var ml=core.Off?null:MachineCodeArea.Read(core);
        var key=new StatusKey(core,core.Off,speedIndex,paused,audio?.Error,settings.Muted,writer.Failure,notice,PadStatus(),ml?.Size??-1,sioWanted);
        if(key==statusKey)return;
        statusKey=key;
        var state=key.Off?new StatusBar.Part('\0',L.T("電源OFF（EscでON）","Power OFF (Esc turns ON)"),Theme.Dark?Color.FromArgb(150,150,150):Color.FromArgb(140,140,140))
            :paused?new StatusBar.Part('\0',L.T("一時停止","Paused"),Color.FromArgb(232,160,0),TogglePause,L.T("押すと再開します","Click to resume"))
            :new StatusBar.Part('\0',L.T("実行中","Running"),Color.FromArgb(16,160,60),TogglePause,L.T("押すと一時停止します","Click to pause"));
        var message=notice is not null?new StatusBar.Part(Theme.Icons.Info,notice)
            :writer.Failure is Exception failed?new StatusBar.Part(Theme.Icons.Warning,L.T("自動保存できません: ","Autosave failed: ")+failed.Message,Warn:true):null;
        var pad=key.Pad is null?null:new StatusBar.Part(Theme.Icons.Game,key.Pad,Click:()=>TryAction(ShowPad),
            Tip:(padDevice is not null?padDevice.Name+L.T($"\nプリセット: {padConfig.Current.Name}",$"\nPreset: {padConfig.Current.Name}"):L.T("コントローラーが見つかりません","No controller found"))+L.T("\n押すと「コントローラー」を開きます","\nClick to open the Controller window"),
            Short:padDevice is not null?L.T("接続中","on"):L.T("未接続","off"));
        // Every family has the SIO (the PC-E200 series, G813 and G815 too, with the same ports; sio.h).
        // SIO はどの系統にもある（PC-E200 系・G813・G815 も同じポート。sio.h）。
        var sio=new StatusBar.Part(Theme.Icons.Serial,key.Sio?(com is not null?$"SIO {com.Name}":L.T("SIO 接続中","SIO plugged in")):L.T("SIO 未接続","SIO unplugged"),Click:()=>TryAction(ShowSio),
            Tip:(key.Sio?L.T("11 ピンに PC をつないでいます","A PC is on the 11 pins"):L.T("11 ピンには何もつないでいません","Nothing is on the 11 pins"))+L.T("\n押すと「11ピン通信」を開きます","\nClick to open the 11-pin SIO window"),
            Short:key.Sio?L.T("接続","on"):L.T("未接続","off"));
        StatusBar.Part[] parts=[
            new(Theme.Icons.Chip,$"ROM {core.RomFamily} ({core.RomBanks}{L.T("頁"," banks")})",Tip:$"{core.RomBanks*16}KB\n{core.RomPath}",Short:core.RomFamily),
            new(Theme.Icons.Memory,"RAM 32KB",Short:"32KB"),
            new(Theme.Icons.Code,ml is not {Size:>0} m?L.T("機械語 なし","ML none"):L.T($"機械語 {RamLayout.Size(m.Size)}",$"ML {RamLayout.Size(m.Size)}"),Click:()=>TryAction(ShowMachineCode),
                Tip:(ml is {Size:>0} a?L.T($"機械語の領域 0100〜{0x100+a.Size-1:X4}（{a.Size} バイト）",$"Machine-code area 0100-{0x100+a.Size-1:X4} ({a.Size} bytes)"):L.T("機械語の領域は確保していません","No machine-code area is reserved"))
                    +L.T("\n押すと「機械語の領域」を開きます","\nClick to open the Machine-code area window"),Short:ml is {Size:>0} b?RamLayout.Size(b.Size):"-"),
            ..(sio is null?(StatusBar.Part[])[]:[sio]),
            new(settings.Muted||audio?.Error is not null?Theme.Icons.Mute:Theme.Icons.Volume,audio?.Error ?? (settings.Muted?L.T("消音","Muted"):L.T("音声ON","Sound on")),
                Click:audio is null?null:ToggleMute,Tip:settings.Muted?L.T("押すと音を出します","Click to unmute"):L.T("押すと消音します","Click to mute"),Warn:audio?.Error is not null,Short:audio?.Error is null && !settings.Muted?"ON":null),
            ..(pad is null?(StatusBar.Part[])[]:[pad]),
            new(Theme.Icons.Speed,L.T("速度 ","Speed ")+Speeds[speedIndex],Click:NextSpeed,Tip:L.T("押すと速度を切り替えます（0.5x → 1x → 2x → 4x）","Click for the next speed (0.5x → 1x → 2x → 4x)"),Short:Speeds[speedIndex]),
        ];
        // Shortened first: everything between the ROM and the speed, then the ROM, then the speed.
        // 短くする順：ROM と速度の間の欄、ROM、速度。
        status.ShortOrder=[..Enumerable.Range(1,parts.Length-2),0,parts.Length-1];
        status.SetParts(state,message,parts);
    }
    void ToggleMute() {
        settings=settings with{Muted=!settings.Muted};if(audio is not null)audio.Muted=settings.Muted;
        SaveSettings();UpdateStatus();
    }
    /// <summary>ROM を開き直す（今のコアは RAM などを保存してから破棄する）。</summary>
    /// <param name="path">ROM ファイル</param>
    /// <param name="restore">保存してある RAM と状態を復元するか</param>
    void SwitchRom(string path,bool restore) {
        var next=new Core(path);
        // The saved RAM goes into the new machine before it takes over; then the
        // machine starts from the reset, as the real one does with its RAM kept.
        // 保存した RAM は、差し替える前に新しいコアへ読む。読めなければ、それまでのコアのまま。
        try {
            if(core is not null) {ReleaseKeys();SavePersistent();loader.Drop();}
            if(restore && !testing){next.LoadMemory(MemoryDirectory(next));next.Reset();}
        }
        catch {next.Dispose();throw;}
        core?.Dispose();core=next;surface.Core=core;audio?.Flush();Keyboard.EqualsOnL=core.EqualsOnL;Keyboard.PowerOnSqrt=core.PowerOnSqrt;
        // The PC stays plugged into the new machine. PC はつないだまま。
        if(sioWanted)core.SioConnected=true;
        // The look follows the ROM's family (PC-G850 or PC-E200 series).
        // 外観は ROM の系統（PC-G850 系か PC-E200 系）に合わせる。
        SetAppearance(CurrentLook);
        paused=false;pause.Text=PauseCommand;
        if(restore && !testing) {
            // The snapshot resumes where the machine was, when it is at least as new as the RAM file.
            // 自動保存の状態は、RAM のファイル以上に新しいときだけ復元する（続きから動く）。
            string snapshot=AutoSavePath(),ram=Core.InternalFile(MemoryDirectory());
            if(File.Exists(snapshot) && (!File.Exists(ram) || File.GetLastWriteTimeUtc(snapshot)>=File.GetLastWriteTimeUtc(ram))) {
                try {core.Load(snapshot);}
                catch(Exception ex) {
                    // The file is kept under another name (.bad-date) first: the autosave would write over it
                    // within seconds, even while this message is open (one from a newer version among them).
                    // 先にファイルを別名（.bad-日時）で残す（自動保存が、このメッセージの表示中にも数秒で上書きする。新しい版のものも）。
                    string aside=snapshot+".bad-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    try {File.Move(snapshot,aside,true);} catch(Exception) {aside="";}
                    MessageBox.Show(L.T("状態を復元できなかったため、保存RAMから起動します。\n","Could not restore the snapshot, starting from the saved RAM.\n")+ex.Message
                        +(aside.Length>0?L.T($"\n元のファイルは {Path.GetFileName(aside)} として残しました。",$"\nThe file was kept as {Path.GetFileName(aside)}."):""),"PC-G850");
                }
            }
        }
        core.Run(core.ClockHz/2);
        Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);UpdateDisplay();previous=clock.Elapsed.TotalSeconds;
    }
    Form ShowWindow(string key,Func<Form> create) {
        if(windows.TryGetValue(key,out var open)&&!open.IsDisposed) {
            if(open.WindowState==FormWindowState.Minimized)open.WindowState=FormWindowState.Normal;
            open.Activate();return open;
        }
        var window=create();windows[key]=window;
        window.FormClosed+=(_,_)=>windows.Remove(key);
        window.Show(this);return window;
    }
    void ConfigureHardware() {
        ShowWindow("hardware",()=>{
            var dialog=new HardwareDialog(settings,core?.Family??PocketLayout.Family.G850,CurrentLook);
            dialog.Apply=edit=>{
                try {ReleaseKeys();ApplyHardware(edit(settings));return true;}
                catch(Exception ex) {MessageBox.Show(ex.Message,"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Error);return false;}
            };
            return dialog;
        });
    }
    /// <summary>設定を適用する。言語・テーマが変われば再起動する。</summary>
    void ApplyHardware(HardwareSettings next) {
        bool language=next.Language!=settings.Language || next.Theme!=settings.Theme;
        settings=next;
        // The look chosen is kept for the open ROM.
        // 選んだ外観は、開いている ROM の外観として覚える。
        if(core is not null)settings=settings.WithLook(core.Hash,settings.AppearanceOf(core.Family));
        if(language&&!testing){SaveSettings();Application.Restart();return;}
        SaveSettings();
        SetAppearance(CurrentLook);
        surface.SetLcd(settings.LcdDotLines,settings.LcdContrast);
        TopMost=settings.TopMost;
        if(audio is not null){audio.Muted=settings.Muted;audio.Volume=settings.Volume/100f;}
        previous=clock.Elapsed.TotalSeconds;statusKey=default;UpdateDisplay();
    }
    /// <summary>開いている ROM の外観（HardwareSettings.LookFor）。</summary>
    string CurrentLook=>core is null?settings.Appearance:settings.LookFor(core.Hash,core.Family,core.SuggestedAppearance);
    /// <summary>ウィンドウのタイトル：外観の機種名と、このアプリの版。</summary>
    internal static string Title(string model)=>$"{model} Emulator v{UpdateCheck.Current} | PokeComG850";
    void SetAppearance(string model) {
        float zoom=surface.Zoom;
        surface.SetModel(model);Text=Title(model);
        if(view!=WindowView.Normal){ClientSize=ViewSize(zoom);surface.Arrange();RememberView();}
    }
    void ShowTextTransfer()=>ShowWindow("text",()=>new ScreenTextDialog(()=>core?.ScreenText()??"",PasteText));
    void ShowDebugger()=>ShowWindow("debug",()=>new DebugDialog(()=>core));
    /// <summary>「機械語の領域」のウィンドウ：今の並びと大きさを見せ、適用でモニタの USER を打ち込む。</summary>
    void ShowMachineCode() {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        var area=core.Off?null:MachineCodeArea.Read(core);int free=MachineCodeArea.FreeBytes(core);
        if(area is not {} a || free<0)throw new InvalidOperationException(L.T("今の RAM からは機械語の領域を読めません。電源を入れ、BASIC の表示にしてから開いてください。","The machine-code area cannot be read from the RAM now. Turn the machine on and go to BASIC first."));
        ShowWindow("machine-code",()=>new MachineCodeDialog(RamLayout.Read(core),a.Size,MachineCodeArea.Largest(a.Size,free)){Apply=size=>{
            try {Notify(ReserveMachineCode(size));return true;}
            catch(Exception ex) {MessageBox.Show(this,ex.Message,L.T("機械語の領域","Machine-code area"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}
        }});
    }
    /// <summary>機械語の領域を 0100h から size バイトにする（ProgramLoader.Reserve）。</summary>
    internal string ReserveMachineCode(int size){ReleaseKeys(true);return loader.Reserve(size);}
    string PadConfigPath=>Path.Combine(root,"state","controller.json");
    void ShowPad()=>ShowWindow("controller",()=>new PadDialog(padConfig){Apply=next=>{
        try {
            if(padConfig.Unread && File.Exists(PadConfigPath)){MessageBox.Show(L.T("起動時に controller.json を読めなかったため、上書きせずに残しています。読めるようになってから（同期の完了など）エミュレータを起動し直してください。","controller.json could not be read at start, so it is kept as it is. Start the emulator again once it can be read (after syncing, for example)."),L.T("コントローラー","Controller"),MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}
            if(!testing)next.Save(PadConfigPath);
            ReleasePad();padConfig=next;padDevice=null;padScanAt=0;statusKey=default;UpdateStatus();
            return true;
        } catch(Exception ex) {MessageBox.Show(ex.Message,L.T("コントローラー","Controller"),MessageBoxButtons.OK,MessageBoxIcon.Error);return false;}
    }});
    string? PadStatus()=>!padConfig.Enabled?null:padDevice is not null?L.T("コントローラー 接続中","Pad connected"):L.T("コントローラー 未接続","Pad not connected");
    Task<List<PadDevice>>? padScan;
    double padRescanAt;
    /// <summary>コントローラーを読み、押されているボタンの割り当てのキーを押したままにする（離されたら離す）。</summary>
    void PollPad(double now) {
        if(testing)return;
        if(!padConfig.Enabled){ReleasePad();return;}
        if(padScan is {IsCompleted:true}) {
            var found=GamePad.Pick(padScan.IsCompletedSuccessfully?padScan.Result:[],padConfig.Device);padScan=null;padScanAt=now+3;
            if(found?.Id!=padDevice?.Id || found?.Index!=padDevice?.Index){ReleasePad();padDevice=found;statusKey=default;}
        }
        if(padScan is null && (padRescanAt>0 && now>=padRescanAt || padDevice is null && now>=padScanAt)){padRescanAt=0;padScan=Task.Run(GamePad.Scan);}
        if(padDevice is null)return;
        if(ActiveForm!=this){ReleasePad();return;}
        if(!GamePad.Read(padDevice,padPressed)){padDevice=null;padScanAt=now+1;ReleasePad();statusKey=default;return;}
        PressPad(padPressed);
    }
    void PressPad(IEnumerable<string> controls) {
        padWanted.Clear();
        var map=padConfig.Current.Map;
        foreach(var c in controls)if(map.TryGetValue(c,out string? b))padWanted.Add(b);
        foreach(var by in input.Holding.Keys.Where(h=>h.Binding is not null && !padWanted.Contains(h.Binding)).ToArray())Unhold(by);
        foreach(var b in padWanted)if(PadConfig.Parse(b,out int code,out int modifier))Hold(new HoldBy(Keys.None,b),code,modifier);
    }
    void ReleasePad(){foreach(var by in input.Holding.Keys.Where(h=>h.Binding is not null).ToArray())Unhold(by);}
    /// <summary>ROM ファイルを選んで開く。</summary>
    void OpenRom() {
        using var d=new OpenFileDialog{Filter=L.T("PC-G850系・PC-E200系・PC-G813・PC-G815 の ROM (*.rom;*.bin)|*.rom;*.bin|頁ごとに分かれた ROM の1枚 (rom00.txt など)|rom*.txt;rom*.ihx;rom*.hex;rom*.bin;bank*.bin|すべてのファイル|*.*","PC-G850, PC-E200 series, PC-G813 or PC-G815 ROM (*.rom;*.bin)|*.rom;*.bin|One bank of a split ROM (rom00.txt ...)|rom*.txt;rom*.ihx;rom*.hex;rom*.bin;bank*.bin|All files|*.*"),InitialDirectory=Path.Combine(root,"rom")};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        OpenRomFile(d.FileName);
    }
    /// <summary>ROM ファイルを開き、次の起動でも使うよう設定に残す。</summary>
    void OpenRomFile(string path) {
        SwitchRom(path,true);
        settings=settings with{RomFile=core!.RomPath};
        SaveSettings();
    }
    // A file dropped on the window: a state (.g850state) is loaded, a ROM (.rom) opened, anything else goes to
    // "Load program", which takes only the kinds it knows and refuses the rest (an image was typed in as keys).
    // ウィンドウに落としたファイル：状態（.g850state）は読み込み、ROM（.rom）は開く。ほかは「プログラム読込」へ
    // （知っている種類だけを読み、ほかは断る。前は画像などもキー入力として打っていた）。
    /// <summary>落としたファイルを、種類に合わせて読み込む。</summary>
    /// <returns>知らせるメッセージ</returns>
    internal string DropFile(string path) {
        string extension=Path.GetExtension(path).ToLowerInvariant();
        if(extension==".g850state"){LoadStateFile(path);return L.T($"状態を読み込みました: {Path.GetFileName(path)}",$"Loaded the state {Path.GetFileName(path)}.");}
        if(extension==".rom"){OpenRomFile(path);return L.T($"ROM を開きました: {Path.GetFileName(path)}",$"Opened the ROM {Path.GetFileName(path)}.");}
        return LoadProgramFile(path,settings.LoadRun);
    }
    /// <summary>「プログラム読込」：ファイルを選んで本体に読み込む（チェックで、読み込んだあと実行する）。</summary>
    // The check box is remembered, and a file dropped on the window goes the same way.
    // チェックは設定に残し、ウィンドウに落としたファイルも同じにする。
    void LoadFile() {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        bool run=settings.LoadRun;
        string? path=FileDialogs.OpenWithCheck(this,[(L.T("BASIC・機械語・C・アセンブラ・テキスト (*.bas;*.txt;*.bin;*.ihx;*.hex;*.c;*.asm)","BASIC, machine code, C, assembler and text (*.bas;*.txt;*.bin;*.ihx;*.hex;*.c;*.asm)"),"*.bas;*.txt;*.bin;*.hex;*.ihx;*.c;*.asm"),(L.T("すべてのファイル","All files"),"*.*")],
            settings.LoadFolder,L.T("読み込んだら実行する（BASIC は RUN、機械語は CALL）","Run after loading (RUN for BASIC, CALL for machine code)"),ref run);
        string folder=path is null?settings.LoadFolder:Path.GetDirectoryName(path)??"";
        if(run!=settings.LoadRun || folder!=settings.LoadFolder){settings=settings with{LoadRun=run,LoadFolder=folder};SaveSettings();}
        if(path is not null)Notify(LoadProgramFile(path,run));
    }
    /// <summary>「プログラム書出」：今の BASIC のプログラムを、テキストのファイルに書く。</summary>
    void SaveProgram() {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        var listing=core.Basic.List(core);
        if(listing.Lines==0)throw new InvalidOperationException(L.T("BASIC のプログラムがありません。","There is no BASIC program."));
        using var d=new SaveFileDialog{Filter=L.T("BASIC (*.bas)|*.bas|テキスト (*.txt)|*.txt|すべてのファイル|*.*","BASIC (*.bas)|*.bas|Text (*.txt)|*.txt|All files|*.*"),FileName="PROGRAM.bas",
            InitialDirectory=Directory.Exists(settings.LoadFolder)?settings.LoadFolder:""};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        Notify(WriteProgram(d.FileName,listing));
    }
    // UTF-8 without a mark, lines ending in CR LF: "Load program" reads it back to the same bytes.
    // UTF-8（BOM なし）、行の終わりは CR LF。「プログラム読込」で読み直すと同じバイトになる。
    /// <summary>BASIC のプログラムのテキストをファイルに書き、知らせるメッセージを返す。</summary>
    static string WriteProgram(string path,(string Text,int Lines,int Unknown) listing) {
        AtomicFile.Write(path,new System.Text.UTF8Encoding(false).GetBytes(listing.Text));
        string done=L.T($"BASIC のプログラム {listing.Lines} 行を {Path.GetFileName(path)} に書き出しました。",$"Saved {listing.Lines} lines of the BASIC program to {Path.GetFileName(path)}.");
        return listing.Unknown==0?done:done+L.T($" PC の文字にない {listing.Unknown} 文字は「?」にしました。",$" {listing.Unknown} characters with no PC character became '?'.");
    }
    internal string TestExport(string path)=>WriteProgram(path,core!.Basic.List(core));
    // A BASIC program goes straight into RAM, machine code into RAM (the machine-code area reserved
    // first when it reaches past it), other text is typed in: ProgramLoader (src/ui), which every
    // window shares. Its questions come here as message boxes; a test answers them by TestAnswer.
    // 読み込みは ProgramLoader（src/ui。ほかの OS の画面と共通）。質問はここでメッセージボックスにする。テストでは TestAnswer が答える。
    /// <summary>ファイルを本体に読み込む：BASIC なら RAM へ直接、機械語なら RAM へ、ほかはキー入力として送る。</summary>
    /// <param name="path">読み込むファイル</param>
    /// <param name="run">読み込んだあと実行する（BASIC は RUN、機械語は CALL）</param>
    /// <param name="address">BIN を書く番地（null なら聞く）</param>
    /// <returns>知らせるメッセージ</returns>
    internal string LoadProgramFile(string path,bool run,int? address=null){loader.Kinds=settings.LoadKinds;return loader.Load(path,run,address).GetAwaiter().GetResult();}
    /// <summary>テスト用：質問（題、文）への答え。null なら、テストではいつも「はい」。</summary>
    internal Func<string,string,ProgramLoader.Answer>? TestAnswer;
    Task<ProgramLoader.Answer> Ask(string title,string question,bool cancel) {
        if(TestAnswer is not null)return Task.FromResult(TestAnswer(title,question));
        if(testing)return Task.FromResult(ProgramLoader.Answer.Yes);
        var icon=title==ProgramLoader.RunAddressTitle?MessageBoxIcon.Question:cancel?MessageBoxIcon.Question:MessageBoxIcon.Warning;
        var r=MessageBox.Show(this,question,title,cancel?MessageBoxButtons.YesNoCancel:MessageBoxButtons.YesNo,icon);
        return Task.FromResult(r==DialogResult.Yes?ProgramLoader.Answer.Yes:r==DialogResult.No?ProgramLoader.Answer.No:ProgramLoader.Answer.Cancel);
    }
    Task<string?> AskText(string title,string question,string value)=>Task.FromResult(testing?value:Prompt.Ask(this,title,question,value));
    void SaveState() {
        if(core is null)return;ReleaseKeys();
        using var d=new SaveFileDialog{Filter=L.T("PC-G850系・PC-E200系 state|*.g850state","PC-G850 or PC-E200 series state|*.g850state"),FileName=CurrentLook+".g850state"};
        if(d.ShowDialog(this)==DialogResult.OK)core.Save(d.FileName);
    }
    void LoadState() {
        if(core is null)return;ReleaseKeys();
        using var d=new OpenFileDialog{Filter=L.T("PC-G850系・PC-E200系 state|*.g850state","PC-G850 or PC-E200 series state|*.g850state")};
        if(d.ShowDialog(this)==DialogResult.OK)LoadStateFile(d.FileName);
    }
    /// <summary>状態のファイルを読み込む（今の RAM と状態は先に保存する）。</summary>
    void LoadStateFile(string path) {
        if(core is null)throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        ReleaseKeys();SavePersistent();
        core.Load(path);
        audio?.Flush();UpdateDisplay();
    }
    /// <summary>RESET 穴：RAM を保存してから CPU を再起動する（RAM は消さない。ROM が初期化するかを聞くことがある）。</summary>
    void ResetPin() {
        if(core is null)return;
        ReleaseKeys();SavePersistent();core.Reset();audio?.Flush();
        core.Run(core.ClockHz/2);
        UpdateDisplay();
    }
    /// <summary>オールリセット：状態を別のファイルに残してからリセットし、ROM の確認画面（MEMORY CLEAR O.K.?）を出す。</summary>
    void AllReset() {
        if(core is null)return;
        ReleaseKeys();SavePersistent();
        if(!testing)core.Save(Path.Combine(root,"state","before-reset-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".g850state"));
        core.Reset();audio?.Flush();core.Run(core.ClockHz);UpdateDisplay();
        Notify(L.T("オールリセット: 画面の Y／N で、メモリを消去するか選んでください。","All reset: answer Y/N on the screen to choose whether to clear the memory."));
    }
    void Help() {
        string manual=Path.Combine(programRoot,"manual",L.En?"index_en.html":"index.html");
        if(File.Exists(manual)){Process.Start(new ProcessStartInfo(manual){UseShellExecute=true});return;}
        MessageBox.Show(L.En?HelpEnglish:HelpJapanese,L.T($"使い方 / PC-G850系・PC-E200系・PC-G813・PC-G815 v{UpdateCheck.Current}",$"Help / PC-G850, PC-E200 series, PC-G813 and PC-G815 v{UpdateCheck.Current}"));
    }
    const string HelpJapanese="初回：「MEMORY CLEAR O.K.?」が出たら Y\nRUNモード：1+2 → Enter\nBASIC キー（PCのF1）で RUN ⇔ PRO\nプログラム：PROで 10 PRINT 123 → Enter、RUNで RUN → Enter\n\nPCのキー：Esc=ON/BREAK、F1=BASIC、F2=TEXT、F3/Home=CLS、F4=2ndF、F5=ANS、F6=CONST、F7=MDF、F8=カナ、F9=CAPS、Delete=DEL（SHIFT+INS）\nSHIFTをクリックすると次のキーまで保持します。\n\n文字入出力：LCD文字のコピー／クリップボードからキー入力\nCtrl+C：文字入出力 / Ctrl+V：直接貼り付け / Ctrl+D：デバッグ\nプログラム読込：BASIC（どの行も行番号つきのテキスト）は RAM へ直接入れます（RUN か PRO モードで。今のプログラムと置き換え）。機械語は、.bin は番地を聞いて、.hex（Intel HEX）はファイルの番地へ書き込みます。.c と .asm（本体の C・アセンブラのソース）は TEXT に入れます。ほかのテキストはキー入力として送ります。ウィンドウへのドラッグ＆ドロップでも読み込めます。\n機械語が機械語の領域（0100〜、モニタの USER）の外にかかるときは、先に確保するかを聞きます。右クリックのメニューの「機械語の領域...」でも大きさを決められます。\n「読み込んだら実行する」に印を付けると、BASIC は RUN、機械語は CALL を打ちます（CALL する番地は、分からなければ中身から推定して聞きます）。種類ごとにするかどうかは「設定」で選べます。\n11ピン通信：右クリックのメニューの「11ピン通信（SIO）...」で、TEXT の Sio、モニタの R・W、OPEN \"COM:\" の相手になります。\nプログラム書出：RAM の BASIC のプログラムをテキストで保存します。\nRAM（32KB）と状態は ROM ごとに、5秒ごと・電源OFF・終了時に保存します。\nRESET穴とオールリセットは ROM の「MEMORY CLEAR O.K.?」を出します。N でメモリを残せます。\n\nPC-E200系（E200・E220・G802）、PC-G813、PC-G815 の ROM も開けます。外観は「設定」で、ROM が動かす液晶の作りに合うものから選び、ROM ごとに覚えます（ROM のない機種の外観は写真から描いたもの）。\nPCのキーは、G850 と同じ位置のキーに当たります（例：E220 では F1 が CAL、F2 が BASIC）。";
    const string HelpEnglish="First run: answer Y to \"MEMORY CLEAR O.K.?\"\nRUN mode: 1+2 → Enter\nThe BASIC key (F1 on the PC) switches RUN / PRO\nProgram: in PRO, 10 PRINT 123 → Enter; in RUN, RUN → Enter\n\nPC keys: Esc=ON/BREAK, F1=BASIC, F2=TEXT, F3/Home=CLS, F4=2ndF, F5=ANS, F6=CONST, F7=MDF, F8=KANA, F9=CAPS, Delete=DEL (SHIFT+INS)\nClicking SHIFT holds it for the next key.\n\nText I/O: copy LCD text / type from the clipboard\nCtrl+C: Text I/O / Ctrl+V: paste directly / Ctrl+D: Debug\nLoad program: a BASIC program (text, every line numbered) goes straight into RAM (at the RUN or PRO prompt; it replaces the program). Machine code is written to RAM: a .bin at the address you give, a .hex (Intel HEX) at the addresses in the file. A .c or .asm (a source for the machine's C or assembler) goes into TEXT. Other text is typed in as keys. A file dropped on the window loads too.\nMachine code that reaches past the machine-code area (0100-, the monitor's USER) is offered the area first. \"Machine-code area...\" in the right-click menu sets its size too.\nWith \"Run after loading\" checked, RUN is typed for BASIC and CALL for machine code (where to CALL, when not known, is guessed from its bytes and asked). Settings chooses this for each kind.\n11-pin SIO: \"11-pin SIO...\" in the right-click menu plugs a PC into TEXT's Sio, the monitor's R and W, and OPEN \"COM:\".\nSave program: the BASIC program in RAM is saved as text.\nThe RAM (32KB) and the state are saved for each ROM every 5 s, at power off and at exit.\nThe RESET hole and All Reset bring up the ROM's \"MEMORY CLEAR O.K.?\"; N keeps the memory.\n\nPC-E200 series (E200, E220, G802), PC-G813 and PC-G815 ROMs open too. In Settings, choose a case made for the glass the ROM drives; the choice is kept for each ROM (the looks of models with no ROM here are drawn from photos).\nThe PC keys reach the keys in the G850 places (on the E220, F1 is CAL and F2 is BASIC).";
    /// <summary>キーを離してから action を実行し、例外はメッセージで示す。</summary>
    void TryAction(Action action) {
        ReleaseKeys(true);
        try {action();}
        catch(OperationCanceledException ex) {if(testing)throw;Notify(ex.Message);}
        catch(Exception ex) {if(testing)throw;MessageBox.Show(ex.Message,"PC-G850",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    // For Shot: the machine, typing, and the surface.
    internal Core TestCore=>core??throw new InvalidOperationException("ROM not loaded");
    internal PocketSurface TestSurface=>surface;
    internal string TestPaste(string text){string result=PasteText(text);while(!input.Idle)RunCycles(CpuHz/10);core!.Run(CpuHz/2);UpdateDisplay();return result;}
    internal void TestTap(string key){input.Tap(Keyboard.Codes[key]);while(!input.Idle)RunCycles(CpuHz/10);core!.Run(CpuHz/2);UpdateDisplay();}
    internal void TestRun(double seconds){RunCycles((int)(CpuHz*seconds));UpdateDisplay();}
    // The sound check: frames of a 60th of a second, as the window runs them; the samples made should
    // be 48,000 a second (more means the machine ran ahead of real time and the surplus is cut).
    // 音の確認：ウィンドウと同じく 1/60 秒ずつ動かし、作られたサンプル数を数える（1秒に 48,000 のはず。多ければ本体が実時間より先に進み、余りが捨てられる）。
    internal (long Samples,ulong Cycles) TestSound(double seconds) {
        long samples=0;ulong start=core!.Cycles;
        // What the steps before left in the queue is not counted (it holds up to 65,535).
        // 前の手順でたまった分（最大 65,535）は数えない。
        while(Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length)>0){}
        int frames=(int)(seconds*60);
        for(int i=0;i<frames;i++){RunCycles(core.ClockHz/60);samples+=Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);}
        return (samples,core.Cycles-start);
    }
    internal string TestLoad(string path,bool run=false,int? address=null)=>LoadProgramFile(path,run,address);
    internal void TestSettings(Func<HardwareSettings,HardwareSettings> edit)=>ApplyHardware(edit(settings));
    internal void TestPressed(string key,bool down)=>surface.SetPressed(key,down);
    internal void TestView(string name)=>SetView(Enum.Parse<WindowView>(name,true),false);
    internal void TestAfterimage(bool on)=>surface.SetAfterimage(on);
    internal void TestResetPin()=>ResetPin();
    // For SmokeTest and ManualShots: time in tenths (so that a load waiting for its reservation goes on),
    // the windows, the menu and the status bar.
    // SmokeTest・ManualShots 用：0.1 秒ずつ進める（確保を待つ読み込みが続くように）、ウィンドウ、メニュー、ステータスバー。
    internal void TestSettle(double seconds){for(double t=0;t<seconds;t+=0.1)RunCycles(CpuHz/10);UpdateDisplay();}
    internal ContextMenuStrip TestMenu=>menu;
    internal void TestShowUpdate(Release release)=>ShowUpdate(release,false);
    internal void TestSkipUpdate()=>SkipUpdate();
    internal (bool Visible,string Text,bool InMenu) TestUpdateNotice=>(updateNotice.Visible,updateNotice.Text,updateItem.Available);
    internal HardwareSettings TestCurrentSettings=>settings;
    internal string TestRoot=>root;
    internal string TestStatus=>status.Text;
    internal Form TestWindow(string key){
        (key switch{"debug"=>(Action)ShowDebugger,"machine-code"=>ShowMachineCode,"sio"=>ShowSio,"text"=>ShowTextTransfer,"display"=>ShowDisplay,"hardware"=>ConfigureHardware,"controller"=>ShowPad,_=>throw new ArgumentException(key)})();
        Application.DoEvents();return windows[key];
    }
    internal void TestSio(bool on)=>SetSio(on);
    internal List<byte> TestSioReceived=>sioReceived;
    internal void TestClearNotice(){notice=null;statusKey=default;UpdateStatus();}
}
