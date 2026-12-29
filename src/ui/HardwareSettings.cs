// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text.Json;
namespace PokeCom;

// What the main window shows: everything, the case alone with no window frame
// around it, or the glass alone. A double-click on the case steps through them.
/// <summary>メインウィンドウの表示（ダブルクリックで順に切り替わる）。</summary>
internal enum WindowView
{
    /// <summary>タイトル・ボタン・案内・ステータスを含む、いつもの表示。</summary>
    Normal,
    /// <summary>ウィンドウの枠や帯のない、本体の絵だけ。</summary>
    Body,
    /// <summary>本体の絵もない、LCD の部分だけ。</summary>
    Screen
}

/// <summary>CE-126P の印字の送り先：USB のサーマルプリンタ（ESC/POS で直接）か、Windows のプリンタ。</summary>
/// <param name="Kind">種類（Usb か Windows）</param>
/// <param name="Id">USB なら機器のパス、Windows ならプリンタの名前</param>
/// <param name="Name">表示する名前</param>
internal sealed partial record PrintTarget(string Kind,string Id,string Name)
{
    /// <summary><see cref="Kind"/> の値：USB のサーマルプリンタ、Windows のプリンタ（Linux・macOS では CUPS のプリンタも）。</summary>
    internal const string Usb="usb",Windows="windows";
    /// <summary>一覧に出す名前。</summary>
    internal string Label=>Kind==Usb?L.T($"USB サーマルプリンタ: {Name}",$"USB thermal printer: {Name}"):L.T($"プリンタ: {Name}",$"Printer: {Name}");
    public override string ToString()=>Label;
}

