// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/cli/Ops.cs (2026-12-01, commit d6cb152) and made over for the
// PC-G850 series. What the PC-G850 has keeps the PC-E500's name and arguments; what it lacks (the
// CE-140F, RAM cards, the CPU's internal RAM) is left out.
using System.Globalization;
using System.Text;
namespace PokeCom;

/// <summary>引数の種類。</summary>
internal enum Kind {Text,Number,Integer,Flag,List,Address}
/// <summary>操作の引数1つ。</summary>
/// <param name="Place">コマンドラインで名前なしに書けるか（書く順。0 なら --名前 だけ）</param>
internal sealed record Field(string Name,Kind Kind,string About,bool Required=false,int Place=0);
/// <summary>操作の結果。</summary>
/// <param name="Text">説明（画面のほかに伝えること。なければ空）</param>
/// <param name="Show">画面も見せるか</param>
/// <param name="Code">0 正常、3 時間内に終わらなかった、4 BASIC のエラー</param>
/// <param name="Picture">PNG（なければ null）</param>
internal sealed record Reply(string Text="",bool Show=true,int Code=0,byte[]? Picture=null);
/// <summary>操作1つ。コマンドラインのコマンドと MCP のツールは、どちらもここから作る。</summary>
/// <param name="Plain">本体を使わない操作か</param>
internal sealed record Op(string Name,string About,Field[] Fields,Func<Values,Reply> Call,bool Plain=false);

/// <summary>操作に渡された値（名前から引く）。種類と範囲は、取り出すときに確かめる。</summary>
internal sealed class Values
{
    readonly Dictionary<string,object> values=new(StringComparer.Ordinal);
    internal Values(Op op,IEnumerable<KeyValuePair<string,object>> given) {
        foreach(var (name,value) in given) {
            if(op.Fields.All(f=>f.Name!=name))throw new ArgumentException(L.T($"{op.Name} に {name} はありません。",$"{op.Name} does not take {name}."));
            values[name]=value;
        }
        if(op.Fields.FirstOrDefault(f=>f.Required && !values.ContainsKey(f.Name)) is Field missing)throw new ArgumentException(L.T($"{missing.Name} がありません。",$"{missing.Name} is missing."));
    }
    internal bool Has(string name)=>values.ContainsKey(name);
    internal string? Text(string name)=>values.TryGetValue(name,out var v)?v as string ?? throw Wrong(name,"text"):null;
    internal string Need(string name)=>Text(name) ?? throw new ArgumentException(L.T($"{name} がありません。",$"{name} is missing."));
    internal double Number(string name,double fallback,double max) {
        if(!values.TryGetValue(name,out var v))return fallback;
        double d=v switch{double n=>n,string s when double.TryParse(s,CultureInfo.InvariantCulture,out double n)=>n,_=>double.NaN};
        return d>=0 && d<=max?d:throw Wrong(name,$"a number from 0 to {max.ToString(CultureInfo.InvariantCulture)}");
    }
    internal int Integer(string name,int fallback,int max) {
        double d=Number(name,fallback,max);
        return d==Math.Floor(d)?(int)d:throw Wrong(name,"a whole number");
    }
    internal bool? Flag(string name)=>!values.TryGetValue(name,out var v)?null:v switch{bool b=>b,"" or "true" or "on" or "yes"=>true,"false" or "off" or "no"=>false,_=>throw Wrong(name,"true or false")};
    internal string[] List(string name)=>values.TryGetValue(name,out var v)?v as string[] ?? throw Wrong(name,"a list of texts"):[];
    internal int? Address(string name,int max=0xffff) {
        if(!values.TryGetValue(name,out var v))return null;
        // Only a text: a JSON number would be read as decimal (1000 → 03E8h) where every address is hex.
        // 文字列だけ（JSON の数は 10 進に読まれ、1000 が 03E8h になる。番地はどれも 16 進）。
        if(v is double)throw Wrong(name,$"an address in hex given as a text (\"1000\"), up to {max:X}");
        if(v is string s && IntelHex.TryParseAddress(s,out int n) && n>=0 && n<=max)return n;
        throw Wrong(name,$"an address in hex, up to {max:X}");
    }
    /// <summary>16進のバイト列（空白は読み飛ばす）。</summary>
    internal byte[] Bytes(string name) {
        try {return Convert.FromHexString(string.Concat(Need(name).Where(c=>!char.IsWhiteSpace(c))));}
        catch(FormatException){throw Wrong(name,"pairs of hex digits");}
    }
    static ArgumentException Wrong(string name,string wanted)=>new(L.T($"{name} の値が正しくありません（{wanted}）。",$"{name} must be {wanted}."));
}

