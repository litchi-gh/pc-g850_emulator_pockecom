// SPDX-License-Identifier: GPL-2.0-or-later
// Moved from src/desktop (2026-12-12) so that every front end can open a COM port.
// The port settings (Latin1, DTR on, RTS/CTS) and the gap after a line follow pc-g850_tools Transfer
// (src/G850Transfer.Gui/SerialPortLink.cs, src/G850Transfer.Core/Link.cs, MIT, 2026-12-03).
using System.Collections.Concurrent;
using System.IO.Ports;
namespace PokeCom;

// A COM port in place of the PC on the emulated machine's 11 pins: what the machine sends goes out of the port
// (to a real machine on a USB serial cable, say), and what comes in goes to the machine. The port takes the
// machine's own Format (speed, bits, parity, stop bits). The real machine sends only while the PC's RTS is up and
// waits for its CTS before it does; it takes a line, then works on it with RTS down, so a line is followed by
// its time on the wire and 150 ms, as G850Transfer and RomDump do. The emulated machine takes what comes in
// whenever its ROM waits for it (sio.h), so nothing is paced that way.
// エミュレートしている本体の 11 ピンの PC の代わりに COM ポートをつなぐ。本体が送るものはポートから出し（USB シリアルのケーブルの先の実機など）、
// 入ってきたものは本体に渡す。ポートの設定は本体の Format に合わせる。実機は PC の RTS が上がっている間だけ送り、送る前に CTS を待つ。
// 1 行受けると RTS を下げて処理するので、1 行のあとに線の上の時間と 150 ms 待つ（G850Transfer・RomDump と同じ）。
/// <summary>11 ピンの SIO と COM ポートの中継。</summary>
internal sealed class SioComBridge : IDisposable
{
    readonly SerialPort port;
    readonly ConcurrentQueue<byte[]> fromPort=new();
    readonly BlockingCollection<byte[]> toPort=new();
    readonly Thread writer;
    readonly int bitsPerChar;
    volatile int baud;
    readonly string form;
    readonly byte lineEndLast;
    long waiting;
    /// <summary>ポートの名前と設定。</summary>
    internal string Name {get;}
    /// <summary>ポートの速さ（PC 側。本体の Format と違ってもよい。合わせるのは先の実機の Format）。</summary>
    internal int Baud=>baud;
    /// <summary>本体の Format の速さに合わせているか（PC 側で速さを選んでいなければ）。</summary>
    internal bool FollowsMachine {get;private set;}
    internal string Settings=>$"{baud} bps{(FollowsMachine?L.T("（本体の Format と同じ）"," (as the machine's Format)"):L.T("（PC 側で選んだ速さ）"," (chosen on the PC)"))}, {form}";
    /// <summary>ポートから受けたバイト数、ポートへ出したバイト数。</summary>
    internal long BytesIn,BytesOut;
    /// <summary>まだポートへ出していないバイト数。</summary>
    internal long Waiting=>Interlocked.Read(ref waiting);
    /// <summary>1 行ごとに待つか（実機が受けるとき）。</summary>
    internal volatile bool Paced=true;
    /// <summary>最後に起きた失敗（抜けたケーブルなど）。</summary>
    internal volatile string? Error;
    internal static readonly TimeSpan LineGap=TimeSpan.FromMilliseconds(150);
    /// <summary>閉じているところか（閉じるときの失敗は Error にしない）。</summary>
    volatile bool closing;

    /// <param name="name">COM ポート</param>
    /// <param name="core">設定を読む本体（Format の速さ・ビット・パリティ・ストップビット・行の終わり）</param>
    /// <param name="speed">PC 側の速さ（null なら本体の Format の速さ）</param>
    // The emulated machine only passes bytes to and from the bridge, so the port's speed need only match the real
    // machine's on the far end; the bits, parity and stop bits stay those of the emulated machine's Format.
    // エミュレートしている本体とはバイトを受け渡すだけなので、ポートの速さは先の実機の Format と合っていればよい。ビット・パリティ・ストップビットは本体の Format のまま。
    internal SioComBridge(string name,Core core,int? speed=null) {
        var f=SioText.PortForm(core);
        baud=speed??f.Baud;FollowsMachine=speed is null;
        port=new SerialPort(name,baud,f.Parity==0?Parity.None:f.Parity==2?Parity.Even:Parity.Odd,f.DataBits,f.StopBits==2?StopBits.Two:StopBits.One) {
            Encoding=System.Text.Encoding.Latin1,Handshake=Handshake.RequestToSend,DtrEnable=true,
            // A write waits on CTS for as long as the machine is not taking; closing the port ends it.
            // 本体が受けていない間は CTS を待ち続ける。ポートを閉じると終わる。
            WriteTimeout=SerialPort.InfiniteTimeout,ReadTimeout=500,
        };
        var lineEnd=SioText.LineEnd(core);lineEndLast=lineEnd[^1];
        bitsPerChar=1+f.DataBits+(f.Parity==0?0:1)+f.StopBits;
        form=$"{f.DataBits} bit, stop {f.StopBits}, parity {(f.Parity==0?"none":f.Parity==2?"even":"odd")}";
        Name=name;
        port.DataReceived+=(_,_)=>{
            try {
                int n=port.BytesToRead;if(n<=0)return;
                var data=new byte[n];n=port.Read(data,0,n);
                if(n>0){fromPort.Enqueue(n<data.Length?data[..n]:data);Interlocked.Add(ref BytesIn,n);}
            // Anything thrown here would end the program (a thread-pool thread): closing the port, a pulled cable.
            // ここで投げるとプログラムごと落ちる（スレッドプールのスレッド）。ポートを閉じたとき、抜いたケーブルなど、何でも受ける。
            } catch(Exception e) {if(!closing)Error=e.Message;}
        };
        port.Open();
        writer=new Thread(Write){IsBackground=true,Name="SIO COM writer"};writer.Start();
    }
    /// <summary>PC 側の速さを変える（開いたまま。null なら本体の Format の速さ）。</summary>
    internal void SetSpeed(int? speed,Core core) {
        int b=speed??SioText.PortForm(core).Baud;
        try {port.BaudRate=b;baud=b;FollowsMachine=speed is null;} catch(Exception e) when (e is IOException or ArgumentException or InvalidOperationException) {Error=e.Message;}
    }
    /// <summary>ポートから受けたバイト（受けた分を全部取り出す）。</summary>
    internal byte[] Take() {
        if(fromPort.IsEmpty)return [];
        var all=new List<byte>();
        while(fromPort.TryDequeue(out var b))all.AddRange(b);
        return all.ToArray();
    }
    /// <summary>本体が送ったバイトをポートへ出す（裏で、1 行ずつ）。</summary>
    internal void Send(byte[] data) {
        if(data.Length==0 || toPort.IsAddingCompleted)return;
        Interlocked.Add(ref waiting,data.Length);toPort.Add(data);
    }
    /// <summary>まだ出していないものを捨てる。</summary>
    internal void Drop(){while(toPort.TryTake(out var b))Interlocked.Add(ref waiting,-b.Length);}
    void Write() {
        try {
            foreach(var chunk in toPort.GetConsumingEnumerable()) {
                int start=0;
                for(int i=0;i<chunk.Length;i++) {
                    if(chunk[i]!=lineEndLast && i!=chunk.Length-1)continue;
                    int n=i-start+1;
                    port.Write(chunk,start,n);
                    Interlocked.Add(ref BytesOut,n);Interlocked.Add(ref waiting,-n);
                    if(chunk[i]==lineEndLast && Paced)Thread.Sleep(TimeSpan.FromSeconds(n*bitsPerChar/(double)baud)+LineGap);
                    start=i+1;
                }
            }
        // Everything is caught: closing the port aborts a write (OperationCanceledException on Windows), and an
        // exception left on this thread ends the program. toPort is not touched here (it may be disposed by now).
        // 何でも受ける：閉じると書き込みが中断される（Windows では OperationCanceledException）。このスレッドで投げるとプログラムごと落ちる。
        // toPort にはここで触らない（もう破棄されているかもしれない）。
        } catch(Exception e) {
            if(!closing)Error=e.Message;
        }
    }
    public void Dispose() {
        closing=true;
        toPort.CompleteAdding();
        // What is still to go is dropped and the handshake let go first, so that closing does not wait on CTS
        // to flush it. A removed USB adapter makes these and Close throw; closing also ends a write waiting on CTS.
        // 出していないものを捨て、ハンドシェークを外してから閉じる（閉じるときの Flush が CTS を待たないように）。
        // 抜いた USB のアダプタはこれらと Close で例外になる。閉じると CTS を待っている書き込みも終わる。
        try {port.Handshake=Handshake.None;} catch(Exception) {}
        try {port.DiscardOutBuffer();} catch(Exception) {}
        try {port.Close();} catch(Exception) {}
        try {port.Dispose();} catch(Exception) {}
        // Disposed only once the writer has ended; one still asleep after a line keeps it.
        // 書き込みのスレッドが終わってから破棄する（行のあとの待ちでまだ寝ていれば残す）。
        if(writer.Join(2000))toPort.Dispose();
    }
}
