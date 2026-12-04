// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/desktop/ManualShots.cs (2026-12-02), for the PC-G850 emulator.
using System.Drawing.Imaging;
namespace PokeCom;

// `PC-G850.exe --manual-shots <rom> <folder> [ja|en]` renders pictures for the HTML manual and the README
// (app/manual/images, app/manual/images-en): the main window, the LCD, the case-only and screen-only views,
// the text I/O, display and controller windows, the debugger with its map, the machine-code area, the BIN
// windows, the 11-pin SIO window, the new-version notice and the settings, each in a known state. It runs in
// testing mode, so the user's own state files are never read or written. The pictures show the emulator's
// screen (what the ROM draws on the LCD); the ROM file itself never goes into the repository or a package.
// HTML のマニュアルと README の画像を決まった状態で撮る（--manual-shots ROM 出力先 [ja|en]）。利用者の状態ファイルは読み書きしない。
// 画像はエミュレータの画面（ROM が液晶に描いたもの）。ROM のファイルそのものはリポジトリにも配布物にも入れない。
/// <summary>マニュアル用の画像を撮る。</summary>
internal static class ManualShots
{
    /// <summary>画像を撮る。</summary>
    /// <param name="rom">ROM ファイル（PC-G850 系）</param>
    /// <param name="output">画像を書くフォルダ</param>
    /// <param name="language">表示言語（ja か en）</param>
    internal static void Run(string rom,string output,string language="ja")
    {
        L.Set(language);
        Directory.CreateDirectory(output);
        string scratch=Path.Combine(Path.GetTempPath(),"pcg850-manual-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try {
            using var form=new MainForm(rom,testing:true){StartPosition=FormStartPosition.Manual,Location=new Point(-3000,0),ShowInTaskbar=false};
            form.ClientSize=new Size(1180,725);
            form.CreateControl();form.Show();Application.DoEvents();
            var core=form.TestCore;
            void Settle(){form.TestClearNotice();Application.DoEvents();}
            void Shot(Control window,string name) {
                Application.DoEvents();
                using var bitmap=new Bitmap(window.Width,window.Height);
                window.DrawToBitmap(bitmap,new Rectangle(0,0,window.Width,window.Height));
                bitmap.Save(Path.Combine(output,name+".png"),ImageFormat.Png);
            }
            void Lcd(string name) {
                Application.DoEvents();
                using var bitmap=new Bitmap(form.Width,form.Height);
                form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));
                var lcd=form.TestSurface.LcdArea();var p=form.TestSurface.PointToScreen(lcd.Location);
                var area=Rectangle.Intersect(new Rectangle(p.X-form.Left,p.Y-form.Top,lcd.Width,lcd.Height),new Rectangle(0,0,bitmap.Width,bitmap.Height));
                using var part=bitmap.Clone(area,bitmap.PixelFormat);
                part.Save(Path.Combine(output,name+".png"),ImageFormat.Png);
            }
            form.TestSettle(1.5);Settle();
            Lcd("lcd-memory-clear");
            form.TestTap("Y");form.TestSettle(1);
            if((core.Symbols&1)==0){form.TestTap("BASIC");form.TestSettle(1);}
            form.TestTap("CLS");form.TestSettle(0.5);
            form.TestPaste("PRINT 1+2\n");Settle();
            Lcd("lcd-run");Shot(form,"main-g850v");
            // The case-only and screen-only views (double-click on the case), and the windows the README shows.
            // 本体だけ・画面だけの表示（本体のダブルクリック）と、README に載せるウィンドウ。
            form.TestView("Body");Settle();Shot(form,"window-body");
            form.TestView("Screen");Settle();Shot(form,"window-screen");
            form.TestView("Normal");Settle();
            var text=form.TestWindow("text");Shot(text,"text-transfer");text.Close();
            var display=form.TestWindow("display");Shot(display,"display");display.Close();
            var pad=form.TestWindow("controller");Shot(pad,"controller");pad.Close();
            // Machine code with a message before it, loaded and run (its entry guessed).
            // 文字列のあとにコードがある機械語を、読み込んで実行する（入口は推定）。
            byte[] code=[(byte)'H',(byte)'E',(byte)'L',(byte)'L',(byte)'O',0x21,0x00,0x01,0x06,0x05,0x11,0x00,0x00,0xcd,0xf1,0xbf,0xc9];
            string bin=Path.Combine(scratch,"hello.bin");File.WriteAllBytes(bin,code);
            form.TestTap("CLS");form.TestLoad(bin,true,0x100);form.TestSettle(3);Settle();
            Lcd("lcd-machine-code");
            var menu=form.TestMenu;menu.Show(form.TestSurface,new Point(40,40));Shot(menu,"context-menu");menu.Close();
            var debugger=(DebugDialog)form.TestWindow("debug");
            debugger.Memory.Jump(0x100);debugger.Render();Shot(debugger,"debugger");
            // The files by name alone (the folder is the scratch one): no path of this PC in the pictures.
            // ファイルは名前だけで見せる（フォルダは一時フォルダ）。この PC のパスを画像に入れない。
            string here=Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(scratch);
            try {
                File.WriteAllBytes("PROGRAM.HEX",BinaryTransfer.Save(core,0x100,code.Length,true));
                using(var load=new BinaryTransferDialog(()=>core,false,0x100)) {
                    load.StartPosition=FormStartPosition.CenterScreen;load.Show(form);load.TestSet("PROGRAM.HEX","0100",true);Shot(load,"bin-load");load.Close();
                }
                using(var save=new BinaryTransferDialog(()=>core,true,0x100)) {
                    save.StartPosition=FormStartPosition.CenterScreen;save.Show(form);save.TestSet("0100.hex","0100",true,"11");Shot(save,"bin-save");save.Close();
                }
            } finally {Directory.SetCurrentDirectory(here);}
            debugger.Close();
            var ml=(MachineCodeDialog)form.TestWindow("machine-code");ml.TestSet(0x400);Shot(ml,"machine-code");ml.Close();
            // The SIO window after the machine has sent a line.
            form.TestSio(true);
            core.Basic.Load(core,"10 OPEN \"COM:\":PRINT #1,\"HELLO PC\":CLOSE\n");
            form.TestPaste("RUN\n");form.TestSettle(4);
            var sio=(SioDialog)form.TestWindow("sio");sio.TestRefresh();Shot(sio,"sio");sio.Close();
            form.TestSio(false);
            // The new-version notice, for a release one past this one, as most see it: the installed copy, with Install
            // (made after the E500's ManualShots.cs, 2026-12-04). Nothing of the ROM is in it.
            // 新しい版のお知らせ（今の版の次の版）。多くの人が見るインストール版の形（「インストール」あり）。ROM のものは写らない。
            var next=new Version(UpdateCheck.Current.Major,UpdateCheck.Current.Minor,UpdateCheck.Current.Build+1);
            var sample=new Release(next,"v"+next,"PC-G850 Emulator "+next,UpdateCheck.Releases,L.T("## 変更点\r\n- （リリースの本文がここに表示されます）","## Changes\r\n- (the release notes show here)"));
            using(var update=new UpdateDialog(sample,UpdateWay.Installer)){update.StartPosition=FormStartPosition.CenterScreen;update.Show(form);Shot(update,"update");update.Close();}
            // The Settings window (with its Load program card).
            // 設定のウィンドウ（プログラム読込の欄を含む）。
            var hardware=form.TestWindow("hardware");Shot(hardware,"settings");hardware.Close();
            File.WriteAllText(Path.Combine(output,"manual-shots.txt"),"OK\n");
        } catch(Exception ex) {File.WriteAllText(Path.Combine(output,"manual-shots.txt"),ex.ToString());Environment.ExitCode=1;}
        finally {try{Directory.Delete(scratch,true);}catch(IOException){}}
    }
}