// Everything the machine can be asked to do, once: the command line's commands and the MCP
// server's tools are both made from this table, so neither has anything the other lacks. The
// descriptions are English: they are read by programs, and the help shows them as they are.
/// <summary>操作の表。</summary>
internal sealed class Ops : IDisposable
{
    Setup setup;
    Session? session;
    /// <summary>今の本体（まだなければ起動する）。</summary>
    internal Session Machine {
        get {
            if(session is null) {
                var s=new Session(setup);
                try {s.Boot();} catch {s.Dispose();throw;}
                session=s;
            }
            return session;
        }
    }
    /// <summary>本体がもう動いているか。</summary>
    internal bool Started=>session is not null;
    internal IReadOnlyList<Op> All {get;}
    /// <param name="setup">最初に起動するときの構成（Rom が空なら探す）</param>
    internal Ops(Setup setup){this.setup=setup;All=Table();}
    public void Dispose(){session?.Dispose();session=null;}
    /// <summary>状態ファイルから始める（起動の手順は飛ばす）。</summary>
    internal void StartFrom(string state) {
        var s=new Session(setup);
        try {s.Core.Load(state);} catch {s.Dispose();throw;}
        session?.Dispose();session=s;
    }
    internal Op Find(string name)=>All.FirstOrDefault(o=>o.Name==name.Replace('-','_')) ?? throw new KeyNotFoundException(name);
    internal Reply Do(Op op,Values v)=>op.Call(v);

