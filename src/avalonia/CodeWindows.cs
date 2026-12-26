// SPDX-License-Identifier: GPL-2.0-or-later
// The windows the PC-G850 Windows program has for machine code and the 11-pin SIO, for this program: the memory map
// (src/desktop/MemoryMapView.cs; the bar itself copied from PockeCom_PC-E500/Emulator/src/avalonia/Windows.cs, MemoryBar,
// 2026-12-02, commit c1f356e), the machine-code area (MachineCodeDialog.cs), BIN and Intel HEX in and out
// (BinaryTransferDialog.cs) and the SIO (SioDialog.cs). They work as those do.
// Windows 版の機械語と 11 ピン通信の窓を、このプログラム用にしたもの：メモリマップ（MemoryMapView.cs。帯は E500 の Avalonia 版の MemoryBar から）、
// 機械語の領域（MachineCodeDialog.cs）、BIN・Intel HEX の書込み・書出し（BinaryTransferDialog.cs）、SIO（SioDialog.cs）。動きはそれらと同じ。
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
namespace PokeCom;

/// <summary>RAM の区画を横の帯で描く（左が低い番地）。マウスを乗せると範囲と大きさ、押すとその区画を知らせる。</summary>
internal sealed class MemoryBar : Control
{
    IReadOnlyList<Region> regions=[];
    readonly List<(Rect Area,Region Region)> laid=[];
    Region? hover;
    int marker=-1;
    string title="";
    /// <summary>帯の上に出す見出し（「RAM 32KB」など）。</summary>
    internal string BarTitle {get=>title;set{if(title==value)return;title=value;InvalidateMeasure();InvalidateVisual();}}
    /// <summary>目立たせる種類（機械語の領域のウィンドウでは機械語の領域）。</summary>
    internal RegionKind? Emphasis;
    /// <summary>凡例を描くか。</summary>
    internal bool Legend=true;
    /// <summary>帯の下に印を付ける番地（-1 なら付けない）。</summary>
    internal int Marker {get=>marker;set{if(marker!=value){marker=value;InvalidateVisual();}}}
    internal event Action<Region>? RegionClicked;
    internal IReadOnlyList<Region> Regions=>regions;
    internal void SetRegions(IReadOnlyList<Region> value){if(regions.SequenceEqual(value))return;regions=value;InvalidateMeasure();InvalidateVisual();}
    const double Line=17,BarHeight=30;
    static FormattedText Form(string text,Color color,bool bold=false)=>new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(Paint.Ui,FontStyle.Normal,bold?FontWeight.SemiBold:FontWeight.Normal),12,Paint.Solid(color));
    IEnumerable<RegionKind> Kinds()=>regions.Select(r=>r.Kind).Distinct().OrderBy(k=>k);
    static double LegendWidth(RegionKind k)=>28+Form(RamLayout.KindName(k),Colors.Black).Width;
    int LegendLines(double width){int lines=1;double x=0;foreach(var k in Kinds()){double w=LegendWidth(k);if(x>0 && x+w>width){lines++;x=0;}x+=w;}return lines;}
    protected override Size MeasureOverride(Size available) {
        double width=double.IsInfinity(available.Width)?560:available.Width;
        return new Size(width,(title.Length>0?Line+4:0)+BarHeight+10+Line+6+(Legend?LegendLines(width)*(Line+3):0));
    }
    public override void Render(DrawingContext g) {
        laid.Clear();g.FillRectangle(Brushes.Transparent,new Rect(Bounds.Size));if(regions.Count==0)return;
        double y=0;
        if(title.Length>0){g.DrawText(Form(title,Ui.Text,true),new Point(0,0));y=Line+4;}
        var bar=new Rect(0,y,Math.Max(10,Bounds.Width-1),BarHeight);
        var widths=RamLayout.Widths(regions,(int)bar.Width,6);
        using(g.PushClip(new RoundedRect(bar,6))) {
            double x=0;
            for(int i=0;i<regions.Count;i++) {
                var r=regions[i];var area=new Rect(x,bar.Y,widths[i],BarHeight);x+=widths[i];laid.Add((area,r));
                var color=Paint.Of(RamLayout.Color(r.Kind,Ui.Dark));
                if(Emphasis is RegionKind em && r.Kind!=em && r.Kind!=RegionKind.Free)color=Ui.Mix(color,Ui.Card,0.45);
                g.FillRectangle(Paint.Solid(color),area);
                // The free space hatched, as on Windows.
                // 空きは斜線（Windows 版と同じ）。
                if(r.Kind==RegionKind.Free)using(g.PushClip(area)) {
                    var hatch=Paint.Pen(Ui.Mix(color,Ui.Dark?Colors.White:Colors.Black,0.07),1);
                    for(double hx=area.X-BarHeight;hx<area.Right;hx+=8)g.DrawLine(hatch,new Point(hx,area.Bottom),new Point(hx+BarHeight,area.Y));
                }
                if(r==hover)g.FillRectangle(Paint.Solid(Color.FromArgb(50,255,255,255)),area);
                g.DrawLine(Paint.Pen(Ui.Card,1),area.TopRight,area.BottomRight);
                var ink=r.Kind==RegionKind.Free?Ui.SubText:Colors.White;
                var text=Form(r.Name+"  "+RamLayout.Size(r.Size),ink);
                if(text.Width+8>area.Width)text=Form(r.Name,ink);
                if(text.Width+8<=area.Width)g.DrawText(text,new Point(area.X+(area.Width-text.Width)/2,area.Y+(BarHeight-text.Height)/2));
            }
        }
        g.DrawRectangle(null,Paint.Pen(Ui.Border,1),new RoundedRect(bar.Deflate(0.5),6));
        y=bar.Bottom+10;
        g.DrawText(Form($"{regions[0].Start:X4}",Ui.SubText),new Point(0,y));
        var end=Form($"{regions[^1].End-1:X4}",Ui.SubText);g.DrawText(end,new Point(Bounds.Width-end.Width-2,y));
        if(marker>=0 && laid.FirstOrDefault(l=>marker>=l.Region.Start && marker<l.Region.End) is {Region: not null} hit) {
            double mx=hit.Area.X+hit.Area.Width*(marker-hit.Region.Start)/Math.Max(1,hit.Region.Size);
            g.DrawGeometry(Paint.Solid(Ui.Text),null,Paint.Lines(true,new Point(mx,bar.Bottom+1),new Point(mx-5,bar.Bottom+8),new Point(mx+5,bar.Bottom+8)));
        }
        if(!Legend)return;
        y+=Line+6;double lx=0;
        foreach(var k in Kinds()) {
            double w=LegendWidth(k);
            if(lx>0 && lx+w>Bounds.Width){lx=0;y+=Line+3;}
            g.DrawRectangle(Paint.Solid(Paint.Of(RamLayout.Color(k,Ui.Dark))),null,new RoundedRect(new Rect(lx,y+3,10,10),2));
            g.DrawText(Form(RamLayout.KindName(k),Ui.SubText),new Point(lx+14,y));lx+=w;
        }
    }
    Region? At(Point p)=>laid.FirstOrDefault(l=>l.Area.Contains(p)).Region;
    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        var now=At(e.GetPosition(this));if(now==hover)return;
        hover=now;InvalidateVisual();
        Cursor=now is not null && RegionClicked is not null?new Cursor(StandardCursorType.Hand):null;
        ToolTip.SetTip(this,now is null?null:$"{now.Name}\n{now.Start:X4}〜{now.End-1:X4}  ({now.Size:X}h = {now.Size:N0} {L.T("バイト","bytes")})");
    }
    protected override void OnPointerExited(PointerEventArgs e){base.OnPointerExited(e);hover=null;InvalidateVisual();}
    protected override void OnPointerReleased(PointerReleasedEventArgs e){base.OnPointerReleased(e);if(e.InitialPressMouseButton==MouseButton.Left && At(e.GetPosition(this)) is {} r)RegionClicked?.Invoke(r);}
}

