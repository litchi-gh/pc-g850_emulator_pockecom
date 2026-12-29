// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/avalonia/Windows.cs (2026-12-02, commit c1f356e). The settings are the PC-G850's
// (src/desktop/HardwareSettings.cs: the look, language, theme, volume); the E500's RAM card, CE-140F, machine-code
// area windows are not here, as the Windows program has none of them. The new-version notice (UpdateWindow) is
// the E500's, added 2026-12-04 with the Windows program's.
// 設定は PC-G850 のもの（src/desktop/HardwareSettings.cs：外観・言語・テーマ・音量）。E500 の RAM カード・CE-140F・機械語エリアの窓は、
// Windows 版にないので作らない。新しい版のお知らせ（UpdateWindow）は、Windows 版と一緒に 2026-12-04 に E500 のものから足した。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
namespace PokeCom;

/// <summary>「設定」ウィンドウ（外観・言語・テーマ・音声）。LCD の表示は「画面」ウィンドウ。</summary>
internal sealed class SettingsWindow : AppWindow
{
    readonly ComboBox appearance=new(){Width=170},language=new(){Width=170},theme=new(){Width=220};
    readonly CheckBox muted=new(){Content=L.T("消音","Mute")},topMost=new(){Content=L.T("常に手前に表示","Always on top")},
        checkUpdates=new(){Content=L.T("起動時に新しいバージョンを確認する（1日に1回）","Check for a new version at start-up (once a day)")},
        autoOff=new(){Content=L.T("自動電源OFF（実機と同じ）","Auto power off (as the real one)")};
    /// <summary>WAV を読み込んだら BLOAD（CLOAD）を打つか。命令の名前は ROM の系統で違う。</summary>
    readonly CheckBox tapeAuto=new();
    // "Load program": run after loading, and what it does for each kind (as the Windows window).
    // 「プログラム読込」：読み込んだら実行する、と種類ごとにすること（Windows 版と同じ）。
    // On Windows the same check box is in the file window; elsewhere "Load program" asks after the file is chosen.
    // Windows ではファイルを選ぶウィンドウに同じチェックがある。ほかのシステムでは、選んだあとに聞く。
    readonly CheckBox loadRun=new(){Content=OperatingSystem.IsWindows()?L.T("読み込んだら実行する（ファイルを選ぶウィンドウのチェックと同じ）","Run after loading (the same as the check box in the file window)")
            :L.T("読み込んだら実行する（「プログラム読込」では、ファイルを選んだあとに聞きます）","Run after loading (\"Load program\" asks after the file is chosen)")},
        runBasic=new(){Content=L.T("BASIC は RUN する","RUN BASIC"),Margin=new(20,0,0,0)},
        callCode=new(){Content=L.T("機械語は CALL する","CALL machine code"),Margin=new(20,0,0,0)},
        askCall=new(){Content=L.T("CALL する番地が中身からの推定のときは、先に聞く","Ask first when the address to CALL is a guess from the bytes"),Margin=new(40,0,0,0)},
        runSource=new(){Content=L.T("C はコンパイルして実行、アセンブラはアセンブルする（G850 系）","Compile and run C, assemble assembler (G850 series)"),Margin=new(20,0,0,0)};
    readonly NumericUpDown volume=new(){Minimum=0,Maximum=100,Width=130,FormatString="0",Increment=5};
    /// <summary>「適用」で呼ぶ処理。引数は今の設定にウィンドウの値を重ねる関数。false を返すとウィンドウを閉じない。</summary>
    internal Func<Func<HardwareSettings,HardwareSettings>,Task<bool>>? Apply;
    sealed record Look(string Value){public override string ToString()=>Value is "PC-G820" or "PC-G830"?Value+"(S)":Value;}
    HardwareSettings Over(HardwareSettings current)=>(current with{
        Muted=muted.IsChecked==true,Volume=(int)(volume.Value??50),TopMost=topMost.IsChecked==true,CheckUpdates=checkUpdates.IsChecked==true,
        AutoPowerOff=autoOff.IsChecked==true,TapeAutoLoad=tapeAuto.IsChecked==true,
        LoadRun=loadRun.IsChecked==true,LoadRunBasic=runBasic.IsChecked==true,LoadCallCode=callCode.IsChecked==true,LoadAskCall=askCall.IsChecked==true,LoadRunSource=runSource.IsChecked==true,
        Language=L.Codes[Math.Max(0,language.SelectedIndex)],Theme=HardwareSettings.Themes[Math.Max(0,theme.SelectedIndex)]}).WithAppearance(((Look)appearance.SelectedItem!).Value);
    /// <summary>ウィンドウを作る。</summary>
    /// <param name="settings">今の設定（初期値）</param>
    /// <param name="family">開いている ROM の系統（選べる外観がその液晶の作りのものになる）</param>
    /// <param name="current">今の外観</param>
    internal SettingsWindow(HardwareSettings settings,PocketLayout.Family family,string current) : base(L.T("設定","Settings"),600) {
        // The G820S and G830S look as the G820 and G830 do, so those two are shown with (S); the value kept stays PC-G820, PC-G830.
        // G820S・G830S は G820・G830 と同じ外観なので、この 2 つは (S) をつけて見せる（覚える値は PC-G820・PC-G830 のまま）。
        var looks=HardwareSettings.AppearancesOf(family).Select(a=>new Look(a)).ToArray();
        appearance.ItemsSource=looks;appearance.SelectedItem=looks.FirstOrDefault(l=>l.Value==current)??looks[0];
        language.ItemsSource=(string[])["日本語","English"];language.SelectedIndex=Math.Max(0,Array.IndexOf(L.Codes,L.Codes.Contains(settings.Language)?settings.Language:L.Default));
        theme.ItemsSource=(string[])[L.T("システムに合わせる","As the system"),L.T("ライト","Light"),L.T("ダーク","Dark")];theme.SelectedIndex=Math.Max(0,Array.IndexOf(HardwareSettings.Themes,settings.Theme));
        const double W=150;
        var body=new StackPanel{Spacing=10};
        body.Children.Add(Ui.CardOf(L.T("表示","Display"),Ui.Stack(Ui.Row(Ui.Label(L.T("言語 / Language","Language / 言語"),W),language),Ui.Row(Ui.Label(L.T("テーマ","Theme"),W),theme),
            Ui.Note(L.T("言語・テーマは、適用するとエミュレータを再起動します（状態は保存）。","A new language or theme restarts the emulator when applied (the state is saved)."),520))));
        body.Children.Add(Ui.CardOf(L.T("本体","Machine"),Ui.Stack(Ui.Row(Ui.Label(L.T("本体の外観","Appearance"),W),appearance),Ui.Note(family==PocketLayout.Family.G815
            ?L.T("開いている ROM は PC-G815 です（行間のない液晶）。RAM は 32KB です。","The open ROM is a PC-G815 (a glass with no gap between the lines). RAM is 32KB.")
            :family is PocketLayout.Family.E200 or PocketLayout.Family.G813
            ?L.T("開いている ROM は字の升にすき間のある液晶のものです。E200・E220・G801・G802・G803・G805・G811・G813・G820・G830 の外観から選べます（G801・G803・G805・G811・G820・G830 は ROM がなく、写真から描いたもの）。外観は ROM ごとに覚えます。","The open ROM drives a glass of character cells with gaps. Choose the E200, E220, G801, G802, G803, G805, G811, G813, G820 or G830 look (the G801, G803, G805, G811, G820 and G830 have no ROM here; they are drawn from photos). The look is kept for each ROM.")
            :L.T("開いている ROM（PC-G850 系）の外観を選びます。G850 系はキーの並びが同じで、本体の色と型番だけが変わります。RAM は 32KB です。","Choose the look for the open ROM (PC-G850 series). The G850 series share one key layout; only the colour and the model name change. RAM is 32KB."),520))));
        loadRun.IsChecked=settings.LoadRun;runBasic.IsChecked=settings.LoadRunBasic;callCode.IsChecked=settings.LoadCallCode;askCall.IsChecked=settings.LoadAskCall;runSource.IsChecked=settings.LoadRunSource;
        void Enable(){runBasic.IsEnabled=callCode.IsEnabled=runSource.IsEnabled=loadRun.IsChecked==true;askCall.IsEnabled=loadRun.IsChecked==true && callCode.IsChecked==true;}
        loadRun.IsCheckedChanged+=(_,_)=>Enable();callCode.IsCheckedChanged+=(_,_)=>Enable();Enable();
        body.Children.Add(Ui.CardOf(L.T("プログラム読込","Load program"),Ui.Stack(loadRun,runBasic,callCode,askCall,runSource,
            Ui.Note(L.T("ウィンドウにファイルを落としたときも同じです。","The same for a file dropped on the window."),520))));
        string load=family==PocketLayout.Family.G850?"BLOAD":"CLOAD",save=family==PocketLayout.Family.G850?"BSAVE":"CSAVE";
        tapeAuto.Content=L.T($"WAV を読み込んだら {load}（{load} M）を打つ",$"Type {load} ({load} M) after loading a WAV");tapeAuto.IsChecked=settings.TapeAutoLoad;autoOff.IsChecked=settings.AutoPowerOff;
        body.Children.Add(Ui.CardOf(L.T("カセット","Cassette"),Ui.Stack(tapeAuto,Ui.Note(L.T($"WAV は「プログラム読込」でテープとして入れます。チェックしないときは入れるだけで、自分で {load} を打つと読み込みます。{save} の音が終わると、WAV の保存先を聞きます。",
            $"Load program puts a WAV in as a tape. Unticked, it is only put in, and is read when you type {load}. When a {save} ends, you are asked where to save it as a WAV."),520))));
        muted.IsChecked=settings.Muted;topMost.IsChecked=settings.TopMost;checkUpdates.IsChecked=settings.CheckUpdates;volume.Value=settings.Volume;
        body.Children.Add(Ui.CardOf(L.T("音・その他","Sound and more"),Ui.Stack(Ui.Row(Ui.Label(L.T("音量 (%)","Volume (%)"),W),volume,muted),autoOff,Ui.Note(L.T("外すと、操作しないまま約 10 分たっても本体の電源が切れません。","Unticked, the machine does not switch itself off after about 10 minutes untouched."),520),topMost,checkUpdates)));
        var ok=Ui.Button(L.T("適用","Apply"),async ()=>{if(Apply is null || await Apply(Over))Close();},true);ok.IsDefault=true;
        // Scrolled on a screen too low for it all, as the Windows program's window was.
        // 画面に収まらないときはスクロールする（WinForms 版と同じ）。
        Fill(body,Ui.Footer(null,ok,Ui.Button(L.T("閉じる","Close"),Close)),true);
    }
}