    static Field F(string name,Kind kind,string about,bool required=false,int place=0)=>new(name,kind,about,required,place);
    static Field Seconds(string about)=>F("seconds",Kind.Number,about);
    Reply Ended(bool ended,string text="") {
        if(!ended)return new((text+"\n"+L.T("時間内に終わりませんでした（実行中か入力待ち）。","It did not end in time (running, or waiting for input).")).TrimStart('\n'),Code:3);
        return Machine.BasicError() is string e?new((text+"\n"+L.T("BASIC のエラー: ","BASIC error: ")+e).TrimStart('\n'),Code:4):new(text);
    }
    static byte[] ReadFile(string path) {
        if(path=="-"){using var m=new MemoryStream();using var i=Console.OpenStandardInput();i.CopyTo(m);return m.ToArray();}
        var info=new FileInfo(path);
        if(!info.Exists)throw new FileNotFoundException(L.T($"ファイルが見つかりません: {path}",$"No such file: {path}"));
        if(info.Length>0x40000)throw new InvalidDataException(L.T("256KB を超えるファイルは読み込めません。","Files larger than 256KB cannot be loaded."));
        return File.ReadAllBytes(path);
    }
    enum Form {Basic,Bin,Hex,C,Asm}
    // A program as given: its text, or a file (a BIN, Intel HEX, C or assembler source by its name).
    (byte[] Data,Form Form) Program(Values v) {
        string? text=v.Text("program"),file=v.Text("file");
        if((text is null)==(file is null))throw new ArgumentException(L.T("file か program のどちらか1つを指定してください。","Give either file or program."));
        if(text is not null)return (Encoding.UTF8.GetBytes(text),Form.Basic);
        byte[] data=ReadFile(file!);
        string extension=Path.GetExtension(file!).ToLowerInvariant();
        return (data,extension switch{".bin"=>Form.Bin,".hex" or ".ihx"=>Form.Hex,".c"=>Form.C,".asm"=>Form.Asm,_=>Form.Basic});
    }
    /// <summary>機械語のファイルを、番地とデータの塊にする（BIN は address が要る）。Start は Intel HEX の開始番地のレコード。</summary>
    static (List<(int Address,byte[] Data)> Blocks,int? Start) Code(byte[] data,Form form,int? address) {
        if(form==Form.Hex) {
            var blocks=IntelHex.Read(Encoding.ASCII.GetString(data),out int? start);
            if(blocks.Count==0)throw new InvalidDataException(L.T("Intel HEX に書き込むデータがありません。","The Intel HEX has no data."));
            if(address is int to){int low=blocks.Min(b=>b.Address);blocks=blocks.Select(b=>(b.Address-low+to,b.Data)).ToList();if(start is int s)start=s-low+to;}
            return (blocks,start);
        }
        if(address is not int at)throw new ArgumentException(L.T("BIN は書き込む番地を address で指定してください（Intel HEX なら番地はファイルにあります）。","A BIN needs address, the place to write it (an Intel HEX carries its own)."));
        if(data.Length==0)throw new InvalidDataException(L.T("ファイルが空です。","The file is empty."));
        return ([(at,data)],null);
    }
    static string Where(EntryFinder.Entry e)=>e.Sure?L.T($" 実行は CALL &H{e.Address:X4}（{e.Source}）。",$" To run it: CALL &H{e.Address:X4} ({e.Source}).")
        :L.T($" CALL する番地は {e.Address:X4}h のようです（{e.Source}{EntryFinder.Others(e)}）。",$" The address to CALL looks like {e.Address:X4}h ({e.Source}{EntryFinder.Others(e)}).");
    static string StatePath(Values v) {
        string path=Path.GetFullPath(v.Need("path"));
        return path.EndsWith(".g850state",StringComparison.OrdinalIgnoreCase)?path:throw new ArgumentException(L.T("ファイル名は .g850state で終わるものにしてください。","The file name must end in .g850state."));
    }
    static string Hex(byte[] data,int at) {
        var b=new StringBuilder();
        for(int i=0;i<data.Length;i+=16)b.Append((at+i).ToString("X4")).Append(": ").Append(string.Join(" ",data.Skip(i).Take(16).Select(x=>x.ToString("X2")))).Append('\n');
        return b.ToString().TrimEnd('\n');
    }
    // The RAM from the bottom (RamLayout, as the debugger's map shows it): the header, the machine-code
    // area (USER), the files, TEXT, the BASIC program, free space, the variables and the ROM's work area.
    // RAM の並び（下から。デバッグのメモリマップと同じ RamLayout）：見出し、機械語の領域、ファイル、TEXT、BASIC、空き、変数、ワークエリア。
    static string Map(List<Region> regions)=>string.Join("\n",regions.Select(r=>$"{r.Start:X4}-{r.End-1:X4} {RamLayout.Size(r.Size),7}  {r.Name}"));
    int Free()=>Math.Max(0,MachineCodeArea.FreeBytes(Machine.Core));
    string Info() {
        var s=Machine;var c=s.Core;var b=new StringBuilder();
        void Line(string name,string value)=>b.Append(name).Append(": ").Append(value).Append('\n');
        Line("ROM",$"{Path.GetFileName(c.RomPath)}, {c.RomBanks} pages ({c.RomFamily})");
        Line("Clock",$"{c.ClockHz/1e6:0.#} MHz");
        Line("RAM","32KB");
        Line("Power",s.PowerOff?"off":"on");
        Line("Symbols",string.Join(" ",s.Symbols()));
        Line("CE-126P",c.PrinterConnected?c.SioConnected?"off the connector (a PC is on the SIO)":"connected":"not connected");
        Line("Auto power off",s.Setup.AutoPowerOff?"on":"held off");
        int user=s.UserEnd();
        Line("Machine-code area",user>0x100?$"0100-{user-1:X4} ({user-0x100:X}h bytes)":"none");
        if(!s.PowerOff)Line("Free for BASIC",$"{Free()} bytes");
        Line("Emulated time",$"{c.Cycles/(double)c.ClockHz:0.0} s");
        return b.ToString().TrimEnd('\n');
    }
    static void Save(string path,byte[] data)=>AtomicFile.Write(path,data);
    string Ran(Session s,EntryFinder.Entry e,int? given,string said,double seconds,out Reply? reply) {
        reply=null;
        int? call=given ?? (e.Sure?e.Address:null);
        if(call is not int c)return said+Where(e)+L.T(" 実行するときは call に番地を書いてください。"," To run it, give call.");
        long before=Printed(s);
        bool done=s.Exec($"CALL &H{c:X4}",seconds);
        reply=Ended(done,said+L.T($" CALL &H{c:X4} で実行しました。",$" Ran it with CALL &H{c:X4}.")+Since(s,before));
        return "";
    }

