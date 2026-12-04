// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
namespace PokeCom;

/// <summary>テキストボックスの中身を、スクロール位置を保ち、ちらつかせずに入れ替える。</summary>
internal static class LiveText
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    const int EM_GETFIRSTVISIBLELINE=0xce,EM_LINESCROLL=0xb6,WM_SETREDRAW=0x0b;
    // Assigning Text scrolls a TextBox back to the top and repaints the whole
    // control, which a periodic refresh would turn into a flicker.
    /// <summary>中身を入れ替える（同じなら何もしない）。</summary>
    /// <param name="box">テキストボックス</param>
    /// <param name="value">新しい中身</param>
    // A selection being made (to copy registers) is not swept away by the refresh,
    // and with follow a view at the end follows what is added there (the CE-140F
    // trace, which also loses lines from its start, so the top line counts for
    // nothing there). An empty box is not at the end: the first text shows its top.
    // 選んでいる範囲（レジスタをコピーするため）があれば入れ替えない。follow なら、最後の行を見ているとき増えた分に追従する（空の欄は先頭から）。
    internal static void Update(TextBox box,string value,bool follow=false) {
        if(box.Text==value || box.SelectionLength>0)return;
        var top=SendMessage(box.Handle,EM_GETFIRSTVISIBLELINE,IntPtr.Zero,IntPtr.Zero);
        int visible=Math.Max(1,box.ClientSize.Height/Math.Max(1,box.Font.Height));
        bool atEnd=follow && box.TextLength>0 && (int)top+visible>=box.GetLineFromCharIndex(box.TextLength-1);
        SendMessage(box.Handle,WM_SETREDRAW,IntPtr.Zero,IntPtr.Zero);
        box.Text=value;
        if(atEnd)top=Math.Max(0,box.GetLineFromCharIndex(Math.Max(0,box.TextLength-1))-visible+1);
        SendMessage(box.Handle,EM_LINESCROLL,IntPtr.Zero,top);
        SendMessage(box.Handle,WM_SETREDRAW,1,IntPtr.Zero);
        box.Invalidate();
    }
}

