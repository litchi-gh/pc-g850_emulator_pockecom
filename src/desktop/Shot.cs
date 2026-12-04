// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

// --shot ROM out.png [steps...]: runs the machine without saving anything, follows the
// steps and writes the window as a picture. A step is "run:seconds", "tap:KEY",
// "type:text" (\n for Enter), "press:KEY" (drawn pressed), "model:PC-G850VS",
// "real" (the real LCD look), "screen" (screen only), "text" (prints the screen text),
// "resetpin" (the RESET hole), "view:Body" (the window's view), "afterimage", "flush" (one paint).
/// <summary>確認用：エミュレータを動かし、手順のあとのウィンドウの絵を PNG に書く（設定や RAM は保存しない）。</summary>
internal static class Shot
{
    static string Load(MainForm form,string arg,bool run) {
        int at=arg.LastIndexOf('@');
        return at<0?form.TestLoad(arg,run):form.TestLoad(arg[..at],run,Convert.ToInt32(arg[(at+1)..],16));
    }
    internal static void Run(string rom,string output,string[] steps) {
        L.Set("ja");
        output=Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var form=new MainForm(rom,testing:true){StartPosition=FormStartPosition.Manual,Location=new Point(-3000,0),ShowInTaskbar=false};
        form.ClientSize=new Size(1180,725);
        form.Show();Application.DoEvents();
        form.TestRun(1.5);
        foreach(var step in steps) {
            int colon=step.IndexOf(':');string name=colon<0?step:step[..colon],arg=colon<0?"":step[(colon+1)..];
            switch(name) {
            case "run":form.TestRun(double.Parse(arg,System.Globalization.CultureInfo.InvariantCulture));break;
            case "tap":form.TestTap(arg);break;
            case "type":form.TestPaste(arg.Replace("\\n","\n"));break;
            case "press":form.TestPressed(arg,true);break;
            case "model":form.TestSurface.SetModel(arg);break;
            case "real":form.TestSurface.SetLcd(true,LcdGlass.DefaultContrast);break;
            case "save":form.TestCore.Save(arg);break;
            case "load":form.TestCore.Load(arg);break;
            case "reset":form.TestCore.Reset();break;
            // resetpin: the RESET hole as the window presses it; view:Body|Screen|Normal; afterimage.
            // resetpin は画面の RESET 穴と同じ処理、view は表示のしかた、afterimage は残像を入れる。
            case "resetpin":form.TestResetPin();break;
            case "view":form.TestView(arg);break;
            case "afterimage":form.TestAfterimage(true);break;
            // flush: one paint as the screen would do it (the window is off screen, so none comes by itself);
            // a pressed or released key then patches the cached picture.
            // flush は画面と同じ描画を 1 回させる（ウィンドウが画面の外なので、自然には来ない）。押した・離したキーの所が描き直される。
            case "flush": {
                var s=form.TestSurface;using var b=new Bitmap(Math.Max(1,s.Width),Math.Max(1,s.Height));using var g=Graphics.FromImage(b);
                s.TestPaint(g,new Rectangle(0,0,b.Width,b.Height));break;
            }
            case "program":Console.WriteLine(Load(form,arg,false));break;
            // programrun:FILE loads and runs it; a BIN takes its address after @ (program:a.bin@100).
            // programrun:ファイル は読み込んで実行する。BIN は @ のあとに番地（program:a.bin@100）。
            case "programrun":Console.WriteLine(Load(form,arg,true));break;
            case "export":Console.WriteLine(form.TestExport(arg));break;
            case "sound": {
                double secs=double.Parse(arg,System.Globalization.CultureInfo.InvariantCulture);
                var (samples,cycles)=form.TestSound(secs);
                File.AppendAllText(Path.ChangeExtension(output,".txt"),$"[sound {secs}s: {samples} samples ({samples/secs:F1}/s), {cycles} cycles ({cycles/secs:F0}/s, clock {form.TestCore.ClockHz})]\n");
                break;
            }
            case "ram":File.WriteAllBytes(arg,form.TestCore.InternalImage());break;
            case "text":
                string shown=form.TestCore.ScreenText()+$"\n[PC={form.TestCore.Register(8):X4} off={form.TestCore.Off} halt={form.TestCore.Register(17)} iff1={form.TestCore.Register(15)} sym={form.TestCore.Symbols:X}]";
                Console.WriteLine(shown);File.AppendAllText(Path.ChangeExtension(output,".txt"),shown+"\n");break;
            }
            Application.DoEvents();
        }
        form.TestRun(0.2);Application.DoEvents();
        using var bitmap=new Bitmap(form.Width,form.Height);
        form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));
        bitmap.Save(output,System.Drawing.Imaging.ImageFormat.Png);
        // The glass alone, three times as large, beside it.
        var lcd=form.TestSurface.LcdArea();var origin=form.PointToClient(form.TestSurface.PointToScreen(Point.Empty));
        var offset=new Point(form.Width-form.ClientSize.Width,form.Height-form.ClientSize.Height);
        lcd.Offset(origin.X+offset.X/2,origin.Y+offset.Y-offset.X/2);
        lcd.Intersect(new Rectangle(0,0,bitmap.Width,bitmap.Height));
        if(lcd.Width>0 && lcd.Height>0) {
            using var zoom=new Bitmap(lcd.Width*3,lcd.Height*3);
            using(var g=Graphics.FromImage(zoom)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;g.DrawImage(bitmap,new Rectangle(0,0,zoom.Width,zoom.Height),lcd,GraphicsUnit.Pixel);}
            zoom.Save(Path.ChangeExtension(output,".lcd.png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
