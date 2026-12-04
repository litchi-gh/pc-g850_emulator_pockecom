// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/desktop/BinaryTransferDialog.cs (2026-12-02): BIN or Intel HEX in
// place of the PC-E500's SAVE M header.
namespace PokeCom;

/// <summary>デバッグの BIN 書込み・書出しのウィンドウ（BIN か Intel HEX）。</summary>
internal sealed class BinaryTransferDialog : ThemedForm
{
    readonly bool saving;
    readonly Func<Core?> read;
    readonly TextBox file=new(){Width=300};
    readonly TextBox address=new(){Width=90,Font=Fonts.Mono};
    readonly TextBox length=new(){Width=90,Font=Fonts.Mono};
    readonly CheckBox atFile=new(){AutoSize=true};
    readonly NoteLabel info=new("",500);
    byte[]? loaded;
    /// <summary>成功したときの先頭アドレス（呼び出し元がその位置を表示する）。</summary>
    internal int? Done {get;private set;}
    /// <summary>成功したときの説明。</summary>
    internal string Said {get;private set;}="";
    /// <summary>ウィンドウを作る。</summary>
    /// <param name="read">今のコアを返す関数</param>
    /// <param name="saving">書出しなら true、書込みなら false</param>
    /// <param name="suggestedAddress">アドレス欄の初期値</param>
    internal BinaryTransferDialog(Func<Core?> read,bool saving,int suggestedAddress)
    {
        this.read=read;this.saving=saving;
        Text=saving?L.T("BIN書出し (メモリ → ファイル)","Save BIN (memory → file)"):L.T("BIN書込み (ファイル → メモリ)","Load BIN (file → memory)");
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;ShowInTaskbar=false;
        StartPosition=FormStartPosition.CenterParent;Font=Fonts.Ui;ClientSize=new Size(572,10);
        var body=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16,16,16,8)};
        var card=new CardPanel{Margin=new Padding(0)};var stack=card.Stack(516);body.Controls.Add(card);
        var browse=new FluentButton{Text=L.T("参照","Browse"),AutoSize=true};
        browse.Click+=(_,_)=>Browse();
        stack.Controls.Add(Row(L.T("ファイル","File"),file,browse));
        // The bytes held belong to the path they came from: a path typed or pasted afterwards is read afresh.
        file.TextChanged+=(_,_)=>loaded=null;
        address.Text=suggestedAddress.ToString("X4");
        stack.Controls.Add(Row(L.T("アドレス (16進)","Address (hex)"),address));
        if(saving) {
            length.Text="100";stack.Controls.Add(Row(L.T("長さ (16進)","Length (hex)"),length));
            atFile.Text=L.T("Intel HEX で書き出す（名前が .ihx か .hex なら Intel HEX）","Save as Intel HEX (a name ending in .ihx or .hex is Intel HEX)");
            file.TextChanged+=(_,_)=>{if(BinaryTransfer.IsHex(file.Text))atFile.Checked=true;};
        } else {
            atFile.Text=L.T("Intel HEX をファイルに書かれた番地へ書き込む","Load the Intel HEX at the addresses in it");atFile.Enabled=false;
            atFile.CheckedChanged+=(_,_)=>address.Enabled=!atFile.Checked;
        }
        atFile.Margin=new Padding(0,6,0,2);stack.Controls.Add(atFile);stack.Controls.Add(info);
        var footer=new FooterBar();
        var cancel=footer.Add(L.T("キャンセル","Cancel"),null,DialogResult.Cancel);
        var ok=footer.Add(saving?L.T("書出し","Save"):L.T("書込み","Load"));
        Controls.Add(body);Controls.Add(footer);AcceptButton=ok;CancelButton=cancel;
        Load+=(_,_)=>FitHeight(body,footer);
        ok.Click+=(_,_)=>{try{Run();}catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}};
        info.Text=saving?L.T("指定した範囲のメモリ（ROM も読めます）を、BIN（そのままのバイト）か Intel HEX でファイルに書き出します。","Writes the memory range (the ROM too) to a file, as BIN (the bytes as they are) or Intel HEX.")
            :L.T("ファイルの内容を RAM（0000〜7FFF）に書き込みます。機械語の領域は確保しません（「プログラム読込」は確保します）。","Writes the file to RAM (0000-7FFF). The machine-code area is not reserved (Load program reserves it).");
    }
    /// <summary>見出しと入力欄を横に並べた1行。</summary>
    static FlowLayoutPanel Row(string label,params Control[] controls) {
        var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,2,0,2)};
        row.Controls.Add(new Label{Text=label,AutoSize=false,Width=110,TextAlign=ContentAlignment.MiddleLeft,Height=28});
        foreach(var c in controls)row.Controls.Add(c);
        return row;
    }
    /// <summary>ファイルを選ぶ。</summary>
    void Browse() {
        if(saving) {
            using var d=new SaveFileDialog{Filter=L.T("BIN (*.bin)|*.bin|Intel HEX (*.ihx)|*.ihx|すべてのファイル|*.*","BIN (*.bin)|*.bin|Intel HEX (*.ihx)|*.ihx|All files|*.*"),FileName=$"{(DebugDialog.TryParseAddress(address.Text,out int a)?a:0):X4}.bin"};
            if(d.ShowDialog(this)==DialogResult.OK){file.Text=d.FileName;atFile.Checked=BinaryTransfer.IsHex(d.FileName);}
        } else {
            using var d=new OpenFileDialog{Filter=L.T("BIN・Intel HEX (*.bin;*.hex;*.ihx)|*.bin;*.hex;*.ihx|すべてのファイル|*.*","BIN and Intel HEX (*.bin;*.hex;*.ihx)|*.bin;*.hex;*.ihx|All files|*.*")};
            if(d.ShowDialog(this)==DialogResult.OK) {
                file.Text=d.FileName;
                // A file that cannot be read says so here, not as an unhandled exception.
                try {Inspect();} catch(Exception ex) {loaded=null;info.Text=L.T("読み込めません: ","Could not read the file: ")+ex.Message;}
            }
        }
    }
    // Describes the chosen file and offers the addresses of an Intel HEX.
    /// <summary>選んだファイルの大きさと、Intel HEX なら番地を調べて表示する。</summary>
    internal void Inspect() {
        loaded=null;
        if(!File.Exists(file.Text)){info.Text=L.T("ファイルが見つかりません。","File not found.");return;}
        long size=new FileInfo(file.Text).Length;
        if(size>0x40000){info.Text=L.T("256KB を超えるファイルは書き込めません。","Files larger than 256KB cannot be loaded.");return;}
        loaded=File.ReadAllBytes(file.Text);
        if(BinaryTransfer.IsHex(file.Text)) {
            var blocks=IntelHex.Read(System.Text.Encoding.ASCII.GetString(loaded));
            if(blocks.Count==0){info.Text=L.T("Intel HEX に書き込むデータがありません。","The Intel HEX has no data.");return;}
            int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1),n=blocks.Sum(b=>b.Data.Length);
            atFile.Enabled=true;atFile.Checked=true;address.Text=at.ToString("X4");
            info.Text=L.T($"Intel HEX: {at:X4}〜{last:X4}、{n} バイト。",$"Intel HEX: {at:X4}-{last:X4}, {n} bytes.");
        } else {
            atFile.Enabled=false;atFile.Checked=false;
            info.Text=L.T($"{loaded.Length} バイト ({loaded.Length:X}h)。BIN には番地がないので、アドレス欄の位置から書き込みます。",$"{loaded.Length} bytes ({loaded.Length:X}h). A BIN carries no address: it goes at the address above.");
        }
    }
    /// <summary>書込み・書出しを実行し、成功したらウィンドウを閉じる。</summary>
    void Run() {
        var core=read()??throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(!DebugDialog.TryParseAddress(address.Text,out int at))throw new FormatException(L.T("アドレスは16進で入力してください。","Enter the address in hex."));
        if(saving) {
            if(!DebugDialog.TryParseAddress(length.Text,out int count))throw new FormatException(L.T("長さは16進で入力してください。","Enter the length in hex."));
            if(string.IsNullOrWhiteSpace(file.Text))throw new InvalidOperationException(L.T("書き出すファイルを指定してください。","Choose the file to save to."));
            AtomicFile.Write(file.Text,BinaryTransfer.Save(core,at,count,atFile.Checked));
            Done=at;Said=L.T($"{at:X4}〜{at+count-1:X4} を {Path.GetFileName(file.Text)} に書き出しました。",$"Saved {at:X4}-{at+count-1:X4} to {Path.GetFileName(file.Text)}.");
        } else {
            if(loaded is null) {
                // A path typed in is looked at only now. When it turns out to be an Intel HEX, the address
                // and the check box change: shown, not written - the user had not seen where it would go.
                // 手で入力したファイルは、ここで初めて調べる。Intel HEX で番地が変わったら、書かずに表示だけする。
                bool was=atFile.Checked;string wasAt=address.Text;
                Inspect();
                if(loaded is null)throw new FileNotFoundException(L.T("読み込むファイルを指定してください。","Choose the file to load."));
                if(atFile.Checked!=was || address.Text!=wasAt)return;
            }
            var (start,n)=BinaryTransfer.Load(core,loaded,BinaryTransfer.IsHex(file.Text),at,atFile.Checked);
            Done=start;Said=L.T($"{start:X4} から {n} バイト書き込みました。",$"Wrote {n} bytes from {start:X4}.");
        }
        DialogResult=DialogResult.OK;Close();
    }
    internal void TestSet(string path,string at,bool useFile,string? count=null) {
        file.Text=path;if(!saving)Inspect();
        address.Text=at;atFile.Checked=useFile && (saving || atFile.Enabled);if(count is not null)length.Text=count;
    }
    internal void TestRun()=>Run();
}