/// <summary>機械語の領域（モニタの USER）の大きさを決めるウィンドウ。今の並びと、大きさを変えたときの並びを帯で見せる。</summary>
internal sealed class MachineCodeWindow : AppWindow
{
    /// <summary>「適用」で呼ぶ処理（新しい大きさ）。false ならウィンドウを閉じない。</summary>
    internal Func<int,Task<bool>>? Apply;
    readonly TextBox size=new(){Width=100,FontFamily=Ui.Mono};
    /// <param name="layout">今の RAM の並び</param>
    /// <param name="current">今の大きさ（バイト）</param>
    /// <param name="largest">選べるいちばん大きい値（今の大きさ＋空き）</param>
    internal MachineCodeWindow(List<Region> layout,int current,int largest) : base(L.T("機械語の領域","Machine-code area"),640) {
        var now=new MemoryBar{Emphasis=RegionKind.MachineCode,Legend=false};var after=new MemoryBar{Emphasis=RegionKind.MachineCode};
        var title=Ui.Heading("");var bytes=Ui.Label("");
        size.Text=current.ToString("X");
        int top=Math.Max(current,largest);
        int Value()=>IntelHex.TryParseAddress(size.Text??"",out int v)?Math.Clamp(v,0,top):current;
        void Show() {
            int value=Value();
            bytes.Text=L.T($"= {value:N0} バイト（{RamLayout.Size(value)}）",$"= {value:N0} bytes ({RamLayout.Size(value)})");
            title.Text=value==current?L.T("適用後（変わりません）","After (no change)")
                :value==0?L.T("適用後（機械語の領域なし、USER00FF）","After (no machine-code area, USER00FF)")
                :L.T($"適用後（機械語の領域 0100〜{0x100+value-1:X4}、USER{0x100+value-1:X4}）",$"After (machine code 0100-{0x100+value-1:X4}, USER{0x100+value-1:X4})");
            after.SetRegions(RamLayout.WithMachineCode(layout,0x100+value));
        }
        void Step(int by)=>size.Text=Math.Clamp((Value()+by)/0x100*0x100,0,top).ToString("X");
        size.TextChanged+=(_,_)=>Show();
        now.SetRegions(layout);Show();
        var body=new StackPanel{Spacing=12,Children={
            Ui.CardOf(L.T("RAM の並び","RAM"),Ui.Stack(Ui.Heading(L.T("今","Now")),now,title,after)),
            Ui.Row(Ui.Label(L.T("大きさ（16進）","Size (hex)")),size,Ui.Button("−100",()=>Step(-0x100)),Ui.Button("+100",()=>Step(0x100)),bytes),
            Ui.Note(L.T($"0100 から上に取ります。0 で返します（最大 {largest:X}h）。BASIC の RUN・PRO の表示で使います。モニタの USER を打ち込み、ファイル・TEXT・BASIC のプログラムは ROM がずらして残します。",
                $"Taken up from 0100; 0 gives it back (at most {largest:X}h). Use it at BASIC's RUN or PRO prompt: the monitor's USER is typed, and the ROM moves the files, TEXT and the BASIC program, which stay."),600)}};
        var ok=Ui.Button(L.T("適用","Apply"),async ()=>{if(Apply is null || await Apply(Value()))Close();},true);ok.IsDefault=true;
        Fill(body,Ui.Footer(null,ok,Ui.Button(L.T("閉じる","Close"),Close)));
    }
    /// <summary>テスト用：大きさを入れる。</summary>
    internal void TestSet(int value)=>size.Text=value.ToString("X");
}

