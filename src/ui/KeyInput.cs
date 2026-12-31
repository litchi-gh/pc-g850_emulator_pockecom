// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

/// <summary>キー入力の待ち行列のうち、キーを送る側が使うもの。</summary>
internal interface IKeyInput
{
    /// <summary>待ち行列：キーコード、押すか離すか、その状態を保つサイクル数。</summary>
    Queue<(int Code,bool Down,int Cycles)> Queue {get;}
    /// <summary>待ち行列が空で、最後のキーの時間も過ぎたか。</summary>
    bool Idle {get;}
    /// <summary>キーを1回押して離す操作を待ち行列に入れ、すぐに始める。</summary>
    void Tap(int code);
    /// <summary>文字列をキー入力として送る。</summary>
    string Paste(string value);
}

/// <summary>
/// キー入力の待ち行列：押す・離すを順に本体へ送り、ROM がキーを読み取れる長さだけ保つ。
/// PC のキーを押している間は本体のキーも押したままにする。
/// </summary>
/// <typeparam name="TBy">押したままにしている元（PC のキー、コントローラーの割り当て）</typeparam>
/// <param name="getCore">今の本体（なければ null）</param>
/// <param name="blocked">キーを受け付けないか（一時停止中など）</param>
/// <param name="show">画面のキーを押した見た目にする・戻す</param>
internal sealed class KeyInput<TBy>(Func<Core?> getCore,Func<bool> blocked,Action<string,bool> show) : IKeyInput where TBy : notnull
{
    // The G850 runs at 8 MHz (measured on a PC-G850VS; g800 counts 9 MHz). The key times below are
    // cycles (the ROM looks at the keys by instructions): a key is held about 30 ms and let go for 30 ms,
    // long enough for the ROM's key scan; BASIC and TEXT change the mode, which takes longer.
    // 押す・離すはそれぞれ 30ms（ROM のキーの読み取りに足りる長さ）。BASIC・TEXT はモードが変わるので長めに待つ。
    internal const int CpuHz=8000000,KeyDownCycles=270000,KeyUpCycles=270000,ModeSettleCycles=1800000,EnterSettleCycles=900000,ModifierCycles=90000,
        ShiftLeadCycles=180000,ShiftTailCycles=180000;
    /// <summary>待ち行列：キーコード、押すか離すか、その状態を保つサイクル数。</summary>
    public Queue<(int Code,bool Down,int Cycles)> Queue {get;}=new();
    /// <summary>画面でクリックして押したままの SHIFT・CTRL。</summary>
    internal readonly HashSet<int> Held=new();
    // A SHIFT held down with the mouse is the finger on it: it comes up with the
    // button when a game is being played (a key already held when it went down, a
    // key pressed while it is down, or a long press). A short click alone still
    // keeps it down for the next key, for typing.
    /// <summary>マウスのボタンで今押している画面の SHIFT（なければ -1）。</summary>
    int pressing=-1;
    /// <summary>pressing を押したときにほかのキーを押したままだったか、押している間にほかのキーを送ったか。</summary>
    bool pressingWithKey;
    // A PC key held down holds the machine's key down until it comes up, as a
    // finger on the real keys would: the ROM's own repeat (BS, DEL, the cursor
    // keys) and games that read a held key then work as on the machine.
    // Windows' repeats are not used; they only ever were taps.
    /// <summary>元ごとに、押したままにしている本体のキーと、一緒に押している SHIFT・CTRL（なければ -1）。</summary>
    internal readonly Dictionary<TBy,(int Code,int Modifier)> Holding=new();
    /// <summary>今のキーの状態を保つ残りのサイクル数（0 なら次のキーへ）。</summary>
    internal int Wait;
    /// <summary>待ち行列が空で、最後のキーの時間も過ぎたか。</summary>
    public bool Idle=>Queue.Count==0 && Wait==0;
    static int Shift=>Keyboard.Codes["SHIFT"];
    static bool ChangesMode(int code)=>code==Keyboard.Codes["BASIC"] || code==Keyboard.Codes["TEXT"];
    static string NameOf(int code)=>Keyboard.Name(code);
    /// <summary>キーを1回押して離す操作を待ち行列に入れ、すぐに始める。</summary>
    /// <param name="code">キーコード</param>
    public void Tap(int code) {
        if(getCore() is null || blocked())return;
        Queue.Enqueue((code,true,KeyDownCycles));Queue.Enqueue((code,false,KeyUpCycles));
        if(ChangesMode(code))Queue.Enqueue((code,false,ModeSettleCycles));
        // After ENTER the ROM files the line; a key pressed meanwhile is missed on the 4 MHz machines.
        // ENTER のあとは ROM が行をしまう間待つ（4 MHz の機種では、その間のキーが抜ける）。
        if(code==Keyboard.Codes["ENTER"])Queue.Enqueue((code,false,EnterSettleCycles));
        // Keep a clicked modifier held until the character's matrix scan completes.
        LetGoHeld();
        // Press now instead of on the next frame: the 16 ms timer would otherwise
        // add its own wait in front of the ROM scan on every keystroke.
        Next();
    }
    // The PC's Ctrl is no longer held down in the machine while it is held on the
    // PC: with a key it goes into the queue around that key, the way SHIFT does.
    // Held down, it reached the first key of a Ctrl+V paste, and stayed down
    // after a Ctrl+letter that sent nothing.
    /// <summary>modifier（SHIFT・CTRL）を押したまま code のキーを押す操作を待ち行列に入れる。</summary>
    internal void TapWith(int modifier,int code) {
        Queue.Enqueue((modifier,true,ShiftLeadCycles));
        Tap(code);
        Queue.Enqueue((modifier,false,ShiftTailCycles));
    }
    /// <summary>画面のキーのクリック：SHIFT・CTRL は次のキーまで押したままにし、ほかは1回押す。</summary>
    /// <param name="name">キーの名前</param>
    /// <param name="ctrl">PC の Ctrl を押しているか（CTRL を付ける）</param>
    internal void Click(string name,bool ctrl) {
        int code=Keyboard.Codes[name];
        // A clicked SHIFT or CTRL joins the queue, so it reaches the key after the
        // ones still waiting, not those too; it stays down for the next key.
        // 画面の SHIFT・CTRL は待ち行列に入れる（待っている前のキーには効かせず、次のキーまで押したまま）。
        if(name is "SHIFT") {
            bool down=Held.Add(code);if(!down)Held.Remove(code);
            pressing=down?code:-1;pressingWithKey=Holding.Count>0;
            Queue.Enqueue((code,down,down?ShiftLeadCycles:ModifierCycles));Next();show(name,down);
        }
        else Tap(code);
    }
    /// <summary>画面のキーからマウスのボタンを離したとき：SHIFT をゲームの操作として押していたなら離す。</summary>
    /// <param name="name">キーの名前</param>
    /// <param name="longPress">長く押していたか</param>
    /// <remarks>短いクリックだけなら、SHIFT は次のキーまで押したままにする（<see cref="Click"/>）。</remarks>
    internal void ClickUp(string name,bool longPress) {
        int code=Keyboard.Codes[name];
        if(pressing!=code)return;
        pressing=-1;
        if(!Held.Contains(code) || !(pressingWithKey || longPress))return;
        Held.Remove(code);Queue.Enqueue((code,false,ModifierCycles));Next();show(name,false);
    }
    /// <summary>画面でクリックして押したままの SHIFT を、待ち行列で離す（マウスで押している最中のものは残す）。</summary>
    void LetGoHeld() {
        foreach(var modifier in Held.ToArray()) {
            if(modifier==pressing){pressingWithKey=true;continue;}
            Queue.Enqueue((modifier,false,ModifierCycles));Held.Remove(modifier);show(NameOf(modifier),false);
        }
    }
    /// <summary>前のキーの時間が過ぎていれば、待ち行列の次の操作を本体へ送る。</summary>
    /// <returns>送ったか</returns>
    internal bool Next() {
        if(getCore() is not {} core || Wait!=0 || !Queue.TryDequeue(out var key))return false;
        core.Key(key.Code,key.Down);Wait=key.Cycles;
        show(NameOf(key.Code),key.Down);
        return true;
    }
    // Windows repeats a held key thirty-one times a second. Those repeats used to
    // be sent as taps (and thinned so they never piled up); now the key is simply
    // held, and the repeats are ignored, so nothing can pile up behind a held key.
    /// <summary>本体のキーを押し、by が離されるまで押したままにする（modifier は一緒に押す SHIFT・CTRL、なければ -1）。</summary>
    internal void Hold(TBy by,int code,int modifier) {
        if(getCore() is null || blocked() || Holding.ContainsKey(by))return;
        if(modifier>=0)Queue.Enqueue((modifier,true,ShiftLeadCycles));
        // The press stays at least one key time, so a quick tap still reaches a scan.
        Queue.Enqueue((code,true,KeyDownCycles));
        Holding[by]=(code,modifier);Next();
    }
    /// <summary>by で押したままにしていた本体のキーを離す。</summary>
    internal void Unhold(TBy by) {
        if(!Holding.Remove(by,out var h))return;
        Queue.Enqueue((h.Code,false,KeyUpCycles));
        if(ChangesMode(h.Code))Queue.Enqueue((h.Code,false,ModeSettleCycles));
        if(h.Modifier>=0)Queue.Enqueue((h.Modifier,false,ShiftTailCycles));
        // A SHIFT or CTRL clicked on the case goes with this key, as with a tap.
        LetGoHeld();
        Next();
    }
    /// <summary>押したままの本体のキーをすべて離す（ウィンドウからフォーカスが離れたとき）。</summary>
    internal void UnholdAll(){foreach(var by in Holding.Keys.ToArray())Unhold(by);}
    /// <summary>本体のキーをすべて離し、待ち行列を空にする。</summary>
    internal void Clear() {Holding.Clear();getCore()?.Release();Held.Clear();pressing=-1;Queue.Clear();Wait=0;overrun=0;}
    // An instruction is never cut short: one WAIT can run 65,535 cycles past the
    // point a run was told to stop at, and a block move as far. Uncounted, each
    // frame of a program that times its sound with WAIT ran that much extra, so the
    // machine went ahead of real time - KAMIHIKOU in flight ran 6% fast and made
    // 50,800 samples a second for the 48,000 played, and the sound queue cut the
    // surplus tens of samples at a time, a rattle on every tone. A recording made
    // outside real time never had it. The overrun comes off the next run, so over
    // any stretch the machine runs the cycles it was given and no more.
    // 命令は途中で止まらない（WAIT は1つで最大 65,535 サイクル）。行き過ぎた分を次の実行から引き、
    // 本体が実時間より先に進まないようにする（進むと音が再生より多く作られ、余りが捨てられてざらつく）。
    long overrun;
    /// <summary>待ち行列を進めながら、CPU を cycles サイクル実行する（前の実行で行き過ぎた分を引く）。</summary>
    internal void Run(int cycles) {
        if(getCore() is not {} core)return;
        long left=cycles-overrun;
        while(left>0) {
            Next();
            int batch=(int)(Wait>0?Math.Min(left,Wait):left);
            ulong before=core.Cycles;core.Run(batch);
            long ran=(long)(core.Cycles-before);
            left-=ran;if(Wait>0)Wait=(int)Math.Max(0,Wait-ran);
        }
        overrun=-left;
    }
    /// <summary>1文字を本体のキー操作に変えて待ち行列に入れる。</summary>
    /// <param name="character">文字</param>
    /// <returns>対応するキーがあったか</returns>
    internal bool Character(char character) {
        if(!CharacterKey(character,out int code,out int modifier))return false;
        if(modifier>=0)TapWith(modifier,code);else Tap(code);
        return true;
    }
    /// <summary>1文字に当たる本体のキーと、一緒に押す SHIFT（なければ -1）。</summary>
    /// <returns>対応するキーがあったか</returns>
    internal static bool CharacterKey(char character,out int code,out int modifier) {
        modifier=-1;
        string text=character==' '?"SPACE":char.ToUpperInvariant(character).ToString();
        // The E220's yˣ is on the key the G850 prints √ on (the E200 and G802 have ^ where the G850 has it).
        // E220 の yˣ は、G850 で √ の位置のキー（E200・G802 の ^ は G850 と同じ位置）。
        if(character=='^' && Keyboard.PowerOnSqrt){code=Keyboard.Codes["SQRT"];return true;}
        // The E200's and E220's = is over L (SHIFT+L); where the G850 has = they have Exp.
        // E200・E220 の = は L の上（SHIFT+L）。G850 の = の位置は Exp。
        if(character=='=' && Keyboard.EqualsOnL){code=Keyboard.Codes["L"];modifier=Shift;return true;}
        if(Keyboard.Codes.TryGetValue(text,out code))return true;
        if(Keyboard.Shifted.TryGetValue(character,out string? baseKey)){code=Keyboard.Codes[baseKey];modifier=Shift;return true;}
        return false;
    }
    /// <summary>文字列をキー入力として送る（改行は ENTER、タブは空白4つ、対応しない文字は省く）。</summary>
    /// <param name="value">貼り付ける文字列（4096文字まで）</param>
    /// <returns>結果のメッセージ</returns>
    public string Paste(string value) {
        if(getCore() is null)return L.T("ROMが読み込まれていません。","No ROM is loaded.");
        if(blocked())return L.T("一時停止を解除してから貼り付けてください。","Resume the machine before pasting.");
        if(value.Length>4096)return L.T("貼り付けは一度に4096文字までです。","Paste up to 4096 characters at a time.");
        value=value.Replace("\r\n","\n").Replace('\r','\n');int queued=0,skipped=0;
        foreach(char character in value) {
            if(character=='\n'){Tap(Keyboard.Codes["ENTER"]);queued++;continue;}
            if(character=='\t'){for(int i=0;i<4;i++)Character(' ');queued+=4;continue;}
            if(Character(character))queued++;else skipped++;
        }
        string message=L.T($"{queued}文字をキー入力へ送信しました。",$"Sent {queued} characters as key input.");
        if(skipped>0)message+=L.T($" 未対応の{skipped}文字は省略しました。",$" Skipped {skipped} unsupported characters.");
        return message;
    }
}
