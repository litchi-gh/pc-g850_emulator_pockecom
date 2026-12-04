// SPDX-License-Identifier: GPL-2.0-or-later
// The Windows program's --smoke-test and --manual-shots (src/desktop/SmokeTest.cs, ManualShots.cs), for this program:
// the same steps and checks on the real window, results in smoke-result.txt or the pictures in the folder given.
// What the ROM draws stays in that folder (a temporary one): nothing of it goes in the repository or a package.
// Windows 版の --smoke-test と --manual-shots（src/desktop/SmokeTest.cs・ManualShots.cs）を、このプログラム用にしたもの。
// 手順と確かめることは同じ。ROM が描いたものは指定したフォルダ（一時フォルダ）に書き、リポジトリや配布物には入れない。
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
namespace PokeCom;

/// <summary>
/// 自動テスト（PC-G850 --smoke-test ROM 出力先）。実際のウィンドウと ROM を動かして、起動、プログラム読込（機械語の CALL する番地の推定）、
/// 機械語の領域、デバッグ（メモリマップ、BIN・Intel HEX の書込み・書出し）、11 ピンの SIO を確かめ、結果を出力先の smoke-result.txt に書く。失敗したら終了コード 1。
/// </summary>
internal static class SmokeTest
{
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

            // ---- machine code: a message, then the code that prints it (entry 0105h) ----
            // 機械語：文字列のあとに、それを出すコード（入口 0105h）。このテストのために書いたもの。
            byte[] code=[(byte)'S',(byte)'M',(byte)'O',(byte)'K',(byte)'E',0x21,0x00,0x01,0x06,0x05,0x11,0x00,0x00,0xcd,0xf1,0xbf,0xc9];
            var guess=EntryFinder.Find(code,0x100);
            Check("EntryFinder: the code after the message",guess.Addresses.Count>0 && guess.Addresses[0]==0x105,string.Join(" ",guess.Addresses.Select(a=>a.ToString("X4")))+" "+guess.Confidence);
            string bin=Path.Combine(scratch,"smoke.bin");File.WriteAllBytes(bin,code);
            string said=await form.TestLoad(bin,true,0x100);form.TestSettle(3);
            Check("Load program: BIN reserved, guessed and CALLed",said.Contains("0100",StringComparison.Ordinal) && MachineCodeArea.End(core)>0x110 && Screen().Contains("SMOKE",StringComparison.Ordinal),said+" / "+Screen().Replace("\n"," / "));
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

            // ---- the debugger: the map, and BIN / Intel HEX out and back ----
            var debugger=(DebugWindow)form.TestWindow("debug");await Task.Delay(500);debugger.Render();
            Check("Debugger renders",true);
            string hexFile=Path.Combine(scratch,"0100.hex");
            File.WriteAllBytes(hexFile,BinaryTransfer.Save(core,0x100,code.Length,true));
            core.Write(0x100,new byte[code.Length]);
            var load=new BinWindow(()=>core,false,0x100);load.Show(form);load.TestSet(hexFile,"0100",true);bool loaded=load.TestRun();load.Close();
            Check("Debugger: Intel HEX saved and loaded back",loaded && core.Dump(0x100,code.Length).SequenceEqual(code));
            string binFile=Path.Combine(scratch,"7000.bin");
            var save=new BinWindow(()=>core,true,0x100);save.Show(form);save.TestSet(binFile,"0100",false,code.Length.ToString("X"));save.TestRun();save.Close();
            Check("Debugger: BIN saved",File.Exists(binFile) && File.ReadAllBytes(binFile).SequenceEqual(code));
            debugger.Close();
            // A dropped state is loaded, as on Windows; a picture is not typed in.
            // 落とした状態ファイルは読み込む（Windows 版と同じ）。画像はキー入力にしない。
            string stateFile=Path.Combine(scratch,"drop.g850state");core.Save(stateFile);
            byte before=core.Dump(0x6200,1)[0];core.Write(0x6200,[(byte)(before^0xff)]);
            await form.Drop(stateFile);
            Check("Drop: a state is loaded",core.Dump(0x6200,1)[0]==before);
            string picture=Path.Combine(scratch,"drop.png");File.WriteAllBytes(picture,[0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a,0,0,0,0]);
            // On a test run a refusal goes to the standard error with exit code 1 (Try), so that is what is looked at.
            // 試験の起動では断りは標準エラーと終了コード 1 になる（Try）ので、それを見る。
            int exitCode=Environment.ExitCode;Environment.ExitCode=0;
            await form.Drop(picture);
            Check("Drop: a picture is refused",Environment.ExitCode==1);Environment.ExitCode=exitCode;

