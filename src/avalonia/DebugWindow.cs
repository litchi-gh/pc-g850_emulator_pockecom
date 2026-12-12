// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/avalonia/DebugWindow.cs (2026-12-02, commit c1f356e), for the Z80 and its 64KB
// as src/desktop/Debugger.cs and HexView.cs show them: the registers and flags, the stack, the RAM's map, the memory and
// BIN and Intel HEX in and out (BinWindow in CodeWindows.cs).
// Z80 と 64KB 用にした。表示は src/desktop/Debugger.cs・HexView.cs と同じ（レジスタとフラグ、スタック、メモリ、BIN の読み書き）。
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
namespace PokeCom;

/// <summary>デバッガのメモリ表示：64KB 全体の HEX ダンプ。カーソルの位置のバイトを16進のキー入力で書き換えられる（RAM のみ）。</summary>
internal sealed class HexPane : Control
{
    // A row: the address, then groups of eight bytes, each followed by its checksum (the low byte of the sum):
    //   XXXX   XX XX XX XX XX XX XX XX : XX  - XX XX XX XX XX XX XX XX : XX
    // 1行：番地のあと 8 バイトずつの組と、その和の下位 8 ビット（チェックサム）。
    const int HexStart=7,GroupChars=32,Group=8,Memory=0x10000;
    const double Size=13;
    readonly Func<Core?> read;
    readonly ScrollBar scroll;
    readonly double charWidth,lineHeight;
    int columns=16,address,cursor=-1,nibble,pending=-1;
    byte[] data=[];
    MemoryKind[] kinds=[];
    Core? shown;
    internal event Action<string>? Note;
    internal event Action? Moved;
    internal int Address=>address;
    internal int Caret=>cursor;
    internal int Columns {get=>columns;set{if(value==columns)return;columns=value;Goto(cursor>=0?cursor:address);InvalidateMeasure();InvalidateVisual();}}
    int LineChars=>HexStart+columns/Group*GroupChars-4;
    static int ByteColumn(int i)=>HexStart+i/Group*GroupChars+i%Group*3;
    static FormattedText Form(string text,Color color)=>new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(Ui.Mono),Size,Paint.Solid(color));
    internal double PreferredWidth=>charWidth*(LineChars+1)+8;
    internal HexPane(Func<Core?> read,ScrollBar scroll) {
        this.read=read;this.scroll=scroll;Focusable=true;ClipToBounds=true;Cursor=new Cursor(StandardCursorType.Ibeam);
        var probe=Form(new string('0',40),Colors.Black);charWidth=probe.Width/40;lineHeight=Math.Ceiling(probe.Height);
        scroll.Minimum=0;scroll.SmallChange=1;
        scroll.Scroll+=(_,e)=>{int row=(int)e.NewValue;if(row!=address/columns)Goto(row*columns);};
        SizeChanged+=(_,_)=>Goto(address);
        GotFocus+=(_,_)=>InvalidateVisual();LostFocus+=(_,_)=>InvalidateVisual();
    }
    protected override Size MeasureOverride(Size available)=>new(PreferredWidth,0);
    int TotalRows=>Memory/columns;
    internal int VisibleRows()=>Math.Max(4,Math.Min(TotalRows,(int)((Bounds.Height-4)/lineHeight)));
    /// <summary>value を含む行が先頭に来るように表示を動かし、読み直す。</summary>
    internal void Goto(int value) {
        int rows=VisibleRows();
        address=Math.Clamp(value,0,Memory-rows*columns)&~(columns-1);
        scroll.Maximum=TotalRows-rows;scroll.ViewportSize=rows;scroll.LargeChange=rows;scroll.Value=address/columns;
        Reload();Moved?.Invoke();
    }
    /// <summary>カーソルを value に置き、見える位置まで動かす。</summary>
    internal void Jump(int value){cursor=Math.Clamp(value,0,Memory-1);nibble=0;pending=-1;Goto(cursor);InvalidateVisual();}
    void EnsureVisible() {
        if(cursor<0)return;
        int rows=VisibleRows();
        if(cursor<address)Goto(cursor);else if(cursor>=address+rows*columns)Goto(cursor-(rows-1)*columns);
    }
    /// <summary>表示している範囲のメモリを読み直す（変わったときだけ描き直す）。</summary>
    internal void Reload() {
        var core=read();
        if(core is null){if(data.Length>0 || shown is not null)InvalidateVisual();data=[];shown=null;return;}
        int count=Math.Min(VisibleRows()*columns,Memory-address);
        byte[] next=core.Dump(address,count);
        var nextKinds=new MemoryKind[count];for(int i=0;i<count;i++)nextKinds[i]=MemoryMap.Kind(core,address+i);
        if(core==shown && next.AsSpan().SequenceEqual(data) && nextKinds.AsSpan().SequenceEqual(kinds))return;
        shown=core;data=next;kinds=nextKinds;InvalidateVisual();
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        int rows=VisibleRows();bool ctrl=e.KeyModifiers.HasFlag(KeyModifiers.Control);
        switch(e.Key) {
        case Key.Left:Move(-1);break;
        case Key.Right:Move(1);break;
        case Key.Up:Move(-columns);break;
        case Key.Down:Move(columns);break;
        case Key.PageUp:if(cursor>=0)Move(-rows*columns);else Goto(address-rows*columns);break;
        case Key.PageDown:if(cursor>=0)Move(rows*columns);else Goto(address+rows*columns);break;
        case Key.Home:if(ctrl)Jump(0);else if(cursor>=0)Move(-(cursor%columns));break;
        case Key.End:if(ctrl)Jump(Memory-1);else if(cursor>=0)Move(columns-1-cursor%columns);break;
        default:
            // A digit with Ctrl, Alt or Shift is a shortcut or a symbol, not a nibble.
            int digit=e.KeyModifiers!=KeyModifiers.None?-1:e.Key is >=Key.D0 and <=Key.D9?e.Key-Key.D0:e.Key is >=Key.NumPad0 and <=Key.NumPad9?e.Key-Key.NumPad0:e.Key is >=Key.A and <=Key.F?e.Key-Key.A+10:-1;
            if(digit<0)return;
            Edit(digit);break;
        }
        e.Handled=true;
    }
    void Move(int delta){if(cursor<0)cursor=address;cursor=Math.Clamp(cursor+delta,0,Memory-1);nibble=0;pending=-1;EnsureVisible();Reload();InvalidateVisual();Moved?.Invoke();}
    // The high digit waits for the low one, and the byte is written once, whole:
    // written straight away, a running program would read the half-typed value.
    /// <summary>カーソルの位置のバイトの、今の桁を digit に書き換え、次の桁へ進む。</summary>
    void Edit(int digit) {
        var core=read();
        if(core is null || cursor<0){Note?.Invoke(L.T("書き換える位置をクリックしてください。","Click the byte to edit."));return;}
        if(MemoryMap.Kind(core,cursor)!=MemoryKind.Ram){Note?.Invoke(L.T($"{cursor:X4} は {MemoryMap.Name(core,cursor)} のため書き換えできません。RAM（0000-7FFF）だけ書き換えられます。",$"{cursor:X4} is {MemoryMap.Name(core,cursor)} and cannot be edited. Only RAM (0000-7FFF) is writable."));return;}
        byte old=core.Dump(cursor,1)[0];
        if(nibble==0) {
            pending=digit;nibble=1;Note?.Invoke(L.T($"{cursor:X4}: {old:X2} → {digit:X}_（下の桁を入力してください）",$"{cursor:X4}: {old:X2} → {digit:X}_ (type the low digit)"));
            InvalidateVisual();Moved?.Invoke();return;
        }
        byte value=pending>=0?(byte)((pending<<4)|digit):(byte)((old&0xf0)|digit);pending=-1;
        try{core.Write(cursor,[value]);}catch(Exception ex){nibble=0;Note?.Invoke(ex.Message);return;}
        Note?.Invoke($"{cursor:X4}: {old:X2} → {value:X2}");
        nibble=0;if(cursor<Memory-1)cursor++;
        EnsureVisible();Reload();InvalidateVisual();Moved?.Invoke();
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        base.OnPointerPressed(e);Focus();
        if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || data.Length==0)return;
        var p=e.GetPosition(this);int row=(int)((p.Y-2)/lineHeight),column=(int)((p.X-4)/charWidth);
        if(column<HexStart || column>=LineChars)return;
        int c=column-HexStart,group=c/GroupChars,within=c%GroupChars;
        if(within>=Group*3-1 || within%3>=2)return;
        int offset=row*columns+group*Group+within/3;
        if(offset<data.Length){cursor=address+offset;nibble=within%3;pending=-1;InvalidateVisual();Moved?.Invoke();}
        e.Handled=true;
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e){base.OnPointerWheelChanged(e);Goto(address-(int)Math.Round(e.Delta.Y*3)*columns);}
    public override void Render(DrawingContext g) {
        g.FillRectangle(Paint.Solid(Ui.Input),new Rect(Bounds.Size));
        if(shown is null || data.Length==0){g.DrawText(Form(L.T("ROMが読み込まれていません。","No ROM is loaded."),Colors.Gray),new Point(4,2));return;}
        Color rom=Ui.Dark?Color.FromRgb(130,170,255):Color.FromRgb(0,0,140),empty=Ui.Dark?Color.FromRgb(110,110,110):Color.FromRgb(160,160,160);
        double X(int column)=>4+column*charWidth;
        for(int row=0;row*columns<data.Length;row++) {
            double y=2+row*lineHeight;int first=row*columns;
            // The whole line in one text, coloured by runs: a call per byte would be some 1300 a page.
            var line=new StringBuilder($"{address+first:X4}   ");var runs=new List<(int At,int Length,Color Color)>{(0,HexStart,Ui.SubText)};
            for(int c=0;c<columns && first+c<data.Length;c++) {
                int a=address+first+c,i=first+c;
                if(c>0 && c%Group==0){runs.Add((line.Length,4,Ui.SubText));line.Append("  - ");}
                if(a==cursor) {
                    double hx=X(ByteColumn(c));
                    g.FillRectangle(Paint.Solid(Ui.Dark?(IsFocused?Color.FromRgb(38,79,120):Color.FromRgb(60,60,60)):(IsFocused?Color.FromRgb(200,222,255):Color.FromRgb(225,225,225))),new Rect(hx,y,charWidth*2,lineHeight));
                    if(IsFocused){double ux=hx+nibble*charWidth;g.DrawLine(Paint.Pen(Ui.Dark?Color.FromRgb(120,180,255):Color.FromRgb(0,90,200),2),new Point(ux,y+lineHeight-1),new Point(ux+charWidth,y+lineHeight-1));}
                }
                runs.Add((line.Length,2,kinds[i] switch{MemoryKind.Ram=>Ui.Text,MemoryKind.Rom=>rom,_=>empty}));
                // The high digit typed and not yet written shows in its place.
                line.Append(a==cursor && pending>=0?$"{pending:X}{data[i]&15:X}":data[i].ToString("X2"));
                if(c%Group==Group-1) {
                    int sum=0;for(int k=0;k<Group;k++)sum+=data[i-k];
                    runs.Add((line.Length,3,Ui.SubText));line.Append(" : ");runs.Add((line.Length,2,Ui.NoteText));line.Append((sum&0xff).ToString("X2"));
                } else line.Append(' ');
            }
            var text=Form(line.ToString(),Ui.Text);
            foreach(var (at,length,color) in runs)text.SetForegroundBrush(Paint.Solid(color),at,Math.Min(length,line.Length-at));
            g.DrawText(text,new Point(4,y));
        }
    }
}