// Made after PockeCom_PC-E500/Emulator/src/avalonia/Windows.cs (2026-12-04): the new-version notice, as there.
// 新しい版のお知らせは PC-E500 のものと同じ（2026-12-04）。
/// <summary>新しい版のお知らせ（変更点、ダウンロードのページ。Windows のインストール版はインストーラーを、install.sh で入れたものは install.sh を起動でき、.deb は更新のコマンドを見せる）。</summary>
internal sealed class UpdateWindow : AppWindow
{
    /// <summary>「この版は通知しない」を押したか。</summary>
    internal bool Skip {get;private set;}
    /// <summary>新しい版を入れ終えたか（エミュレータを起動し直す）。</summary>
    internal bool Updated {get;private set;}
    /// <summary>新しいインストーラーを起動したか（Windows。エミュレータは状態を保存して終わる）。</summary>
    internal bool Started {get;private set;}
    CancellationTokenSource? download;
    bool busy,installing;
    /// <summary>ウィンドウを作る。</summary>
    /// <param name="release">新しい版</param>
    /// <param name="way">更新のしかた</param>
    /// <param name="programFolder">プログラムのフォルダ（Script のときに上書きする所）</param>
    internal UpdateWindow(Release release,UpdateWay way=UpdateWay.Page,string programFolder="") : base(L.T("新しいバージョンのお知らせ","New version"),way==UpdateWay.Page?620:700,480) {
        var heading=Ui.Heading(L.T($"新しいバージョン {release.Tag} が公開されています（今のバージョンは {UpdateCheck.Current}）。",$"Version {release.Tag} is out (this is {UpdateCheck.Current})."));heading.Margin=new Thickness(0,0,0,10);
        var notes=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Text=(release.Notes.Length>0?release.Notes:release.Name).Replace("\r\n","\n")};
        var how=Ui.Note(way switch {
            UpdateWay.Script=>L.T("「インストール」を押すと、新しいバージョンをダウンロードして、リリースのものと同じか（SHA-256）を確かめ、install.sh で今のフォルダに上書きしてから起動し直します。ROM・RAM・設定はそのまま残ります。","Install downloads the new version, checks that it is the release's own (SHA-256), puts it over this folder with install.sh and starts the emulator again. ROMs, RAM and settings stay."),
            // The installed copy on Windows updates by running the new installer, the zip copy by unpacking over itself.
            // Windows のインストール版は新しいインストーラーで、zip 版は上書きの展開で更新する。
            UpdateWay.Installer=>L.T("「インストール」を押すと、新しいインストーラー（-setup.exe）をダウンロードして、リリースのものと同じか（SHA-256）を確かめてから起動します。エミュレータは状態を保存して終わります。ROM・RAM・設定はそのまま残ります。","Install downloads the new installer (-setup.exe), checks that it is the release's own (SHA-256) and starts it. The emulator saves its state and quits. ROMs, RAM and settings stay."),
            _ when OperatingSystem.IsWindows()=>L.T("更新：エミュレータを終了して、ダウンロードした zip を今の PC-G850.exe のフォルダに上書きで展開します。ROM・RAM・設定はそのまま残ります。インストーラー版（-setup.exe）なら、次からはこの画面から更新できます。","To update: quit the emulator and unpack the downloaded zip over the folder of PC-G850.exe. ROMs, RAM and settings stay. With the installer version (-setup.exe), updates can be started from here."),
            UpdateWay.DebCommand=>L.T("更新：エミュレータを終了して、端末で次のコマンドを実行します（.deb で入れたときのもの）。ROM・RAM・設定はそのまま残ります。","To update: quit the emulator and run this command in a terminal (for a copy put in with the .deb). ROMs, RAM and settings stay."),
            _=>L.T("更新：エミュレータを終了して、ダウンロードしたものを今のフォルダに上書きで展開します。ROM・RAM・設定はそのまま残ります。","To update: quit the emulator and unpack the download over its folder. ROMs, RAM and settings stay.")});
        how.Margin=new Thickness(0,8,0,0);
        var bottom=new StackPanel{Spacing=6};bottom.Children.Add(how);
        if(way==UpdateWay.DebCommand)bottom.Children.Add(new SelectableTextBlock{Text=UpdateCheck.DebCommand,FontFamily=Ui.Mono,FontSize=12,TextWrapping=TextWrapping.Wrap});
        var result=Ui.Note("");
        var body=new DockPanel();DockPanel.SetDock(heading,Dock.Top);DockPanel.SetDock(bottom,Dock.Bottom);body.Children.AddRange([heading,bottom,Ui.CardOf(L.T("変更点","Changes"),notes)]);
        var open=Ui.Button(L.T("ダウンロードのページを開く","Open the download page"),async ()=>{try{UpdateCheck.Open(release.Url);Close();}catch(Exception ex){await Ask.Message(this,ex.Message);}},way==UpdateWay.Page);
        var skip=Ui.Button(L.T("このバージョンは通知しない","Skip this version"),()=>{Skip=true;Close();});
        var close=Ui.Button(L.T("閉じる","Close"),Close);
        Button? main=null;
        if(way==UpdateWay.Script) {
            string label=L.T("インストール","Install");
            main=Ui.Button(label,async ()=>{
                if(busy)return;
                busy=true;main!.IsEnabled=open.IsEnabled=skip.IsEnabled=false;
                download=new CancellationTokenSource();
                // The button shows how far the download is, then that it is putting it in.
                var progress=new Progress<double>(p=>{installing=p>=1;main.Content=installing?L.T("入れています…","Installing…"):$"{p:P0}";});
                try {
                    await UpdateCheck.RunInstallScriptAsync(release,programFolder,progress,download.Token);
                    Updated=true;busy=installing=false;Close();
                } catch(OperationCanceledException) {
                } catch(Exception ex) {
                    await Ask.Message(this,ex.Message);
                } finally {
                    download.Dispose();download=null;busy=installing=false;
                    if(!Updated){main.Content=label;main.IsEnabled=open.IsEnabled=skip.IsEnabled=true;}
                }
            },true);
        } else if(way==UpdateWay.Installer) {
            string label=L.T("インストール","Install");
            main=Ui.Button(label,async ()=>{
                if(busy)return;
                busy=true;main!.IsEnabled=open.IsEnabled=skip.IsEnabled=false;
                download=new CancellationTokenSource();
                // The button shows how far the download is.
                var progress=new Progress<double>(p=>main.Content=$"{p:P0}");
                try {
                    await UpdateCheck.StartInstallerAsync(release,progress,download.Token);
                    Started=true;busy=false;Close();
                } catch(OperationCanceledException) {
                } catch(Exception ex) {
                    await Ask.Message(this,ex.Message);
                } finally {
                    download.Dispose();download=null;busy=false;
                    if(!Started){main.Content=label;main.IsEnabled=open.IsEnabled=skip.IsEnabled=true;}
                }
            },true);
        } else if(way==UpdateWay.DebCommand) {
            main=Ui.Button(L.T("コマンドをコピー","Copy the command"),async ()=>{
                try{if(Clipboard is not null)await Clipboard.SetTextAsync(UpdateCheck.DebCommand);result.Text=L.T("コピーしました。","Copied.");}
                catch(Exception ex){result.Text=ex.Message;}
            },true);
        }
        (main??open).IsDefault=true;
        Fill(body,main is null?Ui.Footer(result,open,skip,close):Ui.Footer(result,main,open,skip,close));
        // Closed while downloading, the download stops; once install.sh runs, it is let finish.
        Closing+=(_,e)=>{if(installing)e.Cancel=true;else download?.Cancel();};
    }
}

