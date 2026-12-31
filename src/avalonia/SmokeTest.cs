// SPDX-License-Identifier: GPL-2.0-or-later
// The Windows program's --smoke-test and --manual-shots (src/desktop/SmokeTest.cs, ManualShots.cs), for this program:
// the same steps and checks on the real window, results in smoke-result.txt or the pictures in the folder given.
// What the ROM draws stays in that folder (a temporary one): nothing of it goes in the repository or a package.
// The new-version checks are offline, with made-up answers from GitHub: nothing is fetched.
// Windows 版の --smoke-test と --manual-shots（src/desktop/SmokeTest.cs・ManualShots.cs）を、このプログラム用にしたもの。
// 手順と確かめることは同じ。ROM が描いたものは指定したフォルダ（一時フォルダ）に書き、リポジトリや配布物には入れない。
// 新しい版の確認は、作り物の GitHub の答えで試す（ネットにはつながない）。
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using PcKey=Avalonia.Input.Key;
namespace PokeCom;

/// <summary>
/// 自動テスト（PC-G850 --smoke-test ROM 出力先）。実際のウィンドウと ROM を動かして、起動、プログラム読込（機械語の CALL する番地の推定）、
/// 機械語の領域、デバッグ（メモリマップ、BIN・Intel HEX の書込み・書出し、メモリの書き換え）、落としたファイル、11 ピンの SIO、
/// インストーラーの目印と新しい版を確かめ、結果を出力先の smoke-result.txt に書く。失敗したら終了コード 1。
/// </summary>
internal static class SmokeTest
{
    /// <summary>ウィンドウの中の文字（TextBlock の文と、文字のボタン）。</summary>
    static List<string> Words(Window w)=>[..w.GetLogicalDescendants().Select(c=>c switch{TextBlock t=>t.Text,Button{Content:string s}=>s,_=>null}).OfType<string>()];
    static bool HasButton(Window w,string text)=>w.GetLogicalDescendants().OfType<Button>().Any(b=>b.Content as string==text);
    /// <summary>テストを実行し、終わったらメインウィンドウを閉じる。</summary>
    /// <param name="form">試験の起動のメインウィンドウ（ROM を開いたもの）</param>
    /// <param name="output">結果を書くフォルダ（一時フォルダにする。ROM の画面を含む）</param>
    internal static async Task Run(MainWindow form,string output) {
        Directory.CreateDirectory(output);
        var log=new StringBuilder();
        string scratch=Path.Combine(Path.GetTempPath(),"pcg850-smoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        int failed=0;
        void Check(string name,bool ok,string detail=""){log.AppendLine($"{(ok?"OK  ":"FAIL")} {name}{(detail.Length>0?" — "+detail:"")}");if(!ok)failed++;}
        try {
            var core=form.TestCore;
            if(core.Family!=PocketLayout.Family.G850)throw new InvalidOperationException("The smoke test needs a PC-G850 series ROM.");
            string Screen()=>core.ScreenText().Replace("\r\n","\n");
            // A fresh machine asks MEMORY CLEAR; Y, then BASIC's RUN prompt.
            form.TestSettle(1.5);
            if(Screen().Contains("MEMORY CLEAR",StringComparison.Ordinal)){form.TestTap("Y");form.TestSettle(1);}
            if((core.Symbols&1)==0){form.TestTap("BASIC");form.TestSettle(1);}
            form.TestTap("CLS");form.TestSettle(0.5);
            form.TestPaste("PRINT 1+2\n");form.TestSettle(0.5);
            Check("BASIC: PRINT 1+2",Screen().Contains("3.",StringComparison.Ordinal),Screen().Replace("\n"," / "));
            // ---- SHIFT as a game's button: the PC's Shift alone holds it; a short click on the screen's SHIFT keeps it for the next key ----
            // SHIFT をゲームのボタンとして押す：PC の Shift だけで押したまま。画面の SHIFT は短いクリックだけなら次のキーまで、
            // キーを押したままのときと長押しでは、ボタンを離すと離れる。
            {
                form.TestTap("CLS");form.TestSettle(0.3);
                form.TestPcKey(PcKey.LeftShift,true);form.TestSettle(0.1);
                bool alone=form.TestPcShiftHeld;
                form.TestPcKey(PcKey.Left,true);form.TestSettle(0.1);form.TestPcKey(PcKey.Left,false);form.TestSettle(0.1);
                bool afterCursor=form.TestPcShiftHeld;
                // A character typed with Shift is the character: Shift+1 is !, Shift+Q is Q (not SHIFT+Q).
                form.TestPcKey(PcKey.D1,true,"!");form.TestSettle(0.1);form.TestPcKey(PcKey.D1,false);
                form.TestPcKey(PcKey.Q,true,"Q");form.TestSettle(0.1);form.TestPcKey(PcKey.Q,false);
                form.TestPcKey(PcKey.LeftShift,false);form.TestSettle(0.5);
                Check("Keys: the PC's Shift alone holds SHIFT, a cursor key leaves it down, it comes up with the PC's Shift",alone && afterCursor && !form.TestPcShiftHeld);
                Check("Keys: typed with Shift held, ! and Q are ! and Q",Screen().Contains("!Q",StringComparison.Ordinal),Screen().Replace("\n"," / "));
                form.TestClickShift(100);bool shortKept=form.TestShiftClicked;
                form.TestClickShift(100);
                form.TestClickShift(600);bool longKept=form.TestShiftClicked;
                form.TestHoldKey("LEFT",true);form.TestClickShift(100);bool withKeyKept=form.TestShiftClicked;form.TestHoldKey("LEFT",false);
                form.TestSettle(0.3);
                Check("Keys: the screen's SHIFT stays for the next key after a short click only",shortKept && !longKept && !withKeyKept,$"short {shortKept}, long {longKept}, with a key {withKeyKept}");
                form.TestTap("CLS");form.TestSettle(0.3);
            }
            // ---- BASIC back to text and in again: written as it was loaded (one space between keywords), the same in RAM ----
            // BASIC をテキストに戻して読み直す：読み込んだとおりに書き出し（命令の間の空白は 1 つ）、読み直すと RAM も同じ。
            {
                string basic="10 IF A THEN PRINT B\r\n20 PRINT PI:X=SIN(PI/4)\r\n30 IF X THEN 10 ELSE PRINT \"ｱｲｳ\"\r\n40 DATA 1,\"A:B\",C\r\n"
                    +"50 *LBL:GOTO 10\r\n60 PRINT A ' NOTE\r\n70 REM HELLO\r\n80 FOR I=1 TO 10 STEP 2:NEXT I\r\n";
                core.Basic.Load(core,basic);
                var ram=core.Dump(0,0x8000);
                string listed=core.Basic.List(core).Text;
                core.Basic.Load(core,listed);
                Check("BASIC: written back as loaded, and the same in RAM again",listed==basic && core.Dump(0,0x8000).AsSpan().SequenceEqual(ram),listed.Replace("\r\n"," / "));
            }
            // ---- Text that reads both as UTF-8 and as Shift_JIS: the machine's characters, and told ----
            // UTF-8 としても Shift_JIS としても読めるテキスト：本体の文字になるほうで読み、決めかねたことを知らせる。
            {
                string cafe=TextSource.Decode([0x63,0x61,0x66,0xc3,0xa9],out bool g1),kana=TextSource.Decode([0xc3,0xb7],out bool g2),plain=TextSource.Decode("PRINT 1"u8.ToArray(),out bool g3);
                Check("Text: UTF-8 \"café\" is read as Shift_JIS, and told",cafe=="cafﾃｩ" && g1,cafe);
                Check("Text: Shift_JIS \"ﾃｷ\" (also UTF-8 \"÷\") is read as Shift_JIS, and told",kana=="ﾃｷ" && g2,kana);
                Check("Text: ASCII is not a guess",plain=="PRINT 1" && !g3);
            }

            // ---- machine code: a message, then the code that prints it (entry 0105h) ----
            // 機械語：文字列のあとに、それを出すコード（入口 0105h）。このテストのために書いたもの。
            byte[] code=[(byte)'S',(byte)'M',(byte)'O',(byte)'K',(byte)'E',0x21,0x00,0x01,0x06,0x05,0x11,0x00,0x00,0xcd,0xf1,0xbf,0xc9];
            var guess=EntryFinder.Find(code,0x100);
            Check("EntryFinder: the code after the message",guess.Addresses.Count>0 && guess.Addresses[0]==0x105,string.Join(" ",guess.Addresses.Select(a=>a.ToString("X4")))+" "+guess.Confidence);
            string bin=Path.Combine(scratch,"smoke.bin");File.WriteAllBytes(bin,code);
            string said=await form.TestLoad(bin,true,0x100);form.TestSettle(3);
            Check("Load program: BIN reserved, guessed and CALLed",said.Contains("0100",StringComparison.Ordinal) && MachineCodeArea.End(core)>0x110 && Screen().Contains("SMOKE",StringComparison.Ordinal),said+" / "+Screen().Replace("\n"," / "));
            // "Run after loading" by kind (the Settings window): with CALL off the code goes in but is not run.
            // 「読み込んだら実行する」の種類ごとの設定：CALL を切ると、書き込むが実行しない。
            form.TestSettings(s=>s with{LoadCallCode=false});
            form.TestTap("CLS");form.TestSettle(0.5);
            core.Write(0x100,new byte[code.Length]);
            said=await form.TestLoad(bin,true,0x100);form.TestSettle(3);
            Check("Load program: CALL off in the settings",!Screen().Contains("SMOKE",StringComparison.Ordinal) && core.Dump(0x100,code.Length).SequenceEqual(code),said+" / "+Screen().Replace("\n"," / "));
            form.TestSettings(s=>s with{LoadCallCode=true});
            // The settings are kept: saved and read back; a file from before has them all on.
            // 設定は残る：書いて読み直せる。前の版のファイルでは、どれも入。
            string kept=Path.Combine(scratch,"settings.json");(new HardwareSettings() with{LoadCallCode=false,LoadAskCall=false}).Save(kept);
            var back=HardwareSettings.Load(kept);
            File.WriteAllText(kept,"{\"LoadRun\":true}");var older=HardwareSettings.Load(kept);
            Check("Settings: load-and-run items kept",!back.LoadCallCode && !back.LoadAskCall && back.LoadRunBasic && older.LoadRun && older.LoadRunBasic && older.LoadCallCode && older.LoadAskCall && older.LoadRunSource);
            // An Intel HEX with a start address (05) is sure.
            string hexText=Record(0,0x100,code)+"\r\n"+Record(5,0,[0,0,0x01,0x05])+"\r\n:00000001FF\r\n";
            var blocks=IntelHex.Read(hexText,out int? start);
            var entry=EntryFinder.Locate(core,blocks,start);
            Check("Intel HEX start address (05)",start==0x105 && entry.Sure && entry.Address==0x105,$"{start:X4} {entry.Source}");

            // ---- the machine-code area (the monitor's USER) ----
            form.TestTap("CLS");form.TestSettle(0.3);
            string r1=form.ReserveMachineCode(0x200);form.TestSettle(3);
            var area=MachineCodeArea.Read(core);
            var map=RamLayout.Read(core);
            Check("Machine-code area: 200h",area is {Size:0x200} && map.Any(r=>r.Kind==RegionKind.MachineCode && r.Start==0x100 && r.End==0x300),r1+" / "+string.Join(", ",map.Select(r=>$"{r.Start:X4}-{r.End-1:X4} {r.Name}")));
            Check("RAM map: ordered and whole",map[0].Start==0 && map[^1].End==0x8000 && map.Zip(map.Skip(1)).All(p=>p.First.End==p.Second.Start));
            var ml=(MachineCodeWindow)form.TestWindow("machine-code");await Task.Delay(300);ml.TestSet(0x300);await Task.Delay(100);ml.Close();
            Check("Machine-code area window opens",true);
            Check("Status bar: the machine-code area",form.TestStatus.Contains("機械語 512B",StringComparison.Ordinal),form.TestStatus);

            // ---- .g850: the machine-code area and BASIC out, both gone, then loaded back (the area widened again) and RUN ----
            // .g850：機械語の領域と BASIC を書き出し、両方消してから読み込む（領域をまた広げる）と、RUN で動く。
            {
                core.Basic.Load(core,"10 CALL &H105\r\n20 PRINT 6*7\r\n");
                var package=ProgramPackage.Take(core);
                string g850=Path.Combine(scratch,"smoke.g850");File.WriteAllBytes(g850,package.ToBytes());
                var again=ProgramPackage.Parse(File.ReadAllBytes(g850));
                Check(".g850: taken and read back",again.AreaSize==0x200 && again.Code.Length>=code.Length && again.Code.AsSpan(0,code.Length).SequenceEqual(code) && again.Lines==2 && again.Basic.SequenceEqual(package.Basic),$"{again.AreaSize:X} {again.Code.Length} {again.Lines}");
                bool refused=false;try{ProgramPackage.Parse(package.ToBytes()[..^1]);}catch(InvalidDataException){refused=true;}
                Check(".g850: a cut file is refused",refused);
                core.Basic.Load(core,"10 PRINT 0\r\n");core.Write(0x100,new byte[code.Length]);
                form.TestTap("CLS");form.TestSettle(0.3);form.ReserveMachineCode(0);form.TestSettle(3);
                // Junk in the free RAM that becomes the end of the area again: the load must clear it.
                // 領域の終わりにまたなる空きの RAM にごみを置く。読み込みで消えること。
                core.Write(0x2c0,Enumerable.Repeat((byte)0x55,0x40).ToArray());
                form.TestTap("CLS");form.TestSettle(0.3);
                string packed=await form.TestLoad(g850,true);form.TestSettle(4);
                Check(".g850: loaded, area widened and RUN",MachineCodeArea.Read(core) is {Size:0x200} && core.Dump(0x100,code.Length).SequenceEqual(code) && again.Code.Length<0x1c0 && !core.Dump(0x100+again.Code.Length,0x200-again.Code.Length).AsSpan().ContainsAnyExcept((byte)0) && core.Basic.List(core).Text=="10 CALL &H105\r\n20 PRINT 6*7\r\n"
                    && Screen().Contains("SMOKE",StringComparison.Ordinal) && Screen().Contains("42.",StringComparison.Ordinal),packed+" / "+Screen().Replace("\n"," / "));
                form.TestTap("CLS");form.TestSettle(0.3);
            }

            // ---- the debugger: the map, BIN / Intel HEX out and back, and editing the memory ----
            var debugger=(DebugWindow)form.TestWindow("debug");await Task.Delay(500);debugger.Render();
            Check("Debugger renders",true);
            Check("Sub-windows show the program's icon",AppWindow.AppIcon is not null && ReferenceEquals(debugger.Icon,AppWindow.AppIcon) && ReferenceEquals(form.Icon,AppWindow.AppIcon));
            string hexFile=Path.Combine(scratch,"0100.hex");
            File.WriteAllBytes(hexFile,BinaryTransfer.Save(core,0x100,code.Length,true));
            core.Write(0x100,new byte[code.Length]);
            var load=new BinWindow(()=>core,false,0x100);load.Show(form);load.TestSet(hexFile,"0100",true);bool loaded=load.TestRun();load.Close();
            Check("Debugger: Intel HEX saved and loaded back",loaded && core.Dump(0x100,code.Length).SequenceEqual(code));
            string binFile=Path.Combine(scratch,"7000.bin");
            var save=new BinWindow(()=>core,true,0x100);save.Show(form);save.TestSet(binFile,"0100",false,code.Length.ToString("X"));save.TestRun();save.Close();
            Check("Debugger: BIN saved",File.Exists(binFile) && File.ReadAllBytes(binFile).SequenceEqual(code));
            string rangeFile=Path.Combine(scratch,"range.bin");
            var ranged=new BinWindow(()=>core,true,0x100);ranged.Show(form);ranged.TestSet(rangeFile,"0102",false,last:"0104");ranged.TestRun();ranged.Close();
            Check("Debugger: BIN saved by end address (included)",File.Exists(rangeFile) && File.ReadAllBytes(rangeFile).SequenceEqual(code[2..5]));
            // Editing in the memory view: two hex digits write one byte of RAM; ROM is refused. The view takes no text
            // from an input method (it is no text-input client), so the IME stays off there.
            // メモリの欄の書き換え：16 進 2 桁で RAM の 1 バイトを書く。ROM は書かない。欄は文字入力の相手にならないので、日本語入力は働かない。
            void Press(PcKey key)=>debugger.Memory.RaiseEvent(new KeyEventArgs{RoutedEvent=InputElement.KeyDownEvent,Key=key});
            core.Write(0x6100,[0x00,0x00]);
            debugger.Memory.Jump(0x6100);
            Press(PcKey.A);Press(PcKey.D5);Press(PcKey.NumPad3);Press(PcKey.C);
            Check("Debugger: memory edited by hex keys",core.Dump(0x6100,2).SequenceEqual(new byte[]{0xa5,0x3c}) && debugger.Memory.Caret==0x6102,Convert.ToHexString(core.Dump(0x6100,2)));
            byte romByte=core.Dump(0x8000,1)[0];
            debugger.Memory.Jump(0x8000);Press(PcKey.D1);Press(PcKey.D2);
            Check("Debugger: ROM is not edited",core.Dump(0x8000,1)[0]==romByte);
            var ime=new TextInputMethodClientRequestedEventArgs{RoutedEvent=InputElement.TextInputMethodClientRequestedEvent};
            debugger.Memory.RaiseEvent(ime);
            Check("Debugger: the IME is off in the memory view",ime.Client is null);
            debugger.Close();

            // ---- files dropped on the window: only the kinds known; a state is loaded ----
            // On a test run a refusal goes to the standard error with exit code 1 (Try), so that is what is looked at.
            // ---- ウィンドウに落としたファイル：知っている種類だけ。状態は読み込む ----
            // 試験の起動では断りは標準エラーと終了コード 1 になる（Try）ので、それを見る。
            async Task<bool> Refused(string path){int was=Environment.ExitCode;Environment.ExitCode=0;await form.Drop(path);bool refused=Environment.ExitCode==1;Environment.ExitCode=was;return refused;}
            string image=Path.Combine(scratch,"picture.png");File.WriteAllBytes(image,[0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a,0,0,0,0x0d]);
            Check("Drop: an image is refused",await Refused(image));
            string notText=Path.Combine(scratch,"data.txt");File.WriteAllBytes(notText,[0x41,0x00,0x42,0x03]);
            Check("Drop: a .txt that is not text is refused",await Refused(notText));
            string stateFile=Path.Combine(scratch,"drop.g850state");core.Write(0x6200,[0x11]);core.Save(stateFile);core.Write(0x6200,[0x77]);
            await form.Drop(stateFile);
            Check("Drop: a state is loaded",core.Dump(0x6200,1)[0]==0x11);

            // ---- the 11-pin SIO ----
            form.TestSio(true);
            Check("SIO: plugged in",core.SioConnected && form.TestStatus.Contains("SIO 接続中",StringComparison.Ordinal),form.TestStatus);
            core.Basic.Load(core,"10 OPEN \"COM:\":PRINT #1,\"HELLO SIO\":CLOSE\n");
            form.TestPaste("RUN\n");form.TestSettle(4);
            string got=Encoding.ASCII.GetString(form.TestSioReceived.ToArray());
            Check("SIO: machine → PC (OPEN \"COM:\", PRINT #1)",got.Contains("HELLO SIO\r\n",StringComparison.Ordinal),got.Replace("\r","\\r").Replace("\n","\\n"));
            var sio=(SioWindow)form.TestWindow("sio");await Task.Delay(300);sio.TestRefresh();
            Check("SIO window shows it",sio.TestReceived.Contains("HELLO SIO",StringComparison.Ordinal));
            // The COM-port card lists the system's ports (there may be none) and has none open at first.
            // COM ポートの欄：システムのポートを並べ（ないこともある）、初めは何も開いていない。
            int ports=System.IO.Ports.SerialPort.GetPortNames().Distinct().Count();
            Check("SIO window: the COM-port card lists the ports, none open",sio.TestCom.Ports==ports && !sio.TestCom.Open && sio.TestCom.State.Contains(L.T("COM ポートにはつないでいません","No COM port is open"),StringComparison.Ordinal),$"{sio.TestCom.Ports}/{ports} {sio.TestCom.State}");
            sio.Close();
            // PC → machine: the monitor's R takes an Intel HEX.
            byte[] data=[0x3e,0x41,0xc9,0x12,0x34];
            core.SioSend(Encoding.ASCII.GetBytes(Record(0,0x6000,data)+"\r\n:00000001FF\r\n\x1a"));
            form.TestPaste("MON\n");form.TestPaste("R\n");form.TestSettle(6);
            Check("SIO: PC → machine (monitor R, Intel HEX)",core.Dump(0x6000,data.Length).SequenceEqual(data) && Screen().Contains("6000-6004",StringComparison.Ordinal),Screen().Replace("\n"," / "));
            // The SIO window sends machine code as the Intel HEX the monitor's R takes (a BIN at the address in the window, 100).
            // SIO の窓は機械語を、モニタの R が受ける Intel HEX にして送る（BIN は窓の番地 100 に置く）。
            core.Write(0x100,new byte[code.Length]);
            var sender=(SioWindow)form.TestWindow("sio");await Task.Delay(300);
            await sender.SendPath(bin);
            string guide=sender.TestGuide;
            form.TestPaste("R\n");form.TestSettle(6);sender.TestRefresh();
            Check("SIO window: machine code sent as Intel HEX (monitor R)",guide.Contains("Intel HEX",StringComparison.Ordinal) && core.Dump(0x100,code.Length).SequenceEqual(code) && Screen().Contains("0100-0110",StringComparison.Ordinal) && sender.TestGuide!=guide,
                guide+" / "+Screen().Replace("\n"," / "));
            sender.Close();
            // Machine → PC as a BIN: the monitor's W sends Intel HEX, which "Save..." makes a BIN of (SioMachineCode.ToBin).
            // 本体 → PC の BIN：モニタの W が送る Intel HEX を、「保存...」が BIN にする（SioMachineCode.ToBin）。
            form.TestSioReceived.Clear();
            form.TestPaste("W6000,6004\n");form.TestSettle(4);
            var (from,bytes)=SioMachineCode.ToBin(form.TestSioReceived.ToArray());
            Check("SIO: machine → PC as a BIN (monitor W, Intel HEX)",from==0x6000 && bytes.SequenceEqual(data),$"{from:X4} {Convert.ToHexString(bytes)} / "+Screen().Replace("\n"," / "));
            form.TestTap("BASIC");form.TestSettle(1);
            form.TestSio(false);

            // ---- the menu ----
            var items=form.TestMenu();
            Check("Menu: machine-code area and SIO",items.Contains("機械語の領域...") && items.Contains("11ピン通信（SIO）..."),string.Join(", ",items));
            Check("Menu: check for a new version",items.Contains("新しいバージョンを確認..."),string.Join(", ",items));
            // The Controller window is opened from the status bar and this menu only (not from the toolbar).
            // 「コントローラー」はステータスバーとこのメニューから開く（ツールバーには置かない）。
            Check("Menu: the controller, not as a toolbar command",items.Contains("コントローラー...") && !items.Contains("コントローラー"),string.Join(", ",items));
            Check("Status bar: the controller field",form.TestStatus.Contains("コントローラー",StringComparison.Ordinal),form.TestStatus);

            // ---- the controller window (as in PockeCom_PC-E500) ----
            // ---- コントローラーのウィンドウ ----
            {
                // The presets that come with the emulator are named in the language shown; one the user has already
                // given that name keeps it, and the built-in one keeps its own.
                // 最初からあるプリセットの名前は表示の言語で出す。同じ名前を自分で付けたものがあれば、どちらも変えない。
                var names=PadConfig.BuiltinNames;
                try {
                    L.Set("en");var english=PadConfig.Defaults();
                    L.Set("ja");english.NameBuiltins();
                    Check("Controller: English preset names shown in Japanese",english.Presets[0].Name==names[0].Ja && english.Presets[1].Name==names[1].Ja && english.Active==names[0].Ja,string.Join(", ",english.Presets.Select(p=>p.Name)));
                    var mine=PadConfig.Defaults();mine.Presets.Add(new(){Name=names[1].En,Map=new(){["A"]="SPACE"}});
                    L.Set("en");mine.NameBuiltins();
                    Check("Controller: Japanese preset names shown in English, the user's own kept",mine.Presets[0].Name==names[0].En && mine.Active==names[0].En && mine.Presets[1].Name==names[1].Ja && mine.Presets[2].Map.Count==1,string.Join(", ",mine.Presets.Select(p=>p.Name)));
                }
                finally {L.Set("ja");}
                var padWindow=(PadWindow)form.TestWindow("controller");await Task.Delay(300);
                try {
                    // Every control a DirectInput pad has is somewhere in the picture, and nothing it has not.
                    // DirectInput のパッドの操作は、どれも絵のどこかにあり、ないものは描かない。
                    var testPad=new PadDevice("joy:1234:5678","Test pad",PadKind.DirectInput,15,Buttons:4,Pov:true,Axes:[(0,65535),(0,65535),null,(0,65535),null,null]);
                    padWindow.TestShow(testPad);
                    var drawn=padWindow.TestView.TestDrawn.ToHashSet();
                    Check("Controller: a DirectInput pad's picture draws its controls",drawn.SetEquals(GamePad.Controls(testPad)),string.Join(",",drawn));
                    // Matching places: asked top, right, bottom, left, then the rest (skipped here).
                    // 位置合わせ：上・右・下・左の順に聞き、残りはとばす。
                    padWindow.TestLearn([2,4,3,1,..Enumerable.Repeat(0,PadLayout.Positions.Length-4)]);
                    var learned=padWindow.TestConfig.Layouts.GetValueOrDefault("1234:5678");
                    Check("Controller: button places matched",!padWindow.TestLearning && learned is not null && learned["Top"]==2 && learned["Right"]==4 && learned["Bottom"]==3 && learned["Left"]==1 && learned.Count==4
                        && padWindow.TestView.TestLabelAt("Top")=="2" && padWindow.TestView.TestLabelAt("Right")=="4" && padWindow.TestView.TestDrawn.ToHashSet().SetEquals(GamePad.Controls(testPad)),
                        learned is null?"nothing":string.Join(",",learned));
                    padWindow.TestPress("Button2");
                    Check("Controller: a pressed button lights its row alone",padWindow.TestLit("Button2") && !padWindow.TestLit("Button1"));
                    padWindow.TestSet("Button3","2ndF","A");
                    Check("Controller: 2ndF+A stored for Button 3",padWindow.TestConfig.Current.Map.GetValueOrDefault("Button3")=="2ndF+A",padWindow.TestConfig.Current.Map.GetValueOrDefault("Button3")??"none");
                    // No pad: the Xbox layout, each control drawn once.
                    // つながっていないとき：Xbox の並びで、どの操作も 1 度ずつ描く。
                    padWindow.TestShow(null);
                    Check("Controller: with none, the Xbox layout",padWindow.TestRows.SequenceEqual(GamePad.XInputControls) && padWindow.TestView.TestDrawn.ToHashSet().SetEquals(GamePad.XInputControls));
                    // What is pressed, in words, with the key each holds, in the order of the list.
                    // 押しているものを、押さえるキーと一緒に、一覧の順で文字にする。
                    padWindow.TestShow(new PadDevice("xinput:0","Xbox",PadKind.XInput,0));
                    padWindow.TestPress(new PadAxes{LX=-0.9f,LY=0.1f,RT=0.6f},"LStickLeft","A");
                    var shownMap=padWindow.TestConfig.Current.Map;
                    Check("Controller: the pressed line",padWindow.TestPressedLine=="押しているボタン: "+string.Join("、",$"A → {shownMap["A"]}",$"{GamePad.ControlName("LStickLeft")} → {shownMap["LStickLeft"]}"),padWindow.TestPressedLine);
                    await Task.Delay(200);
                    using(var picture=Shot.Picture(padWindow))picture.Save(Path.Combine(output,"controller.png"),PngBitmapEncoderOptions.Default);
                }
                finally {padWindow.Close();}
            }

            // ---- the installer's marker and the data folder ----
            // ---- インストーラーの目印とデータのフォルダ ----
            {
                // A zip copy keeps its data beside itself; an installed one (the marker) per user.
                // zip 版はデータを自分の横に、インストール版（目印あり）はユーザーごとに置く。
                string program=Path.Combine(scratch,"program"),local=Path.Combine(scratch,"local");
                Directory.CreateDirectory(program);
                bool zipCopy=!AppFolders.IsInstalled(program) && AppFolders.Data(program,local)==program;
                File.WriteAllText(Path.Combine(program,AppFolders.Marker),"");
                string perUser=AppFolders.Data(program,local);
                Check("Installer marker: data per user",zipCopy && AppFolders.IsInstalled(program) && perUser==Path.Combine(local,"PockeComG850") && AppFolders.Marker=="PockeComG850.installed",perUser);
                // This build itself: run from an installed copy, its data is per user.
                // このビルドそのもの：インストール版から動かせば、データはユーザーごと。
                string dataRoot=AppFolders.Installed?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PockeComG850"):AppFolders.Program();
                Check("Data folder of this build",Path.TrimEndingDirectorySeparator(form.TestRoot)==Path.TrimEndingDirectorySeparator(dataRoot),$"{form.TestRoot} / {dataRoot} (installed: {AppFolders.Installed})");
            }
            string title=form.Title??"";
            Check("Title names the version",title.EndsWith(" Emulator v"+UpdateCheck.Current+" | PokeComG850",StringComparison.Ordinal) && title==MainWindow.TestTitle(title.Split(' ')[0]),title);

            // ---- the way to update (offline): on Linux, install.sh's folder ~/pockecom/Emulator-G850 with pokecom-g850 in it
            // updates itself; a .deb (the marker) gets the command; any other folder the page. Elsewhere the Windows rules.
            // ---- 更新のしかた（ネットにはつながない）：Linux では install.sh の入れた ~/pockecom/Emulator-G850（pokecom-g850 がある）は
            // 自分で更新し、.deb（目印あり）はコマンドを見せ、ほかのフォルダはページを開く。
            {
                string Asset(string name)=>$$"""{"name":"{{name}}","browser_download_url":"{{UpdateCheck.Releases}}/download/v99.1.2/{{name}}","size":5,"digest":"sha256:{{new string('a',64)}}"}""";
                var release=UpdateCheck.Parse($$"""{"tag_name":"v99.1.2","name":"PC-G850 Emulator","html_url":"{{UpdateCheck.Releases}}/tag/v99.1.2","prerelease":false,"draft":false,"body":"","assets":[{{Asset("PC-G850-Emulator-99.1.2-linux-x64.tar.gz")}},{{Asset("PC-G850-Emulator-99.1.2-win-x64-setup.exe")}}]}""")!;
                string home=Path.Combine(scratch,"pockecom"),app=Path.Combine(home,"Emulator-G850"),other=Path.Combine(home,"Emulator");
                Directory.CreateDirectory(app);Directory.CreateDirectory(other);
                File.WriteAllText(Path.Combine(app,"pokecom-g850"),"");File.WriteAllText(Path.Combine(other,"pokecom-g850"),"");
                var plain=UpdateCheck.Way(release,app,app);var elsewhere=UpdateCheck.Way(release,other,other);var source=UpdateCheck.Way(release,app,scratch);
                File.WriteAllText(Path.Combine(app,AppFolders.Marker),"");
                var marked=UpdateCheck.Way(release,app,app);
                if(OperatingSystem.IsLinux())
                    Check("Update: the way on Linux (install.sh copy, other folder, source build, .deb)",plain==UpdateWay.Script && elsewhere==UpdateWay.Page && source==UpdateWay.Page && marked==UpdateWay.DebCommand,$"{plain} {elsewhere} {source} {marked}");
                else Check("Update: the way off Linux (no install.sh update)",plain==UpdateWay.Page && elsewhere==UpdateWay.Page && source==UpdateWay.Page && marked==(OperatingSystem.IsWindows()?UpdateWay.Installer:UpdateWay.Page),$"{plain} {elsewhere} {source} {marked}");
                Check("Update: the .deb command is this repository's",UpdateCheck.DebCommand.Contains("/litchi-gh/pc-g850_emulator_pockecom/main/install.sh",StringComparison.Ordinal) && UpdateCheck.DebCommand.EndsWith("--deb",StringComparison.Ordinal));
            }

            // ---- new versions (as the Windows program's checks; offline) ----
            // ---- 新しい版（Windows 版と同じ確認。ネットにはつながない） ----
            {
                string Answer(string tag,string url="https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases/tag/TAG",bool pre=false)=>
                    $$"""{"tag_name":"{{tag}}","name":"PC-G850 Emulator","html_url":"{{url.Replace("TAG",tag)}}","prerelease":{{(pre?"true":"false")}},"draft":false,"body":"## Changes\n- one"}""";
                var newer=UpdateCheck.Parse(Answer("v99.1.2"));
                // The notes come with Windows line breaks, for the text box.
                // 変更点は Windows の改行で来る（テキストの欄のため）。
                Check("Update: a newer release is read",newer is not null && newer.Version==new Version(99,1,2) && UpdateCheck.IsNewer(newer) && newer.Notes.Contains("## Changes\r\n- one",StringComparison.Ordinal) && newer.Url.EndsWith("/v99.1.2",StringComparison.Ordinal),newer?.ToString()??"null");
                var same=UpdateCheck.Parse(Answer("v"+UpdateCheck.Current));
                Check("Update: this version, a prerelease or a tag that is no version is no update",same is not null && !UpdateCheck.IsNewer(same) && UpdateCheck.Parse(Answer("v99.0.0",pre:true)) is null && UpdateCheck.Parse(Answer("nightly")) is null);
                Check("Update: only this repository's release page is opened",UpdateCheck.Releases=="https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases" && UpdateCheck.Parse(Answer("v99.0.0","https://example.com/TAG"))!.Url==UpdateCheck.Releases);
                // Dot segments are no way out of the repository either.
                // 「..」でもほかのリポジトリへは出ない。
                Check("Update: no other repository through ../",UpdateCheck.Parse(Answer("v99.0.0",UpdateCheck.Releases+"/../../../other/repo/releases"))!.Url==UpdateCheck.Releases);
                Check("Update: nothing announced before a check",!form.TestUpdateNotice.Visible && !form.TestUpdateNotice.InMenu);
                form.TestShowUpdate(newer!);await Task.Delay(100);
                var notice=form.TestUpdateNotice;
                Check("Update: announced on the toolbar and in the menu",notice.Visible && notice.InMenu && notice.Text.Contains("v99.1.2",StringComparison.Ordinal),notice.ToString());
                // The installed copy (Windows) updates by its new installer, with Install; the zip copy is told how to unpack it.
                // インストール版（Windows）は新しいインストーラーで更新し「インストール」がある。zip 版には展開のしかたを見せる。
                var installed=new UpdateWindow(newer!,UpdateWay.Installer);installed.Show(form);await Task.Delay(200);
                Check("Update: the installed copy is told of the -setup.exe",Words(installed).Any(t=>t.Contains("setup.exe",StringComparison.Ordinal)));
                Check("Update: the installed copy has Install",HasButton(installed,L.T("インストール","Install")));
                installed.Close();
                Check("Update: closed, no installer was started",!installed.Started && !installed.Skip);
                var zip=new UpdateWindow(newer!);zip.Show(form);await Task.Delay(200);
                Check(OperatingSystem.IsWindows()?"Update: the zip copy does not offer to install, and names PC-G850.exe":"Update: the copy unpacked by hand does not offer to install",
                    !HasButton(zip,L.T("インストール","Install")) && (!OperatingSystem.IsWindows() || Words(zip).Any(t=>t.Contains("PC-G850.exe",StringComparison.Ordinal))));
                await Task.Delay(200);
                using(var picture=Shot.Picture(zip))picture.Save(Path.Combine(output,"update.png"),PngBitmapEncoderOptions.Default);
                zip.Close();
                // Release files: only this repository's downloads, with GitHub's SHA-256.
                // リリースのファイル：このリポジトリのダウンロードだけを、GitHub の SHA-256 と一緒に。
                string hash=new('a',64);
                string Asset(string name,string url,string digest)=>$$"""{"name":"{{name}}","browser_download_url":"{{url}}","size":5,"digest":"{{digest}}"}""";
                string withFiles=Answer("v99.1.2").TrimEnd('}')+",\"assets\":["+string.Join(",",
                    Asset("PC-G850-Emulator-99.1.2-win-x64-setup.exe",UpdateCheck.Releases+"/download/v99.1.2/PC-G850-Emulator-99.1.2-win-x64-setup.exe","sha256:"+hash.ToUpperInvariant()),
                    Asset("PC-G850-Emulator-99.1.2-linux-x64.tar.gz",UpdateCheck.Releases+"/download/v99.1.2/PC-G850-Emulator-99.1.2-linux-x64.tar.gz",""),
                    Asset("evil-win-x64-setup.exe","https://example.com/evil-win-x64-setup.exe","sha256:"+hash),
                    Asset("dots-win-x64-setup.exe",UpdateCheck.Releases+"/download/../../../../other/repo/releases/download/x/dots-win-x64-setup.exe","sha256:"+hash))+"]}";
                var r=UpdateCheck.Parse(withFiles)!;
                Check("Update: release files of this repository only, with their SHA-256",r.Files is {Count:2} && r.File(UpdateCheck.WindowsSetup) is {Sha256:var setupSha,Size:5} && setupSha==hash && r.File(UpdateCheck.LinuxArchive)?.Sha256 is null,string.Join(", ",r.Files?.Select(f=>f.Url)??[]));
                // A tag that is not a plain version is not taken: it also names the install.sh fetched.
                // ただの版でないタグは取らない（取ってくる install.sh の名前にもなる）。
                Check("Update: a tag with a path in it is not taken",UpdateCheck.Parse(Answer("v1.2.3/../../main")) is null);
                string sums=$"{hash} *PC-G850-Emulator-99.1.2-win-x64.zip\n{new string('b',64)} *PC-G850-Emulator-99.1.2-linux-x64.tar.gz\n";
                Check("Update: the SHA-256 list is read",UpdateCheck.HashIn("PC-G850-Emulator-99.1.2-linux-x64.tar.gz",sums)==new string('b',64) && UpdateCheck.HashIn("other.zip",sums) is null);
                // A download is kept only when its size and SHA-256 match.
                // ダウンロードは、大きさと SHA-256 が合うときだけ残す。
                string folder=Path.Combine(scratch,"update");Directory.CreateDirectory(folder);
                byte[] content="hello"u8.ToArray();string good=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)).ToLowerInvariant();
                string target=Path.Combine(folder,"x.bin");
                await UpdateCheck.SaveVerified(new MemoryStream(content),content.Length,good,target,null,CancellationToken.None);
                Check("Update: a matching download is kept",File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(content));
                foreach(var (size,sha) in new[]{(5L,new string('0',64)),(6L,good)}) {
                    string bad=Path.Combine(folder,"bad.bin");bool refused=false;
                    try{await UpdateCheck.SaveVerified(new MemoryStream(content),size,sha,bad,null,CancellationToken.None);}
                    catch(InvalidDataException){refused=true;}
                    Check($"Update: a download that does not match is refused and removed (size {size})",refused && !File.Exists(bad) && !File.Exists(bad+".part"));
                }
                // Installer only for the installed copy that is this program (Windows); a source build never updates itself.
                // インストーラーは、このプログラムであるインストール版だけ（Windows）。ソースからのビルドは自分で更新しない。
                string copy=Path.Combine(folder,"program");Directory.CreateDirectory(copy);
                var zipWay=UpdateCheck.Way(r,copy,copy);
                File.WriteAllText(Path.Combine(copy,AppFolders.Marker),"");
                if(OperatingSystem.IsWindows())
                    Check("Update: the way to update (zip page, installed installer, other process or no setup page)",zipWay==UpdateWay.Page && UpdateCheck.Way(r,copy,copy)==UpdateWay.Installer && UpdateCheck.Way(r,copy,folder)==UpdateWay.Page && UpdateCheck.Way(newer!,copy,copy)==UpdateWay.Page,zipWay.ToString());
                // A new download folder each time, for this user only, under the PC-G850's own name.
                // ダウンロードのフォルダは毎回新しく、このユーザーだけのもの。名前は PC-G850 のもの。
                string made=UpdateCheck.NewDownloadFolder();
                Check("Update: download folder",Path.GetFileName(made).StartsWith("PockeComG850-update-",StringComparison.Ordinal) && Directory.Exists(made),made);
                try{Directory.Delete(made,true);}catch(IOException){}
                // Skipped, it stays quiet on the next automatic check.
                // 「通知しない」にした版は、次の自動の確認で知らせない。
                form.TestSkipUpdate();
                Check("Update: skipped, no longer announced",!form.TestUpdateNotice.Visible && !form.TestUpdateNotice.InMenu && form.TestCurrentSettings.SkippedUpdate=="v99.1.2");
                form.TestShowUpdate(newer!);
                Check("Update: a skipped version is not announced again",!form.TestUpdateNotice.Visible);
                // A check time in the future (a clock once wrong) is dropped, or it would hold off the daily check.
                // 未来の確認の時刻（時計が狂っていたとき）は捨てる（残すと毎日の確認が止まる）。
                string later=Path.Combine(scratch,"settings-future.json");
                (new HardwareSettings{UpdateCheckedAt=DateTime.UtcNow.AddYears(3)}).Save(later);
                Check("Settings: a check time in the future is dropped",HardwareSettings.Load(later).UpdateCheckedAt==default && HardwareSettings.Load(later).CheckUpdates);
            }

            // The real-like afterimage (LcdMotion): a dot driven on half the time settles to the grey filmed on the real LCD
            // (0.38 of the light, drawn as about a quarter of the way from glass to ink), and one switched on is only on its way
            // after 86 ms.
            // 実機に近い残像：半分点いているドットは、実機を撮って測った灰色（光の量で 0.38、ガラスからインクへ約 1/4 の色）になり、
            // 点けたドットは 86 ms ではまだ途中。
            {
                var motion=new LcdMotion();motion.SetAfterimage(true,true);
                byte[] none=new byte[LcdSize.W*LcdSize.H],half=new byte[none.Length],full=new byte[none.Length];
                Array.Fill(half,(byte)128);Array.Fill(full,(byte)255);
                motion.Settle(0,none,none);motion.Settle(1,none,half);int grey=motion.Shade[0];
                motion.Settle(1.5,none,none);motion.Settle(3,none,none);motion.Settle(3.086,none,full);int rising=motion.Shade[0];
                motion.Settle(5,none,full);int on=motion.Shade[0];
                Check("LCD: real-like afterimage greys and rise",grey is >=45 and <=80 && rising is >=80 and <=180 && on==255,$"grey {grey}, after 86 ms {rising}, on {on}");
            }
            // A grey made by blinking stays when paused, when the settings are applied while paused, and when resumed: the
            // LCD is read again only after the machine has run (MainWindow.Draw); read with nothing run, its dots are solid.
            // 点滅で出した灰色は、一時停止、一時停止中の設定の適用、再開のあとも同じ（液晶は本体が動いたあとだけ読み直す。何も動かさずに読むと、ドットは黒か白になる）。
            {
                form.TestTap("CLS");
                core.Basic.Load(core,"10 GCURSOR(0,7):GPRINT \"FFFFFFFFFFFFFFFF\"\n20 GCURSOR(0,7):GPRINT \"0000000000000000\"\n30 GOTO 10\n");
                form.TestPaste("RUN\n");form.TestRun(0.3);
                int Band(){var s=form.TestSurface.TestShade;int sum=0;for(int y=0;y<8;y++)for(int x=0;x<8;x++)sum+=s[y*LcdSize.W+x];return sum/64;}
                int running=Band();
                form.TestPause();int paused=Band();
                form.TestSettings(s=>s);int applied=Band();
                form.TestPause();int resumed=Band();
                if(VideoEncoder.Available()) {
                    // Recording (as PockeCom_PC-E500): two seconds of the blinking band, as MP4.
                    // 録画（E500 版と同じ）：点滅を 2 秒、MP4 にする。
                    string video=Path.Combine(output,"record.mp4");
                    await form.TestRecord(2,video);
                    long size=File.Exists(video)?new FileInfo(video).Length:0;
                    Check("Record: an MP4 comes out",size>10000 && Encoding.ASCII.GetString(File.ReadAllBytes(video),4,4)=="ftyp",$"{size} bytes");
                }
                form.TestTap("ON/BRK");form.TestSettle(0.5);
                Check("LCD: a blinking grey stays when paused, applied and resumed",running is >10 and <245 && paused==running && applied==running && resumed==running,$"running {running}, paused {paused}, applied {applied}, resumed {resumed}");
            }

            // ---- the cassette: BSAVE (BSAVE M) comes out as a WAV when its sound ends, a BEEP does not; "Load program" puts the
            // WAV in as a tape and types BLOAD (BLOAD M), which reads it back. The PC-E200 series and PC-G815, when their ROMs
            // are beside this one, the same with CSAVE and CLOAD. ----
            // カセット：BSAVE（BSAVE M）は音の終わりで WAV になり、BEEP はならない。「プログラム読込」でその WAV をテープとして入れると
            // BLOAD（BLOAD M）を打ち、読み戻す。PC-E200 系と PC-G815 も、ROM がこの ROM と同じフォルダにあれば、CSAVE と CLOAD で同じことを確かめる。
            {
                var cassette=form.TestCassette;
                TapeFile? RunTape(double seconds,Func<bool>? until=null) {
                    TapeFile? found=null;
                    for(int i=0;i<seconds*10 && until?.Invoke()!=true;i++){form.TestSettle(0.1);found??=cassette.Tick(core,_=>{});if(found is not null && until is null)break;}
                    return found;
                }
                form.TestTap("CLS");form.TestPaste("BEEP 3\n");
                Check("Tape: a BEEP is no tape file",RunTape(3) is null);
                core.Basic.Load(core,"10 PRINT 6*7\n");
                form.TestTap("CLS");form.TestPaste("BSAVE \"TT\"\n");
                var saved=RunTape(40);
                Check("Tape: BSAVE comes out as a file when its sound ends",saved is {Kind:2,Name:"TT"},saved is null?"none":$"kind {saved.Kind}, {saved.Name}");
                if(saved is not null) {
                    string wav=Path.Combine(scratch,"tape-basic.wav");File.WriteAllBytes(wav,TapeWav.Write(saved.Pulses,core.ClockHz));
                    RunTape(15,()=>(core.Symbols&0x8000)==0);
                    core.Basic.Load(core,"10 END\n");
                    string heard=await form.TestLoad(wav);
                    RunTape(60,()=>cassette.TapeName is null);RunTape(1);
                    string listed=core.Basic.List(core).Text;
                    Check("Tape: the WAV is put in, BLOAD typed, and the program comes back",heard.Contains("BLOAD",StringComparison.Ordinal) && cassette.TapeName is null && listed.Contains("PRINT 6*7",StringComparison.Ordinal),heard+" / "+listed.Trim());
                }
                if(saved is not null) {
                    string wav=Path.Combine(scratch,"tape-hold.wav");File.WriteAllBytes(wav,TapeWav.Write(saved.Pulses,core.ClockHz));
                    form.TestApply(s=>s with{TapeAutoLoad=false});form.TestTap("CLS");
                    string told=await form.TestLoad(wav);RunTape(1);
                    Check("Tape: put in without typing BLOAD, when the setting says so",told.Contains("BLOAD",StringComparison.Ordinal) && cassette.TapeName is not null && !Screen().Contains("BLOAD",StringComparison.Ordinal),told+" / "+Screen().Replace("\n"," / "));
                    cassette.Eject(core);form.TestApply(s=>s with{TapeAutoLoad=true});
                }
                byte[] codeBytes=[0x3e,0x41,0xc9,0x12,0x34];
                core.Write(0x6000,codeBytes);
                form.TestTap("CLS");form.TestPaste("BSAVE M \"MM\";&H6000,&H6004\n");
                var machine=RunTape(40);
                Check("Tape: BSAVE M comes out as a file",machine is {Kind:1,Name:"MM"},machine is null?"none":$"kind {machine.Kind}, {machine.Name}");
                if(machine is not null) {
                    string wav=Path.Combine(scratch,"tape-code.wav");File.WriteAllBytes(wav,TapeWav.Write(machine.Pulses,core.ClockHz));
                    RunTape(15,()=>(core.Symbols&0x8000)==0);
                    core.Write(0x6000,new byte[codeBytes.Length]);
                    string heard=await form.TestLoad(wav);
                    RunTape(60,()=>cassette.TapeName is null);RunTape(1);
                    Check("Tape: BLOAD M reads the bytes back",heard.Contains("BLOAD M",StringComparison.Ordinal) && core.Dump(0x6000,codeBytes.Length).SequenceEqual(codeBytes),heard+" / "+Convert.ToHexString(core.Dump(0x6000,codeBytes.Length)));
                }
                foreach(string other in (string[])["PC-E200.ROM","PC-G815.ROM"]) {
                    string path=Path.Combine(Path.GetDirectoryName(core.RomPath)??"",other);
                    if(!File.Exists(path))continue;
                    using var c=new Core(path);
                    var deck=new Cassette();
                    void Run(double s)=>c.Run((int)(c.ClockHz*s));
                    void Push(string key){c.Key(Keyboard.Codes[key],true);Run(0.05);c.Key(Keyboard.Codes[key],false);Run(0.05);}
                    void Type(string text){foreach(char ch in text)Push(ch=='\n'?"ENTER":ch==' '?"SPACE":ch.ToString());Run(0.2);}
                    TapeFile? Tape(double seconds,Func<bool>? until=null) {
                        TapeFile? found=null;
                        for(int i=0;i<seconds*10 && until?.Invoke()!=true;i++){Run(0.1);found??=deck.Tick(c,_=>{});if(found is not null && until is null)break;}
                        return found;
                    }
                    Run(1.5);
                    for(int i=0;i<3 && c.ScreenText().Contains("MEMORY CLEAR",StringComparison.Ordinal);i++){Push("Y");Run(1);}
                    if((c.Symbols&1)==0){Push(c.BasicKey);Run(0.5);}
                    c.Basic.Load(c,"10 PRINT 6*7\n");
                    Push("CLS");Type("CSAVE\n");
                    var file=Tape(40);
                    if(file is not null) {
                        Tape(3);
                        c.Basic.Load(c,"10 END\n");
                        deck.Insert(c,TapeWav.Read(TapeWav.Write(file.Pulses,c.ClockHz),c.ClockHz),"tape.wav");
                        Push("CLS");Run(0.3);Type("CLOAD\n");
                        Tape(60,()=>deck.TapeName is null);Tape(1);
                    }
                    string restored=c.Basic.List(c).Text;
                    Check($"Tape: {c.RomFamily} CSAVE and CLOAD through a WAV",file is {Kind:2} && deck.TapeName is null && restored.Contains("PRINT 6*7",StringComparison.Ordinal),
                        (file is null?"no file":$"kind {file.Kind}")+" / "+restored.Trim()+" / "+c.ScreenText().Replace("\r\n"," / "));
                }
            }

            // The Display window's choices: what is picked is what is set, whichever was picked before. A radio button says it is
            // picked before the other of its group is let go, and the contrast is left alone here, as moving it set the LCD again.
            // 「画面設定」の選択肢：前に何を選んでいても、選んだものになる。ラジオボタンは、同じ組のほかの選択が外れる前に選ばれたと
            // 知らせる。コントラストを動かすと液晶の表示も入れ直されるので、ここでは動かさない。
            {
                var before=form.TestCurrentSettings;
                var display=(DisplayWindow)form.TestWindow("display");await Task.Delay(300);
                try {
                    var wrong=new List<string>();
                    foreach(bool real in (bool[])[false,true,false,true,false]){display.TestLcd(real);if(form.TestSurface.RealLcd!=real || form.TestCurrentSettings.LcdDotLines!=real)wrong.Add(real?"Real":"Standard");}
                    Check("Display: Standard and Real are what is picked",wrong.Count==0,string.Join(", ",wrong));
                    wrong.Clear();
                    foreach(int choice in (int[])[0,2,1,0,1,2,0]) {
                        display.TestAfterimage(choice);var now=form.TestCurrentSettings;
                        if(now.LcdAfterimage!=(choice>0) || choice>0 && now.LcdAfterimageReal!=(choice==2))wrong.Add(choice.ToString());
                    }
                    Check("Display: the afterimage is what is picked",wrong.Count==0,string.Join(", ",wrong));
                    var views=new List<WindowView>();WindowView[] asked=[WindowView.Screen,WindowView.Body,WindowView.Normal,WindowView.Body,WindowView.Normal];
                    display.ViewChanged=views.Add;
                    foreach(var view in asked)display.TestView(view);
                    Check("Display: the window's view is what is picked",views.SequenceEqual(asked),string.Join(", ",views));
                }
                finally {display.TestLcd(before.LcdDotLines);display.TestAfterimage(!before.LcdAfterimage?0:before.LcdAfterimageReal?2:1);display.Close();}
            }

            // ---- restoring the saved RAM and snapshot when a ROM is opened (MainWindow.RestoreSaved), on files in the scratch folder ----
            // ROM を開くときの保存 RAM と状態の復元を、一時フォルダのファイルで確かめる。
            {
                string memory=Path.Combine(scratch,"memory"),snapshot=Path.Combine(scratch,"auto.g850state"),ram=Core.InternalFile(memory);
                Directory.CreateDirectory(memory);
                var ramImage=core.InternalImage();var state=core.Snapshot();
                using(var c=new Core(core.RomPath)) {
                    File.WriteAllBytes(ram,[1,2,3,4,5,6]);
                    string told=MainWindow.RestoreSaved(c,memory,snapshot);
                    Check("Restore: a broken RAM file is put aside",!File.Exists(ram) && Directory.GetFiles(memory,"*.bad-*").Length==1 && told.Contains(".bad-",StringComparison.Ordinal),told);
                }
                File.WriteAllBytes(ram,ramImage);
                File.WriteAllBytes(snapshot,[1,2,3]);File.SetLastWriteTimeUtc(snapshot,File.GetLastWriteTimeUtc(ram).AddMinutes(-1));
                using(var c=new Core(core.RomPath)) {
                    string told=MainWindow.RestoreSaved(c,memory,snapshot);
                    Check("Restore: the RAM file is read, a snapshot older than it is not",told.Length==0 && File.Exists(snapshot) && c.InternalImage().AsSpan().SequenceEqual(ramImage),told);
                }
                File.SetLastWriteTimeUtc(snapshot,File.GetLastWriteTimeUtc(ram).AddMinutes(1));
                using(var c=new Core(core.RomPath)) {
                    string told=MainWindow.RestoreSaved(c,memory,snapshot);
                    Check("Restore: a newer broken snapshot is put aside",!File.Exists(snapshot) && Directory.GetFiles(scratch,"auto.g850state.bad-*").Length==1 && told.Length>0,told);
                }
                core.Save(snapshot);File.SetLastWriteTimeUtc(snapshot,File.GetLastWriteTimeUtc(ram).AddMinutes(1));
                using(var c=new Core(core.RomPath)) {
                    string told=MainWindow.RestoreSaved(c,memory,snapshot);
                    Check("Restore: a newer snapshot is read",told.Length==0 && c.Snapshot().AsSpan().SequenceEqual(state),told);
                }
            }

            // ---- the CE-126P: LPRINT reaches the paper, not when it is unplugged or a PC is on the 11 pins ----
            // CE-126P：LPRINT が紙に届く。外したときと、11 ピンに PC をつないでいるときは届かない。
            {
                var printer=(PrinterWindow)form.TestWindow("printer");
                void Print(string text){form.TestTap("CLS");form.TestPaste($"LPRINT \"{text}\"\n");form.TestSettle(3);}
                form.TestSio(false);
                Print("SMOKE 0O");
                Check("CE-126P: LPRINT reaches the paper",form.TestPaper.Text().EndsWith("SMOKE 0O\r\n",StringComparison.Ordinal),form.TestPaper.Text().Replace("\r\n"," / "));
                Check("CE-126P: the ROM's letters are found",core.PrintFont.Length>0 && printer.TestView is not null);
                printer.TestRender();await Task.Delay(300);
                using(var picture=Shot.Picture(printer))picture.Save(Path.Combine(output,"printer.png"),PngBitmapEncoderOptions.Default);
                int before=form.TestPaper.Count;
                printer.TestAttach.IsChecked=false;
                Print("UNPLUGGED");form.TestTap("ON/BRK");form.TestSettle(0.5);
                Check("CE-126P: unplugged, nothing prints, and it is kept in the settings",form.TestPaper.Count==before && !form.TestCurrentSettings.PrinterConnected && form.TestStatus.Contains("CE-126P なし",StringComparison.Ordinal),form.TestStatus);
                printer.TestAttach.IsChecked=true;
                form.TestSio(true);Print("SIO IN USE");form.TestTap("ON/BRK");form.TestSettle(0.5);
                Check("CE-126P: with a PC on the SIO, nothing prints",form.TestPaper.Count==before,form.TestPaper.Text().Replace("\r\n"," / "));
                form.TestSio(false);Print("BACK");
                Check("CE-126P: plugged in again, it prints",form.TestPaper.Count==before+1,form.TestPaper.Text().Replace("\r\n"," / "));
                printer.Close();
            }
            // ---- the auto power off (about 10 minutes): held off, and left on ----
            // 自動電源 OFF（約 10 分）：止める設定では切れず、働かせる設定では切れる。
            {
                int SecondsToOff(int limit){for(int s=1;s<=limit;s++){form.TestSettle(1);if(core.Off)return s;}return -1;}
                form.TestApply(s=>s with{AutoPowerOff=false});form.TestTap("CLS");
                int held=SecondsToOff(800);
                Check("Auto power off: held off",held<0,$"off after {held} s");
                form.TestApply(s=>s with{AutoPowerOff=true});form.TestTap("CLS");
                int gone=SecondsToOff(800);
                Check("Auto power off: left on",gone>500,$"off after {gone} s");
                form.TestTap("ON/BRK");form.TestSettle(2);
                Check("Auto power off: ON wakes it",!core.Off);
            }

            // Give the machine-code area back.
            form.TestTap("CLS");form.TestSettle(0.3);
            form.ReserveMachineCode(0);form.TestSettle(3);
            Check("Machine-code area given back",MachineCodeArea.Read(core) is {Size:0});
        } catch(Exception ex) {log.AppendLine("FAIL "+ex);failed++;}
        finally {try{Directory.Delete(scratch,true);}catch(IOException){}}
        log.AppendLine(failed==0?"All passed.":$"{failed} failed.");
        File.WriteAllText(Path.Combine(output,"smoke-result.txt"),log.ToString());
        Console.Write(log.ToString());
        Environment.ExitCode=failed==0?0:1;
        form.Close();
    }
    /// <summary>Intel HEX のレコード1行。</summary>
    internal static string Record(int type,int address,byte[] data) {
        var r=new List<byte>{(byte)data.Length,(byte)(address>>8),(byte)address,(byte)type};r.AddRange(data);
        byte sum=0;foreach(byte b in r)sum+=b;
        return ":"+Convert.ToHexString(r.ToArray())+((byte)-sum).ToString("X2");
    }
}

