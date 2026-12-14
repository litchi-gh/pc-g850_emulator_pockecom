// SPDX-License-Identifier: GPL-2.0-or-later
// The Windows program's --shot (src/desktop/Shot.cs), for this program, with the same steps: `PC-G850 --shot ROM out.png
// [steps...]` runs the machine without the timer and without saving anything, follows the steps and writes the window as
// a picture, and the LCD three times as large beside it (out.lcd.png). The older form (--shot out.png with the ROM
// anywhere, and --script file) runs in real time: MainWindow.RunScript.
// Windows 版の --shot（src/desktop/Shot.cs）を、同じ手順でこのプログラム用にしたもの。タイマーなしで本体を動かし、何も保存しない。
// 手順のあとのウィンドウの絵と、液晶を 3 倍にした絵（out.lcd.png）を書く。前からの形（--shot out.png と --script）は MainWindow.RunScript。
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
namespace PokeCom;

// A step is "run:seconds", "tap:KEY", "type:text" (\n for Enter), "press:KEY" (drawn pressed), "model:PC-G850VS",
// "real" (the real LCD look), "screen" (screen only), "text" (prints the screen text), "resetpin" (the RESET hole),
// "view:Body" (the window's view), "afterimage" ("afterimage:real" for the real-like one), "flush" (one paint), "save:/load:FILE" (the state), "reset",
// "program:/programrun:FILE[@hex address]", "export:FILE", "sound:seconds", "ram:FILE".
/// <summary>確認用：エミュレータを動かし、手順のあとのウィンドウの絵を PNG に書く（設定や RAM は保存しない）。</summary>
internal static class Shot
{
    static Task<string> Load(MainWindow form,string arg,bool run) {
        int at=arg.LastIndexOf('@');
        return at<0?form.TestLoad(arg,run):form.TestLoad(arg[..at],run,Convert.ToInt32(arg[(at+1)..],16));
    }
    static double Seconds(string arg)=>double.Parse(arg,CultureInfo.InvariantCulture);
    /// <summary>窓の絵（見えている大きさ、画面の実際のピクセル）。</summary>
    internal static RenderTargetBitmap Picture(TopLevel w) {
        var size=new PixelSize(Math.Max(1,(int)(w.ClientSize.Width*w.RenderScaling)),Math.Max(1,(int)(w.ClientSize.Height*w.RenderScaling)));
        var bitmap=new RenderTargetBitmap(size,new Vector(96*w.RenderScaling,96*w.RenderScaling));
        bitmap.Render(w);return bitmap;
    }
    /// <summary>メインウィンドウの絵から液晶の所を切り出し、zoom 倍にする（ドットはぼかさない）。液晶が絵の外なら null。</summary>
    internal static RenderTargetBitmap? Lcd(MainWindow form,RenderTargetBitmap whole,int zoom) {
        double s=form.RenderScaling;var area=form.TestSurface.LcdArea;
        var at=form.TestSurface.TranslatePoint(area.TopLeft,form)??area.TopLeft;
        var part=new PixelRect((int)(at.X*s),(int)(at.Y*s),(int)(area.Width*s),(int)(area.Height*s)).Intersect(new PixelRect(whole.PixelSize));
        if(part.Width<=0 || part.Height<=0)return null;
        var crop=new RenderTargetBitmap(new PixelSize(part.Width*zoom,part.Height*zoom),new Vector(96,96));
        using(var g=crop.CreateDrawingContext())
        using(g.PushRenderOptions(new RenderOptions{BitmapInterpolationMode=BitmapInterpolationMode.None}))
            g.DrawImage(whole,new Rect(part.X,part.Y,part.Width,part.Height),new Rect(0,0,part.Width*zoom,part.Height*zoom));
        return crop;
    }
    /// <summary>手順を実行して絵を書き、メインウィンドウを閉じる。エラーは標準エラーに書き、終了コード 1。</summary>
    /// <param name="form">試験の起動のメインウィンドウ（ROM を開いたもの）</param>
    /// <param name="output">書く PNG</param>
    /// <param name="steps">手順</param>
    internal static async Task Run(MainWindow form,string output,string[] steps) {
        try {
            output=Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            string notes=Path.ChangeExtension(output,".txt");
            form.Width=1180;form.Height=725;await Task.Delay(300);
            form.TestRun(1.5);
            foreach(var step in steps) {
                int colon=step.IndexOf(':');string name=colon<0?step:step[..colon],arg=colon<0?"":step[(colon+1)..];
                var core=form.TestCore;
                switch(name) {
                case "run":form.TestRun(Seconds(arg));break;
                case "tap":form.TestTap(arg);break;
                case "type":form.TestPaste(arg.Replace("\\n","\n"));break;
                case "press":form.TestPressed(arg,true);break;
                case "model":form.TestModel(arg);break;
                case "real":form.TestSurface.SetLcd(true,LcdGlass.DefaultContrast);break;
                case "save":core.Save(arg);break;
                case "load":core.Load(arg);form.TestSurface.Redraw();break;
                case "reset":core.Reset();break;
                // resetpin: the RESET hole as the window presses it; view:Body|Screen|Normal ("screen" is view:Screen);
                // afterimage. A new view takes the window manager a while (MainWindow.Settle).
                // resetpin は画面の RESET 穴と同じ処理、view は表示のしかた（screen は view:Screen）、afterimage は残像を入れる。表示を変えたら落ち着くまで待つ。
                case "resetpin":form.TestResetPin();break;
                case "view":form.TestView(arg);await Task.Delay(900);break;
                case "screen":form.TestView("Screen");await Task.Delay(900);break;
                case "afterimage":form.TestAfterimage(true,arg=="real");break;
                // flush: one paint as the screen would do it.
                // flush は画面と同じ描画を 1 回させる。
                case "flush":using(Picture(form)){}break;
                case "program":Console.WriteLine(await Load(form,arg,false));break;
                // programrun:FILE loads and runs it; a BIN takes its address after @ (program:a.bin@100).
                // programrun:ファイル は読み込んで実行する。BIN は @ のあとに番地（program:a.bin@100）。
                case "programrun":Console.WriteLine(await Load(form,arg,true));break;
                case "export":Console.WriteLine(form.TestExport(arg));break;
                case "sound": {
                    double secs=Seconds(arg);
                    var (samples,cycles)=form.TestSound(secs);
                    File.AppendAllText(notes,$"[sound {secs}s: {samples} samples ({samples/secs:F1}/s), {cycles} cycles ({cycles/secs:F0}/s, clock {core.ClockHz})]\n");
                    break;
                }
                case "ram":File.WriteAllBytes(arg,core.InternalImage());break;
                case "text":
                    string shown=core.ScreenText()+$"\n[PC={core.Register(8):X4} off={core.Off} halt={core.Register(17)} iff1={core.Register(15)} sym={core.Symbols:X}]";
                    Console.WriteLine(shown);File.AppendAllText(notes,shown+"\n");break;
                default:throw new ArgumentException(L.T($"知らない手順です: {step}",$"Unknown step: {step}"));
                }
                await Task.Delay(10);
            }
            form.TestRun(0.2);await Task.Delay(300);
            using var whole=Picture(form);
            whole.Save(output,PngBitmapEncoderOptions.Default);
            // The glass alone, three times as large, beside it.
            // 液晶だけを 3 倍にした絵も横に書く。
            using var zoom=Lcd(form,whole,3);
            zoom?.Save(Path.ChangeExtension(output,".lcd.png"),PngBitmapEncoderOptions.Default);
        } catch(Exception ex) {Console.Error.WriteLine("PC-G850 --shot: "+ex.Message);Environment.ExitCode=1;}
        form.Close();
    }
}