/// <summary>デバッグの BIN 書込み・書出しのウィンドウ（BIN か Intel HEX）。</summary>
internal sealed class BinWindow : AppWindow
{
    readonly bool saving;
    readonly Func<Core?> read;
    readonly TextBox file=new(){Width=300},address=new(){Width=100,FontFamily=Ui.Mono},length=new(){Width=100,FontFamily=Ui.Mono,Text="100"},end=new(){Width=100,FontFamily=Ui.Mono,IsEnabled=false};
    /// <summary>書き出す範囲を、長さ（byLength）か終了アドレス（byEnd。その番地も含む）のどちらで決めるか（E500 版と同じ）。</summary>
    readonly RadioButton byLength=new(){Content=L.T("長さ (16進)","Length (hex)"),GroupName="binRange",Width=150,IsChecked=true},
        byEnd=new(){Content=L.T("終了アドレス (16進)","End address (hex)"),GroupName="binRange",Width=150};
    readonly CheckBox atFile=new();
    readonly TextBlock info=Ui.Note("",520);
    byte[]? loaded;
    /// <summary>成功したときの先頭アドレスと説明（呼び出し元がその位置を表示する）。</summary>
    internal int? Done {get;private set;}
    internal string Said {get;private set;}="";
    /// <param name="read">今のコア</param>
    /// <param name="saving">書出しなら true、書込みなら false</param>
    /// <param name="suggested">アドレス欄の初期値</param>
    internal BinWindow(Func<Core?> read,bool saving,int suggested) : base(saving?L.T("BIN書出し (メモリ → ファイル)","Save BIN (memory → file)"):L.T("BIN書込み (ファイル → メモリ)","Load BIN (file → memory)"),600) {
        this.read=read;this.saving=saving;
        address.Text=suggested.ToString("X4");
        // The bytes held belong to the path they came from: a path typed or pasted afterwards is read afresh.
        file.TextChanged+=(_,_)=>loaded=null;
        if(saving) {
            atFile.Content=L.T("Intel HEX で書き出す（名前が .ihx か .hex なら Intel HEX）","Save as Intel HEX (a name ending in .ihx or .hex is Intel HEX)");
            file.TextChanged+=(_,_)=>{if(BinaryTransfer.IsHex(file.Text??""))atFile.IsChecked=true;};
        } else {
            atFile.Content=L.T("Intel HEX をファイルに書かれた番地へ書き込む","Load the Intel HEX at the addresses in it");atFile.IsEnabled=false;
            atFile.IsCheckedChanged+=(_,_)=>address.IsEnabled=atFile.IsChecked!=true;
        }
        var browse=Ui.Button(L.T("参照","Browse"),async ()=>{
            var types=saving?new[]{Ui.Type("BIN","*.bin"),Ui.Type("Intel HEX","*.ihx")}:new[]{Ui.Type(L.T("BIN・Intel HEX","BIN and Intel HEX"),"*.bin","*.hex","*.ihx")};
            // An async lambda for an Action: an exception here would end the program. The file chooser throws
            // where Linux has neither the portal nor GTK ("Unable to select a suitable storage provider").
            // Action に渡す async ラムダなので、ここの例外はプログラムを終わらせる。ファイル選択は portal も GTK もない Linux で例外を出す。
            string? path;
            try {path=saving?await Ui.SaveFile(this,null,$"{(IntelHex.TryParseAddress(address.Text??"",out int a)?a:0):X4}.bin","bin",types):await Ui.OpenFile(this,null,types);}
            catch(Exception ex){info.Text=L.T("ファイルを選べません: ","Cannot choose a file: ")+ex.Message;return;}
            if(path is null)return;
            file.Text=path;
            if(saving)atFile.IsChecked=BinaryTransfer.IsHex(path);
            else try{Inspect();}catch(Exception ex){loaded=null;info.Text=L.T("読み込めません: ","Could not read the file: ")+ex.Message;}
        });
        var rows=Ui.Stack(Ui.Row(Ui.Label(L.T("ファイル","File"),150),file,browse),Ui.Row(Ui.Label(L.T("アドレス (16進)","Address (hex)"),150),address));
        if(saving) {
            byEnd.IsCheckedChanged+=(_,_)=>{end.IsEnabled=byEnd.IsChecked==true;length.IsEnabled=!end.IsEnabled;};
            rows.Children.Add(Ui.Row(byLength,length));rows.Children.Add(Ui.Row(byEnd,end));
        }
        rows.Children.Add(atFile);rows.Children.Add(info);
        info.Text=saving?L.T("指定した範囲のメモリ（ROM も読めます）を、BIN（そのままのバイト）か Intel HEX でファイルに書き出します。範囲は長さか終了アドレス（その番地も含む）で決めます。","Writes the memory range (the ROM too) to a file, as BIN (the bytes as they are) or Intel HEX. The range is a length or an end address (that address included).")
            :L.T("ファイルの内容を RAM（0000〜7FFF）に書き込みます。機械語の領域は確保しません（「プログラム読込」は確保します）。","Writes the file to RAM (0000-7FFF). The machine-code area is not reserved (Load program reserves it).");
        var ok=Ui.Button(saving?L.T("書出し","Save"):L.T("書込み","Load"),async ()=>{try{if(Run())Close();}catch(Exception ex){await Ask.Message(this,ex.Message,Title??"");}},true);ok.IsDefault=true;
        Fill(Ui.CardOf(null,rows),Ui.Footer(null,ok,Ui.Button(L.T("キャンセル","Cancel"),Close)));
    }
    /// <summary>選んだファイルの大きさと、Intel HEX なら番地を調べて表示する。</summary>
    void Inspect() {
        loaded=null;string path=file.Text??"";
        if(!File.Exists(path)){info.Text=L.T("ファイルが見つかりません。","File not found.");return;}
        if(new FileInfo(path).Length>0x40000){info.Text=L.T("256KB を超えるファイルは書き込めません。","Files larger than 256KB cannot be loaded.");return;}
        loaded=File.ReadAllBytes(path);
        if(BinaryTransfer.IsHex(path)) {
            var blocks=IntelHex.Read(System.Text.Encoding.ASCII.GetString(loaded));
            if(blocks.Count==0){info.Text=L.T("Intel HEX に書き込むデータがありません。","The Intel HEX has no data.");return;}
            int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1),n=blocks.Sum(b=>b.Data.Length);
            atFile.IsEnabled=true;atFile.IsChecked=true;address.Text=at.ToString("X4");
            info.Text=L.T($"Intel HEX: {at:X4}〜{last:X4}、{n} バイト。",$"Intel HEX: {at:X4}-{last:X4}, {n} bytes.");
        } else {
            atFile.IsEnabled=false;atFile.IsChecked=false;
            info.Text=L.T($"{loaded.Length} バイト ({loaded.Length:X}h)。BIN には番地がないので、アドレス欄の位置から書き込みます。",$"{loaded.Length} bytes ({loaded.Length:X}h). A BIN carries no address: it goes at the address above.");
        }
    }
    /// <summary>書込み・書出しを実行する。</summary>
    /// <returns>終わったか（手で入れたファイルの番地が変わって、表示だけしたときは false）</returns>
    bool Run() {
        var core=read()??throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(!IntelHex.TryParseAddress(address.Text??"",out int at))throw new FormatException(L.T("アドレスは16進で入力してください。","Enter the address in hex."));
        string path=file.Text??"";
        if(saving) {
            int count;
            if(byEnd.IsChecked==true) {
                if(!IntelHex.TryParseAddress(end.Text??"",out int last))throw new FormatException(L.T("終了アドレスは16進で入力してください。","Enter the end address in hex."));
                if(last<at)throw new FormatException(L.T("終了アドレスは開始アドレス以上にしてください。","The end address must not be below the start."));
                count=last-at+1;
            }
            else if(!IntelHex.TryParseAddress(length.Text??"",out count))throw new FormatException(L.T("長さは16進で入力してください。","Enter the length in hex."));
            if(string.IsNullOrWhiteSpace(path))throw new InvalidOperationException(L.T("書き出すファイルを指定してください。","Choose the file to save to."));
            AtomicFile.Write(path,BinaryTransfer.Save(core,at,count,atFile.IsChecked==true));
            Done=at;Said=L.T($"{at:X4}〜{at+count-1:X4} を {Path.GetFileName(path)} に書き出しました。",$"Saved {at:X4}-{at+count-1:X4} to {Path.GetFileName(path)}.");
        } else {
            if(loaded is null) {
                // A path typed in is looked at only now. When it turns out to be an Intel HEX, the address
                // and the check box change: shown, not written - the user had not seen where it would go.
                // 手で入力したファイルは、ここで初めて調べる。Intel HEX で番地が変わったら、書かずに表示だけする。
                bool was=atFile.IsChecked==true;string? wasAt=address.Text;
                Inspect();
                if(loaded is null)throw new FileNotFoundException(L.T("読み込むファイルを指定してください。","Choose the file to load."));
                if((atFile.IsChecked==true)!=was || address.Text!=wasAt)return false;
            }
            var (start,n)=BinaryTransfer.Load(core,loaded,BinaryTransfer.IsHex(path),at,atFile.IsChecked==true);
            Done=start;Said=L.T($"{start:X4} から {n} バイト書き込みました。",$"Wrote {n} bytes from {start:X4}.");
        }
        return true;
    }
    /// <summary>テスト用：欄を埋める。</summary>
    /// <param name="last">終了アドレスの欄（null でなければ、範囲を終了アドレスで決める）</param>
    internal void TestSet(string path,string at,bool useFile,string? count=null,string? last=null) {
        file.Text=path;if(!saving)Inspect();
        address.Text=at;atFile.IsChecked=useFile && (saving || atFile.IsEnabled);if(count is not null)length.Text=count;
        if(last is not null){byEnd.IsChecked=true;end.Text=last;}
    }
    /// <summary>テスト用：書込み・書出しを実行する。</summary>
    internal bool TestRun()=>Run();
}