/// <summary>ハードウェアと外観の設定（state/settings.json に保存する）。</summary>
/// <param name="Muted">消音するか</param>
/// <param name="Volume">音量（0〜100）</param>
/// <param name="LcdDotLines">LCD をリアル表示（ドットの間をあける）にするか</param>
/// <param name="Appearance">PC-G850 系の ROM のときの外観（PC-G850・PC-G850S・PC-G850V・PC-G850VS。キーの並びは同じで、色と型番が違う）</param>
/// <param name="Language">表示言語（ja か en）</param>
/// <param name="LcdContrast">LCD のコントラスト（0〜100、50 が既定）</param>
/// <param name="View">ウィンドウの表示（通常・本体だけ・画面だけ）</param>
/// <param name="ViewZoom">本体だけ・画面だけの表示の拡大率（0 なら通常の表示から決める）</param>
/// <param name="ViewLeft">本体だけ・画面だけの表示のウィンドウの左端（画面の座標）</param>
/// <param name="ViewTop">同じく上端</param>
/// <param name="RomFile">「ROMを開く」で最後に開いた ROM（空なら rom フォルダから選ぶ）</param>
/// <param name="LcdAfterimage">LCD の残像（フレーム補完）を使うか</param>
/// <param name="Theme">見た目のテーマ（System は Windows に合わせる、Light、Dark）</param>
/// <param name="TopMost">メインウィンドウを常にほかのウィンドウより手前に出すか</param>
/// <param name="AppearanceE200">字の升にすき間のある液晶の ROM（E200・E220・G802・G813）のときの外観（PC-E200・PC-E220・PC-G801・PC-G802・PC-G811・PC-G803・PC-G805・PC-G813・PC-G820・PC-G830）</param>
/// <param name="RomLooks">ROM（SHA-256）ごとに選んだ外観</param>
/// <param name="LoadRun">「プログラム読込」で読み込んだあと、そのまま実行するか（BASIC は RUN、機械語は CALL。ファイルを選ぶウィンドウのチェック）</param>
/// <param name="LoadFolder">「プログラム読込」で最後にファイルを選んだフォルダ</param>
/// <param name="LoadRunBasic">読み込んだら実行するとき、BASIC を RUN するか</param>
/// <param name="LoadCallCode">読み込んだら実行するとき、機械語を CALL するか</param>
/// <param name="LoadAskCall">CALL する番地が中身からの推定のとき、CALL する前に聞くか</param>
/// <param name="LoadRunSource">読み込んだら実行するとき、本体の C をコンパイルして実行し、アセンブラのソースをアセンブルするか</param>
/// <param name="CheckUpdates">起動時に新しい版を確認するか（1日に1回まで）</param>
/// <param name="UpdateCheckedAt">最後に新しい版を確認した時刻（UTC）</param>
/// <param name="SkippedUpdate">「この版は通知しない」にした版のタグ</param>
/// <param name="LcdAfterimageReal">残像を、見やすい残像（フレーム補完）ではなく、実機に近い残像にするか</param>
/// <param name="AutoPowerOff">本体の自動電源 OFF（放っておくと約 10 分で切れる）を働かせるか</param>
/// <param name="TapeAutoLoad">「プログラム読込」で WAV を選んだら、テープを入れたうえで BLOAD（CLOAD）を打つか（false ならテープを入れるだけ）</param>
/// <param name="PrinterConnected">CE-126P を 11 ピンにつなぐか</param>
/// <param name="PrintTo">CE-126P の印字を送る先（null ならウィンドウの紙だけ）</param>
internal sealed record HardwareSettings(bool Muted=false,int Volume=50,bool LcdDotLines=false,string Appearance="PC-G850V",string Language="",int LcdContrast=LcdGlass.DefaultContrast,
    WindowView View=WindowView.Normal,float ViewZoom=0,int ViewLeft=0,int ViewTop=0,
    string RomFile="",bool LcdAfterimage=true,string Theme="System",bool TopMost=false,string AppearanceE200="PC-E220",Dictionary<string,string>? RomLooks=null,
    bool LoadRun=false,string LoadFolder="",bool LoadRunBasic=true,bool LoadCallCode=true,bool LoadAskCall=true,bool LoadRunSource=true,
    bool CheckUpdates=true,DateTime UpdateCheckedAt=default,string SkippedUpdate="",bool LcdAfterimageReal=false,
    bool AutoPowerOff=true,bool TapeAutoLoad=true,bool PrinterConnected=true,PrintTarget? PrintTo=null)
{
    /// <summary>「読み込んだら実行する」の種類ごとの決まり（ProgramLoader に渡す）。</summary>
    internal ProgramLoader.RunKinds LoadKinds=>new(LoadRunBasic,LoadCallCode,LoadAskCall,LoadRunSource);
    /// <summary>PC-G850 系の ROM で選べる外観。</summary>
    internal static readonly string[] Appearances=["PC-G850","PC-G850S","PC-G850V","PC-G850VS"];
    /// <summary>PC-E200 系の ROM で選べる外観。</summary>
    internal static readonly string[] AppearancesE200=["PC-E200","PC-E220","PC-G801","PC-G802","PC-G811"];
    /// <summary>PC-G813 の本体の外観（PC-G803・G805・G820・G830 は同じ本体の色違い。これらは ROM がなく、字の升にすき間のある液晶の ROM で選ぶ）。</summary>
    internal static readonly string[] AppearancesG813=["PC-G803","PC-G805","PC-G813","PC-G820","PC-G830"];
    /// <summary>PC-G815 の ROM の外観。</summary>
    internal static readonly string[] AppearancesG815=["PC-G815"];
    // The looks are grouped by the glass the ROM drives: characters in cells with gaps (E200, E220, G802, G813,
    // and by their photos the G801, G803, G805, G811, G820 and G830), dots with no gaps (G815), or six lines (G850).
    // 外観は ROM が動かす液晶の作りで分ける：字の升にすき間のあるもの（E200・E220・G802・G813、写真から G801・G803・G805・G811・G820・G830 も）、
    // すき間のないドット（G815）、6 行（G850）。
    /// <summary>字の升にすき間のある液晶の ROM で選べる外観。</summary>
    internal static readonly string[] AppearancesGapped=[..AppearancesE200,..AppearancesG813];
    /// <summary>ROM の系統で選べる外観。</summary>
    internal static string[] AppearancesOf(PocketLayout.Family romFamily)=>romFamily switch {
        PocketLayout.Family.E200 or PocketLayout.Family.G813=>AppearancesGapped,PocketLayout.Family.G815=>AppearancesG815,_=>Appearances};
    /// <summary>外観を描く系統（キーの並び・本体の絵）。</summary>
    internal static PocketLayout.Family FamilyOf(string appearance)=>AppearancesE200.Contains(appearance)?PocketLayout.Family.E200:AppearancesG813.Contains(appearance)?PocketLayout.Family.G813
        :AppearancesG815.Contains(appearance)?PocketLayout.Family.G815:PocketLayout.Family.G850;
    /// <summary>外観として受け付ける名前か。</summary>
    internal static bool Known(string appearance)=>Appearances.Contains(appearance) || AppearancesGapped.Contains(appearance) || AppearancesG815.Contains(appearance);
    /// <summary>ROM の系統の今の外観（ROM ごとに選んだものが無いとき）。</summary>
    internal string AppearanceOf(PocketLayout.Family romFamily)=>romFamily switch {
        PocketLayout.Family.E200 or PocketLayout.Family.G813=>AppearanceE200,PocketLayout.Family.G815=>"PC-G815",_=>Appearance};
    /// <summary>外観を変えた設定（その液晶の作りの外観として覚える）。</summary>
    internal HardwareSettings WithAppearance(string appearance)=>AppearancesGapped.Contains(appearance)?this with{AppearanceE200=appearance}
        :AppearancesG815.Contains(appearance)?this:this with{Appearance=appearance};
    // A ROM keeps the look chosen for it; a ROM never seen takes the look it names (G813, G802, E220...), else the
    // last look of its kind of glass.
    // ROM ごとに選んだ外観を覚える。初めての ROM は、型番の分かるもの（G813・G802・E220 など）はその外観、ほかは同じ液晶の作りの最後の外観。
    /// <summary>ROM の外観：その ROM で選んだもの、なければ ROM の型番から分かるもの、なければ同じ液晶の作りの最後の外観。</summary>
    internal string LookFor(string romHash,PocketLayout.Family romFamily,string? suggested) {
        var choices=AppearancesOf(romFamily);
        if(RomLooks is not null && RomLooks.TryGetValue(romHash,out var chosen) && choices.Contains(chosen))return chosen;
        return suggested is not null && choices.Contains(suggested)?suggested:AppearanceOf(romFamily);
    }
    /// <summary>ROM に外観を選んだ設定。</summary>
    internal HardwareSettings WithLook(string romHash,string appearance) {
        var looks=RomLooks is null?new Dictionary<string,string>():new Dictionary<string,string>(RomLooks);
        looks[romHash]=appearance;
        return WithAppearance(appearance) with{RomLooks=looks};
    }
    /// <summary>選べるテーマ：システムに合わせる・ライト・ダーク。</summary>
    internal static readonly string[] Themes=["System","Light","Dark"];
    /// <summary>設定ファイルを読む（なければ既定の設定）。古い値や受け付けない値は直し、JSON として読めなければ例外。</summary>
    /// <param name="path">設定ファイル</param>
    // With no file yet (the first start) the language is Windows' own, as with a stored one this build does not know.
    // 初めての起動（ファイルなし）では、表示言語を Windows の言語にする。
    internal static HardwareSettings Load(string path) {
        if(!File.Exists(path))return Defaults;
        var s=JsonSerializer.Deserialize<HardwareSettings>(File.ReadAllText(path))??throw new InvalidDataException(L.T("設定ファイルが不正です。","The settings file is invalid."));
        if(string.IsNullOrWhiteSpace(s.RomFile))s=s with{RomFile=""};
        if(string.IsNullOrWhiteSpace(s.LoadFolder))s=s with{LoadFolder=""};
        if(!L.Codes.Contains(s.Language))s=s with{Language=L.Default};
        // A file from before the contrast setting takes the parameter's default; one out of range, the same.
        // コントラストのない古い設定ファイルは既定値になる。範囲外の値も既定値にする。
        if(s.LcdContrast<0||s.LcdContrast>100)s=s with{LcdContrast=LcdGlass.DefaultContrast};
        // A check time in the future (a clock once set wrong) would hold off the daily check until then.
        // 未来の確認時刻（一度だけ時計がずれていたなど）は、その時まで毎日の確認を止めてしまうので捨てる。
        if(s.UpdateCheckedAt>DateTime.UtcNow.AddDays(1))s=s with{UpdateCheckedAt=default};
        // A view this build does not know, or a zoom that is no number, starts normal.
        // 知らない表示や、数でない拡大率は、通常の表示から始める。
        if(!Enum.IsDefined(s.View)||!float.IsFinite(s.ViewZoom)||s.ViewZoom<0)s=s with{View=WindowView.Normal,ViewZoom=0};
        // A value this build does not take (one a newer build wrote, or one edited by
        // hand) goes back to its default alone; the rest of the file is kept.
        // この版で受け付けない値（新しい版や手で書いたもの）は、その項目だけ既定値にする（ほかの項目は残す）。
        if(s.Volume<0||s.Volume>100)s=s with{Volume=50};
        if(!Appearances.Contains(s.Appearance))s=s with{Appearance="PC-G850V"};
        if(!AppearancesGapped.Contains(s.AppearanceE200))s=s with{AppearanceE200="PC-E220"};
        if(!Themes.Contains(s.Theme))s=s with{Theme="System"};
        if(s.PrintTo is {} to && (to.Kind is not (PrintTarget.Usb or PrintTarget.Windows) || string.IsNullOrEmpty(to.Id)))s=s with{PrintTo=null};
        return s;
    }
    // A settings file that cannot be read stopped the program at every start until
    // the user found and deleted it by hand. Its content is now set aside beside it
    // and the program starts on the defaults. A file that only could not be opened
    // (held by a sync client, not downloaded yet, no right to read it) is left as it is: the program starts on
    // the defaults marked Unread, which are never saved over settings that may be fine (as PadConfig does).
    // 中身の壊れた設定ファイルは別名で残し、既定の設定で始める。開けないだけのファイル（同期中、権限がないなど）はそのまま残し、
    // 既定の設定（Unread の印つき）で始める。その設定は保存しない（よい設定を上書きしないように。PadConfig と同じ）。
    /// <summary>設定ファイルを読む。中身が壊れていれば、ファイルを別名（.bad-日時）で残し、既定の設定にする。</summary>
    /// <param name="path">設定ファイル</param>
    /// <param name="problem">中身が壊れていたときの理由（なければ null）</param>
    /// <param name="kept">壊れたファイルを残した名前（残せなかった、または壊れていなければ null）</param>
    internal static HardwareSettings LoadOrReset(string path,out string? problem,out string? kept) {
        problem=kept=null;
        try {return Load(path);}
        catch(Exception ex) when (ex is JsonException or InvalidDataException or NotSupportedException) {
            problem=ex.Message;
            string aside=path+".bad-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            try {File.Move(path,aside,true);kept=aside;} catch(Exception) {}
            return Defaults;
        }
        catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {problem=ex.Message;return Defaults with{Unread=true};}
    }
    /// <summary>起動時に、設定ファイルを読めなかったことを知らせる文（LoadOrReset の problem・kept と、設定の Unread から）。</summary>
    internal static string StartNote(string problem,string? kept,bool unread)=>unread
        ?L.T("設定ファイル（state/settings.json）を開けないため、既定の設定で起動します。ファイルは上書きしないよう、このあいだに変えた設定は保存しません。開けるようになってから（同期の完了など）起動し直してください。\n",
            "The settings file (state/settings.json) cannot be opened, so the emulator starts with the default settings. Not to write over the file, settings changed meanwhile are not saved. Start again once it can be opened (after syncing, for example).\n")+problem
        :L.T("設定ファイルを読めなかったため、既定の設定で起動します。\n","The settings file could not be read, so the emulator starts with the default settings.\n")+problem+"\n\n"+
            (kept is not null?L.T("元のファイルは別名で残しました: ","The file was kept under another name: ")+kept
                :L.T("元のファイルを別名にできませんでした。次に設定を保存すると上書きされます。","The file could not be renamed; it will be overwritten when the settings are next saved."));
    /// <summary>起動時に設定ファイルを開けなかった（既定の設定で動いていて、保存しない）。</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal bool Unread {get;init;}
    /// <summary>既定の設定（表示言語は Windows の言語）。</summary>
    internal static HardwareSettings Defaults=>new(){Language=L.Default};
    // One options object: a new one each time rebuilt the serializer's metadata on every save.
    static readonly JsonSerializerOptions Indented=new(){WriteIndented=true};
    /// <summary>設定ファイルに書く。</summary>
    internal void Save(string path){if(!Unread)AtomicFile.Write(path,JsonSerializer.SerializeToUtf8Bytes(this,Indented));}
}