/// <summary>
/// デバッグウィンドウ：Z80 のレジスタ・フラグ・スタックの表示と、RAM のメモリマップ、64KB のメモリの HEX 表示・書き換え、BIN・Intel HEX の読込・保存。
/// </summary>
internal sealed class DebugDialog : ThemedForm
{
    // Machine::reg ids (g850.cpp).
    const int RegSP=7,RegPC=8,RegIX=5,RegIY=6,RegHL=4;
    readonly Func<Core?> read;
    readonly TextBox cpu=new(){Multiline=true,ReadOnly=true,WordWrap=false,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=Fonts.Mono,BorderStyle=BorderStyle.None};
    readonly RegisterView registers=new(){Dock=DockStyle.Top};
    /// <summary>メモリの HEX 表示。</summary>
    internal readonly HexView Memory;
    readonly TextBox addressBox=new(){Width=72,Font=Fonts.Mono,Text="0100",ImeMode=ImeMode.Disable};
    readonly CheckBox live=new(){Text=L.T("自動更新","Auto refresh"),Checked=true,AutoSize=true,Margin=new Padding(4,9,0,0)};
    readonly Label region=new(){Dock=DockStyle.Bottom,Height=24,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,0,0),Font=Fonts.Small};
    readonly Label note=new(){Dock=DockStyle.Bottom,Height=24,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,0,0),Font=Fonts.Small,ForeColor=Color.FromArgb(0,80,160)};
    /// <summary>RAM のメモリマップ（押した区画へ飛ぶ）。</summary>
    readonly MemoryMapView map=new(){Dock=DockStyle.Top,Legend=true};
    readonly CardPanel mapCard=new(){Title=L.T("メモリマップ（押すとその区画へ）","Memory map (click to go there)"),Dock=DockStyle.Fill};
    readonly System.Windows.Forms.Timer timer=new(){Interval=250};
    /// <summary>ウィンドウを作る。</summary>
    /// <param name="read">今のコアを返す関数（ROM の切り替えに追従するため）</param>
    internal DebugDialog(Func<Core?> read)
    {
        this.read=read;
        Memory=new HexView(read){Dock=DockStyle.Fill};
        Text=L.T("デバッグ / Z80レジスタ・メモリ","Debug / Z80 registers and memory");
        StartPosition=FormStartPosition.CenterScreen;Font=Fonts.Ui;
        var probe=TextRenderer.MeasureText(new string('0',40),cpu.Font);
        int charWidth=Math.Max(6,probe.Width/40),scrollbar=SystemInformation.VerticalScrollBarWidth;
        int lineHeight=Math.Max(12,probe.Height);
        int leftWidth=charWidth*40+scrollbar+10;
        ClientSize=new Size(leftWidth+Memory.PreferredWidth+64,Math.Max(760,lineHeight*40));
        MinimumSize=new Size(charWidth*60,lineHeight*28);
        var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12,10,12,4)};
        main.RowStyles.Add(new RowStyle(SizeType.AutoSize));main.RowStyles.Add(new RowStyle(SizeType.AutoSize));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Controls.Add(main);Controls.Add(note);Controls.Add(region);
        // The map of the RAM across the top (RamLayout): the machine-code area, the files, TEXT, BASIC, the free space, the variables, the work area.
        // 上に RAM のメモリマップ（RamLayout）：機械語の領域、ファイル、TEXT、BASIC、空き、変数、ワーク。
        var mapHolder=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,8,0,0),Height=10};
        mapHolder.Controls.Add(mapCard);mapCard.Controls.Add(map);
        main.Controls.Add(mapHolder,0,1);
        map.RegionClicked+=r=>{Memory.Jump(r.Start);Render();};
        void SizeMap(){map.Height=map.PreferredHeight;mapHolder.Height=mapCard.Padding.Vertical+map.Height;}
        mapCard.Resize+=(_,_)=>SizeMap();mapSized=SizeMap;
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0)};main.Controls.Add(bar,0,0);
        bar.Controls.Add(new Label{Text=L.T("アドレス","Address"),AutoSize=true,Margin=new Padding(0,9,4,0)});
        bar.Controls.Add(addressBox);
        void Jump(string text,Func<Core,int> target) {
            var b=new FluentButton{Text=text,AutoSize=true,Margin=new Padding(3,0,0,0)};
            b.Click+=(_,_)=>{if(read() is {} core){Memory.Jump(target(core));Render();}};
            bar.Controls.Add(b);
        }
        Jump("PC",c=>(int)c.Register(RegPC));Jump("SP",c=>(int)c.Register(RegSP));Jump("HL",c=>(int)c.Register(RegHL));
        Jump("IX",c=>(int)c.Register(RegIX));Jump("IY",c=>(int)c.Register(RegIY));Jump("ROM",_=>0x8000);
        var refresh=new FluentButton{Text=L.T("更新","Refresh"),AutoSize=true,Margin=new Padding(12,0,0,0)};
        refresh.Click+=(_,_)=>Render();bar.Controls.Add(refresh);bar.Controls.Add(live);
        var load=new FluentButton{Text=L.T("BIN書込み","Load BIN"),AutoSize=true,Margin=new Padding(12,0,0,0)};
        var save=new FluentButton{Text=L.T("BIN書出し","Save BIN"),AutoSize=true,Margin=new Padding(3,0,0,0)};
        load.Click+=(_,_)=>Transfer(false);save.Click+=(_,_)=>Transfer(true);
        bar.Controls.Add(load);bar.Controls.Add(save);
        var width=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=140,Margin=new Padding(12,4,0,0)};
        width.Items.AddRange([L.T("16 バイト/行","16 bytes/row"),L.T("8 バイト/行","8 bytes/row")]);width.SelectedIndex=0;
        width.Width=width.Items.Cast<string>().Max(t=>TextRenderer.MeasureText(t,width.Font).Width)+SystemInformation.VerticalScrollBarWidth+12;
        width.SelectedIndexChanged+=(_,_)=>{Memory.Columns=width.SelectedIndex==0?16:8;Render();};
        bar.Controls.Add(width);rowWidth=width;
        Load+=(_,_)=>{int need=bar.PreferredSize.Width+main.Padding.Horizontal+(Width-ClientSize.Width);if(Width<need)Width=need;};
        var panes=new SplitContainer{Dock=DockStyle.Fill,Margin=new Padding(0,8,0,0),FixedPanel=FixedPanel.Panel1,Panel1MinSize=140,Panel2MinSize=140,SplitterWidth=8};
        main.Controls.Add(panes,0,2);
        var cpuCard=new CardPanel{Title="Z80",Dock=DockStyle.Fill};
        var stackCaption=new Label{Text=L.T("スタック（SP から）","Stack (from SP)"),Dock=DockStyle.Top,Height=LogicalToDeviceUnits(26),Font=Fonts.UiBold,TextAlign=ContentAlignment.BottomLeft};
        cpuCard.Controls.Add(cpu);cpuCard.Controls.Add(stackCaption);cpuCard.Controls.Add(registers);
        var memoryCard=new CardPanel{Title=L.T("メモリ","Memory"),Dock=DockStyle.Fill};
        memoryCard.Controls.Add(Memory);
        panes.Panel1.Controls.Add(cpuCard);panes.Panel2.Controls.Add(memoryCard);
        Load+=(_,_)=>panes.SplitterDistance=Math.Min(leftWidth,Math.Max(panes.Panel1MinSize,panes.Width-panes.Panel2MinSize-panes.SplitterWidth));
        addressBox.KeyDown+=(_,e)=>{
            if(e.KeyCode!=Keys.Enter)return;
            e.Handled=e.SuppressKeyPress=true;
            if(TryParseAddress(addressBox.Text,out int value))Memory.Jump(value&0xffff);
            Render();
        };
        Memory.Moved+=()=>{addressBox.Text=(Memory.Caret>=0?Memory.Caret:Memory.Address).ToString("X4");UpdateRegion();map.Marker=Memory.Caret>=0?Memory.Caret:Memory.Address;};
        Memory.Note+=text=>note.Text=text;
        timer.Tick+=(_,_)=>{if(live.Checked)Render();};
        Shown+=(_,_)=>{Memory.Jump(0x0100);Render();timer.Start();};
        FormClosed+=(_,_)=>timer.Stop();
        note.Text=L.T("メモリ欄をクリックして16進を入力すると、その場で書き換えます（RAM 0000-7FFF のみ）。青はROM、「:」の右は8バイトのチェックサムです。","Click a byte and type hex digits to edit it in place (RAM 0000-7FFF only). Blue is ROM; after each \":\" is the checksum of eight bytes.");
    }
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    /// <summary>16進のアドレスを読む（&amp;H・0x・$・&amp; の付いた形も受け付ける）。</summary>
    internal static bool TryParseAddress(string text,out int value) {
        text=text.Trim();
        if(text.StartsWith("&H",StringComparison.OrdinalIgnoreCase)||text.StartsWith("0x",StringComparison.OrdinalIgnoreCase))text=text[2..];
        else if(text.StartsWith('$')||text.StartsWith('&'))text=text[1..];
        return int.TryParse(text,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value);
    }
    /// <summary>メモリマップの高さを合わせ直す。</summary>
    Action? mapSized;
    ComboBox? rowWidth;
    /// <summary>テスト用：1行のバイト数を選ぶ（0 で 16、1 で 8）。</summary>
    internal void TestRowWidth(int index)=>rowWidth!.SelectedIndex=index;
    /// <summary>BIN の書込み・書出しのウィンドウを開き、終わったらその位置を表示する。</summary>
    /// <param name="saving">書出しなら true</param>
    void Transfer(bool saving) {
        using var dialog=new BinaryTransferDialog(read,saving,Memory.Caret>=0?Memory.Caret:Memory.Address);
        if(dialog.ShowDialog(this)!=DialogResult.OK||dialog.Done is not {} at)return;
        note.Text=dialog.Said;
        Memory.Jump(at);Render();
    }
    /// <summary>表示している範囲とカーソルの位置が、どの領域かを表示する。</summary>
    void UpdateRegion() {
        var core=read();
        if(core is null){region.Text="";return;}
        int rows=Memory.VisibleRows(),address=Memory.Address;
        // In RAM, the region of the map too (the machine-code area, TEXT, the BASIC program...).
        // RAM なら、メモリマップの区画の名前も出す。
        var layout=map.Regions;
        string Name(int a)=>a<0x8000 && layout.FirstOrDefault(r=>a>=r.Start && a<r.End) is {} r?$"{MemoryMap.Name(core,a)}: {r.Name}":MemoryMap.Name(core,a);
        string caret=Memory.Caret>=0?L.T($"   カーソル {Memory.Caret:X4} ({Name(Memory.Caret)})",$"   Caret {Memory.Caret:X4} ({Name(Memory.Caret)})"):"";
        region.Text=$"{address:X4}-{Math.Min(0xffff,address+rows*Memory.Columns-1):X4}   {Name(address)}{caret}";
    }
    /// <summary>レジスタ・スタック・メモリの表示を読み直す。</summary>
    internal void Render() {
        var core=read();
        if(core is null){LiveText.Update(cpu,L.T("ROMが読み込まれていません。","No ROM is loaded."));Memory.Reload();region.Text="";return;}
        int sp=(int)core.Register(RegSP)&0xffff;
        var text=new StringBuilder();
        var stack=core.Dump(sp,Math.Min(32,0x10000-sp));
        for(int i=0;i+1<stack.Length;i+=2)text.AppendLine($"{sp+i:X4}  {stack[i]|stack[i+1]<<8:X4}");
        LiveText.Update(cpu,text.ToString());
        registers.Show(core);
        map.Title=L.T("RAM 32KB（0000〜7FFF）","RAM 32KB (0000-7FFF)");map.SetRegions(RamLayout.Read(core));mapSized?.Invoke();
        Memory.Reload();UpdateRegion();
    }
    internal void TestType(Keys key)=>Memory.TestKey(key);
}