    List<Op> Table()=>[
        // ---- the machine ----
        new("start","Starts a fresh machine (RAM empty, the memory cleared) at BASIC's RUN prompt. Other operations start one by themselves; this is for a clean start or another ROM.",[
            F("rom",Kind.Text,"ROM image file (omit to keep, or find one)",place:1)],v=>{
                var next=setup with{Rom=v.Text("rom") is string r?Roms.Find(r):setup.Rom};
                if(next.Rom.Length==0)next=next with{Rom=Roms.Find(null)};
                session?.Dispose();session=null;
                var s=new Session(next);
                try {s.Boot();} catch {s.Dispose();throw;}
                session=s;setup=next;
                return new(Info());
            }),
        new("info","Tells the ROM, clock, power, symbols lit, printer, machine-code area and free memory.",[],_=>new(Info(),false)),
        new("configure","Changes what the machine is made of; the machine keeps running.",[
            F("printer",Kind.Flag,"Connect the CE-126P printer (on or off)"),F("auto_power_off",Kind.Flag,"Let the machine switch itself off when left alone, on or off (about 10 minutes; off at the start)")],v=>{
                var s=Machine;
                s.Configure(setup=s.Setup with{Printer=v.Flag("printer")??s.Setup.Printer,AutoPowerOff=v.Flag("auto_power_off")??s.Setup.AutoPowerOff});
                return new(Info(),false);
            }),
        new("reset","Presses the RESET hole; the ROM asks \"MEMORY CLEAR O.K.?\" and is answered N, so the data stays.",[],_=>{Machine.Reset(false);return new();}),
        new("all_reset","Presses the RESET hole and answers the ROM's \"MEMORY CLEAR O.K.?\".",[F("answer",Kind.Text,"\"yes\" erases all data, \"no\" keeps it; omit to stop at the question",place:1)],v=>{
            string? a=v.Text("answer");
            if(a is not (null or "yes" or "no"))throw new ArgumentException(L.T("answer は yes か no です。","answer must be yes or no."));
            Machine.Reset(a is null?null:a=="yes");return new();
        }),
        new("save_state","Saves the whole machine to a file, to go back to later (the emulator with a window reads it too).",[F("path",Kind.Text,"File name ending in .g850state",true,1)],v=>{string f=StatePath(v);Machine.Core.Save(f);return new(L.T("保存しました: ","Saved ")+f,false);}),
        new("load_state","Goes back to a saved state (of the same ROM).",[F("path",Kind.Text,"File name ending in .g850state",true,1)],v=>{
            string f=StatePath(v);var s=Machine;s.Core.Release();s.Core.Load(f);return new();
        }),
        // ---- programs ----
        new("run","Replaces the BASIC program with this one and runs it, showing the screen. Machine code (a BIN at address, or an Intel HEX) is written, with the machine-code area reserved up to it, and CALLed at call, or at the one CALL &H... into it in the BASIC program; with neither it is only loaded, and the address it seems to start at is told.",[
            F("file",Kind.Text,"Program file: BASIC text (UTF-8 or Shift_JIS), a BIN (.bin), an Intel HEX (.ihx or .hex), or the machine's C (.c, compiled and run) or assembler (.asm, assembled) put into TEXT; - is standard input",place:1),F("program",Kind.Text,"The program text itself, one numbered line per line"),
            F("input",Kind.Text,"Typed while it runs, one line per INPUT"),F("address",Kind.Address,"For a BIN: where to write it, in hex"),F("call",Kind.Address,"For machine code: the address to CALL, in hex"),Seconds("Emulated seconds to wait for it to end (60)")],v=>{
                double seconds=v.Number("seconds",60,36000);var (data,form)=Program(v);var s=Machine;
                if(form is Form.C or Form.Asm) {
                    string said=s.LoadSource(v.Text("file")!,form==Form.C);
                    return s.BuildSource(form==Form.C,seconds)?new(said):new(said+"\n"+L.T("時間内に終わりませんでした（実行中か入力待ち）。","It did not end in time (running, or waiting for input)."),Code:3);
                }
                if(form!=Form.Basic) {
                    var (blocks,start)=Code(data,form,v.Address("address"));
                    var entry=s.Entry(blocks,start);
                    s.Prompt("RUN");
                    string said=s.LoadCode(blocks,true);
                    string text=Ran(s,entry,v.Address("call"),said,seconds,out var reply);
                    return reply ?? new(text);
                }
                s.LoadBasic(data,v.Text("file"));
                long before=Printed(s);bool ended=s.RunBasic(v.Text("input"),seconds);
                return Ended(ended,Since(s,before).TrimStart('\n'));
            }),
        new("load","Loads a program without running it, as the emulator's \"Load program\" does: BASIC text straight into RAM, a BIN at address, or an Intel HEX at its own addresses (the machine-code area reserved up to it).",[
            F("file",Kind.Text,"The file; - is standard input",place:1),F("program",Kind.Text,"BASIC text itself"),F("address",Kind.Address,"For a BIN: where to write it, in hex"),
            F("no_reserve",Kind.Flag,"Do not reserve the machine-code area for machine code outside it")],v=>{
                var (data,form)=Program(v);var s=Machine;
                if(form==Form.Basic)return new(s.LoadBasic(data,v.Text("file")));
                if(form is Form.C or Form.Asm)return new(s.LoadSource(v.Text("file")!,form==Form.C));
                var (blocks,start)=Code(data,form,v.Address("address"));
                var entry=s.Entry(blocks,start);
                if(v.Flag("no_reserve")!=true)s.Prompt("RUN");
                string said=s.LoadCode(blocks,v.Flag("no_reserve")!=true);
                return new(said+Where(entry));
            }),
        new("program","Reads the BASIC program in the machine as text, changing nothing.",[F("to",Kind.Text,"Write it to this file instead of showing it")],v=>{
            var (text,unknown)=Machine.SaveBasic();
            // Characters with no PC character (graphics, control codes) come out as '?'; saying so keeps
            // a file that would load back as a different program from passing unnoticed.
            // PC の文字にない字（グラフィック、制御コード）は「?」になる。読み直すと違うプログラムになるので、そう知らせる。
            string lost=unknown==0?"":L.T($"\n注意: PC の文字にない {unknown} 文字を「?」にしました（読み直すと元のプログラムとは違います）。",$"\nNote: {unknown} characters with no PC character became '?' (loading it back gives a different program).");
            if(v.Text("to") is not string to)return new((text.Length>0?text:L.T("（プログラムはありません）","(no program)"))+lost,false);
            // No program: the file is left as it is (each command starts a new machine, so without --state there is none).
            // プログラムがないときはファイルをそのままにする（コマンドごとに本体は新しく、--state がなければ空なので）。
            if(text.Length==0)return new(L.T($"プログラムがないので {to} に書きませんでした（続きの本体は --state で渡します）。",$"There is no program, so {to} was not written (pass the machine on with --state)."),false,1);
            Save(to,Encoding.UTF8.GetBytes(text.Replace("\n","\r\n")+"\r\n"));return new(L.T("保存しました: ","Saved ")+to+lost,false);
        }),
        new("exec","Runs one line of BASIC at the RUN prompt (PRINT 12*34, RUN ...; LIST is for PRO mode), stopping a program that is running.",[F("line",Kind.Text,"The line, without ENTER",true,1),Seconds("Emulated seconds to wait for it to end (60)")],v=>{
            var s=Machine;long before=Printed(s);bool ended=s.Exec(v.Need("line"),v.Number("seconds",60,36000));
            return Ended(ended,Since(s,before).TrimStart('\n'));
        }),
        new("reserve","Sets the size of the machine-code area from 0100h (the monitor's USER; 0 gives it back). The files and the BASIC program move up and stay.",[F("size",Kind.Address,"Bytes in hex",true,1)],v=>{Machine.Reserve(v.Address("size",0x7600)!.Value);return new(Info());}),
        // ---- keys and screen ----
        new("type","Types text on the keyboard as it stands (a newline is ENTER). Letters come out as capitals.",[F("text",Kind.Text,"The text",true,1),Seconds("Emulated seconds to run afterwards (0.5)")],v=>{
            var s=Machine;s.Type(v.Need("text"));s.Run(v.Number("seconds",0.5,36000));return new();
        }),
        new("key","Presses keys one after another. Names: letters, digits, ENTER SPACE BS INS TAB LEFT RIGHT UP DOWN SHIFT BASIC TEXT CAPS KANA 2ndF CLS ON (BREAK) OFF ANS CONST MDF and the others printed on the case. SHIFT+Q holds SHIFT with Q.",[
            F("keys",Kind.List,"The keys in order",true,1),F("hold",Kind.Number,"Emulated seconds to hold each (0 for a tap)"),Seconds("Emulated seconds to run afterwards (0.3)")],v=>{
                var keys=v.List("keys");
                if(keys.Length is 0 or >1000)throw new ArgumentException(L.T("keys は 1〜1000 個です。","keys must be 1 to 1000 names."));
                foreach(string k in keys)Session.CheckKey(k);
                double hold=v.Number("hold",0,600);var s=Machine;
                foreach(string k in keys){s.Key(k,hold);s.Run(0.1);}
                s.Run(v.Number("seconds",0.3,36000));return new();
            }),
        new("key_down","Presses keys and keeps them down (a game's keys, with wait between).",[F("keys",Kind.List,"The keys",true,1)],v=>Hold(v,true)),
        new("key_up","Lets go of keys.",[F("keys",Kind.List,"The keys, or none for all of them",place:1)],v=>{if(v.List("keys").Length>0)return Hold(v,false);Machine.Core.Release();Machine.Run(0.05);return new();}),
        new("wait","Lets the machine run for a while.",[F("seconds",Kind.Number,"Emulated seconds (1)",place:1)],v=>{Machine.Run(v.Number("seconds",1,36000));return new();}),
        new("wait_text","Lets the machine run until the screen shows a text.",[F("text",Kind.Text,"The text",true,1),Seconds("Emulated seconds at most (60)")],v=>{
            var s=Machine;string text=v.Need("text");double seconds=v.Number("seconds",60,36000);
            for(double t=0;t<seconds;t+=0.05){if(s.Screen().Contains(text,StringComparison.Ordinal))return new();s.Run(0.05);}
            return s.Screen().Contains(text,StringComparison.Ordinal)?new():new(L.T("時間内に表示されませんでした。","It did not come up in time."),Code:3);
        }),
        new("screen","Shows the LCD: the characters read from it (24x6 on the PC-G850 series, 24x4 on the others) and the symbols lit, and its dots as a picture.",[F("picture",Kind.Flag,"Also return the dots as a PNG (MCP)"),F("png",Kind.Text,"Save the dots as a PNG file"),F("scale",Kind.Integer,"Pixels per dot, 1 to 16 (4)")],v=>{
            var s=Machine;int scale=v.Integer("scale",4,16);
            if(scale<1)throw new ArgumentException(L.T("scale は 1〜16 です。","scale must be 1 to 16."));
            byte[]? png=v.Has("png") || v.Flag("picture")==true?s.Picture(scale):null;
            if(v.Text("png") is string f)Save(f,png!);
            return new(Picture:v.Flag("picture")==true?png:null);
        }),
        // ---- sound ----
        new("record","Records the sound (BEEP) to a WAV file while the machine runs, after a line of BASIC if one is given.",[F("to",Kind.Text,"The WAV file",true,1),F("line",Kind.Text,"A line of BASIC to run first"),Seconds("Emulated seconds to record (3)")],v=>{
            string to=v.Need("to");double seconds=v.Number("seconds",3,600);var s=Machine;
            string? line=v.Text("line");
            if(line is not null)s.Prompt("RUN");
            s.Recording=[];
            try {if(line is not null)s.Type(line.TrimEnd('\r','\n')+"\n");s.Run(seconds);Save(to,Png.Wave(s.Recording));} finally {s.Recording=null;}
            return new(L.T("録音しました: ","Recorded ")+to);
        }),
        // ---- the CE-126P ----
        new("printed","Shows everything on the CE-126P printer's paper (LPRINT, LLIST).",[F("to",Kind.Text,"Save it as a text file"),F("png",Kind.Text,"Save a picture of the paper as a PNG file")],v=>{
            var s=Machine;string text=s.Printed();
            if(v.Text("to") is string f)Save(f,Encoding.UTF8.GetBytes(text+"\n"));
            if(v.Text("png") is string p)Save(p,Png.Paper(s.Paper,s.Core.PrintFont));
            return new(text.Length>0?text:L.T("（印字はありません）","(nothing printed)"),false);
        }),
        new("paper_cut","Cuts the CE-126P's paper: what was printed is gone.",[],_=>{Machine.Paper.Clear();return new(L.T("紙を切りました。","Cut."),false);}),
        // ---- the 11-pin SIO ----
        new("sio_send","Plugs a PC into the 11-pin SIO (COM:) and gives it bytes to send: the machine takes them with TEXT's Sio Load, the monitor's R (Intel HEX) or INPUT #1 after OPEN \"COM:\". Text has its newlines made the machine's end of line and its end-of-file code (78EFh) added, unless raw. The bytes go as the machine asks for them (RTS), at its speed setting. Machine code (.bin, .hex, .ihx) goes as the Intel HEX the monitor's R takes (a BIN at address), unless raw.",[
            F("file",Kind.Text,"A file to send",place:1),F("text",Kind.Text,"Text to send instead of a file"),F("raw",Kind.Flag,"Send the bytes as they are (no end of line or end-of-file changes)"),
            F("address",Kind.Address,"Where a BIN goes, in hex (100)"),
            Seconds("Emulated seconds to run afterwards (0)")],v=>{
                string? text=v.Text("text"),file=v.Text("file");
                if((text is null)==(file is null))throw new ArgumentException(L.T("file か text のどちらか1つを指定してください。","Give either file or text."));
                var s=Machine;s.ConnectSio();
                byte[] data;
                // Machine code: made into the Intel HEX the monitor's R takes, with the end-of-file code for the PC-G850 series only.
                // 機械語は、モニタの R が受ける Intel HEX にする（ファイルの終わりのコードは PC-G850 系だけ）。
                if(v.Flag("raw")!=true && file is not null && file!="-" && SioMachineCode.IsMachineCode(file)) {
                    var code=SioMachineCode.FromFile(file,v.Address("address")??SioMachineCode.AreaStart);
                    data=code.ForMonitor(SioText.LineEnd(s.Core),s.Core.Family==PocketLayout.Family.G850,SioText.EndOfFileCode(s.Core));
                    int queued=s.Core.SioSend(data);
                    s.Run(v.Number("seconds",0,36000));
                    string warn=string.Join(" ",code.Warnings());
                    return new(L.T($"{code.Origin} を {code.Low:X4}〜{code.High:X4} の Intel HEX（{queued} バイト）にして SIO に入れました（まだ送っていないもの {s.Core.SioPending} バイト）。本体で MON → {code.UserCommand} → R。受け終わると {code.InfoText}、実行は {code.RunCommand}。{warn}",
                        $"Queued {code.Origin} as Intel HEX for {code.Low:X4}-{code.High:X4} ({queued} bytes; {s.Core.SioPending} not yet sent). On the machine: MON, {code.UserCommand}, R. It shows {code.InfoText}; run it with {code.RunCommand}. {warn}").TrimEnd(),false);
                }
                bool guessed=false;
                if(v.Flag("raw")==true)data=text is not null?Encoding.Latin1.GetBytes(text):ReadFile(file!);
                else {
                    string body=text ?? TextSource.Decode(ReadFile(file!),out guessed).TrimEnd('\x1a');
                    data=[..SioText.ToMachine(body.TrimEnd('\r','\n'),SioText.LineEnd(s.Core)),..SioText.LineEnd(s.Core),SioText.EndOfFileCode(s.Core)];
                }
                int n=s.Core.SioSend(data);
                s.Run(v.Number("seconds",0,36000));
                return new(L.T($"SIO に {n} バイトを入れました（まだ送っていないもの {s.Core.SioPending} バイト。本体の設定: {SioText.Settings(s.Core)}）。",
                    $"Queued {n} bytes on the SIO ({s.Core.SioPending} not yet sent; the machine's setting: {SioText.Settings(s.Core)}).")+(guessed?"\n"+TextSource.GuessNote(file!):""),false);
            }),
        new("sio_received","Shows what the machine sent on the 11-pin SIO since last asked (TEXT's Sio Save, the monitor's W, PRINT #1 after OPEN \"COM:\"), and forgets it. Plugs a PC in first if none is.",[
            F("to",Kind.Text,"Save the bytes to this file as they are"),F("hex",Kind.Flag,"Show the bytes in hex instead of as text")],v=>{
                var s=Machine;s.ConnectSio();
                byte[] got=[..s.SioOut];s.SioOut.Clear();
                // Frames that did not fit are told after it (a speed or form other than the machine's).
                // 形の合わなかった文字があれば、あとに書く（本体と違う速さか形）。
                string errors=s.Core.SioErrors>0?L.T($"\n注意: 形の合わなかった文字が {s.Core.SioErrors} 回ありました。",$"\nNote: {s.Core.SioErrors} frames did not fit."):"";
                if(v.Text("to") is string to){Save(to,got);return new(L.T($"{got.Length} バイトを保存しました: {to}",$"Saved {got.Length} bytes to {to}")+errors,false);}
                if(got.Length==0)return new(L.T("（受け取ったものはありません）","(nothing received)")+errors,false);
                if(v.Flag("hex")==true)return new(Hex(got,0)+errors,false);
                var (shown,unknown)=SioText.FromMachine(got);
                return new(shown.TrimEnd('\n')+(unknown>0?L.T($"\n（表せない {unknown} バイトを「?」にしました。hex で見られます）",$"\n({unknown} bytes with no character became '?'; hex shows them)"):"")+errors,false);
            }),
        // ---- the debugger ----
        new("registers","Shows the Z80's registers.",[],_=>{
            var c=Machine.Core;
            string R(string n)=>$"{n}={c.Register(Session.Registers[n]):X4}";
            uint f=c.Register(1);
            return new($"PC={c.Register(8):X4} SP={c.Register(7):X4} A={c.Register(0):X2} F={f:X2} (S={f>>7&1} Z={f>>6&1} H={f>>4&1} P/V={f>>2&1} N={f>>1&1} C={f&1}) "
                +string.Join(" ",R("BC"),R("DE"),R("HL"),R("IX"),R("IY"),R("AF'"),R("BC'"),R("DE'"),R("HL'"))+$" I={c.Register(13):X2} R={c.Register(14):X2} IFF1={c.Register(15)} IM={c.Register(16)} page={c.Register(18)}"
                +(c.Register(17)!=0?" HALT":"")+(Machine.PowerOff?" OFF":""),false);
        }),
        new("set_register","Sets a Z80 register.",[F("name",Kind.Text,"A F BC DE HL IX IY SP PC AF' BC' DE' HL' I R",true,1),F("value",Kind.Address,"The value in hex",true,2)],v=>{Machine.SetRegister(v.Need("name"),v.Address("value")!.Value);return new(L.T("書きました。","Set."),false);}),
        new("memory","Shows memory in hex as the CPU sees it (RAM 0000-7FFF, ROM above).",[F("address",Kind.Address,"Where from, in hex",true,1),F("length",Kind.Integer,"Bytes, up to 4096 (64)",place:2)],v=>{
            int at=v.Address("address")!.Value,length=Math.Min(v.Integer("length",64,4096),0x10000-at);
            if(length<1)throw new ArgumentException(L.T("length は 1 以上です。","length must be at least 1."));
            return new(Hex(Machine.Core.Dump(at,length),at),false);
        }),
        new("poke","Writes bytes to RAM (0000-7FFF).",[F("address",Kind.Address,"Where to, in hex",true,1),F("bytes",Kind.Text,"The bytes in hex, e.g. \"3E 41 C9\"",true,2)],v=>{
            byte[] data=v.Bytes("bytes");int at=v.Address("address")!.Value;
            if(at+data.Length>0x8000)throw new ArgumentException(L.T("RAM（0000〜7FFF）の外には書けません。","Only RAM (0000-7FFF) can be written."));
            Machine.Core.Write(at,data);return new(L.T($"{at:X4} に {data.Length} バイト書きました。",$"Wrote {data.Length} bytes at {at:X4}."),false);
        }),
        new("ram_map","Shows how the RAM is laid out: header, machine-code area, files (each by name), TEXT, BASIC program, free space, variables, work area, stack.",[],_=>
            new(Map(RamLayout.Read(Machine.Core)),false)),
        new("load_bin","Writes a file's bytes to RAM: a BIN at an address, an Intel HEX at its own addresses (or moved to address). The machine-code area is not touched.",[F("file",Kind.Text,"The file",true,1),F("address",Kind.Address,"Where to, in hex",place:2)],v=>{
            string file=v.Need("file");var form=Path.GetExtension(file).ToLowerInvariant() is ".hex" or ".ihx"?Form.Hex:Form.Bin;
            return new(Machine.LoadCode(Code(ReadFile(file),form,v.Address("address")).Blocks,false),false);
        }),
        new("save_bin","Saves a range of memory to a file: the bytes as they are, or Intel HEX (by --hex, or a name ending in .ihx or .hex) to load back to its place.",[F("file",Kind.Text,"The file",true,1),F("address",Kind.Address,"Where from, in hex",true,2),F("length",Kind.Address,"Bytes in hex",true,3),F("hex",Kind.Flag,"As Intel HEX")],v=>{
            string file=v.Need("file");int at=v.Address("address")!.Value,length=v.Address("length",0x10000)!.Value;
            if(length<1 || at+length>0x10000)throw new ArgumentException(L.T("範囲が 0000〜FFFF を超えます。","The range goes past FFFF."));
            byte[] data=Machine.Core.Dump(at,length);
            bool hex=v.Flag("hex")==true || Path.GetExtension(file).ToLowerInvariant() is ".hex" or ".ihx";
            Save(file,hex?Encoding.ASCII.GetBytes(IntelHex.Write(at,data)):data);
            return new(L.T("保存しました: ","Saved ")+file,false);
        }),
        new("roms","Lists the ROM images found.",[],_=>new(string.Join("\n",Roms.All()) is {Length:>0} t?t:L.T("（ROM はありません）","(no ROMs)"),false),Plain:true),
    ];
    /// <summary>今までに印字された行の数。</summary>
    static long Printed(Session s)=>s.Paper.Dropped+s.Paper.Count;
    /// <summary>before（Printed）より後に印字された行を、結果に足す文にする（改行で始まる。なければ空）。</summary>
    static string Since(Session s,long before) {
        var lines=s.Paper.Lines.Skip((int)Math.Max(0,before-s.Paper.Dropped)).Select(l=>new string([..l.Select(PrinterPaper.ToChar)]).TrimEnd()).ToList();
        return lines.Count==0?"":"\n"+L.T("印字:","Printed:")+"\n"+string.Join("\n",lines);
    }
    Reply Hold(Values v,bool down) {
        foreach(string k in v.List("keys"))Session.CheckKey(k);
        foreach(string k in v.List("keys"))Machine.Hold(k,down);
        return new();
    }
}