// The registers as tiles: the state as a coloured badge with the cycle count,
// each register its name over its value, and the flags as lamps that light when set.
/// <summary>Z80 のレジスタの表示：状態とサイクル数、各レジスタ（裏のレジスタ・I・R・割り込み・ROM の頁も）、フラグ。</summary>
internal sealed class RegisterView : Control
{
    (string Name,string Value)[] cells=[];
    string state="",cycles="";
    Color stateColor;
    int flags;
    internal RegisterView(){Height=268;}
    internal void Show(Core core) {
        uint R(int id)=>core.Register(id);
        flags=(int)R(1);
        cells=[("AF",$"{R(0)<<8|R(1):X4}"),("BC",$"{R(2):X4}"),("DE",$"{R(3):X4}"),("HL",$"{R(4):X4}"),
            ("IX",$"{R(5):X4}"),("IY",$"{R(6):X4}"),("SP",$"{R(7):X4}"),("PC",$"{R(8):X4}"),
            ("AF′",$"{R(9):X4}"),("BC′",$"{R(10):X4}"),("DE′",$"{R(11):X4}"),("HL′",$"{R(12):X4}"),
            ("I",$"{R(13):X2}"),("R",$"{R(14):X2}"),("IM / IFF",$"{R(16)} / {R(15)}"),(L.T("ROM 頁","ROM bank"),$"{R(18):X2}")];
        (state,stateColor)=core.Off?(L.T("電源OFF","Power OFF"),Color.FromRgb(128,128,128))
            :R(17)!=0?("HALT",Color.FromRgb(202,128,0)):(L.T("実行中","Running"),Color.FromRgb(16,140,60));
        cycles=L.T($"サイクル {core.Cycles:N0}",$"Cycles {core.Cycles:N0}");InvalidateVisual();
    }
    static FormattedText Form(string text,Color color,bool mono=false)=>new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(mono?Ui.Mono:Paint.Ui),mono?13:12,Paint.Solid(color));
    public override void Render(DrawingContext g) {
        if(cells.Length==0)return;
        var badge=Form(state,Colors.White);var box=new Rect(0,0,badge.Width+20,22);
        g.DrawRectangle(Paint.Solid(stateColor),null,new RoundedRect(box,11));g.DrawText(badge,new Point(10,(22-badge.Height)/2));
        var count=Form(cycles,Ui.SubText);g.DrawText(count,new Point(box.Right+10,(22-count.Height)/2));
        double gap=6,top=32,w=(Bounds.Width-gap*3)/4,h=44;
        var tile=Paint.Solid(Ui.Dark?Color.FromRgb(50,50,50):Color.FromRgb(243,245,248));
        for(int n=0;n<cells.Length;n++) {
            var r=new Rect(n%4*(w+gap),top+n/4*(h+gap),w,h);
            g.DrawRectangle(tile,null,new RoundedRect(r,5));
            g.DrawText(Form(cells[n].Name,Ui.SubText),new Point(r.X+8,r.Y+4));g.DrawText(Form(cells[n].Value,Ui.Text,true),new Point(r.X+8,r.Y+21));
        }
        double fy=top+4*(h+gap)+2,fx=0;
        foreach(var (name,bit) in new[]{("S",7),("Z",6),("H",4),("P/V",2),("N",1),("C",0)}) {
            bool on=(flags>>bit&1)!=0;
            g.DrawEllipse(Paint.Solid(on?Ui.Accent:Ui.Dark?Color.FromRgb(70,70,70):Color.FromRgb(215,215,215)),null,new Rect(fx,fy+3,12,12));
            g.DrawText(Form(name,on?Ui.Text:Ui.SubText),new Point(fx+16,fy+1));fx+=52;
        }
    }
}