/// <summary>「画面」ウィンドウ（LCD のリアル表示・残像・コントラスト・ウィンドウの表示）。変更はすぐに反映する。</summary>
internal sealed class DisplayWindow : AppWindow
{
    readonly RadioButton packed=new(){Content=L.T("標準（ドットを詰めて表示）","Standard (dots packed together)"),GroupName="lcd"},real=new(){Content=L.T("リアル（実機の液晶のようにドットの間をあける）","Real (dots apart, as on the real LCD)"),GroupName="lcd"};
    readonly RadioButton noAfterimage=new(){Content=L.T("残像なし","No afterimage"),GroupName="afterimage"},
        smoothAfterimage=new(){Content=L.T("見やすい残像（フレーム補完）","Easy-to-read afterimage (frame interpolation)"),GroupName="afterimage"},
        realAfterimage=new(){Content=L.T("実機に近い残像","Afterimage like the real LCD"),GroupName="afterimage"};
    readonly Slider contrast=new(){Minimum=0,Maximum=100,Width=250,TickFrequency=10,SmallChange=1,LargeChange=10,IsSnapToTickEnabled=false};
    readonly TextBlock value=Ui.Label("",30);
    readonly RadioButton[] views=[..((string[])[L.T("通常（タイトル・ボタンを表示）","Normal (title and buttons)"),L.T("本体だけ","Case only"),L.T("画面だけ","Screen only")]).Select(t=>new RadioButton{Content=t,GroupName="view"})];
    bool syncing;
    internal Action<bool,int>? LcdChanged;
    /// <summary>残像を変えたとき（使うか、実機に近いものか）。</summary>
    internal Action<bool,bool>? AfterimageChanged;
    internal Action<WindowView>? ViewChanged;
    internal DisplayWindow() : base(L.T("画面設定","Display"),540) {
        var motionNote=Ui.Note(L.T("1ドットずつ動くものをなめらかに滑らせ、ちらつきも抑えます。","Things moving a dot at a time slide smoothly, without flicker."),440);motionNote.Margin=new Thickness(28,0,0,0);
        var realNote=Ui.Note(L.T("実機の液晶を撮って測った速さと濃さで表示します。動くものは尾を引き、点滅は実機と同じ濃さの灰色や、流れる縞になります。",
            "Shown as fast and as dark as the real LCD, as filmed: moving things leave a trail, and blinking gives the same greys, or running bands, as on the real glass."),440);realNote.Margin=new Thickness(28,0,0,0);
        var body=new StackPanel{Spacing=10,Children={
            Ui.CardOf(L.T("液晶の表示","LCD"),Ui.Stack(packed,real)),
            Ui.CardOf(L.T("液晶の残像","LCD afterimage"),Ui.Stack(noAfterimage,smoothAfterimage,motionNote,realAfterimage,realNote)),
            Ui.CardOf(L.T("液晶のコントラスト","LCD contrast"),Ui.Stack(Ui.Row(contrast,value,Ui.Button(L.T("標準に戻す","Default"),()=>contrast.Value=LcdGlass.DefaultContrast)),
                Ui.Note(L.T("ドットと表示シンボルの濃さが一緒に変わります（実機のつまみと同じ）。","The dots and legends darken together, as with the real dial."),440))),
            Ui.CardOf(L.T("ウィンドウの表示","Window"),Ui.Stack([..views,Ui.Note(L.T("本体のキーのない所をダブルクリックしても切り替わります。右クリックでメニュー。","A double-click on the case off the keys switches too. Right-click for the menu."),440)]))}};
        Fill(body,Ui.Footer(null,Ui.Button(L.T("閉じる","Close"),Close)));
        // Each choice says what it is: when one is picked, the other of the group is still checked.
        // どちらを選んだかは、選ばれた本人が伝える（選ばれたと知らせる時点では、同じ組のほかの選択はまだ外れていない）。
        void Lcd(bool dots){value.Text=((int)contrast.Value).ToString();if(!syncing)LcdChanged?.Invoke(dots,(int)contrast.Value);}
        packed.IsCheckedChanged+=(_,_)=>{if(packed.IsChecked==true)Lcd(false);};real.IsCheckedChanged+=(_,_)=>{if(real.IsChecked==true)Lcd(true);};
        contrast.ValueChanged+=(_,_)=>Lcd(real.IsChecked==true);
        foreach(var b in (RadioButton[])[noAfterimage,smoothAfterimage,realAfterimage])
            b.IsCheckedChanged+=(_,_)=>{if(!syncing && b.IsChecked==true)AfterimageChanged?.Invoke(b!=noAfterimage,b==realAfterimage);};
        for(int i=0;i<views.Length;i++){var v=(WindowView)i;var b=views[i];b.IsCheckedChanged+=(_,_)=>{if(!syncing && b.IsChecked==true)ViewChanged?.Invoke(v);};}
    }
    /// <summary>試験用：液晶の表示だけを選ぶ（押したときと同じに知らせる。コントラストは動かさない）。</summary>
    internal void TestLcd(bool realLcd)=>(realLcd?real:packed).IsChecked=true;
    /// <summary>試験用：残像を選ぶ（0 なし、1 見やすい、2 実機に近い）。</summary>
    internal void TestAfterimage(int choice)=>((RadioButton[])[noAfterimage,smoothAfterimage,realAfterimage])[choice].IsChecked=true;
    /// <summary>試験用：ウィンドウの表示を選ぶ。</summary>
    internal void TestView(WindowView view)=>views[(int)view].IsChecked=true;
    /// <summary>表示を今の値に合わせる（メインウィンドウ側で変わったとき）。変更は知らせない。</summary>
    internal void Sync(bool realLcd,int lcdContrast,WindowView view,bool lcdAfterimage,bool realLike) {
        syncing=true;
        try{(realLcd?real:packed).IsChecked=true;(!lcdAfterimage?noAfterimage:realLike?realAfterimage:smoothAfterimage).IsChecked=true;contrast.Value=lcdContrast;value.Text=lcdContrast.ToString();views[(int)view].IsChecked=true;}
        finally{syncing=false;}
    }
}