// The registers as tiles: the state as a coloured badge with the cycle count,
// each register its name over its value, and the flags as lamps that light when set.
/// <summary>Z80 のレジスタの表示。</summary>
internal sealed class RegisterView : Control
{
    (string Name,string Value)[] cells=[];
    string state="";Color stateColor;string cycles="";int flags;
    internal RegisterView() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        SetStyle(ControlStyles.Selectable,false);Height=LogicalToDeviceUnits(268);
    }
    /// <summary>今のレジスタを描く。</summary>
    internal void Show(Core core) {
        uint R(int id)=>core.Register(id);
        flags=(int)R(1);
        cells=[("AF",$"{R(0)<<8|R(1):X4}"),("BC",$"{R(2):X4}"),("DE",$"{R(3):X4}"),("HL",$"{R(4):X4}"),
            ("IX",$"{R(5):X4}"),("IY",$"{R(6):X4}"),("SP",$"{R(7):X4}"),("PC",$"{R(8):X4}"),
            ("AF′",$"{R(9):X4}"),("BC′",$"{R(10):X4}"),("DE′",$"{R(11):X4}"),("HL′",$"{R(12):X4}"),
            ("I",$"{R(13):X2}"),("R",$"{R(14):X2}"),("IM / IFF",$"{R(16)} / {R(15)}"),(L.T("ROM 頁","ROM bank"),$"{R(18):X2}")];
        (state,stateColor)=core.Off?(L.T("電源OFF","Power OFF"),Color.FromArgb(128,128,128))
            :R(17)!=0?("HALT",Color.FromArgb(202,128,0)):(L.T("実行中","Running"),Color.FromArgb(16,140,60));
        cycles=L.T($"サイクル {core.Cycles:N0}",$"Cycles {core.Cycles:N0}");
        Invalidate();
    }
    int S(int v)=>LogicalToDeviceUnits(v);
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.Clear(Parent?.BackColor??Theme.Card);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if(cells.Length==0)return;
        var badgeText=TextRenderer.MeasureText(state,Fonts.Small,Size.Empty,TextFormatFlags.NoPadding);
        var badge=new Rectangle(0,0,badgeText.Width+S(20),S(22));
        using(var path=Theme.Rounded(badge,S(11)))using(var brush=new SolidBrush(stateColor))g.FillPath(brush,path);
        TextRenderer.DrawText(g,state,Fonts.Small,badge,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g,cycles,Fonts.Small,new Rectangle(badge.Right+S(10),0,Width,badge.Height),Theme.SubText,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        int columns=4,gap=S(6),top=badge.Bottom+S(10);
        int w=(Width-gap*(columns-1))/columns,h=S(44);
        Color tile=Theme.Dark?Color.FromArgb(50,50,50):Color.FromArgb(243,245,248);
        for(int n=0;n<cells.Length;n++) {
            var r=new Rectangle(n%columns*(w+gap),top+n/columns*(h+gap),w,h);
            using(var path=Theme.Rounded(r,S(5)))using(var brush=new SolidBrush(tile))g.FillPath(brush,path);
            TextRenderer.DrawText(g,cells[n].Name,Fonts.Small,new Point(r.X+S(8),r.Y+S(4)),Theme.SubText,TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g,cells[n].Value,Fonts.Mono,new Point(r.X+S(8),r.Y+S(20)),Theme.Text,TextFormatFlags.NoPadding);
        }
        int fy=top+4*(h+gap)+S(2),fx=0;
        foreach(var (name,bit) in new[]{("S",7),("Z",6),("H",4),("P/V",2),("N",1),("C",0)}) {
            bool on=(flags>>bit&1)!=0;
            var lamp=new Rectangle(fx,fy+S(3),S(12),S(12));
            using(var brush=new SolidBrush(on?Theme.Accent:Theme.Dark?Color.FromArgb(70,70,70):Color.FromArgb(215,215,215)))g.FillEllipse(brush,lamp);
            TextRenderer.DrawText(g,name,Fonts.Small,new Point(lamp.Right+S(4),fy+S(1)),on?Theme.Text:Theme.SubText,TextFormatFlags.NoPadding);
            fx+=S(52);
        }
    }
}