            // ---- the 11-pin SIO ----
            form.TestSio(true);
            Check("SIO: plugged in",core.SioConnected && form.TestStatus.Contains("SIO 接続中",StringComparison.Ordinal),form.TestStatus);
            core.Basic.Load(core,"10 OPEN \"COM:\":PRINT #1,\"HELLO SIO\":CLOSE\n");
            form.TestPaste("RUN\n");form.TestSettle(4);
            string got=Encoding.ASCII.GetString(form.TestSioReceived.ToArray());
            Check("SIO: machine → PC (OPEN \"COM:\", PRINT #1)",got.Contains("HELLO SIO\r\n",StringComparison.Ordinal),got.Replace("\r","\\r").Replace("\n","\\n"));
            var sio=(SioWindow)form.TestWindow("sio");await Task.Delay(300);sio.TestRefresh();
            Check("SIO window shows it",sio.TestReceived.Contains("HELLO SIO",StringComparison.Ordinal));sio.Close();
            // PC → machine: the monitor's R takes an Intel HEX.
            byte[] data=[0x3e,0x41,0xc9,0x12,0x34];
            core.SioSend(Encoding.ASCII.GetBytes(Record(0,0x6000,data)+"\r\n:00000001FF\r\n\x1a"));
            form.TestPaste("MON\n");form.TestPaste("R\n");form.TestSettle(6);
            Check("SIO: PC → machine (monitor R, Intel HEX)",core.Dump(0x6000,data.Length).SequenceEqual(data) && Screen().Contains("6000-6004",StringComparison.Ordinal),Screen().Replace("\n"," / "));
            form.TestTap("BASIC");form.TestSettle(1);
            form.TestSio(false);

