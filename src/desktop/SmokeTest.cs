// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/desktop/SmokeTest.cs (2026-12-02): the same way of testing (the real
// window and a ROM, results in smoke-result.txt), with the checks of the PC-G850 emulator's loading, transfer
// and debugging. ROM output stays in the output folder given (a temporary one): nothing of it goes in the repository.
// The installer's marker and new-version checks were added after the E500's (2026-12-04): offline, as there.
using System.Text;
namespace PokeCom;

/// <summary>
/// 自動テスト（PC-G850.exe --smoke-test ROM 出力先）。実際のウィンドウと ROM を動かして、
/// 起動、プログラム読込（機械語の CALL する番地の推定）、機械語の領域、デバッグ（メモリマップ、BIN・Intel HEX の書込み・書出し）、
/// 11 ピンの SIO（本体から PC、PC から本体）を確かめ、結果を出力先の smoke-result.txt に書く。失敗したら終了コード 1。
/// </summary>
internal static class SmokeTest
{
    /// <summary>テストを実行する。</summary>
    /// <param name="rom">ROM ファイル（PC-G850 系）</param>
    /// <param name="output">結果を書くフォルダ（一時フォルダにする。ROM の画面を含む）</param>
    internal static void Run(string rom,string output)
    {
        L.Set("ja");
        Directory.CreateDirectory(output);
        var log=new StringBuilder();
        string scratch=Path.Combine(Path.GetTempPath(),"pcg850-smoke-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        int failed=0;
        void Check(string name,bool ok,string detail=""){log.AppendLine($"{(ok?"OK  ":"FAIL")} {name}{(detail.Length>0?" — "+detail:"")}");if(!ok)failed++;}
        try {
            using var form=new MainForm(rom,testing:true){StartPosition=FormStartPosition.Manual,Location=new Point(-3000,0),ShowInTaskbar=false};
            form.CreateControl();form.Show();Application.DoEvents();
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
            string said=form.TestLoad(bin,true,0x100);form.TestSettle(3);
            Check("Load program: BIN reserved, guessed and CALLed",said.Contains("0100",StringComparison.Ordinal) && MachineCodeArea.End(core)>0x110 && Screen().Contains("SMOKE",StringComparison.Ordinal),said+" / "+Screen().Replace("\n"," / "));
            // "Run after loading" by kind (the Settings window): with CALL off the code goes in but is not run.
            // 「読み込んだら実行する」の種類ごとの設定：CALL を切ると、書き込むが実行しない。
            form.TestSettings(s=>s with{LoadCallCode=false});
            form.TestTap("CLS");form.TestSettle(0.5);
            said=form.TestLoad(bin,true,0x100);form.TestSettle(3);
            Check("Load program: CALL off in the settings",!Screen().Contains("SMOKE",StringComparison.Ordinal) && core.Dump(0x100,code.Length).SequenceEqual(code),said+" / "+Screen().Replace("\n"," / "));
            form.TestSettings(s=>s with{LoadCallCode=true});
            // The settings are kept: saved and read back; a file from before has them all on.
            // 設定は残る：書いて読み直せる。前の版のファイルでは、どれも入。
            string kept=Path.Combine(scratch,"settings.json");(new HardwareSettings() with{LoadCallCode=false,LoadAskCall=false}).Save(kept);
            var back=HardwareSettings.Load(kept);
            File.WriteAllText(kept,"{\"LoadRun\":true}");var older=HardwareSettings.Load(kept);
            Check("Settings: load-and-run items kept",!back.LoadCallCode && !back.LoadAskCall && back.LoadRunBasic && older.LoadRun && older.LoadRunBasic && older.LoadCallCode && older.LoadAskCall && older.LoadRunSource);
            // An Intel HEX with a start address (05) is sure.
            string Record(int type,int address,byte[] data){var r=new List<byte>{(byte)data.Length,(byte)(address>>8),(byte)address,(byte)type};r.AddRange(data);byte sum=0;foreach(byte b in r)sum+=b;return ":"+Convert.ToHexString(r.ToArray())+((byte)-sum).ToString("X2");}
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
            using(var dialog=(MachineCodeDialog)form.TestWindow("machine-code")){dialog.TestSet(0x300);Application.DoEvents();dialog.TestClose();}
            Check("Machine-code area window opens",true);

            // ---- the debugger: the map, and BIN / Intel HEX out and back ----
            var debugger=(DebugDialog)form.TestWindow("debug");debugger.Render();
            Check("Debugger renders",true);
            Check("Sub-windows show the program's icon",ThemedForm.AppIcon is not null && ReferenceEquals(debugger.Icon,ThemedForm.AppIcon) && ReferenceEquals(form.Icon,ThemedForm.AppIcon));
            string hexFile=Path.Combine(scratch,"0100.hex");
            File.WriteAllBytes(hexFile,BinaryTransfer.Save(core,0x100,code.Length,true));
            core.Write(0x100,new byte[code.Length]);
            using(var load=new BinaryTransferDialog(()=>core,false,0x100)){load.Show(form);load.TestSet(hexFile,"0100",true);load.TestRun();}
            Check("Debugger: Intel HEX saved and loaded back",core.Dump(0x100,code.Length).SequenceEqual(code));
            string binFile=Path.Combine(scratch,"7000.bin");
            using(var save=new BinaryTransferDialog(()=>core,true,0x100)){save.Show(form);save.TestSet(binFile,"0100",false,code.Length.ToString("X"));save.TestRun();}
            Check("Debugger: BIN saved",File.Exists(binFile) && File.ReadAllBytes(binFile).SequenceEqual(code));
            // Editing in the memory view: two hex digits write one byte of RAM; ROM is refused; the IME is kept off.
            // メモリの欄の書き換え：16 進 2 桁で RAM の 1 バイトを書く。ROM は書かない。日本語入力はオフ。
            core.Write(0x6100,[0x00,0x00]);
            debugger.Memory.Jump(0x6100);
            debugger.Memory.TestKey(Keys.A);debugger.Memory.TestKey(Keys.D5);debugger.Memory.TestKey(Keys.NumPad3);debugger.Memory.TestKey(Keys.C);
            Check("Debugger: memory edited by hex keys",core.Dump(0x6100,2).SequenceEqual(new byte[]{0xa5,0x3c}) && debugger.Memory.Caret==0x6102,Convert.ToHexString(core.Dump(0x6100,2)));
            byte romByte=core.Dump(0x8000,1)[0];
            debugger.Memory.Jump(0x8000);debugger.Memory.TestKey(Keys.D1);debugger.Memory.TestKey(Keys.D2);
            Check("Debugger: ROM is not edited",core.Dump(0x8000,1)[0]==romByte);
            Check("Debugger: the IME is off in the memory view",debugger.Memory.ImeMode==ImeMode.Disable);
            debugger.Close();

            // ---- files dropped on the window: only the kinds known; a state is loaded ----
            // ---- ウィンドウに落としたファイル：知っている種類だけ。状態は読み込む ----
            string Refused(string path){try{form.DropFile(path);return "";}catch(InvalidDataException ex){return ex.Message;}}
            string image=Path.Combine(scratch,"picture.png");File.WriteAllBytes(image,[0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a,0,0,0,0x0d]);
            Check("Drop: an image is refused",Refused(image).Length>0);
            string notText=Path.Combine(scratch,"data.txt");File.WriteAllBytes(notText,[0x41,0x00,0x42,0x03]);
            Check("Drop: a .txt that is not text is refused",Refused(notText).Length>0);
            string state=Path.Combine(scratch,"drop.g850state");core.Write(0x6200,[0x11]);core.Save(state);core.Write(0x6200,[0x77]);
            string loaded=form.DropFile(state);
            Check("Drop: a state is loaded",core.Dump(0x6200,1)[0]==0x11,loaded);

            // ---- the 11-pin SIO ----
            form.TestSio(true);
            Check("SIO: plugged in",core.SioConnected && form.TestStatus.Contains("SIO 接続中",StringComparison.Ordinal),form.TestStatus);
            core.Basic.Load(core,"10 OPEN \"COM:\":PRINT #1,\"HELLO SIO\":CLOSE\n");
            form.TestPaste("RUN\n");form.TestSettle(4);
            string got=Encoding.ASCII.GetString(form.TestSioReceived.ToArray());
            Check("SIO: machine → PC (OPEN \"COM:\", PRINT #1)",got.Contains("HELLO SIO\r\n",StringComparison.Ordinal),got.Replace("\r","\\r").Replace("\n","\\n"));
            using(var sio=(SioDialog)form.TestWindow("sio")){sio.TestRefresh();Check("SIO window shows it",sio.TestReceived.Contains("HELLO SIO",StringComparison.Ordinal));sio.Close();}
            // PC → machine: the monitor's R takes an Intel HEX.
            byte[] data=[0x3e,0x41,0xc9,0x12,0x34];
            core.SioSend(Encoding.ASCII.GetBytes(Record(0,0x6000,data)+"\r\n:00000001FF\r\n\x1a"));
            form.TestPaste("MON\n");form.TestPaste("R\n");form.TestSettle(6);
            Check("SIO: PC → machine (monitor R, Intel HEX)",core.Dump(0x6000,data.Length).SequenceEqual(data) && Screen().Contains("6000-6004",StringComparison.Ordinal),Screen().Replace("\n"," / "));
            form.TestTap("BASIC");form.TestSettle(1);
            form.TestSio(false);

            // ---- the installer's marker and new versions (made after the E500's smoke test, 2026-12-04; offline) ----
            // ---- インストーラーの目印と新しい版（PC-E500 の試験に合わせた。ネットにはつながない） ----
            {
                // A zip copy keeps its data beside itself; an installed one (the marker) per user.
                string program=Path.Combine(scratch,"program"),local=Path.Combine(scratch,"local");
                Directory.CreateDirectory(program);
                bool zipCopy=!AppFolders.IsInstalled(program) && AppFolders.Data(program,local)==program;
                File.WriteAllText(Path.Combine(program,AppFolders.Marker),"");
                string perUser=AppFolders.Data(program,local);
                Check("Installer marker: data per user",zipCopy && AppFolders.IsInstalled(program) && perUser==Path.Combine(local,"PockeComG850") && AppFolders.Marker=="PockeComG850.installed",perUser);
                // This build itself: run from an installed copy, its data is per user.
                string dataRoot=AppFolders.Installed?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PockeComG850"):AppFolders.Program();
                Check("Data folder of this build",Path.TrimEndingDirectorySeparator(form.TestRoot)==Path.TrimEndingDirectorySeparator(dataRoot),$"{form.TestRoot} / {dataRoot} (installed: {AppFolders.Installed})");
            }
            Check("Title names the version",form.Text.EndsWith(" Emulator v"+UpdateCheck.Current+" | PokeComG850",StringComparison.Ordinal) && form.Text==MainForm.Title(form.Text.Split(' ')[0]),form.Text);
            {
                string Answer(string tag,string url="https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases/tag/TAG",bool pre=false)=>
                    $$"""{"tag_name":"{{tag}}","name":"PC-G850 Emulator","html_url":"{{url.Replace("TAG",tag)}}","prerelease":{{(pre?"true":"false")}},"draft":false,"body":"## Changes\n- one"}""";
                var newer=UpdateCheck.Parse(Answer("v99.1.2"));
                // The notes come with Windows line breaks, for the text box.
                Check("Update: a newer release is read",newer is not null && newer.Version==new Version(99,1,2) && UpdateCheck.IsNewer(newer) && newer.Notes.Contains("## Changes\r\n- one",StringComparison.Ordinal) && newer.Url.EndsWith("/v99.1.2",StringComparison.Ordinal),newer?.ToString()??"null");
                var same=UpdateCheck.Parse(Answer("v"+UpdateCheck.Current));
                Check("Update: this version, a prerelease or a tag that is no version is no update",same is not null && !UpdateCheck.IsNewer(same) && UpdateCheck.Parse(Answer("v99.0.0",pre:true)) is null && UpdateCheck.Parse(Answer("nightly")) is null);
                Check("Update: only this repository's release page is opened",UpdateCheck.Releases=="https://github.com/litchi-gh/pc-g850_emulator_pockecom/releases" && UpdateCheck.Parse(Answer("v99.0.0","https://example.com/TAG"))!.Url==UpdateCheck.Releases);
                // Dot segments are no way out of the repository either.
                Check("Update: no other repository through ../",UpdateCheck.Parse(Answer("v99.0.0",UpdateCheck.Releases+"/../../../other/repo/releases"))!.Url==UpdateCheck.Releases);
                Check("Update: nothing announced before a check",!form.TestUpdateNotice.Visible && !form.TestUpdateNotice.InMenu);
                form.TestShowUpdate(newer!);Application.DoEvents();
                var notice=form.TestUpdateNotice;
                Check("Update: announced on the toolbar and in the menu",notice.Visible && notice.InMenu && notice.Text.Contains("v99.1.2",StringComparison.Ordinal),notice.ToString());
                static IEnumerable<Control> Inside(Control c)=>c.Controls.Cast<Control>().SelectMany(x=>Inside(x).Prepend(x));
                using(var installed=new UpdateDialog(newer!,UpdateWay.Installer)){installed.StartPosition=FormStartPosition.CenterScreen;installed.Show(form);Application.DoEvents();
                    Check("Update: the installed copy is told of the -setup.exe",Inside(installed).Any(c=>c is Label && c.Text.Contains("setup.exe",StringComparison.Ordinal)));
                    Check("Update: the installed copy has Install",Inside(installed).Any(c=>c is Button && c.Text==L.T("インストール","Install")));
                    installed.Close();}
                using(var zip=new UpdateDialog(newer!)){zip.Show(form);Application.DoEvents();
                    Check("Update: the zip copy does not offer to install, and names PC-G850.exe",!Inside(zip).Any(c=>c is Button && c.Text==L.T("インストール","Install")) && Inside(zip).Any(c=>c is Label && c.Text.Contains("PC-G850.exe",StringComparison.Ordinal)));
                    zip.Close();}
                // Release files: only this repository's downloads, with GitHub's SHA-256.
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
                Check("Update: a tag with a path in it is not taken",UpdateCheck.Parse(Answer("v1.2.3/../../main")) is null);
                string sums=$"{hash} *PC-G850-Emulator-99.1.2-win-x64.zip\n{new string('b',64)} *PC-G850-Emulator-99.1.2-linux-x64.tar.gz\n";
                Check("Update: the SHA-256 list is read",UpdateCheck.HashIn("PC-G850-Emulator-99.1.2-linux-x64.tar.gz",sums)==new string('b',64) && UpdateCheck.HashIn("other.zip",sums) is null);
                // A download is kept only when its size and SHA-256 match.
                string folder=Path.Combine(scratch,"update");Directory.CreateDirectory(folder);
                byte[] content="hello"u8.ToArray();string good=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)).ToLowerInvariant();
                string target=Path.Combine(folder,"x.bin");
                Task.Run(()=>UpdateCheck.SaveVerified(new MemoryStream(content),content.Length,good,target,null,CancellationToken.None)).GetAwaiter().GetResult();
                Check("Update: a matching download is kept",File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(content));
                foreach(var (size,sha) in new[]{(5L,new string('0',64)),(6L,good)}) {
                    string bad=Path.Combine(folder,"bad.bin");bool refused=false;
                    try{Task.Run(()=>UpdateCheck.SaveVerified(new MemoryStream(content),size,sha,bad,null,CancellationToken.None)).GetAwaiter().GetResult();}
                    catch(InvalidDataException){refused=true;}
                    Check($"Update: a download that does not match is refused and removed (size {size})",refused && !File.Exists(bad) && !File.Exists(bad+".part"));
                }
                // Installer only for the installed copy that is this program; a source build never updates itself.
                string copy=Path.Combine(folder,"program");Directory.CreateDirectory(copy);
                var zipWay=UpdateCheck.Way(r,copy,copy);
                File.WriteAllText(Path.Combine(copy,AppFolders.Marker),"");
                Check("Update: the way to update (zip page, installed installer, other process or no setup page)",zipWay==UpdateWay.Page && UpdateCheck.Way(r,copy,copy)==UpdateWay.Installer && UpdateCheck.Way(r,copy,folder)==UpdateWay.Page && UpdateCheck.Way(newer!,copy,copy)==UpdateWay.Page,zipWay.ToString());
                // A new download folder each time, for this user only, under the PC-G850's own name.
                string made=UpdateCheck.NewDownloadFolder();
                Check("Update: download folder",Path.GetFileName(made).StartsWith("PockeComG850-update-",StringComparison.Ordinal) && Directory.Exists(made),made);
                try{Directory.Delete(made,true);}catch(IOException){}
                using(var dialog=new UpdateDialog(newer!)){dialog.StartPosition=FormStartPosition.CenterScreen;dialog.Show(form);Application.DoEvents();
                    using var bitmap=new Bitmap(dialog.Width,dialog.Height);dialog.DrawToBitmap(bitmap,new Rectangle(0,0,dialog.Width,dialog.Height));bitmap.Save(Path.Combine(output,"update.png"));dialog.Close();}
                // Skipped, it stays quiet on the next automatic check.
                form.TestSkipUpdate();
                Check("Update: skipped, no longer announced",!form.TestUpdateNotice.Visible && !form.TestUpdateNotice.InMenu && form.TestCurrentSettings.SkippedUpdate=="v99.1.2");
                form.TestShowUpdate(newer!);
                Check("Update: a skipped version is not announced again",!form.TestUpdateNotice.Visible);
                // A check time in the future (a clock once wrong) is dropped, or it would hold off the daily check.
                string later=Path.Combine(scratch,"settings-future.json");
                (new HardwareSettings{UpdateCheckedAt=DateTime.UtcNow.AddYears(3)}).Save(later);
                Check("Settings: a check time in the future is dropped",HardwareSettings.Load(later).UpdateCheckedAt==default && HardwareSettings.Load(later).CheckUpdates);
            }

            // ---- the menu ----
            var items=form.TestMenu.Items.OfType<ToolStripMenuItem>().Select(i=>i.Text).ToList();
            Check("Menu: machine-code area and SIO",items.Contains("機械語の領域...") && items.Contains("11ピン通信（SIO）..."),string.Join(", ",items));
            Check("Menu: check for a new version",items.Contains("新しいバージョンを確認..."),string.Join(", ",items));

            // Give the machine-code area back.
            form.TestTap("CLS");form.TestSettle(0.3);
            form.ReserveMachineCode(0);form.TestSettle(3);
            Check("Machine-code area given back",MachineCodeArea.Read(core) is {Size:0});
        } catch(Exception ex) {log.AppendLine("FAIL "+ex);failed++;}
        finally {try{Directory.Delete(scratch,true);}catch(IOException){}}
        log.AppendLine(failed==0?"All passed.":$"{failed} failed.");
        File.WriteAllText(Path.Combine(output,"smoke-result.txt"),log.ToString());
        Environment.ExitCode=failed==0?0:1;
    }
}
