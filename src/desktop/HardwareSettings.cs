// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

/// <summary>「設定」ウィンドウ（外観・言語・テーマ・音声）。LCD の表示は「画面」ウィンドウ。</summary>
internal sealed class HardwareDialog : ThemedForm
{
    readonly ComboBox appearance=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=170};
    readonly ComboBox language=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=170};
    readonly ComboBox theme=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=220};
    static string[] ThemeNames=>[L.T("Windows に合わせる","As Windows"),L.T("ライト","Light"),L.T("ダーク","Dark")];
    static readonly string[] LanguageNames=["日本語","English"];
    readonly CheckBox muted=new(){Text=L.T("消音","Mute"),AutoSize=true};
    readonly CheckBox topMost=new(){Text=L.T("常に手前に表示","Always on top"),AutoSize=true};
    readonly CheckBox checkUpdates=new(){Text=L.T("起動時に新しいバージョンを確認する（1日に1回）","Check for a new version at start-up (once a day)"),AutoSize=true};
    readonly NumericUpDown volume=new(){Minimum=0,Maximum=100,Width=85};
    // "Load program": run after loading (the same as the check box in the file window), and what it does for each kind.
    // 「プログラム読込」：読み込んだら実行する（ファイルを選ぶウィンドウのチェックと同じ）と、種類ごとにすること。
    readonly CheckBox loadRun=new(){Text=L.T("読み込んだら実行する（ファイルを選ぶウィンドウのチェックと同じ）","Run after loading (the same as the check box in the file window)"),AutoSize=true};
    readonly CheckBox runBasic=new(){Text=L.T("BASIC は RUN する","RUN BASIC"),AutoSize=true,Margin=new Padding(20,2,0,2)};
    readonly CheckBox callCode=new(){Text=L.T("機械語は CALL する","CALL machine code"),AutoSize=true,Margin=new Padding(20,2,0,2)};
    readonly CheckBox askCall=new(){Text=L.T("CALL する番地が中身からの推定のときは、先に聞く","Ask first when the address to CALL is a guess from the bytes"),AutoSize=true,Margin=new Padding(40,2,0,2)};
    readonly CheckBox runSource=new(){Text=L.T("C はコンパイルして実行、アセンブラはアセンブルする（G850 系）","Compile and run C, assemble assembler (G850 series)"),AutoSize=true,Margin=new Padding(20,2,0,2)};
    /// <summary>「適用」で呼ぶ処理。引数は Over（今の設定にウィンドウの値を重ねる関数）。false を返すとウィンドウを閉じない。</summary>
    internal Func<Func<HardwareSettings,HardwareSettings>,bool>? Apply;
    /// <summary>今の設定に、このウィンドウが扱う項目の値だけを重ねた設定。</summary>
    internal HardwareSettings Over(HardwareSettings current)=>(current with{
        Muted=muted.Checked,Volume=(int)volume.Value,TopMost=topMost.Checked,CheckUpdates=checkUpdates.Checked,
        LoadRun=loadRun.Checked,LoadRunBasic=runBasic.Checked,LoadCallCode=callCode.Checked,LoadAskCall=askCall.Checked,LoadRunSource=runSource.Checked,
        Language=L.Codes[Math.Max(0,language.SelectedIndex)],Theme=Theme.Choices[Math.Max(0,theme.SelectedIndex)]}).WithAppearance((string)appearance.SelectedItem!);
    /// <summary>ウィンドウを作る。</summary>
    /// <param name="settings">今の設定（初期値）</param>
    /// <param name="family">開いている ROM の系統（選べる外観がその液晶の作りのものになる）</param>
    /// <param name="current">今の外観</param>
    internal HardwareDialog(HardwareSettings settings,PocketLayout.Family family=PocketLayout.Family.G850,string? current=null)
    {
        Text=L.T("設定","Settings");ClientSize=new(560,720);MinimumSize=new Size(480,320);StartPosition=FormStartPosition.CenterScreen;Load+=(_,_)=>LockWidth();
        Font=Fonts.Ui;
        var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(16,16,16,8)};
        FlowLayoutPanel Card(string title){var card=new CardPanel{Title=title,Margin=new Padding(0,0,0,10)};panel.Controls.Add(card);return card.Stack(484);}
        // The G820S and G830S look as the G820 and G830 do, so those two are shown with (S); the value kept stays PC-G820, PC-G830.
        // G820S・G830S は G820・G830 と同じ外観なので、この 2 つは (S) をつけて見せる（覚える値は PC-G820・PC-G830 のまま）。
        appearance.FormattingEnabled=true;
        appearance.Format+=(_,e)=>{if(e.ListItem is "PC-G820" or "PC-G830")e.Value=e.ListItem+"(S)";};
        appearance.Items.AddRange(HardwareSettings.AppearancesOf(family));appearance.SelectedItem=current??settings.AppearanceOf(family);
        language.Items.AddRange(LanguageNames);language.SelectedIndex=Math.Max(0,Array.IndexOf(L.Codes,L.Codes.Contains(settings.Language)?settings.Language:L.Default));
        const int Label=150;
        var look=Card(L.T("表示","Display"));
        look.Controls.Add(Row(L.T("言語 / Language","Language / 言語"),Label,language));
        theme.Items.AddRange(ThemeNames);theme.SelectedIndex=Math.Max(0,Array.IndexOf(Theme.Choices,settings.Theme));
        look.Controls.Add(Row(L.T("テーマ","Theme"),Label,theme));
        look.Controls.Add(new NoteLabel(L.T("言語・テーマは、適用するとエミュレータを再起動します（状態は保存）。","A new language or theme restarts the emulator when applied (the state is saved)."),460));
        var machine=Card(L.T("本体","Machine"));
        machine.Controls.Add(Row(L.T("本体の外観","Appearance"),Label,appearance));
        machine.Controls.Add(new NoteLabel(family==PocketLayout.Family.G815
            ?L.T("開いている ROM は PC-G815 です（行間のない液晶）。RAM は 32KB です。","The open ROM is a PC-G815 (a glass with no gap between the lines). RAM is 32KB.")
            :family is PocketLayout.Family.E200 or PocketLayout.Family.G813
            ?L.T("開いている ROM は字の升にすき間のある液晶のものです。E200・E220・G801・G802・G803・G805・G811・G813・G820・G830 の外観から選べます（G801・G803・G805・G811・G820・G830 は ROM がなく、写真から描いたもの）。外観は ROM ごとに覚えます。","The open ROM drives a glass of character cells with gaps. Choose the E200, E220, G801, G802, G803, G805, G811, G813, G820 or G830 look (the G801, G803, G805, G811, G820 and G830 have no ROM here; they are drawn from photos). The look is kept for each ROM.")
            :L.T("開いている ROM（PC-G850 系）の外観を選びます。G850 系はキーの並びが同じで、本体の色と型番だけが変わります。RAM は 32KB です。","Choose the look for the open ROM (PC-G850 series). The G850 series share one key layout; only the colour and the model name change. RAM is 32KB."),460));
        loadRun.Checked=settings.LoadRun;runBasic.Checked=settings.LoadRunBasic;callCode.Checked=settings.LoadCallCode;askCall.Checked=settings.LoadAskCall;runSource.Checked=settings.LoadRunSource;
        var load=Card(L.T("プログラム読込","Load program"));
        load.Controls.AddRange([loadRun,runBasic,callCode,askCall,runSource]);
        load.Controls.Add(new NoteLabel(L.T("ウィンドウにファイルを落としたときも同じです。","The same for a file dropped on the window."),460));
        void Enable(){runBasic.Enabled=callCode.Enabled=runSource.Enabled=loadRun.Checked;askCall.Enabled=loadRun.Checked && callCode.Checked;}
        loadRun.CheckedChanged+=(_,_)=>Enable();callCode.CheckedChanged+=(_,_)=>Enable();Enable();
        muted.Checked=settings.Muted;topMost.Checked=settings.TopMost;checkUpdates.Checked=settings.CheckUpdates;volume.Value=settings.Volume;
        var other=Card(L.T("音・その他","Sound and more"));
        other.Controls.Add(Row(L.T("音量 (%)","Volume (%)"),Label,volume,muted));
        other.Controls.Add(topMost);other.Controls.Add(checkUpdates);
        var footer=new FooterBar();
        var cancel=footer.Add(L.T("閉じる","Close"),(_,_)=>Close());
        var ok=footer.Add(L.T("適用","Apply"),(_,_)=>{if(Apply is null||Apply(Over))Close();});
        Controls.Add(panel);Controls.Add(footer);AcceptButton=ok;CancelButton=cancel;
    }
}