// `PC-G850 --manual-shots <rom> <folder> [ja|en] [Light|Dark]`: the pictures the Windows program makes for the HTML manual
// and the README, with the same names, made with this program's windows: the main window, the LCD, the case-only and
// screen-only views, the text I/O, display and controller windows, the right-click menu, the debugger, the BIN windows,
// the machine-code area, the 11-pin SIO, the new-version notice and the settings. The pictures show what the ROM draws,
// so they stay in the folder given.
// HTML のマニュアルと README 用の画像を、このプログラムの窓で撮る（Windows 版の --manual-shots と同じ名前）。ROM が描いたものが入るので、指定したフォルダに置く。
/// <summary>マニュアル用の画像を撮る。</summary>
internal static class ManualShots
{
    /// <summary>画像を撮る。終わったら manual-shots.txt に OK（失敗なら理由）を書き、メインウィンドウを閉じる。</summary>
    internal static async Task Run(MainWindow form,string output) {
        Directory.CreateDirectory(output);
        string scratch=Path.Combine(Path.GetTempPath(),"pcg850-manual-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try {
            var core=form.TestCore;
            form.Width=1180;form.Height=725;await Task.Delay(300);
            async Task Settle(){form.TestClearNotice();await Task.Delay(400);}
            async Task Take(TopLevel w,string name){await Task.Delay(400);using var b=Shot.Picture(w);b.Save(Path.Combine(output,name+".png"),PngBitmapEncoderOptions.Default);}
            async Task Lcd(string name) {
                await Task.Delay(400);
                using var whole=Shot.Picture(form);
                using var part=Shot.Lcd(form,whole,1)??throw new InvalidOperationException("The LCD is not in the window.");
                part.Save(Path.Combine(output,name+".png"),PngBitmapEncoderOptions.Default);
            }
            // A new view takes the window manager a while (MainWindow.Settle).
            // 表示を変えたら、ウィンドウが落ち着くまで待つ。
            async Task View(string name){form.TestView(name);await Task.Delay(900);await Settle();}
            form.TestSettle(1.5);await Settle();
            await Lcd("lcd-memory-clear");
            form.TestTap("Y");form.TestSettle(1);
            if((core.Symbols&1)==0){form.TestTap("BASIC");form.TestSettle(1);}
            form.TestTap("CLS");form.TestSettle(0.5);
            // The LCD's darkness is the share of the time a dot was lit since it was last drawn. TestPaste draws once, after
            // all the typing, so the text typed would come out grey; draw again after a still while, short enough that the
            // blinking cursor is caught on or off, not grey.
            // 液晶の濃さは前に描いてからの点いていた時間の割合。TestPaste は打ち終わりに 1 回だけ描くので、打った字が灰色になる。
            // 止まったあとで描き直す（点滅するカーソルが灰色にならないよう、最後は短く）。
            form.TestPaste("PRINT 1+2\n");form.TestSettle(0.5);form.TestSettle(0.1);await Settle();
            await Lcd("lcd-run");await Take(form,"main-g850v");
            // The case-only and screen-only views (double-click on the case), and the windows the README shows.
            // 本体だけ・画面だけの表示（本体のダブルクリック）と、README に載せるウィンドウ。
            await View("Body");await Take(form,"window-body");
            await View("Screen");await Take(form,"window-screen");
            await View("Normal");
            var text=form.TestWindow("text");await Take(text,"text-transfer");text.Close();
            var display=form.TestWindow("display");await Take(display,"display");display.Close();
            // The controller window: an Xbox pad drawn as if plugged in, with A held, so the picture, the pressed line and
            // the table's row all light (as in PockeCom_PC-E500).
            // コントローラー：Xbox のパッドをつながっているものとして描き、A を押して、絵・押しているボタン・表の行を光らせる。
            {
                var pad=(PadWindow)form.TestWindow("controller");await Task.Delay(300);
                pad.TestShow(new PadDevice("xinput:0",L.T("Xbox コントローラー","Xbox controller"),PadKind.XInput,0));pad.TestPress(new PadAxes(),"A");
                await Take(pad,"controller");pad.Close();
            }
            // Machine code with a message before it, loaded and run (its entry guessed).
            // 文字列のあとにコードがある機械語を、読み込んで実行する（入口は推定）。
            byte[] code=[(byte)'H',(byte)'E',(byte)'L',(byte)'L',(byte)'O',0x21,0x00,0x01,0x06,0x05,0x11,0x00,0x00,0xcd,0xf1,0xbf,0xc9];
            string bin=Path.Combine(scratch,"hello.bin");File.WriteAllBytes(bin,code);
            form.TestTap("CLS");await form.TestLoad(bin,true,0x100);form.TestSettle(3);await Settle();
            await Lcd("lcd-machine-code");
            // The right-click menu is a window of its own (a popup).
            // 右クリックのメニューは、それだけのウィンドウ（ポップアップ）になる。
            var menu=form.TestOpenMenu();await Task.Delay(300);
            if(TopLevel.GetTopLevel(menu) is not {} popup || popup==form)throw new InvalidOperationException("The right-click menu did not open in a popup.");
            await Take(popup,"context-menu");menu.Close();
            var debugger=(DebugWindow)form.TestWindow("debug");await Task.Delay(500);
            debugger.Memory.Jump(0x100);debugger.Render();await Take(debugger,"debugger");
            // The files by name alone (the folder is the scratch one): no path of this PC in the pictures.
            // ファイルは名前だけで見せる（フォルダは一時フォルダ）。この PC のパスを画像に入れない。
            string here=Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(scratch);
            try {
                File.WriteAllBytes("PROGRAM.HEX",BinaryTransfer.Save(core,0x100,code.Length,true));
                var load=new BinWindow(()=>core,false,0x100);load.Show(form);load.TestSet("PROGRAM.HEX","0100",true);await Take(load,"bin-load");load.Close();
                var save=new BinWindow(()=>core,true,0x100);save.Show(form);save.TestSet("0100.hex","0100",true,"11");await Take(save,"bin-save");save.Close();
            } finally {Directory.SetCurrentDirectory(here);}
            debugger.Close();
            var ml=(MachineCodeWindow)form.TestWindow("machine-code");ml.TestSet(0x400);await Take(ml,"machine-code");ml.Close();
            // The SIO window after the machine has sent a line.
            form.TestSio(true);
            core.Basic.Load(core,"10 OPEN \"COM:\":PRINT #1,\"HELLO PC\":CLOSE\n");
            form.TestPaste("RUN\n");form.TestSettle(4);
            var sio=(SioWindow)form.TestWindow("sio");await Task.Delay(300);sio.TestRefresh();await Take(sio,"sio");sio.Close();
            form.TestSio(false);
            // The CE-126P's paper after a line and a listing.
            // CE-126P の紙（1 行の印字と、プログラムの一覧）。
            core.Basic.Load(core,"10 FOR I=1 TO 3\n20 LPRINT I;I*I\n30 NEXT I\n");
            form.TestTap("CLS");foreach(string line in (string[])["LPRINT \"HELLO\"\n","LLIST\n","RUN\n"]){form.TestPaste(line);form.TestSettle(3);}
            var printer=(PrinterWindow)form.TestWindow("printer");printer.TestRender();await Take(printer,"printer");printer.Close();
            // The new-version notice, for a release one past this one, as most see it: the installed copy, with Install.
            // Nothing of the ROM is in it.
            // 新しい版のお知らせ（今の版の次の版）。多くの人が見るインストール版の形（「インストール」あり）。ROM のものは写らない。
            var next=new Version(UpdateCheck.Current.Major,UpdateCheck.Current.Minor,UpdateCheck.Current.Build+1);
            var sample=new Release(next,"v"+next,"PC-G850 Emulator "+next,UpdateCheck.Releases,L.T("## 変更点\r\n- （リリースの本文がここに表示されます）","## Changes\r\n- (the release notes show here)"));
            var update=new UpdateWindow(sample,UpdateWay.Installer);update.Show(form);await Take(update,"update");update.Close();
            // The Settings window (with its Load program card).
            // 設定のウィンドウ（プログラム読込の欄を含む）。
            var settings=form.TestWindow("settings");await Take(settings,"settings");settings.Close();
            File.WriteAllText(Path.Combine(output,"manual-shots.txt"),"OK\n");
        } catch(Exception ex) {File.WriteAllText(Path.Combine(output,"manual-shots.txt"),ex.ToString());Environment.ExitCode=1;}
        finally {try{Directory.Delete(scratch,true);}catch(IOException){}}
        form.Close();
    }
}