            // ---- the menu ----
            var items=form.TestMenu();
            Check("Menu: machine-code area and SIO",items.Contains("機械語の領域...") && items.Contains("11ピン通信（SIO）..."),string.Join(", ",items));
            Check("Menu: check for a new version",items.Contains("新しいバージョンを確認..."),string.Join(", ",items));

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

// `PC-G850 --manual-shots <rom> <folder> [ja|en]`: the pictures the Windows program makes for the HTML manual, made with
// this program's windows. The pictures show what the ROM draws, so they stay in the folder given.
// HTML のマニュアル用の画像を、このプログラムの窓で撮る（Windows 版の --manual-shots と同じ名前）。ROM が描いたものが入るので、指定したフォルダに置く。
/// <summary>マニュアル用の画像を撮る。</summary>
internal static class ManualShots
{
    /// <summary>窓の絵（見えている大きさ、画面の実際のピクセル）。</summary>
    static RenderTargetBitmap Picture(Window w) {
        var size=new PixelSize(Math.Max(1,(int)(w.ClientSize.Width*w.RenderScaling)),Math.Max(1,(int)(w.ClientSize.Height*w.RenderScaling)));
        var bitmap=new RenderTargetBitmap(size,new Vector(96*w.RenderScaling,96*w.RenderScaling));
        bitmap.Render(w);return bitmap;
    }
    /// <summary>画像を撮る。終わったら manual-shots.txt に OK（失敗なら理由）を書き、メインウィンドウを閉じる。</summary>
    internal static async Task Run(MainWindow form,string output) {
        Directory.CreateDirectory(output);
        string scratch=Path.Combine(Path.GetTempPath(),"pcg850-manual-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try {
            var core=form.TestCore;
            async Task Settle(){form.TestClearNotice();await Task.Delay(400);}
            async Task Shot(Window w,string name){await Task.Delay(400);using var b=Picture(w);b.Save(Path.Combine(output,name+".png"),PngBitmapEncoderOptions.Default);}
            async Task Lcd(string name) {
                await Task.Delay(400);
                using var whole=Picture(form);
                double s=form.RenderScaling;var area=form.TestSurface.LcdArea;
                var at=form.TestSurface.TranslatePoint(area.TopLeft,form)??area.TopLeft;
                var part=new PixelRect((int)(at.X*s),(int)(at.Y*s),(int)(area.Width*s),(int)(area.Height*s)).Intersect(new PixelRect(whole.PixelSize));
                using var crop=new RenderTargetBitmap(part.Size,new Vector(96,96));
                using(var g=crop.CreateDrawingContext())g.DrawImage(whole,new Rect(part.X,part.Y,part.Width,part.Height),new Rect(0,0,part.Width,part.Height));
                crop.Save(Path.Combine(output,name+".png"),PngBitmapEncoderOptions.Default);
            }
            form.TestSettle(1.5);await Settle();
            await Lcd("lcd-memory-clear");
            form.TestTap("Y");form.TestSettle(1);
            if((core.Symbols&1)==0){form.TestTap("BASIC");form.TestSettle(1);}
            form.TestTap("CLS");form.TestSettle(0.5);
            form.TestPaste("PRINT 1+2\n");await Settle();
            await Lcd("lcd-run");await Shot(form,"main-g850v");
            // Machine code with a message before it, loaded and run (its entry guessed).
            // 文字列のあとにコードがある機械語を、読み込んで実行する（入口は推定）。
            byte[] code=[(byte)'H',(byte)'E',(byte)'L',(byte)'L',(byte)'O',0x21,0x00,0x01,0x06,0x05,0x11,0x00,0x00,0xcd,0xf1,0xbf,0xc9];
            string bin=Path.Combine(scratch,"hello.bin");File.WriteAllBytes(bin,code);
            form.TestTap("CLS");await form.TestLoad(bin,true,0x100);form.TestSettle(3);await Settle();
            await Lcd("lcd-machine-code");
            var debugger=(DebugWindow)form.TestWindow("debug");await Task.Delay(500);
            debugger.Memory.Jump(0x100);debugger.Render();await Shot(debugger,"debugger");
            // The files by name alone (the folder is the scratch one): no path of this PC in the pictures.
            // ファイルは名前だけで見せる（フォルダは一時フォルダ）。この PC のパスを画像に入れない。
            string here=Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(scratch);
            try {
                File.WriteAllBytes("PROGRAM.HEX",BinaryTransfer.Save(core,0x100,code.Length,true));
                var load=new BinWindow(()=>core,false,0x100);load.Show(form);load.TestSet("PROGRAM.HEX","0100",true);await Shot(load,"bin-load");load.Close();
                var save=new BinWindow(()=>core,true,0x100);save.Show(form);save.TestSet("0100.hex","0100",true,"11");await Shot(save,"bin-save");save.Close();
            } finally {Directory.SetCurrentDirectory(here);}
            debugger.Close();
            var ml=(MachineCodeWindow)form.TestWindow("machine-code");ml.TestSet(0x400);await Shot(ml,"machine-code");ml.Close();
            // The SIO window after the machine has sent a line.
            form.TestSio(true);
            core.Basic.Load(core,"10 OPEN \"COM:\":PRINT #1,\"HELLO PC\":CLOSE\n");
            form.TestPaste("RUN\n");form.TestSettle(4);
            var sio=(SioWindow)form.TestWindow("sio");await Task.Delay(300);sio.TestRefresh();await Shot(sio,"sio");sio.Close();
            form.TestSio(false);
            File.WriteAllText(Path.Combine(output,"manual-shots.txt"),"OK\n");
        } catch(Exception ex) {File.WriteAllText(Path.Combine(output,"manual-shots.txt"),ex.ToString());Environment.ExitCode=1;}
        finally {try{Directory.Delete(scratch,true);}catch(IOException){}}
        form.Close();
    }
}