/// <summary>デバッグウィンドウ：Z80 のレジスタ・フラグ・スタックの表示と、RAM のメモリマップ、64KB のメモリの HEX 表示・書き換え、BIN・Intel HEX の読込・保存。</summary>
internal sealed class DebugWindow : AppWindow
{
    // Machine::reg ids (g850.cpp).
    const int RegSP=7,RegPC=8,RegIX=5,RegIY=6,RegHL=4;
    readonly Func<Core?> read;
    readonly HexPane memory;
    /// <summary>メモリの HEX 表示。</summary>
    internal HexPane Memory=>memory;
    /// <summary>RAM のメモリマップ（押した区画へ飛ぶ）。</summary>
    readonly MemoryBar map=new();
    readonly RegisterView registers=new();
    readonly TextBox addressBox=new(){Width=80,FontFamily=Ui.Mono,Text="0100"};
    readonly CheckBox live=new(){Content=L.T("自動更新","Auto refresh"),IsChecked=true};
    readonly SelectableTextBlock cpu=new(){FontFamily=Ui.Mono,FontSize=12.5};
    readonly TextBlock region=new(){FontSize=12},note=new(){FontSize=12,TextWrapping=TextWrapping.Wrap};
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    internal DebugWindow(Func<Core?> read) : base(L.T("デバッグ / Z80レジスタ・メモリ","Debug / Z80 registers and memory"),1120,820) {
        this.read=read;MinWidth=640;MinHeight=480;
        var scroll=new ScrollBar{Orientation=Orientation.Vertical,AllowAutoHide=false};
        memory=new HexPane(read,scroll);
        note.Foreground=Paint.Solid(Ui.NoteText);
        static Button Small(string text,Action click){var b=Ui.Button(text,click);b.MinWidth=0;b.Padding=new Thickness(8,5);b.Margin=new Thickness(0,0,4,4);return b;}
        Button Jump(string text,Func<Core,int> target)=>Small(text,()=>{if(read() is {} core){memory.Jump(target(core)&0xffff);Render();}});
        var width=new ComboBox{ItemsSource=(string[])[L.T("16 バイト/行","16 bytes/row"),L.T("8 バイト/行","8 bytes/row")],SelectedIndex=0,Margin=new Thickness(8,0,0,4)};
        width.SelectionChanged+=(_,_)=>{memory.Columns=width.SelectedIndex==0?16:8;Render();};
        var bar=new WrapPanel();var label=Ui.Label(L.T("アドレス","Address"));label.Margin=new Thickness(0,0,8,4);addressBox.Margin=new Thickness(0,0,8,4);live.Margin=new Thickness(8,0,8,4);
        bar.Children.AddRange([label,addressBox,Jump("PC",c=>(int)c.Register(RegPC)),Jump("SP",c=>(int)c.Register(RegSP)),Jump("HL",c=>(int)c.Register(RegHL)),
            Jump("IX",c=>(int)c.Register(RegIX)),Jump("IY",c=>(int)c.Register(RegIY)),Jump("ROM",_=>0x8000),Small(L.T("更新","Refresh"),Render),live,
            Small(L.T("BIN書込み","Load BIN"),()=>_=Transfer(false)),Small(L.T("BIN書出し","Save BIN"),()=>_=Transfer(true)),width]);
        // The map of the RAM across the top (RamLayout): the machine-code area, the files, TEXT, BASIC, the free space, the variables, the work area.
        // 上に RAM のメモリマップ（RamLayout）：機械語の領域、ファイル、TEXT、BASIC、空き、変数、ワーク。
        var maps=Ui.CardOf(L.T("メモリマップ（押すとその区画へ）","Memory map (click to go there)"),map);maps.Margin=new Thickness(0,4,0,8);
        map.RegionClicked+=r=>{memory.Jump(r.Start);Render();};
        var caption=Ui.Heading(L.T("スタック（SP から）","Stack (from SP)"));
        var left=Ui.CardOf("Z80",new ScrollViewer{Content=new Border{Padding=new Thickness(0,0,16,0),Child=Ui.Stack(registers,caption,cpu)}});left.Margin=new Thickness(0,4,0,0);
        var hex=new DockPanel();DockPanel.SetDock(scroll,Dock.Right);hex.Children.AddRange([scroll,memory]);
        var body=new DockPanel();
        foreach(var (c,d) in new (Control,Dock)[]{(bar,Dock.Top),(maps,Dock.Top)}){DockPanel.SetDock(c,d);body.Children.Add(c);}
        var memoryCard=Ui.CardOf(L.T("メモリ","Memory"),hex);memoryCard.Margin=new Thickness(0,4,0,0);
        // The line between the Z80 and the memory can be dragged, as the Windows program's could.
        // Z80 とメモリの境目はドラッグで動かせる（WinForms 版と同じ）。
        var panes=new Grid{ColumnDefinitions=new ColumnDefinitions("430,8,*")};
        panes.ColumnDefinitions[0].MinWidth=240;panes.ColumnDefinitions[2].MinWidth=240;
        var splitter=new GridSplitter{ResizeDirection=GridResizeDirection.Columns,Background=Brushes.Transparent};
        Grid.SetColumn(left,0);Grid.SetColumn(splitter,1);Grid.SetColumn(memoryCard,2);
        panes.Children.AddRange([left,splitter,memoryCard]);
        body.Children.Add(panes);
        Fill(body,Ui.Footer(Ui.Stack(note,region),Ui.Button(L.T("閉じる","Close"),Close)));
        // The address is hex digits, not text: no input method (a Japanese IME would hold the keys back).
        // 番地は16進の数字なので、入力方式（日本語の IME）を使わない。
        InputMethod.SetIsInputMethodEnabled(addressBox,false);
        addressBox.KeyDown+=(_,e)=>{if(e.Key!=Key.Enter)return;e.Handled=true;if(TryParse(addressBox.Text??"",out int v))memory.Jump(v&0xffff);Render();};
        memory.Moved+=()=>{int at=memory.Caret>=0?memory.Caret:memory.Address;addressBox.Text=at.ToString("X4");ShowRegion();map.Marker=at;};
        memory.Note+=text=>note.Text=text;
        note.Text=L.T("メモリ欄をクリックして16進を入力すると、その場で書き換えます（RAM 0000-7FFF のみ）。青はROM、「:」の右は8バイトのチェックサムです。","Click a byte and type hex digits to edit it in place (RAM 0000-7FFF only). Blue is ROM; after each \":\" is the checksum of eight bytes.");
        timer.Tick+=(_,_)=>{if(live.IsChecked==true)Render();};
        Opened+=(_,_)=>{memory.Jump(0x0100);Render();timer.Start();};
        Closed+=(_,_)=>timer.Stop();
    }
    /// <summary>16進のアドレスを読む（&amp;H・0x・$・&amp; の付いた形も受け付ける）。</summary>
    internal static bool TryParse(string text,out int value) {
        text=text.Trim();
        if(text.StartsWith("&H",StringComparison.OrdinalIgnoreCase) || text.StartsWith("0x",StringComparison.OrdinalIgnoreCase))text=text[2..];
        else if(text.StartsWith('$') || text.StartsWith('&'))text=text[1..];
        return int.TryParse(text,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value);
    }
    /// <summary>BIN の書込み・書出しのウィンドウを開き、終わったらその位置を表示する。</summary>
    /// <param name="saving">書出しなら true</param>
    async Task Transfer(bool saving) {
        var dialog=new BinWindow(read,saving,memory.Caret>=0?memory.Caret:memory.Address);
        await dialog.ShowDialog(this);
        if(dialog.Done is not int at)return;
        note.Text=dialog.Said;
        memory.Jump(at);Render();
    }
    /// <summary>表示している範囲とカーソルの位置が、どの領域かを表示する。</summary>
    void ShowRegion() {
        var core=read();if(core is null){region.Text="";return;}
        int at=memory.Address;
        // In RAM, the region of the map too (the machine-code area, TEXT, the BASIC program...).
        // RAM なら、メモリマップの区画の名前も出す。
        var layout=map.Regions;
        string Name(int a)=>a<0x8000 && layout.FirstOrDefault(r=>a>=r.Start && a<r.End) is {} r?$"{MemoryMap.Name(core,a)}: {r.Name}":MemoryMap.Name(core,a);
        region.Text=$"{at:X4}-{Math.Min(0xffff,at+memory.VisibleRows()*memory.Columns-1):X4}   {Name(at)}"+(memory.Caret>=0?L.T($"   カーソル {memory.Caret:X4} ({Name(memory.Caret)})",$"   Caret {memory.Caret:X4} ({Name(memory.Caret)})"):"");
    }
    /// <summary>レジスタ・スタック・メモリの表示を読み直す。</summary>
    internal void Render() {
        var core=read();
        if(core is null){cpu.Text=L.T("ROMが読み込まれていません。","No ROM is loaded.");memory.Reload();region.Text="";return;}
        int sp=(int)core.Register(RegSP)&0xffff;
        var text=new StringBuilder();
        var stack=core.Dump(sp,Math.Min(32,0x10000-sp));
        for(int i=0;i+1<stack.Length;i+=2)text.AppendLine($"{sp+i:X4}  {stack[i]|stack[i+1]<<8:X4}");
        // A selection being made (to copy) is not swept away.
        if(cpu.SelectionStart==cpu.SelectionEnd)cpu.Text=text.ToString().TrimEnd();
        registers.Show(core);
        map.BarTitle=L.T("RAM 32KB（0000〜7FFF）","RAM 32KB (0000-7FFF)");map.SetRegions(RamLayout.Read(core));
        memory.Reload();ShowRegion();
    }
}