/// <summary>LCD 文字のコピー・貼り付けのウィンドウ。</summary>
internal sealed class TextWindow : AppWindow
{
    readonly TextBox text=new(){IsReadOnly=true,AcceptsReturn=true,FontFamily=Ui.Mono,FontSize=17,TextWrapping=TextWrapping.NoWrap,MinHeight=120,BorderThickness=new Thickness(0)};
    readonly TextBlock result=new(){FontSize=12,VerticalAlignment=VerticalAlignment.Center,Foreground=Paint.Solid(Ui.SubText)};
    internal TextWindow(Func<string> read,Func<string,string> paste) : base(L.T("LCD文字のコピー・貼り付け","LCD text copy and paste"),760,400) {
        MinWidth=600;MinHeight=320;
        // The selection is kept where it can be, as in the Windows program.
        // 選択範囲はできるだけ保つ（WinForms 版と同じ）。
        void Refresh(){int start=Math.Min(text.SelectionStart,text.SelectionEnd),end=Math.Max(text.SelectionStart,text.SelectionEnd);text.Text=read();int length=(text.Text??"").Length;text.SelectionStart=Math.Min(start,length);text.SelectionEnd=Math.Min(end,length);result.Text=L.T("画面を読み取りました。","Screen read.");}
        var tools=Ui.Row(Ui.Button(L.T("画面を更新","Refresh"),Refresh),Ui.Button(L.T("全選択","Select all"),()=>{text.Focus();text.SelectAll();}),
            Ui.Button(L.T("選択範囲をコピー","Copy selection"),async ()=>{
                string value=text.SelectedText is {Length:>0} s?s:text.Text??"";
                if(value.Length==0){result.Text=L.T("コピーする文字がありません。","Nothing to copy.");return;}
                try{if(Clipboard is not null)await Clipboard.SetTextAsync(value);result.Text=L.T($"{value.Length}文字をコピーしました。",$"Copied {value.Length} characters.");}
                catch(Exception ex){result.Text=L.T("コピーできません: ","Could not copy: ")+ex.Message;}
            }),
            Ui.Button(L.T("クリップボードから貼り付け","Paste from clipboard"),async ()=>{
                try {
                    string? value=Clipboard is null?null:await Clipboard.TryGetTextAsync();
                    result.Text=string.IsNullOrEmpty(value)?L.T("クリップボードに文字列がありません。","The clipboard has no text."):paste(value);
                } catch(Exception ex){result.Text=L.T("貼り付けできません: ","Could not paste: ")+ex.Message;}
            }));
        tools.Margin=new Thickness(0,0,0,8);
        var card=new DockPanel();DockPanel.SetDock(tools,Dock.Top);card.Children.AddRange([tools,text]);
        var note=Ui.Note(L.T("LCD を 24 桁 × 6 行の文字で読み取ります。貼り付けは ASCII と改行をキー入力として送ります。","Reads the LCD as 24 × 6 characters. Paste types ASCII and line breaks as keys."));note.Margin=new Thickness(0,0,0,8);
        var body=new DockPanel();DockPanel.SetDock(note,Dock.Top);body.Children.AddRange([note,Ui.CardOf(L.T("LCD の文字","LCD text"),card)]);
        Fill(body,Ui.Footer(result,Ui.Button(L.T("閉じる","Close"),Close)));
        Opened+=(_,_)=>Refresh();
    }
}