// The PC end of the 11-pin SIO (src/native/sio.h): plug it in, give the machine a file or text to
// take (TEXT's Sio Load, the monitor's R, INPUT # after OPEN "COM:"), and see or save what it sent
// (TEXT's Sio Save, the monitor's W, PRINT #). The speed and form are the machine's own: this end follows them.
// 11 ピンの SIO の PC の側：つなぎ、本体に受け取らせるファイルや文字を渡し、本体が送ったものを見る・保存する。速さと形は本体の設定に合わせる。
/// <summary>「11ピン通信」のウィンドウ。</summary>
internal sealed class SioWindow : AppWindow
{
    readonly Func<Core?> read;
    readonly Func<bool> getConnected;
    readonly Action<bool> setConnected;
    readonly Func<List<byte>> received;
    readonly CheckBox connect=new(){Content=new TextBlock{Text=L.T("PC をつなぐ（CTS を上げ、本体の送るものを受け、渡したものを送る）","Plug in the PC (CTS up; takes what the machine sends and sends what it is given)"),TextWrapping=TextWrapping.Wrap}};
    readonly TextBlock settings=Ui.Note("",600);
    readonly CheckBox asText=new(){IsChecked=true,Content=new TextBlock{Text=L.T("テキストとして送る（改行を本体の行の終わりにし、最後にファイルの終わりのコードを付ける）","Send as text (newlines as the machine's end of line, its end-of-file code last)"),TextWrapping=TextWrapping.Wrap}};
    readonly TextBox outgoing=new(){AcceptsReturn=true,FontFamily=Ui.Mono,Height=90,TextWrapping=TextWrapping.NoWrap};
    readonly TextBlock pending=Ui.Label(""),count=Ui.Label("");
    readonly TextBox incoming=new(){IsReadOnly=true,AcceptsReturn=true,FontFamily=Ui.Mono,Height=150,TextWrapping=TextWrapping.NoWrap};
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    int shown=-1;
    bool filling;
    readonly TextBox binAddress=new(){Text="100",Width=70,FontFamily=Ui.Mono};
    // What to do on the machine for the machine code being sent, and whether it has all gone.
    // 送っている機械語について本体ですること、送り終わったか。
    readonly TextBlock guide=Ui.Note("",600);
    SioMachineCode? sending;
    readonly Func<SioComBridge?> com;
    readonly Func<string,int?,SioComBridge> openCom;
    readonly Action closeCom;
    readonly ComboBox ports=new(){Width=160};
    readonly Button comButton;
    readonly CheckBox paced=new(){IsChecked=true,Content=new TextBlock{Text=L.T("1 行ごとに少し待つ（実機が受けるとき。実機は 1 行ごとに処理する）","Wait a little after each line (for a real machine taking it: it works on each line)"),TextWrapping=TextWrapping.Wrap}};
    readonly ComboBox speeds=new(){Width=220};
    static readonly int[] Speeds=[300,600,1200,2400,4800,9600];
    readonly TextBlock comState=Ui.Note("",600);
    /// <summary>選んだ PC 側の速さ（本体の Format に合わせるなら null）。</summary>
    int? Speed()=>speeds.SelectedIndex>0?Speeds[speeds.SelectedIndex-1]:null;
    /// <summary>COM ポートの一覧を読み直す（選んでいたものは残す）。</summary>
    void FillPorts() {
        string? was=ports.SelectedItem as string??com()?.Name;
        string[] names;
        try{names=System.IO.Ports.SerialPort.GetPortNames().Distinct().OrderBy(n=>n.Length).ThenBy(n=>n,StringComparer.Ordinal).ToArray();}catch(Exception){names=[];}
        ports.Items.Clear();foreach(var n in names)ports.Items.Add(n);
        if(was is not null && names.Contains(was))ports.SelectedItem=was;else if(names.Length>0)ports.SelectedIndex=0;
    }
    /// <param name="read">今のコア</param>
    /// <param name="getConnected">つないでいるか</param>
    /// <param name="setConnected">つなぐ・外す</param>
    /// <param name="received">本体が送ったバイト（メインウィンドウがためる）</param>
    /// <param name="com">PC の代わりにつないでいる COM ポート（なければ null）</param>
    /// <param name="openCom">COM ポートをつなぐ</param>
    /// <param name="closeCom">COM ポートを外す</param>
    internal SioWindow(Func<Core?> read,Func<bool> getConnected,Action<bool> setConnected,Func<List<byte>> received,
        Func<SioComBridge?> com,Func<string,int?,SioComBridge> openCom,Action closeCom) : base(L.T("11ピン通信（SIO）","11-pin SIO"),680) {
        this.read=read;this.getConnected=getConnected;this.setConnected=setConnected;this.received=received;
        this.com=com;this.openCom=openCom;this.closeCom=closeCom;
        comButton=Ui.Button(L.T("つなぐ","Open"),()=>_=TryAsync(()=>{
            if(this.com() is not null){this.closeCom();Refresh();return Task.CompletedTask;}
            if(ports.SelectedItem is not string name)throw new InvalidOperationException(L.T("COM ポートを選んでください。","Choose a COM port."));
            var c=this.openCom(name,Speed());c.Paced=paced.IsChecked==true;Refresh();return Task.CompletedTask;
        }));
        // The PC's speed: the machine's Format at first, or one chosen to match the real machine's Format.
        // PC 側の速さ：初めは本体の Format、先の実機の Format に合わせて選んでもよい。
        speeds.Items.Add(L.T("本体の Format に合わせる","As the machine's Format"));
        foreach(int s in Speeds)speeds.Items.Add($"{s} bps");
        speeds.SelectedIndex=com() is {FollowsMachine:false} open?Array.IndexOf(Speeds,open.Baud)+1:0;
        FillPorts();
        // A COM port in place of the PC: a real machine on a USB serial cable, say (SioComBridge).
        // PC の代わりに COM ポートをつなぐ（USB シリアルのケーブルの先の実機など。SioComBridge）。
        var portCard=Ui.CardOf(L.T("COM ポート（実機などとつなぐ）","COM port (to a real machine, say)"),Ui.Stack(
            Ui.Row(ports,Ui.Button(L.T("更新","Refresh"),FillPorts),comButton),
            Ui.Row(Ui.Label(L.T("PC 側の速さ","The PC's speed")),speeds),
            paced,comState,
            Ui.Note(L.T("本体が送るものを COM ポートから出し、COM ポートに来たものを本体に渡します。ポートの速さは「PC 側の速さ」（つないだままでも変えられます）、ビット数・パリティ・ストップビットはつないだときの本体の Format です。どれも先の実機の Format と同じにしてください。フロー制御は RTS/CTS です。",
                "What the machine sends goes out of the COM port, and what comes in goes to the machine. The port's speed is the PC's speed (it can change while open); its bits, parity and stop bits are the machine's Format when opened. Make them all the real machine's Format. The flow control is RTS/CTS."),600)));
        var body=new StackPanel{Spacing=10,Children={
            Ui.CardOf(L.T("つなぎ方","Connection"),Ui.Stack(connect,settings,Ui.Note(L.T("速さ・形は本体の TEXT → Sio → Format の設定に合わせます。COM1:（UART）は使えません。","The speed and form follow the machine's TEXT → Sio → Format. COM1: (the UART) is not there."),600))),
            portCard,
            // Machine code (.bin, .hex, .ihx) goes to the monitor's R as Intel HEX; a BIN is placed at the address here.
            // 機械語（.bin、.hex、.ihx）はモニタの R へ Intel HEX にして送る。BIN はここの番地に置く。
            Ui.CardOf(L.T("PC → 本体（TEXT の Sio Load、モニタの R、INPUT #）","PC → machine (TEXT's Sio Load, monitor R, INPUT #)"),Ui.Stack(
                Ui.Note(L.T("機械語（.bin・.hex・.ihx）は、モニタの R が受ける Intel HEX にして送ります（BIN は下の番地に置きます）。ほかのファイルと下の文字はテキストとして送ります。",
                    "Machine code (.bin, .hex, .ihx) is sent as the Intel HEX the monitor's R takes (a BIN at the address below). Other files and the text below go as text."),600),
                Ui.Row(Ui.Label(L.T("BIN を置く番地（16 進）","Address for a BIN (hex)")),binAddress),
                asText,outgoing,Ui.Row(
                Ui.Button(L.T("ファイルを送る...","Send a file..."),()=>_=TryAsync(SendFile)),
                Ui.Button(L.T("下の文字を送る","Send the text below"),()=>_=TryAsync(()=>{sending=null;guide.Text="";Send(System.Text.Encoding.UTF8.GetBytes(outgoing.Text??""),asText.IsChecked==true);return Task.CompletedTask;})),
                Ui.Button(L.T("送るのをやめる","Stop sending"),()=>{read()?.SioClear();sending=null;guide.Text="";Refresh();}),pending),guide)),
            Ui.CardOf(L.T("本体 → PC（TEXT の Sio Save、モニタの W、PRINT #）","Machine → PC (TEXT's Sio Save, monitor W, PRINT #)"),Ui.Stack(incoming,Ui.Row(
                Ui.Button(L.T("保存...","Save..."),()=>_=TryAsync(SaveReceived)),
                Ui.Button(L.T("消す","Clear"),()=>{received().Clear();shown=-1;Refresh();}),count)))}};
        // Scrolled when the screen is too low for the COM port card and the rest. 画面に収まらないときはスクロールする。
        Fill(body,Ui.Footer(null,Ui.Button(L.T("閉じる","Close"),Close)),true);
        connect.IsCheckedChanged+=(_,_)=>{if(filling)return;_=TryAsync(()=>{if((connect.IsChecked==true)!=getConnected())setConnected(connect.IsChecked==true);Refresh();return Task.CompletedTask;});};
        paced.IsCheckedChanged+=(_,_)=>{if(this.com() is {} c)c.Paced=paced.IsChecked==true;};
        speeds.SelectionChanged+=(_,_)=>{if(filling)return;if(this.com() is {} c && read() is {} core){c.SetSpeed(Speed(),core);Refresh();}};
        timer.Tick+=(_,_)=>Refresh();
        Opened+=(_,_)=>{Refresh();timer.Start();};Closed+=(_,_)=>timer.Stop();
        Refresh();
    }
    async Task TryAsync(Func<Task> action){try{await action();}catch(Exception ex){await Ask.Message(this,ex.Message,Title??"");}}
    /// <summary>つなぎ方、送っていない数、COM ポート、受け取ったものの表示を読み直す。</summary>
    void Refresh() {
        var core=read();
        bool on=core is not null && getConnected();
        filling=true;try{if((connect.IsChecked==true)!=on)connect.IsChecked=on;}finally{filling=false;}
        connect.IsEnabled=core is not null;
        settings.Text=core is null?"":L.T("本体の設定: ","The machine's setting: ")+SioText.Settings(core)+(core.SioErrors>0?L.T($"　形の合わなかった文字 {core.SioErrors}",$"  frames that did not fit: {core.SioErrors}"):"");
        pending.Text=core is null?"":L.T($"送っていないもの {core.SioPending} バイト",$"{core.SioPending} bytes still to send");
        var c=com();
        string comText=c is null?L.T("つなぐ","Open"):L.T("外す","Close");
        if(!Equals(comButton.Content,comText))comButton.Content=comText;
        ports.IsEnabled=c is null && core is not null;comButton.IsEnabled=core is not null;
        comState.Text=c is null?L.T("COM ポートにはつないでいません。","No COM port is open.")
            :L.T($"{c.Name} につないでいます（{c.Settings}）。COM から受けた {c.BytesIn} バイト、COM へ出した {c.BytesOut} バイト（出していないもの {c.Waiting} バイト）。",
                $"{c.Name} is open ({c.Settings}). {c.BytesIn} bytes in from it, {c.BytesOut} out to it ({c.Waiting} waiting).")+(c.Error is string e?"\n× "+e:"");
        comState.Foreground=Paint.Solid(c?.Error is not null?Ui.Warn:Ui.SubText);
        if(sending is {} m && core is not null && core.SioPending==0) {
            sending=null;
            guide.Text=L.T($"送り終わりました（{m.Size} バイト）。本体に {m.InfoText} が出ます。実行は {m.RunCommand}（BASIC からは {m.CallCommand}）。",
                $"All sent ({m.Size} bytes). The machine shows {m.InfoText}. Run it with {m.RunCommand} ({m.CallCommand} from BASIC).");
        }
        var got=received();
        if(got.Count!=shown) {
            shown=got.Count;
            var (text,unknown)=SioText.FromMachine(got.ToArray());
            incoming.Text=text;incoming.CaretIndex=text.Length;
            count.Text=L.T($"{got.Count} バイト",$"{got.Count} bytes")+(unknown>0?L.T($"（表せない {unknown} バイトは「?」）",$" ({unknown} shown as ?)"):"");
        }
    }
    /// <summary>本体へ送るバイトを渡す（つないでいなければ、つなぐ）。</summary>
    internal void Send(byte[] data,bool text) {
        var core=read()??throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(!getConnected())setConnected(true);
        if(text) {
            string body=new System.Text.UTF8Encoding(false).GetString(data).TrimStart('\uFEFF').TrimEnd('\x1a').TrimEnd('\r','\n');
            data=[..SioText.ToMachine(body,SioText.LineEnd(core)),..SioText.LineEnd(core),SioText.EndOfFileCode(core)];
        }
        if(data.Length==0)return;
        int n=core.SioSend(data);
        if(n<data.Length)throw new InvalidOperationException(L.T($"{data.Length} バイトのうち {n} バイトしか入れられませんでした。",$"Only {n} of {data.Length} bytes could be queued."));
        Refresh();
    }
    async Task SendFile() {
        if(await Ui.OpenFile(this,null,Ui.Type(L.T("送れるファイル","Files to send"),"*.bin","*.hex","*.ihx","*.txt","*.bas","*.c","*.asm"),
            Ui.Type(L.T("機械語","Machine code"),"*.bin","*.hex","*.ihx"),Ui.AllFiles) is not string path)return;
        await SendPath(path);
    }
    /// <summary>ファイルを送る：機械語ならモニタの R への Intel HEX にし、ほかはテキスト（「テキストとして送る」に従う）。</summary>
    internal async Task SendPath(string path) {
        if(new FileInfo(path).Length>0x40000)throw new InvalidDataException(L.T("256KB を超えるファイルは送れません。","Files larger than 256KB cannot be sent."));
        if(!SioMachineCode.IsMachineCode(path)) {
            sending=null;guide.Text="";
            // As text, the file is read as UTF-8 or Shift_JIS (TextSource.Decode) and handed on as UTF-8, as the text box is.
            // テキストとして送るときは、ファイルを UTF-8 か Shift_JIS として読み、テキスト欄と同じ UTF-8 にして渡す。
            var bytes=File.ReadAllBytes(path);bool text=asText.IsChecked==true,guessed=false;
            Send(text?System.Text.Encoding.UTF8.GetBytes(TextSource.Decode(bytes,out guessed)):bytes,text);
            if(guessed)guide.Text=TextSource.GuessNote(path);
            return;
        }
        var core=read()??throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(!IntelHex.TryParseAddress(binAddress.Text??"",out int at))
            throw new InvalidDataException(L.T("BIN を置く番地を 16 進で入れてください（例 100）。","Give the address for a BIN in hex (e.g. 100)."));
        var code=SioMachineCode.FromFile(path,at);
        var warnings=code.Warnings();
        if(warnings.Count>0 && !await Ask.YesNo(this,string.Join("\n",warnings)+L.T("\n\nこのまま送りますか？","\n\nSend it anyway?"),Title??""))return;
        // Only the PC-G850 series' R waits for the end-of-file code (29_TRANSFER_APP.md §29.4).
        // ファイルの終わりのコードを待つのは PC-G850 系の R だけ。
        Send(code.ForMonitor(SioText.LineEnd(core),core.Family==PocketLayout.Family.G850,SioText.EndOfFileCode(core)),false);
        sending=code;
        string entry=code.Entry.Sure?"":L.T($"（実行の番地は{code.Entry.Source}）",$" (the run address: {code.Entry.Source})");
        guide.Text=L.T($"{code.Origin} を {code.Low:X4}〜{code.High:X4} の Intel HEX にして送ります。本体で: BASIC の RUN モードで MON → {code.UserCommand} → R。受け終わると {code.InfoText} が出ます。実行は {code.RunCommand}{entry}。",
            $"Sending {code.Origin} as Intel HEX for {code.Low:X4}-{code.High:X4}. On the machine: MON in BASIC's RUN mode, then {code.UserCommand}, then R. It shows {code.InfoText} when done. Run it with {code.RunCommand}{entry}.");
        Refresh();
    }
    async Task SaveReceived() {
        if(await Ui.SaveFile(this,null,"RECEIVED.txt","txt",Ui.Type(L.T("テキスト","Text"),"*.txt"),Ui.Type("Intel HEX","*.ihx"),
            Ui.Type(L.T("BIN（モニタの W の Intel HEX から）","BIN (from the monitor's W Intel HEX)"),"*.bin")) is not string path)return;
        // A BIN is made from what the monitor's W sent: its Intel HEX, from the lowest address (gaps as 00h).
        // BIN は、モニタの W が送った Intel HEX から作る（いちばん低い番地から、塊の間は 00h）。
        if(Path.GetExtension(path).Equals(".bin",StringComparison.OrdinalIgnoreCase)) {
            var (start,data)=SioMachineCode.ToBin(received().ToArray());
            AtomicFile.Write(path,data);
            await Ask.Message(this,L.T($"{start:X4}〜{start+data.Length-1:X4} の {data.Length} バイトを BIN で保存しました。",$"Saved {data.Length} bytes ({start:X4}-{start+data.Length-1:X4}) as a BIN."),Title??"");
            return;
        }
        AtomicFile.Write(path,received().ToArray());
    }
    /// <summary>テスト用：受け取ったものの表示。</summary>
    internal string TestReceived=>incoming.Text??"";
    internal void TestRefresh()=>Refresh();
    /// <summary>テスト用：機械語を送るときの本体ですることの案内。</summary>
    internal string TestGuide=>guide.Text??"";
    /// <summary>テスト用：COM ポートの欄（一覧のポートの数、開いているか、その様子）。</summary>
    internal (int Ports,bool Open,string State) TestCom=>(ports.Items.Count,com() is not null,comState.Text??"");
}
