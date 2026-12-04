// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

// The PC end of the 11-pin SIO (src/native/sio.h): plug it in, give the machine a file or text to
// take (TEXT's Sio Load, the monitor's R, INPUT # after OPEN "COM:"), and see or save what it sent
// (TEXT's Sio Save, the monitor's W, PRINT #). The speed and form are the machine's own (TEXT's Sio
// Format): this end follows them.
// 11 ピンの SIO の PC の側：つなぎ、本体に受け取らせるファイルや文字を渡し（TEXT の Sio Load、モニタの R、OPEN "COM:" のあとの INPUT #）、
// 本体が送ったもの（TEXT の Sio Save、モニタの W、PRINT #）を見る・保存する。速さと形は本体の設定（TEXT の Sio Format）に合わせる。
/// <summary>「11ピン通信」のウィンドウ。</summary>
internal sealed class SioDialog : ThemedForm
{
    readonly Func<Core?> read;
    readonly Func<bool> getConnected;
    readonly Action<bool> setConnected;
    readonly Func<List<byte>> received;
    readonly CheckBox connect=new(){AutoSize=true,Text=L.T("PC をつなぐ（CTS を上げ、本体の送るものを受け、渡したものを送る）","Plug in the PC (CTS up; takes what the machine sends and sends what it is given)")};
    readonly Label settings=new(){AutoSize=true,Font=Fonts.Small,ForeColor=Theme.SubText,Margin=new Padding(0,4,0,4)};
    readonly CheckBox asText=new(){AutoSize=true,Checked=true,Text=L.T("テキストとして送る（改行を本体の行の終わりにし、最後にファイルの終わりのコードを付ける）","Send as text (newlines as the machine's end of line, its end-of-file code last)")};
    readonly TextBox outgoing=new(){Multiline=true,ScrollBars=ScrollBars.Vertical,Font=Fonts.Mono,Height=90,Width=560,AcceptsReturn=true};
    readonly Label pending=new(){AutoSize=true,Margin=new Padding(8,8,0,0)};
    readonly TextBox incoming=new(){Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Font=Fonts.Mono,Height=150,Width=560,WordWrap=false};
    readonly Label count=new(){AutoSize=true,Margin=new Padding(8,8,0,0)};
    readonly TextBox binAddress=new(){Text="100",Width=70,CharacterCasing=CharacterCasing.Upper,Margin=new Padding(6,3,0,0)};
    // What to do on the machine for the machine code being sent, and whether it has all gone.
    // 送っている機械語について本体ですること、送り終わったか。
    readonly Label guide=new(){AutoSize=true,MaximumSize=new Size(584,0),Margin=new Padding(0,6,0,0)};
    SioMachineCode? sending;
    readonly System.Windows.Forms.Timer timer=new(){Interval=250};
    int shown=-1;
    readonly Func<SioComBridge?> com;
    readonly Func<string,int?,SioComBridge>? openCom;
    readonly Action? closeCom;
    readonly ComboBox ports=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=140};
    readonly FluentButton comButton=new(){Text=L.T("つなぐ","Open"),AutoSize=true,Margin=new Padding(6,0,0,0)};
    readonly CheckBox paced=new(){AutoSize=true,Checked=true,Text=L.T("1 行ごとに少し待つ（実機が受けるとき。実機は 1 行ごとに処理する）","Wait a little after each line (for a real machine taking it: it works on each line)")};
    readonly ComboBox speeds=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=190};
    static readonly int[] Speeds=[300,600,1200,2400,4800,9600];
    /// <summary>選んだ PC 側の速さ（本体の Format に合わせるなら null）。</summary>
    int? Speed()=>speeds.SelectedIndex>0?Speeds[speeds.SelectedIndex-1]:null;
    readonly Label comState=new(){AutoSize=true,MaximumSize=new Size(584,0),Margin=new Padding(0,4,0,0)};
    /// <summary>COM ポートの一覧を読み直す（選んでいたものは残す）。</summary>
    void FillPorts() {
        string? was=ports.SelectedItem as string??com()?.Name;
        ports.Items.Clear();
        string[] names;
        try{names=System.IO.Ports.SerialPort.GetPortNames().Distinct().OrderBy(n=>n.Length).ThenBy(n=>n,StringComparer.Ordinal).ToArray();}catch(Exception){names=[];}
        ports.Items.AddRange(names);
        if(was is not null && names.Contains(was))ports.SelectedItem=was;else if(names.Length>0)ports.SelectedIndex=0;
    }
    /// <param name="read">今のコア</param>
    /// <param name="getConnected">つないでいるか</param>
    /// <param name="setConnected">つなぐ・外す</param>
    /// <param name="received">本体が送ったバイト（メインウィンドウがためる）</param>
    /// <param name="com">PC の代わりにつないでいる COM ポート（なければ null）</param>
    /// <param name="openCom">COM ポートをつなぐ</param>
    /// <param name="closeCom">COM ポートを外す</param>
    internal SioDialog(Func<Core?> read,Func<bool> getConnected,Action<bool> setConnected,Func<List<byte>> received,
        Func<SioComBridge?>? com=null,Func<string,int?,SioComBridge>? openCom=null,Action? closeCom=null)
    {
        this.read=read;this.getConnected=getConnected;this.setConnected=setConnected;this.received=received;
        this.com=com??(()=>null);this.openCom=openCom;this.closeCom=closeCom;
        Text=L.T("11ピン通信（SIO）","11-pin SIO");FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;ShowInTaskbar=false;
        StartPosition=FormStartPosition.CenterParent;Font=Fonts.Ui;ClientSize=new Size(640,10);
        var body=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16,16,16,8)};
        var top=new CardPanel{Title=L.T("つなぎ方","Connection"),Margin=new Padding(0,0,0,10)};var a=top.Stack(584);
        a.Controls.Add(connect);a.Controls.Add(settings);
        a.Controls.Add(new NoteLabel(L.T("速さ・形は本体の TEXT → Sio → Format の設定に合わせます。COM1:（UART）は使えません。","The speed and form follow the machine's TEXT → Sio → Format. COM1: (the UART) is not there."),584));
        body.Controls.Add(top);
        // A COM port in place of the PC: a real machine on a USB serial cable, say (SioComBridge).
        // PC の代わりに COM ポートをつなぐ（USB シリアルのケーブルの先の実機など。SioComBridge）。
        if(openCom is not null) {
            var port=new CardPanel{Title=L.T("COM ポート（実機などとつなぐ）","COM port (to a real machine, say)"),Margin=new Padding(0,0,0,10)};var p=port.Stack(584);
            var portRow=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
            var refresh=new FluentButton{Text=L.T("更新","Refresh"),AutoSize=true,Margin=new Padding(6,0,0,0)};
            portRow.Controls.AddRange([ports,refresh,comButton]);
            // The PC's speed: the machine's Format at first, or one chosen to match the real machine's Format.
            // PC 側の速さ：初めは本体の Format、先の実機の Format に合わせて選んでもよい。
            var speedRow=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,4,0,0)};
            speedRow.Controls.Add(new Label{AutoSize=true,Margin=new Padding(0,6,6,0),Text=L.T("PC 側の速さ","The PC's speed")});
            speeds.Items.Add(L.T("本体の Format に合わせる","As the machine's Format"));
            foreach(int s in Speeds)speeds.Items.Add($"{s} bps");
            speeds.SelectedIndex=this.com() is {FollowsMachine:false} open?Array.IndexOf(Speeds,open.Baud)+1:0;
            speedRow.Controls.Add(speeds);
            p.Controls.Add(portRow);p.Controls.Add(speedRow);p.Controls.Add(paced);p.Controls.Add(comState);
            p.Controls.Add(new NoteLabel(L.T("本体が送るものを COM ポートから出し、COM ポートに来たものを本体に渡します。ポートの速さは「PC 側の速さ」（つないだままでも変えられます）、ビット数・パリティ・ストップビットはつないだときの本体の Format です。どれも先の実機の Format と同じにしてください。フロー制御は RTS/CTS です。",
                "What the machine sends goes out of the COM port, and what comes in goes to the machine. The port's speed is the PC's speed (it can change while open); its bits, parity and stop bits are the machine's Format when opened. Make them all the real machine's Format. The flow control is RTS/CTS."),584));
            body.Controls.Add(port);
            refresh.Click+=(_,_)=>FillPorts();
            comButton.Click+=(_,_)=>Try(()=>{
                if(this.com() is not null){this.closeCom?.Invoke();Refresh2();return;}
                if(ports.SelectedItem is not string name)throw new InvalidOperationException(L.T("COM ポートを選んでください。","Choose a COM port."));
                var c=this.openCom!(name,Speed());c.Paced=paced.Checked;Refresh2();
            });
            paced.CheckedChanged+=(_,_)=>{if(this.com() is {} c)c.Paced=paced.Checked;};
            speeds.SelectedIndexChanged+=(_,_)=>{if(this.com() is {} c && read() is {} core){c.SetSpeed(Speed(),core);Refresh2();}};
            FillPorts();
        }
        var send=new CardPanel{Title=L.T("PC → 本体（TEXT の Sio Load、モニタの R、INPUT #）","PC → machine (TEXT's Sio Load, monitor R, INPUT #)"),Margin=new Padding(0,0,0,10)};var b=send.Stack(584);
        var sendRow=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
        var file=new FluentButton{Text=L.T("ファイルを送る...","Send a file..."),AutoSize=true};
        var typed=new FluentButton{Text=L.T("下の文字を送る","Send the text below"),AutoSize=true,Margin=new Padding(6,0,0,0)};
        var drop=new FluentButton{Text=L.T("送るのをやめる","Stop sending"),AutoSize=true,Margin=new Padding(6,0,0,0)};
        sendRow.Controls.AddRange([file,typed,drop,pending]);
        // Machine code (.bin, .hex, .ihx) goes to the monitor's R as Intel HEX; a BIN is placed at the address here.
        // 機械語（.bin、.hex、.ihx）はモニタの R へ Intel HEX にして送る。BIN はここの番地に置く。
        var binRow=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,4)};
        binRow.Controls.Add(new Label{AutoSize=true,Margin=new Padding(0,6,0,0),Text=L.T("BIN を置く番地（16 進）","Address for a BIN (hex)")});
        binRow.Controls.Add(binAddress);
        b.Controls.Add(new NoteLabel(L.T("機械語（.bin・.hex・.ihx）は、モニタの R が受ける Intel HEX にして送ります（BIN は下の番地に置きます）。ほかのファイルと下の文字はテキストとして送ります。",
            "Machine code (.bin, .hex, .ihx) is sent as the Intel HEX the monitor's R takes (a BIN at the address below). Other files and the text below go as text."),584));
        b.Controls.Add(binRow);
        b.Controls.Add(asText);b.Controls.Add(outgoing);b.Controls.Add(sendRow);b.Controls.Add(guide);
        body.Controls.Add(send);
        var recv=new CardPanel{Title=L.T("本体 → PC（TEXT の Sio Save、モニタの W、PRINT #）","Machine → PC (TEXT's Sio Save, monitor W, PRINT #)"),Margin=new Padding(0)};var c=recv.Stack(584);
        var recvRow=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
        var save=new FluentButton{Text=L.T("保存...","Save..."),AutoSize=true};
        var clear=new FluentButton{Text=L.T("消す","Clear"),AutoSize=true,Margin=new Padding(6,0,0,0)};
        recvRow.Controls.AddRange([save,clear,count]);
        c.Controls.Add(incoming);c.Controls.Add(recvRow);
        body.Controls.Add(recv);
        var footer=new FooterBar();
        footer.Add(L.T("閉じる","Close"),(_,_)=>Close());
        Controls.Add(body);Controls.Add(footer);
        Load+=(_,_)=>{FitHeight(body,footer);Refresh2();timer.Start();};
        FormClosed+=(_,_)=>timer.Stop();
        timer.Tick+=(_,_)=>Refresh2();
        connect.CheckedChanged+=(_,_)=>Try(()=>{if(connect.Checked!=getConnected())setConnected(connect.Checked);Refresh2();});
        file.Click+=(_,_)=>Try(SendFile);
        typed.Click+=(_,_)=>{sending=null;guide.Text="";};
        typed.Click+=(_,_)=>Try(()=>Send(System.Text.Encoding.UTF8.GetBytes(outgoing.Text),asText.Checked));
        drop.Click+=(_,_)=>Try(()=>{read()?.SioClear();sending=null;guide.Text="";Refresh2();});
        save.Click+=(_,_)=>Try(SaveReceived);
        clear.Click+=(_,_)=>{received().Clear();shown=-1;Refresh2();};
        KeyPreview=true;KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape){e.Handled=true;Close();}};
    }
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    void Try(Action action){try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    /// <summary>つなぎ方、送っていない数、受け取ったものの表示を読み直す。</summary>
    void Refresh2() {
        var core=read();
        bool on=core is not null && getConnected();
        if(connect.Checked!=on)connect.Checked=on;
        connect.Enabled=core?.Family==PocketLayout.Family.G850;
        settings.Text=core is null?"":core.Family!=PocketLayout.Family.G850?L.T("この ROM（PC-G850 系でない）では使えません。","Not with this ROM (not the PC-G850 series).")
            :L.T("本体の設定: ","The machine's setting: ")+SioText.Settings(core)+(core.SioErrors>0?L.T($"　形の合わなかった文字 {core.SioErrors}",$"  frames that did not fit: {core.SioErrors}"):"");
        pending.Text=core is null?"":L.T($"送っていないもの {core.SioPending} バイト",$"{core.SioPending} bytes still to send");
        if(openCom is not null) {
            var c=com();
            comButton.Text=c is null?L.T("つなぐ","Open"):L.T("外す","Close");
            ports.Enabled=c is null && core?.Family==PocketLayout.Family.G850;comButton.Enabled=core?.Family==PocketLayout.Family.G850;
            comState.Text=c is null?L.T("COM ポートにはつないでいません。","No COM port is open.")
                :L.T($"{c.Name} につないでいます（{c.Settings}）。COM から受けた {c.BytesIn} バイト、COM へ出した {c.BytesOut} バイト（出していないもの {c.Waiting} バイト）。",
                    $"{c.Name} is open ({c.Settings}). {c.BytesIn} bytes in from it, {c.BytesOut} out to it ({c.Waiting} waiting).")+(c.Error is string e?"\n× "+e:"");
            comState.ForeColor=c?.Error is not null?Color.Firebrick:ForeColor;
        }
        if(sending is {} m && core is not null && core.SioPending==0) {
            sending=null;
            guide.Text=L.T($"送り終わりました（{m.Size} バイト）。本体に {m.InfoText} が出ます。実行は {m.RunCommand}（BASIC からは {m.CallCommand}）。",
                $"All sent ({m.Size} bytes). The machine shows {m.InfoText}. Run it with {m.RunCommand} ({m.CallCommand} from BASIC).");
        }
        var got=received();
        if(got.Count!=shown) {
            shown=got.Count;
            var (text,unknown)=SioText.FromMachine(got.ToArray());
            incoming.Text=text.Replace("\n","\r\n");incoming.SelectionStart=incoming.TextLength;incoming.ScrollToCaret();
            count.Text=L.T($"{got.Count} バイト",$"{got.Count} bytes")+(unknown>0?L.T($"（表せない {unknown} バイトは「?」）",$" ({unknown} shown as ?)"):"");
        }
    }
    /// <summary>本体へ送るバイトを渡す（つないでいなければ、つなぐ）。</summary>
    internal void Send(byte[] data,bool text) {
        var core=read()??throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(!getConnected())setConnected(true);
        if(text) {
            string body=new System.Text.UTF8Encoding(false).GetString(data).TrimStart('﻿').TrimEnd('\x1a').TrimEnd('\r','\n');
            data=[..SioText.ToMachine(body,SioText.LineEnd(core)),..SioText.LineEnd(core),SioText.EndOfFileCode(core)];
        }
        if(data.Length==0)return;
        int n=core.SioSend(data);
        if(n<data.Length)throw new InvalidOperationException(L.T($"{data.Length} バイトのうち {n} バイトしか入れられませんでした。",$"Only {n} of {data.Length} bytes could be queued."));
        Refresh2();
    }
    void SendFile() {
        using var d=new OpenFileDialog{Filter=L.T("送れるファイル (*.bin;*.hex;*.ihx;*.txt;*.bas;*.c;*.asm)|*.bin;*.hex;*.ihx;*.txt;*.bas;*.c;*.asm|機械語 (*.bin;*.hex;*.ihx)|*.bin;*.hex;*.ihx|すべてのファイル|*.*",
            "Files to send (*.bin;*.hex;*.ihx;*.txt;*.bas;*.c;*.asm)|*.bin;*.hex;*.ihx;*.txt;*.bas;*.c;*.asm|Machine code (*.bin;*.hex;*.ihx)|*.bin;*.hex;*.ihx|All files|*.*")};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        SendPath(d.FileName);
    }
    /// <summary>ファイルを送る：機械語ならモニタの R への Intel HEX にし、ほかはテキスト（「テキストとして送る」に従う）。</summary>
    internal void SendPath(string path) {
        if(new FileInfo(path).Length>0x40000)throw new InvalidDataException(L.T("256KB を超えるファイルは送れません。","Files larger than 256KB cannot be sent."));
        if(!SioMachineCode.IsMachineCode(path)){sending=null;guide.Text="";Send(File.ReadAllBytes(path),asText.Checked);return;}
        var core=read()??throw new InvalidOperationException(L.T("ROMが読み込まれていません。","No ROM is loaded."));
        if(!int.TryParse(binAddress.Text.Trim().TrimEnd('H','h'),System.Globalization.NumberStyles.HexNumber,null,out int at))
            throw new InvalidDataException(L.T("BIN を置く番地を 16 進で入れてください（例 100）。","Give the address for a BIN in hex (e.g. 100)."));
        var code=SioMachineCode.FromFile(path,at);
        var warnings=code.Warnings();
        if(warnings.Count>0 && MessageBox.Show(this,string.Join("\n",warnings)+L.T("\n\nこのまま送りますか？","\n\nSend it anyway?"),Text,MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
        // Only the PC-G850 series' R waits for the end-of-file code (29_TRANSFER_APP.md §29.4).
        // ファイルの終わりのコードを待つのは PC-G850 系の R だけ。
        Send(code.ForMonitor(SioText.LineEnd(core),core.Family==PocketLayout.Family.G850,SioText.EndOfFileCode(core)),false);
        sending=code;
        string entry=code.Entry.Sure?"":L.T($"（実行の番地は{code.Entry.Source}）",$" (the run address: {code.Entry.Source})");
        guide.Text=L.T($"{code.Origin} を {code.Low:X4}〜{code.High:X4} の Intel HEX にして送ります。本体で: BASIC の RUN モードで MON → {code.UserCommand} → R。受け終わると {code.InfoText} が出ます。実行は {code.RunCommand}{entry}。",
            $"Sending {code.Origin} as Intel HEX for {code.Low:X4}-{code.High:X4}. On the machine: MON in BASIC's RUN mode, then {code.UserCommand}, then R. It shows {code.InfoText} when done. Run it with {code.RunCommand}{entry}.");
        Refresh2();
    }
    void SaveReceived() {
        using var d=new SaveFileDialog{Filter=L.T("テキスト (*.txt)|*.txt|Intel HEX (*.ihx)|*.ihx|BIN（モニタの W の Intel HEX から） (*.bin)|*.bin|すべてのファイル|*.*",
            "Text (*.txt)|*.txt|Intel HEX (*.ihx)|*.ihx|BIN (from the monitor's W Intel HEX) (*.bin)|*.bin|All files|*.*"),FileName="RECEIVED.txt"};
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        // A BIN is made from what the monitor's W sent: its Intel HEX, from the lowest address (gaps as 00h).
        // BIN は、モニタの W が送った Intel HEX から作る（いちばん低い番地から、塊の間は 00h）。
        if(Path.GetExtension(d.FileName).Equals(".bin",StringComparison.OrdinalIgnoreCase)) {
            var (at,data)=SioMachineCode.ToBin(received().ToArray());
            AtomicFile.Write(d.FileName,data);
            MessageBox.Show(this,L.T($"{at:X4}〜{at+data.Length-1:X4} の {data.Length} バイトを BIN で保存しました。",$"Saved {data.Length} bytes ({at:X4}-{at+data.Length-1:X4}) as a BIN."),Text);
            return;
        }
        AtomicFile.Write(d.FileName,received().ToArray());
    }
    internal string TestReceived=>incoming.Text;
    internal void TestRefresh()=>Refresh2();
}
