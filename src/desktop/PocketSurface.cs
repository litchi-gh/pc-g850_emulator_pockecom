// SPDX-License-Identifier: GPL-2.0-or-later
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PokeCom;
using Key=PocketLayout.Key;

// Coordinates use a 400-high device space, 834 wide (PocketLayout).
/// <summary>
/// 本体の絵（ケース・キー・LCD・表示シンボル）を描き、キーのクリックを知らせるコントロール。
/// 座標は高さ400・幅834の仮想の座標（PocketLayout）。ウィンドウの大きさに合わせて拡大する。
/// ケースとキーは変化したときだけ描き直してビットマップに取っておき、LCD だけを毎回描く。
/// </summary>
internal sealed class PocketSurface : Control
{
    /// <summary>表示するエミュレーションコア（LCD と表示シンボルを読む）。</summary>
    internal Core? Core;
    /// <summary>キーがクリックされたときに、キーの Id を知らせる。</summary>
    internal event Action<string>? KeyClicked;
    // The case around the keys, or anywhere on the glass when only the screen
    // shows: a double-click there changes the window, and a drag moves it.
    /// <summary>キーのない所（画面だけの表示ではどこでも）をダブルクリックしたことを知らせる。</summary>
    internal event Action? BackgroundDoubleClicked;
    /// <summary>キーのない所から、ドラッグを始めたことを知らせる（枠のないウィンドウを動かすため）。</summary>
    internal event Action? BackgroundDragged;
    /// <summary>今の外観のキーの一覧。</summary>
    internal List<PocketLayout.Key> Keys {get;}=[];
    readonly HashSet<string> pressed=[];
    readonly Bitmap lcdBitmap=new(LcdSize.W,LcdSize.H,PixelFormat.Format32bppArgb);
    readonly int[] lcdArgb=new int[LcdSize.W*LcdSize.H];
    /// <summary>濃さ（0〜255）ごとのドットの色と、それを作ったときの色。</summary>
    readonly int[] shadeArgb=new int[256];
    (int,int) shadeFor=(1,1);
    /// <summary>仮想の座標からコントロールの座標への拡大率と、左上のずれ。</summary>
    float scale=1,ox,oy;
    /// <summary>外観（PC-G850・PC-G850S・PC-G850V・PC-G850VS）。</summary>
    string model="PC-G850V";
    static float CanvasWidth=>PocketLayout.CanvasWidth;
    // Real: each dot drawn apart from its neighbours, as on the glass, rather than
    // packed edge to edge. Contrast runs 0-100, as the case's dial: 50 is the ink
    // this always had; lower fades the dots, higher darkens them until the dots
    // that are off begin to show.
    bool showDotLines;
    int contrast=DefaultContrast;
    /// <summary>コントラストの既定値（0〜100。今までの表示と同じ濃さ）。</summary>
    internal const int DefaultContrast=LcdGlass.DefaultContrast;
    // The case-only window's see-through colour: dark, so the case's anti-aliased
    // rim blends toward a colour no part of it is drawn in.
    /// <summary>本体だけの表示で透ける色（ケースのどこにも使っていない暗い色）。</summary>
    internal static readonly Color SeeThrough=Color.FromArgb(12,14,20);
    /// <summary>LCD のリアル表示とコントラストを設定する。</summary>
    /// <param name="real">ドットの間をあけるか</param>
    /// <param name="value">コントラスト（0〜100、50 が既定）</param>
    internal void SetLcd(bool real,int value) {showDotLines=real;contrast=Math.Clamp(value,0,100);Invalidate();}
    /// <summary>LCD がリアル表示か。</summary>
    internal bool RealLcd=>showDotLines;
    /// <summary>LCD のドットの濃さと動き（残像）。</summary>
    readonly LcdMotion motion=new();
    byte[] shade=>motion.Shade;
    List<(int Index,float X,float Y)> slides=>motion.Slides;
    readonly System.Diagnostics.Stopwatch levelClock=System.Diagnostics.Stopwatch.StartNew();
    /// <summary>LCD の残像（フレーム補完）を使うか。</summary>
    internal bool Afterimage=>motion.Afterimage;
    /// <summary>LCD の残像（フレーム補完）を切り替える。切り替えたら、今の絵から始め直す。</summary>
    internal void SetAfterimage(bool on)=>motion.SetAfterimage(on);
    /// <summary>描いているドットの濃さ（テスト用。0〜255）。</summary>
    internal byte TestShade(int index)=>motion.Shade[index];
    /// <summary>滑っているドットの数（テスト用）。</summary>
    internal int TestSliding=>motion.Slides.Count;
    /// <summary>LCD のコントラスト（0〜100）。</summary>
    internal int Contrast=>contrast;
    bool screenOnly;
    // Only the glass, the LCD and its legends, filling the control; no keys.
    /// <summary>LCD の部分だけを表示するか（キーは描かず、クリックも受けない）。</summary>
    internal bool ScreenOnly=>screenOnly;
    /// <summary>LCD の部分だけを表示するかを切り替える。</summary>
    internal void SetScreenOnly(bool value) {if(screenOnly==value)return;screenOnly=value;Arrange();Invalidate();}
    /// <summary>表示している部分の大きさ（仮想の座標）。本体全体か、LCD の部分。</summary>
    internal SizeF ShownSize=>screenOnly?LcdRegion().Size:new SizeF(CanvasWidth,400);
    /// <summary>周りの余白（ピクセル、左右と上下それぞれの合計）。画面だけの表示では 0。</summary>
    internal int Border=>screenOnly?0:12;
    /// <summary>今の拡大率（仮想の座標1あたりのピクセル）。</summary>
    internal float Zoom=>scale;
    /// <summary>外観を切り替える。系統（PC-G850 系・PC-E200 系）が変われば、キーの並びと LCD の大きさも変わる。</summary>
    /// <param name="value">HardwareSettings.Appearances・AppearancesE200 のどれか</param>
    internal void SetModel(string value) {
        if(!HardwareSettings.Known(value))throw new ArgumentException("Unknown appearance");
        if(model==value && PocketLayout.Kind==HardwareSettings.FamilyOf(value))return;
        model=value;PocketLayout.SetFamily(HardwareSettings.FamilyOf(value));
        // The E200 and E220 differ in the labels on their keys, so the keys are laid out again.
        // E200 と E220 はキーの刻印が違うので、キーを並べ直す。
        pressed.Clear();BuildKeys();Arrange();Invalidate();
    }
    readonly Color gold=Color.FromArgb(236,184,72),orange=Color.FromArgb(240,146,58);
    internal PocketSurface() {
        Dock=DockStyle.Fill;DoubleBuffered=true;BackColor=SeeThrough;TabStop=true;
        // A frame repaints only the LCD, so a new size must ask for all of it.
        ResizeRedraw=true;
        BuildKeys();
        MouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            var k=KeyAt(e.Location);
            if(k is null){dragFrom=e.Location;return;}
            dragFrom=null;KeyClicked?.Invoke(k.Value.Id);Focus();
        };
        MouseUp+=(_,_)=>dragFrom=null;
        MouseMove+=(_,e)=>{
            Cursor=KeyAt(e.Location) is null?Cursors.Default:Cursors.Hand;
            // Past the system's drag distance, so that a double-click still reads as one.
            if(dragFrom is Point from && (e.Button&MouseButtons.Left)!=0 &&
               (Math.Abs(e.X-from.X)>SystemInformation.DragSize.Width/2 || Math.Abs(e.Y-from.Y)>SystemInformation.DragSize.Height/2)) {
                dragFrom=null;BackgroundDragged?.Invoke();
            }
        };
        MouseDoubleClick+=(_,e)=>{if(e.Button==MouseButtons.Left)DoubleClickAt(e.Location);};
    }
    // Without a frame the window is resized by the edges of the picture itself:
    // the case's outline, or the glass's. The surface covers the whole window,
    // so it hands those hits on to the window (HTTRANSPARENT), which answers
    // with the edge and lets Windows do the sizing.
    /// <summary>絵の端をつかんで大きさを変えられるか（枠のない表示のとき true）。</summary>
    internal bool Resizable;
    /// <summary>表示している絵の範囲（コントロールの座標）。本体だけならケースの外形、画面だけなら全体。</summary>
    internal Rectangle PictureArea() {
        if(screenOnly)return ClientRectangle;
        var r=PocketLayout.Body;
        return Rectangle.Round(new RectangleF(ox+r.X*scale,oy+r.Y*scale,r.Width*scale,r.Height*scale));
    }
    /// <summary>点が絵のどの端にあるか（WM_NCHITTEST の HTLEFT などの値。端でなければ 0）。</summary>
    /// <param name="p">コントロールの座標</param>
    internal int EdgeAt(Point p) {
        if(!Resizable)return 0;
        var r=PictureArea();if(!r.Contains(p) || KeyAt(p) is not null)return 0;
        // A key is a key, never an edge; and the grip grows with the DPI only as far
        // as the picture's own scale allows, or at a small zoom it reached the keys.
        // キーの上は端にしない。つかめる幅は DPI で広がるが、絵の拡大率を超えない（小さく表示するとキーまで届いた）。
        int g=Math.Max(3,Math.Min(8*DeviceDpi/96,(int)(6*scale))),c=g*2;
        bool l=p.X<r.Left+g,rt=p.X>=r.Right-g,t=p.Y<r.Top+g,b=p.Y>=r.Bottom-g;
        bool lc=p.X<r.Left+c,rc=p.X>=r.Right-c,tc=p.Y<r.Top+c,bc=p.Y>=r.Bottom-c;
        if((t&&lc)||(l&&tc))return 13;
        if((t&&rc)||(rt&&tc))return 14;
        if((b&&lc)||(l&&bc))return 16;
        if((b&&rc)||(rt&&bc))return 17;
        return l?10:rt?11:t?12:b?15:0;
    }
    protected override void WndProc(ref Message m) {
        const int WM_NCHITTEST=0x84,HTTRANSPARENT=-1;
        if(m.Msg==WM_NCHITTEST && Resizable) {
            var p=PointToClient(new Point(unchecked((short)(long)m.LParam),unchecked((short)((long)m.LParam>>16))));
            if(EdgeAt(p)!=0){m.Result=HTTRANSPARENT;return;}
        }
        base.WndProc(ref m);
    }
    /// <summary>ダブルクリック：キーのない所なら BackgroundDoubleClicked を知らせる（キーの上は2回の入力のまま）。</summary>
    internal void DoubleClickAt(Point point) {if(KeyAt(point) is null)BackgroundDoubleClicked?.Invoke();}
    /// <summary>テスト用：仮想の座標の点を、コントロールの座標にする。</summary>
    internal Point TestPoint(float x,float y)=>Point.Round(new PointF(ox+x*scale,oy+y*scale));
    /// <summary>テスト用：LCD のドットの範囲（コントロールの座標）。</summary>
    internal RectangleF TestDotArea() {var r=DotRegion();return new RectangleF(ox+r.X*scale,oy+r.Y*scale,r.Width*scale,r.Height*scale);}
    /// <summary>左ボタンを押した所（キーのない所のときだけ。ドラッグの始まりを見るため）。</summary>
    Point? dragFrom;
    /// <summary>コントロールの点にあるキー（なければ null。画面だけの表示ではいつも null）。</summary>
    Key? KeyAt(Point point) {
        if(screenOnly)return null;
        var p=new PointF((point.X-ox)/scale,(point.Y-oy)/scale);
        foreach(var k in Keys)if(k.Bounds.Contains(p))return k;
        return null;
    }
    /// <summary>キーを押した見た目にする・戻す。</summary>
    internal void SetPressed(string id,bool down) {
        if(!(down?pressed.Add(id):pressed.Remove(id)))return;
        InvalidateKey(id);
    }
    /// <summary>すべてのキーを戻した見た目にする。</summary>
    internal void ReleaseKeys() {
        var was=pressed.ToArray();pressed.Clear();
        foreach(var id in was)InvalidateKey(id);
    }
    /// <summary>キーの範囲だけを描き直させる（画面だけの表示ではキーを描かないので何もしない）。</summary>
    void InvalidateKey(string id) {
        if(screenOnly)return;
        Arrange();foreach(var k in Keys)if(k.Id==id)Invalidate(DeviceArea(KeyArea(k)));
    }
    /// <summary>テスト用：キーをクリックしたことにする。</summary>
    internal void TriggerForTest(string id) {if(!Keys.Any(k=>k.Id==id))throw new ArgumentException("Unknown surface key");KeyClicked?.Invoke(id);}
    /// <summary>今の外観のキーを並べる。</summary>
    void BuildKeys(){Keys.Clear();Keys.AddRange(PocketLayout.KeysOf(model));}
    /// <summary>角の丸い四角形の形を作る。</summary>
    static GraphicsPath Round(RectangleF r,float radius) {
        var p=new GraphicsPath();float d=radius*2;
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    /// <summary>文字を描く。width を指定すると、その幅の中央に置き、入らなければ縮める。</summary>
    /// <param name="g">描画先</param>
    /// <param name="text">文字</param>
    /// <param name="x">左端（width 指定時は範囲の左端）</param>
    /// <param name="y">上端</param>
    /// <param name="size">文字の大きさ（ピクセル）</param>
    /// <param name="color">色</param>
    /// <param name="bold">太字にするか</param>
    /// <param name="width">範囲の幅（0 なら x から左寄せ）</param>
    // Fonts, measured widths and formats kept: a whole case made several hundred
    // fonts and measured every label each time, in virtual units that never change.
    // フォント・測った幅・書式は使い回す（ケースを描くたびに数百のフォントを作り、毎回測っていた）。
    static readonly Dictionary<(string Family,float Size,bool Bold),Font> fonts=[];
    static readonly Dictionary<(string Text,string Family,float Size,bool Bold),float> widths=[];
    static readonly StringFormat Centred=new(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
    static readonly Dictionary<(string Family,float Size,FontStyle Style),Font> styled=[];
    static Font FontOf(string family,float size,FontStyle style) {
        if(!styled.TryGetValue((family,size,style),out var font))styled[(family,size,style)]=font=new Font(family,size,style,GraphicsUnit.Pixel);
        return font;
    }
    static readonly Dictionary<(string,string,bool),(GraphicsPath Path,RectangleF Ink,RectangleF Cap)> faceOutlines=[];
    /// <summary>書体 family の、文字の外形・インクの範囲・大文字 H の範囲（一度作ったら使い回す）。</summary>
    static (GraphicsPath Path,RectangleF Ink,RectangleF Cap) OutlineIn(FontFamily family,string text,bool bold) {
        if(faceOutlines.TryGetValue((family.Name,text,bold),out var known))return known;
        var style=bold&&family.IsStyleAvailable(FontStyle.Bold)?FontStyle.Bold:FontStyle.Regular;
        var path=new GraphicsPath();path.AddString(text,family,(int)style,100,PointF.Empty,StringFormat.GenericTypographic);
        using var capital=new GraphicsPath();capital.AddString("H",family,(int)style,100,PointF.Empty,StringFormat.GenericTypographic);
        return faceOutlines[(family.Name,text,bold)]=(path,path.GetBounds(),capital.GetBounds());
    }
    /// <summary>書体 family の text のインクの幅（大きさ 100 のとき）。</summary>
    static float InkWidth(FontFamily family,string text,bool bold=false)=>OutlineIn(family,text,bold).Ink.Width;
    static readonly Dictionary<(string,string,bool,float,float,float,float),GraphicsPath> placedIn=[];
    /// <summary>書体 family で、測った範囲に文字の外形がぴったり収まるように描く。</summary>
    static void LetteringIn(Graphics g,FontFamily family,string text,float left,float right,float top,float bottom,Color color,bool bold=true) {
        var key=(family.Name,text,bold,left,right,top,bottom);
        if(!placedIn.TryGetValue(key,out var path)) {
            var (outline,ink,cap)=OutlineIn(family,text,bold);
            path=(GraphicsPath)outline.Clone();using var m=new Matrix();
            m.Translate(left,top);m.Scale((right-left)/Math.Max(1,ink.Width),(bottom-top)/Math.Max(1,cap.Height));m.Translate(-ink.Left,-cap.Top);
            path.Transform(m);placedIn[key]=path;
        }
        using var brush=new SolidBrush(color);g.FillPath(brush,path);
    }
    static Font FontOf(string family,float size,bool bold) {
        if(!fonts.TryGetValue((family,size,bold),out var font))fonts[(family,size,bold)]=font=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        return font;
    }
    static void TextAt(Graphics g,string text,float x,float y,float size,Color color,bool bold=false,float width=0) {
        string family=text.Any(c=>c>255)?"Yu Gothic UI":"Arial";
        if(!widths.TryGetValue((text,family,size,bold),out float measured))
            widths[(text,family,size,bold)]=measured=g.MeasureString(text,FontOf(family,size,bold),1000,StringFormat.GenericTypographic).Width;
        float actual=width>0&&measured>width-3?size*(width-3)/measured:size;
        var f=FontOf(family,Math.Max(4,actual),bold);
        using var b=new SolidBrush(color);
        if(width>0)g.DrawString(text,f,b,new RectangleF(x,y,width,size*1.5f),Centred);else g.DrawString(text,f,b,new PointF(x,y));
    }
    // Lettering measured off the real case and glass: the ink spans left..right and the
    // capitals top..bottom. The printing is wider than any installed face, so the text
    // is stretched to fit rather than placed by a font size; lower case and kana keep
    // their place against the capitals.
    /// <summary>実機で測った範囲に、文字の外形がぴったり収まるように描く（横に伸ばして合わせる）。</summary>
    /// <param name="g">描画先</param>
    /// <param name="text">文字</param>
    /// <param name="left">インクの左端</param>
    /// <param name="right">インクの右端</param>
    /// <param name="top">大文字の上端</param>
    /// <param name="bottom">大文字の下端（ベースライン）</param>
    /// <param name="color">色</param>
    /// <param name="bold">太字にするか</param>
    internal static void Lettering(Graphics g,string text,float left,float right,float top,float bottom,Color color,bool bold=true) {
        var key=(text,bold,left,right,top,bottom);
        if(!placed.TryGetValue(key,out var path)) {
            var (outline,ink,cap)=Outline(text,bold);
            // A face without these glyphs outlines nothing, and nothing cannot be
            // stretched to a span; GDI's own font fallback draws such text instead.
            if(ink.Width>0 && ink.Height>0 && cap.Height>0) {
                path=(GraphicsPath)outline.Clone();using var m=new Matrix();
                m.Translate(left,top);m.Scale((right-left)/ink.Width,(bottom-top)/cap.Height);m.Translate(-ink.Left,-cap.Top);
                path.Transform(m);
            }
            placed[key]=path;
        }
        if(path is null) {
            float size=(bottom-top)/0.72f;
            TextAt(g,text,left,(top+bottom)/2-size*0.75f,size,color,bold,right-left);
            return;
        }
        using var brush=new SolidBrush(color);g.FillPath(brush,path);
    }
    // Lettering where it was last placed: the same strings at the same spans on
    // every redraw of the case layer, so each is shaped and moved there once.
    static readonly Dictionary<(string,bool,float,float,float,float),GraphicsPath?> placed=[];
    // The faces, with stand-ins where Windows lacks them: a FontFamily, unlike a
    // Font, throws for a missing face, and the whole case would fail to draw.
    static readonly FontFamily Latin=Face("Arial"),Kana=Face("Yu Gothic UI","Meiryo","MS Gothic");
    /// <summary>書体を探す。どれもなければ既定の書体。</summary>
    /// <param name="names">候補の書体名（先にあるものを優先）</param>
    static FontFamily Face(params string[] names) {
        foreach(var name in names)try {return new FontFamily(name);} catch(ArgumentException) {}
        return FontFamily.GenericSansSerif;
    }
    // The case layer is redrawn on every key press, and the lettering is the same
    // few dozen strings each time, so each is outlined once, with the capitals of
    // its face, at a size from which any span scales.
    static readonly Dictionary<(string,bool),(GraphicsPath Path,RectangleF Ink,RectangleF Cap)> outlines=[];
    /// <summary>文字の外形と、インクの範囲と、その書体の大文字 H の範囲を返す（一度作ったら使い回す）。</summary>
    /// <param name="text">文字</param>
    /// <param name="bold">太字か</param>
    static (GraphicsPath Path,RectangleF Ink,RectangleF Cap) Outline(string text,bool bold) {
        if(outlines.TryGetValue((text,bold),out var known))return known;
        var family=text.Any(c=>c>255)?Kana:Latin;
        var style=bold&&family.IsStyleAvailable(FontStyle.Bold)?FontStyle.Bold:FontStyle.Regular;
        var path=new GraphicsPath();path.AddString(text,family,(int)style,100,PointF.Empty,StringFormat.GenericTypographic);
        using var capital=new GraphicsPath();capital.AddString("H",family,(int)style,100,PointF.Empty,StringFormat.GenericTypographic);
        return outlines[(text,bold)]=(path,path.GetBounds(),capital.GetBounds());
    }
    // The ink width of text against other text in the same face, for a model name
    // printed in the style of the one that was measured.
    /// <summary>text のインクの幅が、measured の何倍か（別の型番を同じ字幅で描くため）。</summary>
    static float InkRatio(string text,string measured,bool bold)=>Outline(text,bold).Ink.Width/Outline(measured,bold).Ink.Width;
    // The case and its seventy keys cost 5.4 ms to draw and only change when a key
    // goes down or the window is resized, while the LCD repaints 62 times a second.
    // Redrawing all of it every frame spent a third of the frame budget on plastic,
    // and WM_PAINT outranks the WM_TIMER that runs the machine, so a repaint landing
    // across a tick made that tick late and the audio it produced arrive in a burst.
    // Cache the chrome and blit it; only the LCD is actually drawn per frame.
    // A key going down or a legend changing patches just its own area of the
    // cache, and only the areas that changed go back to the screen: at a large
    // window size blitting the whole case took 20 ms a frame, and rebuilding it
    // for a keystroke 50 ms, longer than the tick that runs the machine.
    // ケースの絵はキャッシュし、キーや表示シンボルが変わったらその範囲だけ描き直す。画面へも変わった範囲だけを写す。
    Bitmap? chrome;
    (int Width,int Height,string Model,bool ScreenOnly) chromeFor;
    /// <summary>キャッシュの絵の表示シンボルの色（コントラストが変わったら、LCD の範囲だけ描き直す）。</summary>
    (Color Lit,Color Off) drawnColors;
    /// <summary>描き直す範囲（毎コマ作らずに使い回す）。</summary>
    readonly List<RectangleF> areas=[];
    /// <summary>キャッシュの絵に描いてある、押したキーと表示シンボルの状態。</summary>
    readonly HashSet<string> drawnPressed=[];
    uint drawnSymbols;
    /// <summary>画面に出した LCD のドットと表示シンボル（変わったときだけ描き直すため）。</summary>
    readonly byte[] shownPixels=new byte[LcdSize.W*LcdSize.H];
    uint shownSymbols;
    bool shownAny;
    /// <summary>ケースの絵を全部作り直した回数（テスト用）。</summary>
    internal int ChromeBuilds {get;private set;}
    /// <summary>LCD の範囲を描き直させた回数（テスト用）。</summary>
    internal int LcdRepaints {get;private set;}
    /// <summary>テスト用：次の描画でケースの絵を全部作り直させる。</summary>
    internal void TestRebuild()=>chromeFor=default;
    // The backdrop is in the cached picture: a new one (the case-only view's see-through colour) redraws it.
    protected override void OnBackColorChanged(EventArgs e){base.OnBackColorChanged(e);chromeFor=default;Invalidate();}
    /// <summary>ケースの絵の一部（キー・表示シンボル）だけを描き直した回数（テスト用）。</summary>
    internal int ChromePatches {get;private set;}
    /// <summary>キーの絵が届く範囲（仮想の座標）：上の印字、押したときのずれと影、右下の句読点まで。</summary>
    static RectangleF KeyArea(Key k)=>PocketLayout.KeyArea(k);
    /// <summary>仮想の座標の範囲を、それを覆うコントロールの座標の範囲にする（にじみの分を足す）。</summary>
    Rectangle DeviceArea(RectangleF r)=>Rectangle.Inflate(Rectangle.FromLTRB((int)MathF.Floor(ox+r.Left*scale),(int)MathF.Floor(oy+r.Top*scale),(int)MathF.Ceiling(ox+r.Right*scale),(int)MathF.Ceiling(oy+r.Bottom*scale)),2,2);
    /// <summary>
    /// LCD を読み直したあとに呼ぶ：ドットか表示シンボルが変わっていれば、LCD の範囲だけを描き直させる。
    /// </summary>
    /// <returns>残像のドットがまだ変わっている途中か（なら、次のコマも呼ぶ）</returns>
    internal bool UpdateLcd()=>UpdateLcd(levelClock.Elapsed.TotalSeconds);
    /// <summary>UpdateLcd の、時刻（秒）を渡す形（テストで時間を進めるため）。</summary>
    /// <param name="now">今の時刻（秒）</param>
    internal bool UpdateLcd(double now) {
        if(Core is null){Invalidate();return false;}
        bool settling=motion.Settle(now,Core.Duty);
        var symbols=Symbols;
        if(shownAny && symbols==shownSymbols && !motion.OffsetsChanged && shade.AsSpan().SequenceEqual(shownPixels))return settling;
        shade.CopyTo(shownPixels,0);shownSymbols=symbols;shownAny=true;
        Arrange();Invalidate(DeviceArea(LcdRegion()));LcdRepaints++;
        return settling;
    }
    /// <summary>今の大きさに合わせて、拡大率と左上のずれを決める（描画の前と、大きさが変わったとき）。</summary>
    internal void Arrange() {
        if(screenOnly) {
            // The glass fills the control, the case around it falling outside.
            var region=LcdRegion();
            scale=Math.Max(0.01f,Math.Min(Width/region.Width,Height/region.Height));
            ox=(Width-region.Width*scale)/2-region.X*scale;oy=(Height-region.Height*scale)/2-region.Y*scale;
        } else {
            scale=Math.Max(0.01f,Math.Min((Width-12)/CanvasWidth,(Height-12)/400f));ox=(Width-CanvasWidth*scale)/2;oy=(Height-400*scale)/2;
        }
    }
    protected override void OnResize(EventArgs e) {base.OnResize(e);Arrange();}
    /// <summary>描画：拡大率を決め、ケース・キー・表示シンボルの絵が古ければ作り直し、その上に LCD を描く。</summary>
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);var g=e.Graphics;
        Arrange();
        var colors=LcdColors();
        var symbols=Symbols;
        // The colours are not part of the layout: a contrast step changed them, and
        // rebuilt the whole case for each step of the slider. They only colour the
        // legends, so a new contrast patches the LCD's area as a legend does.
        // 色はレイアウトに含めない（コントラストを動かすたびにケース全体を作り直していた）。色は表示シンボルにしか使わないので、LCD の範囲だけ直す。
        var want=(Width,Height,model,screenOnly);
        if(chrome is null || chromeFor!=want) {
            // Only a resize needs a new bitmap. A new look redraws into the one
            // already here, so the collector is not handed a 2 MB surface each time.
            if(chrome is null || chrome.Width!=Math.Max(1,Width) || chrome.Height!=Math.Max(1,Height)) {
                chrome?.Dispose();
                chrome=new Bitmap(Math.Max(1,Width),Math.Max(1,Height),PixelFormat.Format32bppPArgb);
            }
            using(var c=Graphics.FromImage(chrome))DrawChrome(c,null,colors.Lit,colors.Off);
            chromeFor=want;ChromeBuilds++;
            drawnPressed.Clear();drawnPressed.UnionWith(pressed);drawnSymbols=symbols;drawnColors=(colors.Lit,colors.Off);
        } else {
            // A patch is drawn with everything that reaches into it, clipped to it,
            // so it comes out exactly as a full redraw would.
            // 変わった範囲だけを、そこに届くものをすべて描いて直す（全部描き直したのと同じ絵になる）。
            areas.Clear();
            if(symbols!=drawnSymbols || (colors.Lit,colors.Off)!=drawnColors)areas.Add(LcdRegion());
            if(!screenOnly)foreach(var k in Keys)if(pressed.Contains(k.Id)!=drawnPressed.Contains(k.Id))areas.Add(KeyArea(k));
            if(areas.Count>0) {
                using(var c=Graphics.FromImage(chrome))foreach(var area in areas)DrawChrome(c,area,colors.Lit,colors.Off);
                ChromePatches++;
                drawnPressed.Clear();drawnPressed.UnionWith(pressed);drawnSymbols=symbols;drawnColors=(colors.Lit,colors.Off);
            }
        }
        // Only the part to repaint is copied: an LCD frame touches a fraction of the case.
        var clip=Rectangle.Intersect(e.ClipRectangle,new Rectangle(0,0,chrome.Width,chrome.Height));
        if(clip.Width<=0 || clip.Height<=0)return;
        var mode=g.CompositingMode;g.CompositingMode=CompositingMode.SourceCopy;
        g.DrawImage(chrome,clip,clip,GraphicsUnit.Pixel);
        g.CompositingMode=mode;
        if(!clip.IntersectsWith(DeviceArea(DotRegion())))return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);
        DrawLcd(g,colors.Lit,colors.Unlit);
    }
    /// <summary>ケースの絵（ケース・枠・表示シンボル・キー）を描く。area を渡せば、その範囲だけを描き直す。</summary>
    /// <param name="c">描画先（キャッシュの絵）</param>
    /// <param name="area">描き直す範囲（仮想の座標）。null なら全部</param>
    /// <param name="lit">点灯した表示シンボルの色</param>
    /// <param name="off">消えた表示シンボルの色</param>
    void DrawChrome(Graphics c,RectangleF? area,Color lit,Color off) {
        c.ResetTransform();c.ResetClip();
        // Compared in screen pixels: the patch is the area grown by the bleed, so a
        // neighbour that only comes within that margin is in it too.
        Rectangle? patch=area is RectangleF part?DeviceArea(part):null;
        bool Reaches(RectangleF r)=>patch is null || DeviceArea(r).IntersectsWith(patch.Value);
        if(patch is Rectangle clip)c.SetClip(clip);
        c.SmoothingMode=SmoothingMode.AntiAlias;c.Clear(BackColor);
        c.TranslateTransform(ox,oy);c.ScaleTransform(scale,scale);
        if(screenOnly)DrawGlass(c,LcdRegion());else DrawBody(c);
        // Nothing here overlaps the LCD window, so drawing it last is the same
        // picture and keeps the whole of the chrome in one cached layer.
        if(!screenOnly)DrawTransportFrame(c);
        if(Reaches(LcdRegion()))DrawSymbols(c,lit,off);
        if(!screenOnly)foreach(var k in Keys)if(Reaches(KeyArea(k)))DrawKey(c,k);
        c.ResetClip();
    }
    /// <summary>外観ごとの色：本体の上・下、液晶のまわりのパネル、右端の部品。G850・G850S は灰色に黒いパネル、V・VS は紺（写真から取った色）。</summary>
    (Color Top,Color Bottom,Color Panel,Color End) BodyColors()=>model switch {
        "PC-G850"=>(Color.FromArgb(112,114,110),Color.FromArgb(84,86,83),Color.FromArgb(16,16,16),Color.FromArgb(92,94,91)),
        "PC-G850S"=>(Color.FromArgb(116,118,114),Color.FromArgb(88,90,87),Color.FromArgb(18,18,18),Color.FromArgb(96,98,95)),
        "PC-G850VS"=>(Color.FromArgb(50,54,74),Color.FromArgb(34,37,52),Color.FromArgb(40,41,48),Color.FromArgb(38,41,56)),
        _=>(Color.FromArgb(58,63,88),Color.FromArgb(40,44,64),Color.FromArgb(52,54,62),Color.FromArgb(44,48,66))
    };
    static readonly Color Print=Color.FromArgb(236,236,232);
    static float L(float pixels)=>PocketLayout.L(pixels);
    static float X(float px)=>PocketLayout.X(px);
    static float Y(float py)=>PocketLayout.Y(py);
    /// <summary>写真の画素の範囲を仮想の座標の範囲にする。</summary>
    static RectangleF P(float x,float y,float w,float h)=>PocketLayout.P(x,y,w,h);
    /// <summary>角ごとに丸みの違う四角形（左上・右上・右下・左下）。</summary>
    static GraphicsPath Corners(RectangleF r,float tl,float tr,float br,float bl) {
        var p=new GraphicsPath();
        if(tl>0)p.AddArc(r.X,r.Y,tl*2,tl*2,180,90);else p.AddLine(r.X,r.Y,r.X,r.Y);
        if(tr>0)p.AddArc(r.Right-tr*2,r.Y,tr*2,tr*2,270,90);else p.AddLine(r.Right,r.Y,r.Right,r.Y);
        if(br>0)p.AddArc(r.Right-br*2,r.Bottom-br*2,br*2,br*2,0,90);else p.AddLine(r.Right,r.Bottom,r.Right,r.Bottom);
        if(bl>0)p.AddArc(r.X,r.Bottom-bl*2,bl*2,bl*2,90,90);else p.AddLine(r.X,r.Bottom,r.X,r.Bottom);
        p.CloseFigure();return p;
    }
    /// <summary>本体（外形・上ぶた・右端の部品・左の出っ張り・パネル・ロゴと型番・ガラス・行の目印・桁の目盛り・ケースの印）を描く。</summary>
    void DrawBody(Graphics g) {
        if(PocketLayout.E200){DrawBodyE200(g);return;}
        if(PocketLayout.G813){DrawBodyG813(g);return;}
        if(PocketLayout.G815Case){DrawBodyG815(g);return;}
        var (top,bottom,panelColor,endColor)=BodyColors();
        // The left side: the cover over the terminals (y 161-452). Drawn before the case, so only the
        // edge standing out of the case shows; the case runs straight past it.
        // 左側面：端子のフタ（y 161〜452）。本体より先に描き、本体の縁から外に出た部分だけが見える。
        var side=RectangleF.FromLTRB(X(86),Y(161),X(98),Y(452));
        using(var piece=Round(side,L(5)))
        using(var sideFill=new LinearGradientBrush(side,Mix(bottom,Color.White,0.14f),Mix(bottom,Color.Black,0.25f),0f))
        using(var sideEdge=new Pen(Color.FromArgb(170,0,0,0),1.4f)) {g.FillPath(sideFill,piece);g.DrawPath(sideEdge,piece);}
        // The case: the face, and the end piece to the right of the ridge at x 1070.
        var face=P(90,43,1027,514);
        using var body=Corners(face,L(34),L(24),L(20),L(26));
        using(var shell=new LinearGradientBrush(face,top,bottom,90))g.FillPath(shell,body);
        var end=P(1072,43,45,514);
        var outer=g.Clip;
        g.SetClip(body,CombineMode.Intersect);
        using(var endFill=new LinearGradientBrush(end,Mix(endColor,Color.White,0.06f),Mix(endColor,Color.Black,0.2f),0f))g.FillRectangle(endFill,end);
        using(var ridge=new LinearGradientBrush(P(1064,50,10,10),Color.FromArgb(60,255,255,255),Color.FromArgb(0,255,255,255),0f))g.FillRectangle(ridge,P(1066,58,8,480));
        using(var seam=new Pen(Color.FromArgb(150,0,0,0),1f)) {
            g.DrawLine(seam,X(1065),Y(60),X(1065),Y(540));
            g.DrawLine(seam,X(1074),Y(210),X(1117),Y(210));g.DrawLine(seam,X(1074),Y(492),X(1117),Y(492));
        }
        // The top cover: a lighter band across the top, down to the groove above the panel.
        var cover=P(90,43,980,43);
        using(var coverFill=new LinearGradientBrush(cover,Color.FromArgb(56,255,255,255),Color.FromArgb(14,255,255,255),90))g.FillRectangle(coverFill,cover);
        using(var groove=new Pen(Color.FromArgb(200,0,0,0),L(3)))g.DrawLine(groove,PocketLayout.Panel.X,Y(85),X(1064),Y(85));
        using(var shine=new Pen(Color.FromArgb(80,255,255,255),1f))g.DrawLine(shine,X(125),Y(45),X(1040),Y(45));
        g.Clip=outer;outer.Dispose();
        using(var edge=new Pen(Color.FromArgb(170,0,0,0),1.4f)) {
            g.DrawPath(edge,body);
        }
        // The panel round the glass: square on the left, rounded on the right, with a dark rim.
        using var panel=Corners(PocketLayout.Panel,0,L(16),L(16),0);
        using(var panelFill=new SolidBrush(panelColor))g.FillPath(panelFill,panel);
        using(var panelRim=new Pen(Color.FromArgb(220,0,0,0),L(2.6f)))g.DrawPath(panelRim,panel);
        // Lettering measured on a PC-G850V; another model name is set in the same lettering.
        DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(160),Y(109.5f),X(295),Y(129.5f)),Heavy);
        string plate="POCKET COMPUTER "+model;
        LetteringIn(g,Latin,plate,X(312),X(312)+L(205)*InkWidth(Latin,plate)/InkWidth(Latin,"POCKET COMPUTER PC-G850V"),Y(120.5f),Y(132),Color.White,false);
        DrawGraphicLogo(g);
        DrawPicture(g,"clanguage.png","C-LANGUAGE",RectangleF.FromLTRB(X(546),Y(119.6f),X(661.2f),Y(132.9f)),Latin);
        var (glass,glassTop,glassBottom)=GlassPanel();
        using(var glassPath=Round(glass,L(3)))using(var greenFill=new LinearGradientBrush(glass,glassTop,glassBottom,90)) {
            g.FillPath(greenFill,glassPath);
            using var inner=new Pen(Color.FromArgb(110,0,0,0),1f);g.DrawPath(inner,glassPath);
        }
        // The marks beside each line of text, and the column scale under the glass.
        using var mark=new SolidBrush(Print);
        for(int row=0;row<6;row++) {
            float y=Y(156+23.3f*row)-L(1.7f);
            g.FillRectangle(mark,X(129),y,L(18),L(3.4f));g.FillRectangle(mark,X(690),y,L(18),L(3.4f));
        }
        var dots=DotRegion();float dotW=dots.Width/LcdSize.W;
        for(int col=0;col<24;col++) {
            float x=dots.X+(col*6+2.5f)*dotW;
            if(col%5==0)KeyText(g,col.ToString(),new RectangleF(x-L(14),Y(300),L(28),L(14)),L(12),Print,FontStyle.Regular,Latin);
            else g.FillEllipse(mark,x-L(1.7f),Y(307)-L(1.7f),L(3.4f),L(3.4f));
        }
        // Printed on the case: the line over OFF and ON, the kana marks.
        using var line=new Pen(Print,L(1.6f));
        g.DrawLines(line,[new PointF(X(957),Y(131)),new PointF(X(957),Y(117)),new PointF(X(1003),Y(117))]);
        using var thin=new Pen(Print,L(1.3f));
        g.DrawLines(thin,[new PointF(X(1000),Y(298)),new PointF(X(1000),Y(288)),new PointF(X(1007),Y(288))]);
        g.DrawLines(thin,[new PointF(X(1047),Y(296)),new PointF(X(1054),Y(296)),new PointF(X(1054),Y(286))]);
        foreach(var (bx,by) in new[]{(866f,508f),(992f,508f),(609f,458f)})g.DrawRectangle(thin,X(bx),Y(by),L(7),L(8));
        KeyText(g,"RESET",new RectangleF(X(140),Y(468),L(56),L(15)),L(13),Print,FontStyle.Regular,Latin);
    }
    // The GRAPHIC logo: the shape traced over a close-up of the case (GraphicLogo), laid where it
    // sits on the PC-G850V (x 532-677.5, y 97.3-113.9).
    // GRAPHIC のロゴ：接写に重ねて写し取った形（GraphicLogo）を、PC-G850V の位置に置く。
    static void DrawGraphicLogo(Graphics g) {
        const float W=GraphicLogo.Right-GraphicLogo.Left,H=GraphicLogo.Bottom-GraphicLogo.Top;
        using var path=GraphicLogo.Build((x,y)=>new PointF(X(532+(x-GraphicLogo.Left)*145.5f/W),Y(97.3f+(y-GraphicLogo.Top)*16.6f/H)));
        using var white=new SolidBrush(Color.White);
        g.FillPath(white,path);
    }
    // Lettering pictures: SHARP traced off a close-up of the case, C-LANGUAGE set in Century Gothic Bold
    // (tools/TraceLogo); white with alpha, scaled into place.
    // 文字の絵：SHARP は接写から取り出したもの、C-LANGUAGE は Century Gothic Bold（tools/TraceLogo）。白と透明度で、位置に合わせて縮める。
    static readonly Dictionary<string,Image?> pictures=[];
    static Image? Picture(string name) {
        if(pictures.TryGetValue(name,out var known))return known;
        using var stream=typeof(PocketSurface).Assembly.GetManifestResourceStream(name);
        return pictures[name]=stream is null?null:Image.FromStream(stream);
    }
    /// <summary>文字の絵を範囲に描く（絵がなければ書体で描く）。</summary>
    /// <param name="tint">白の代わりに塗る色（なければ白のまま）</param>
    static void DrawPicture(Graphics g,string name,string text,RectangleF area,FontFamily fallback,Color? tint=null) {
        if(Picture(name) is not Image picture){LetteringIn(g,fallback,text,area.Left,area.Right,area.Top,area.Bottom,tint??Color.White);return;}
        var mode=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        var offset=g.PixelOffsetMode;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        if(tint is Color c) {
            // The white picture times the colour.
            // 白い絵に色を掛ける。
            using var attributes=new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix([[c.R/255f,0,0,0,0],[0,c.G/255f,0,0,0],[0,0,c.B/255f,0,0],[0,0,0,1,0],[0,0,0,0,1]]));
            g.DrawImage(picture,Rectangle.Round(area),0,0,picture.Width,picture.Height,GraphicsUnit.Pixel,attributes);
        }
        else g.DrawImage(picture,area);
        g.InterpolationMode=mode;g.PixelOffsetMode=offset;
    }
    static Color Mix(Color a,Color b,float t)=>Color.FromArgb(a.A,(int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    (RectangleF Rect,Color Top,Color Bottom) GlassPanel()=>PocketLayout.GlassPanel();
    // Screen only: the glass alone, square and out to the edges.
    /// <summary>画面だけの表示で、範囲 area を LCD のガラスの色で埋める（枠は描かない）。</summary>
    void DrawGlass(Graphics g,RectangleF area) {
        var (glass,top,bottom)=GlassPanel();
        using var fill=new LinearGradientBrush(glass,top,bottom,90){WrapMode=WrapMode.TileFlipXY};g.FillRectangle(fill,area);
    }
    // Glass is the bare LCD colour, for legends cut out of a segment.
    static readonly Color Glass=LcdGlass.Glass;
    /// <summary>表示シンボルの点灯ビット（LcdGlass.Legends の Bit）。</summary>
    uint Symbols=>Core?.Symbols??0;
    /// <summary>LCD の表示シンボル（RUN・PRO・2ndF・CAPS・BUSY・BATT など）を、点灯していれば濃く、消えていれば薄く描く。</summary>
    void DrawSymbols(Graphics g,Color lit,Color off) {
        uint bits=Symbols;
        float cap=LcdGlass.Cap;
        foreach(var s in LcdGlass.Legends) {
            var color=(bits>>s.Bit&1)!=0?lit:off;
            if(s.Boxed) {
                // A solid block with the name cut out of it (BATT, M). BATT is a battery: the
                // block has a terminal on its left, 0.1 of its height wide and 0.4 of it tall.
                // 塗った四角に名前を抜く。BATT は電池の形で、左に端子（高さの 0.1 の幅・0.4 の高さ）がつく。
                using var block=new SolidBrush(color);
                float left=s.Left-cap*0.3f,height=cap*1.7f;
                g.FillRectangle(block,left,s.Middle-height/2,s.Right-s.Left+cap*0.6f,height);
                if(s.Name=="BATT")g.FillRectangle(block,left-height*0.1f,s.Middle-height*0.2f,height*0.1f+0.5f,height*0.4f);
                Lettering(g,s.Name,s.Left,s.Right,s.Middle-cap/2,s.Middle+cap/2,Glass,false);
            }
            else Lettering(g,s.Name,s.Left,s.Right,s.Middle-cap/2,s.Middle+cap/2,color,false);
        }
    }
    /// <summary>コントラストに応じた色（LcdGlass.Colors）。</summary>
    internal (Color Lit,Color Unlit,Color Off) LcdColors()=>LcdGlass.Colors(contrast,showDotLines);
    /// <summary>LCD の 144×48 ドットを描く（詰めた表示か、ドットの間をあけたリアル表示）。</summary>
    /// <param name="g">描画先</param>
    /// <param name="lit">点灯したドットの色</param>
    /// <param name="unlit">消えたドットの色（透明度つき）</param>
    void DrawLcd(Graphics g,Color lit,Color unlit) {
        var dots=DotRegion();float pixelX=dots.X,pixelY=dots.Y,pixelW=dots.Width,pixelH=dots.Height;
        if(Core is null){TextAt(g,PokeCom.L.T("ROMを開いてください","Open a ROM"),pixelX+6,pixelY+10,12,lit);return;}
        if(lcdArgb.Length!=shade.Length)return;
        g.SmoothingMode=SmoothingMode.None;
        // The real look needs a screen pixel or more a dot: smaller, a pixel would
        // span three dots and the share of the third was lost (thin strokes dropped).
        // リアル表示は1ドットに1ピクセル以上要る（それより小さいと、3つ目のドットの分が抜けて細い線が消えた）。
        if(showDotLines && PokeCom.RealLcd.Fits(pixelW*scale,pixelH*scale))DrawRealLcd(g,dots,lit,unlit);
        else {
            // The colour of a dot on its way between off and on: the ink at an alpha
            // between that of a dot off and an opaque one.
            // 途中の濃さのドットは、消えたドットの透明度から不透明までの間の透明度にする。
            if(shadeFor!=(lit.ToArgb(),unlit.ToArgb())) {
                shadeFor=(lit.ToArgb(),unlit.ToArgb());
                int rgb=lit.ToArgb()&0xffffff;
                for(int s=0;s<256;s++) {int a=unlit.A+((255-unlit.A)*s+127)/255;shadeArgb[s]=a==0?0:a<<24|rgb;}
            }
            for(int i=0;i<lcdArgb.Length;i++)lcdArgb[i]=shadeArgb[shade[i]];
            // E200: no dot between the characters.
            // E200 系：字の間にはドットが無い。
            if(PocketLayout.CharLcd)for(int i=0;i<LcdSize.W*LcdSize.Rows;i++)if(LcdSize.Gap(i%LcdSize.W,i/LcdSize.W))lcdArgb[i]=0;
            // A sliding dot leaves its cell off and is laid on top where it is on its way.
            // 滑っているドットは、セルを消えた色にして、途中の位置に上から描く。
            foreach(var s in slides)lcdArgb[s.Index]=shadeArgb[0];
            var bits=lcdBitmap.LockBits(new Rectangle(0,0,LcdSize.W,LcdSize.H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try {Marshal.Copy(lcdArgb,0,bits.Scan0,lcdArgb.Length);} finally {lcdBitmap.UnlockBits(bits);}
            var interpolation=g.InterpolationMode;var pixelOffset=g.PixelOffsetMode;
            g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
            var to=new Rectangle((int)pixelX,(int)pixelY,(int)pixelW,(int)pixelH);
            g.DrawImage(lcdBitmap,to,0,0,LcdSize.W,LcdSize.Rows,GraphicsUnit.Pixel);
            if(slides.Count>0) {
                float w=to.Width/(float)LcdSize.W,h=to.Height/(float)LcdSize.Rows;
                using var ink=new SolidBrush(Color.FromArgb(shadeArgb[255]));
                g.SmoothingMode=SmoothingMode.AntiAlias;
                foreach(var (index,dx,dy) in slides)g.FillRectangle(ink,to.X+(index%LcdSize.W+dx)*w,to.Y+(index/LcdSize.W+dy)*h,w,h);
            }
            g.InterpolationMode=interpolation;g.PixelOffsetMode=pixelOffset;
        }
        g.SmoothingMode=SmoothingMode.AntiAlias;
    }
    // リアル表示の絵（RealLcd が作ったピクセルを入れる）。大きさが変わったときだけ作り直す。
    Bitmap? real;
    readonly PokeCom.RealLcd realLcd=new();
    /// <summary>リアル表示の LCD を描く。</summary>
    /// <param name="g">描画先（仮想の座標）</param>
    /// <param name="area">ドットの範囲（仮想の座標）</param>
    /// <param name="lit">点灯したドットの色</param>
    /// <param name="unlit">消えたドットの色（透明度つき）</param>
    void DrawRealLcd(Graphics g,RectangleF area,Color lit,Color unlit) {
        PointF[] corners=[new(area.Left,area.Top),new(area.Right,area.Bottom)];
        using(var transform=g.Transform)transform.TransformPoints(corners);
        var r=Rectangle.Round(RectangleF.FromLTRB(corners[0].X,corners[0].Y,corners[1].X,corners[1].Y));
        if(r.Width<1 || r.Height<1)return;
        if(realLcd.Update(r.Width,r.Height,lit,unlit,showDotLines,shade,slides)) {
            if(real is null || real.Width!=r.Width || real.Height!=r.Height){real?.Dispose();real=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);}
            var bits=real.LockBits(new Rectangle(0,0,r.Width,r.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try {Marshal.Copy(realLcd.Argb,0,bits.Scan0,realLcd.Argb.Length);} finally {real.UnlockBits(bits);}
        }
        var saved=g.Transform;g.ResetTransform();g.DrawImageUnscaled(real!,r.X,r.Y);g.Transform=saved;saved.Dispose();
    }
    // The E200 series, measured on a PC-E220 photo (pixels of that photo; X, Y, L, P take them while
    // PocketLayout.E200). The photo leans a little; the case is drawn square.
    // E200 系（PC-E220 の写真の画素で測った。PocketLayout.E200 のあいだ X・Y・L・P はこの写真の画素を取る）。写真は少し斜めなので、外形は四角に直す。
    /// <summary>E200 系の外観ごとの色：本体の上・下、ロゴの帯、ひだ、右のロゴ。E220 は黒、E200 は灰色。</summary>
    // The PC-E200's logo band and ribs are the colour of its case.
    // PC-E200 のロゴの帯とひだは、本体と同じ色。
    (Color Top,Color Bottom,Color Band,Color Ribs,Color Logo) E200Colors()=>model=="PC-E200"
        ?(Color.FromArgb(128,128,126),Color.FromArgb(96,96,95),Color.FromArgb(125,125,123),Color.FromArgb(150,150,148),Color.FromArgb(224,66,56))
        // The PC-G801 is grey (its photo: case 110), its logo band the colour of the case as on the PC-E200, and the print at the right is light grey.
        // PC-G801 は灰色（写真：本体 110）。ロゴの帯は PC-E200 と同じく本体と同じ色。右の刻印は薄い灰色。
        :model=="PC-G801"?(Color.FromArgb(114,114,113),Color.FromArgb(86,86,86),Color.FromArgb(112,112,111),Color.FromArgb(132,132,131),Color.FromArgb(226,226,222))
        :model=="PC-G802"?(Color.FromArgb(52,54,60),Color.FromArgb(30,31,36),Color.FromArgb(36,37,42),Color.FromArgb(140,142,150),Color.FromArgb(206,176,100))
        // The PC-G811 is the G802's case with its Assembler in a light blue (its photo: 116,161,208).
        // PC-G811 は G802 と同じ本体で、Assembler が水色（写真：116,161,208）。
        :model=="PC-G811"?(Color.FromArgb(52,54,60),Color.FromArgb(30,31,36),Color.FromArgb(36,37,42),Color.FromArgb(140,142,150),Color.FromArgb(124,170,222))
        :(Color.FromArgb(56,59,68),Color.FromArgb(32,33,39),Color.FromArgb(44,46,54),Color.FromArgb(150,154,164),Color.FromArgb(204,172,142));
    static readonly FontFamily Gothic=Face("Century Gothic","Arial");
    /// <summary>E200 系の本体（外形・ひだ・ロゴの帯・液晶の枠・ガラス・目盛り・行の目印）を描く。</summary>
    void DrawBodyE200(Graphics g) {
        var (top,bottom,band,ribs,logo)=E200Colors();
        var face=P(28,22,1317,608);
        using var body=Corners(face,L(34),L(46),L(30),L(30));
        using(var shell=new LinearGradientBrush(face,top,bottom,90))g.FillPath(shell,body);
        // Keep the patch's clip: a reset clip let the rest of the body paint over the
        // whole cached picture (the glass hid the legends, the E200's recess darkened).
        // 描き直す範囲の制限を残す（ResetClip で外すと、残りの本体が絵の全体に塗られ、ガラスが表示シンボルを隠し、E200 のくぼみが黒くなった）。
        var outer=g.Clip;
        g.SetClip(body,CombineMode.Intersect);
        // The ribbed strip along the top, and the logo band under it.
        // 上の縁のひだと、その下のロゴの帯。
        var strip=P(108,30,1172,27);
        bool grey=model is "PC-E200" or "PC-G801";
        using(var stripFill=new SolidBrush(grey?Mix(band,Color.Black,0.12f):Mix(band,Color.Black,0.3f)))g.FillRectangle(stripFill,strip);
        using(var rib=new LinearGradientBrush(strip,ribs,Mix(ribs,Color.Black,grey?0.3f:0.6f),90)) {
            using var ribPen=new Pen(rib,L(3.2f));
            for(float x=111;x<1278;x+=6.3f)g.DrawLine(ribPen,X(x),strip.Top+L(2),X(x),strip.Bottom-L(2));
        }
        var logoBand=P(108,57,1172,66);
        using(var bandFill=new SolidBrush(band))g.FillRectangle(bandFill,logoBand);
        using(var dark=new Pen(Color.FromArgb(170,0,0,0),L(2)))g.DrawLine(dark,logoBand.Left,logoBand.Top,logoBand.Right,logoBand.Top);
        using(var light=new Pen(Color.FromArgb(70,255,255,255),L(1.4f)))g.DrawLine(light,logoBand.Left,logoBand.Bottom,logoBand.Right,logoBand.Bottom);
        // The step down to the lower case.
        // 下のケースへの段。
        // It runs just under the logo band, clear of the print above the function keys (sin⁻¹ ...), as on the case.
        // 段はロゴの帯のすぐ下（実機と同じく、関数キーの上の印字 sin⁻¹ などに重ならない）。
        using(var step=new Pen(Color.FromArgb(150,0,0,0),L(2.4f)))g.DrawLine(step,X(28),Y(126),X(1345),Y(126));
        using(var stepLight=new Pen(Color.FromArgb(40,255,255,255),L(1.2f)))g.DrawLine(stepLight,X(28),Y(128.5f),X(1345),Y(128.5f));
        g.Clip=outer;outer.Dispose();
        using(var edge=new Pen(Color.FromArgb(170,0,0,0),1.4f))g.DrawPath(edge,body);
        // Lettering: SHARP, the model, and the logo at the right (ENGINEER SOFTWARE & ASSEMBLER, or PROGRAM FILE).
        // 印字：SHARP、型番、右のロゴ（E220 は ENGINEER SOFTWARE & ASSEMBLER、E200 は PROGRAM FILE）。
        DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(138),Y(80),X(294),Y(101)),Heavy);
        LetteringIn(g,Latin,"POCKET COMPUTER",X(324),X(484),Y(86),Y(97),Color.White,false);
        LetteringIn(g,Latin,model,X(502),X(569),Y(86),Y(97),Color.White,false);
        // PROGRAM FILE, traced off a close-up (tools/TraceLogo, by redness), in red.
        // PROGRAM FILE は接写から写し取った絵（tools/TraceLogo、赤さで取り出した）を赤で描く。
        if(model=="PC-E200")DrawPicture(g,"programfile.png","PROGRAM FILE",RectangleF.FromLTRB(X(885),Y(78),X(1258),Y(106.4f)),Heavy,logo);
        // The PC-G802's Assembler, in a bold round face, measured against its function keys (4.6 keys wide, ending
        // a fifth of a key short of the CLS key's right edge; its capitals 0.45 of the keys' pitch high).
        // PC-G802 の Assembler（太い丸い書体）。関数キーに対して測った（幅はキー 4.6 個分、CLS の右端の 0.2 個分手前まで、大文字の高さは 0.45 個分）。
        // The PC-G801's three lines at the right, measured on its photo against the function keys (sin's left
        // edge and CLS's right edge): the first two as wide as each other, the third a little wider, all ending together.
        // PC-G801 の右の3行。写真で関数キー（sin の左端・CLS の右端）に対して測った。上の2行は同じ幅、3行目は少し広く、右端はそろう。
        else if(model=="PC-G801") {
            LetteringIn(g,Latin,"SCIENTIFIC  CALCULATIONS",X(1062.6f),X(1224.1f),Y(70),Y(77.4f),logo,false);
            LetteringIn(g,Latin,"BASIC / CASL / TEXT  EDITOR",X(1062.6f),X(1224.1f),Y(81.4f),Y(89),logo,false);
            LetteringIn(g,Latin,"MACHINE  LANGUAGE  MONITOR",X(1041.3f),X(1224.1f),Y(93.4f),Y(101),logo,false);
        }
        else if(model is "PC-G802" or "PC-G811")LetteringIn(g,Gothic,"Assembler",X(941),X(1247),Y(76),Y(105),logo,true);
        else LetteringIn(g,Gothic,"ENGINEER SOFTWARE & ASSEMBLER",X(769),X(1260),Y(79),Y(94),logo,false);
        // The dark window round the glass, the three dots at its left.
        // ガラスのまわりの暗い枠と、その左の3つの点。
        using(var window=Round(PocketLayout.Panel,L(14))) {
            using var windowFill=new SolidBrush(Color.FromArgb(26,22,24));g.FillPath(windowFill,window);
            using var rim=new Pen(Color.FromArgb(60,255,255,255),L(1.4f));g.DrawPath(rim,window);
        }
        foreach(float y in new[]{222f,248f,275f}) {
            using var dot=new SolidBrush(Color.FromArgb(14,14,16));g.FillEllipse(dot,X(63),Y(y-4),L(8),L(8));
            using var shine=new Pen(Color.FromArgb(70,255,255,255),L(1));g.DrawArc(shine,X(63),Y(y-4),L(8),L(8),200,120);
        }
        var (glass,glassTop,glassBottom)=GlassPanel();
        using(var glassPath=Round(glass,L(3)))using(var greenFill=new LinearGradientBrush(glass,glassTop,glassBottom,90)) {
            g.FillPath(greenFill,glassPath);
            using var inner=new Pen(Color.FromArgb(110,0,0,0),1f);g.DrawPath(inner,glassPath);
        }
        // The column scale above the glass (a number every 5, a dot between), the marks beside the four lines.
        // ガラスの上の桁の目盛り（5桁ごとに数、間に点）と、4行の横の目印。
        using var mark=new SolidBrush(Color.FromArgb(200,200,196));
        for(int col=0;col<24;col++) {
            float x=X(173+col*24.5f+10.2f);
            if(col%5==0)KeyText(g,col.ToString(),new RectangleF(x-L(14),Y(164),L(28),L(14)),L(13),Color.FromArgb(200,200,196),FontStyle.Regular,Latin);
            else g.FillEllipse(mark,x-L(2),Y(172)-L(2),L(4),L(4));
        }
        using var thin=new Pen(Color.FromArgb(70,200,200,196),L(1));
        for(int row=0;row<4;row++) {
            float y=Y(209+27.5f*row);
            g.DrawLine(thin,X(114),y,X(143),y);
            g.FillRectangle(mark,X(143),y-L(1.6f),L(11),L(3.2f));g.FillRectangle(mark,X(772),y-L(1.6f),L(11),L(3.2f));
        }
        // The PC-E200's ON and OFF sit in a dark recess together.
        // PC-E200 の ON と OFF は、いっしょに暗いくぼみに入っている。
        if(GoldE200)using(var recess=Round(P(91,372,56,110),L(6))) {
            using var fill=new SolidBrush(Color.FromArgb(70,0,0,0));g.FillPath(fill,recess);
            using var rim=new Pen(Color.FromArgb(50,255,255,255),L(1.2f));g.DrawPath(rim,recess);
        }
        // RESET over its hole, clear of the recess's rim (x 147) and of A's print.
        // RESET は穴の上に。くぼみの縁（x 147）にも A の印字にもかからない幅に収める。
        KeyText(g,"RESET",RectangleF.FromLTRB(X(148),Y(426),X(191),Y(442)),L(13),Print,FontStyle.Regular,Latin);
    }
    // The PC-G813, measured on its photo (pixels of that photo while PocketLayout.G813).
    // PC-G813（写真の画素で測った。PocketLayout.G813 のあいだ X・Y・L・P はこの写真の画素を取る）。
    static readonly FontFamily HeavyItalic=Face("Arial Black","Arial");
    /// <summary>PC-G813 の本体（外形・黒いパネル・ロゴ・ガラス・目盛り・C-LANGUAGE・すき間・SYSTEM BUS のふた）を描く。</summary>
    void DrawBodyG813(Graphics g) {
        var face=P(0,418,1665,810);
        using var body=Round(face,L(18));
        // The PC-G803 is the same case in a dark blue-grey (its photo: 38-40, 46-50, 54-58).
        // PC-G803 は同じ本体で、濃い青みの灰色（写真：38〜40、46〜50、54〜58）。
        // The PC-G805 is a warm light grey (its photo: 159,155,145 above, 124,121,117 below).
        // PC-G805 は暖かみのある明るい灰色（写真：上 159,155,145、下 124,121,117）。
        // The PC-G820 is a khaki (its photo: 147,128,88 above, 108,95,57 below); its panel is as the G805's.
        // PC-G820 はカーキ色（写真：上 147,128,88、下 108,95,57）。パネルは G805 と同じ作り。
        // The PC-G830 is a brownish grey (its photo: 99-108, 93-103, 90-100); its panel is as the G805's too.
        // PC-G830 は茶色がかった灰色（写真：99〜108、93〜103、90〜100）。パネルも G805 と同じ作り。
        bool g803=model=="PC-G803",g805=model=="PC-G805",g820=model=="PC-G820",g830=model=="PC-G830",lit=g805 || g820 || g830;
        var (shellTop,shellBottom)=g803?(Color.FromArgb(46,54,62),Color.FromArgb(32,38,45)):g805?(Color.FromArgb(158,154,145),Color.FromArgb(122,119,114))
            :g820?(Color.FromArgb(140,123,86),Color.FromArgb(106,93,58)):g830?(Color.FromArgb(110,105,101),Color.FromArgb(84,80,77)):(Color.FromArgb(92,102,122),Color.FromArgb(70,77,92));
        using(var shell=new LinearGradientBrush(face,shellTop,shellBottom,90))g.FillPath(shell,body);
        var outer=g.Clip;
        g.SetClip(body,CombineMode.Intersect);
        // The serrated top edge.
        // 上の縁のぎざぎざ。
        using(var tooth=new Pen(Color.FromArgb(70,0,0,0),L(3)))for(float x=20;x<1650;x+=14)g.DrawLine(tooth,X(x),Y(418),X(x),Y(424));
        using(var rim=new Pen(Color.FromArgb(60,255,255,255),L(2)))g.DrawLine(rim,X(0),Y(428),X(1665),Y(428));
        g.Clip=outer;outer.Dispose();
        using(var edge=new Pen(Color.FromArgb(170,0,0,0),1.4f))g.DrawPath(edge,body);
        // The black panel round the logo and the glass, its fine ribs at the left and below.
        // ロゴとガラスのまわりの黒いパネル。左と下に細いすじ。
        var panel=PocketLayout.Panel;
        using(var panelPath=Corners(panel,L(6),L(14),L(14),L(6))) {
            using var panelFill=new LinearGradientBrush(panel,Color.FromArgb(40,40,46),Color.FromArgb(22,22,26),90);g.FillPath(panelFill,panelPath);
            using var panelRim=new Pen(Color.FromArgb(200,0,0,0),L(2.4f));g.DrawPath(panelRim,panelPath);
        }
        // The PC-G805's, G820's and G830's panels are plain black, with no ribs (their photos).
        // PC-G805・G820・G830 のパネルはすじのない黒（写真から）。
        if(!lit)using(var rib=new Pen(Color.FromArgb(60,255,255,255),L(1))) {
            for(float y=560;y<852;y+=6)g.DrawLine(rib,X(12),Y(y),X(160),Y(y));
            for(float y=824;y<852;y+=6)g.DrawLine(rib,X(160),Y(y),X(1040),Y(y));
        }
        if(g805) {
            // The PC-G805's panel carries the lettering just above the glass (its close-up, placed by the column
            // scale's 0 and 20 and the glass's top edge): SHARP in cream, POCKET COMPUTER over the model,
            // Assembler in blue, and a gold line under them all.
            // PC-G805 のパネルは、ガラスのすぐ上に文字がある（接写を、桁の目盛りの 0・20 とガラスの上端に合わせて置いた）：
            // クリーム色の SHARP、POCKET COMPUTER とその下に型番、青い Assembler、その下に金色の線。
            DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(101.9f),Y(537.8f),X(300.8f),Y(565.2f)),Heavy,Color.FromArgb(214,194,146));
            var cream=Color.FromArgb(234,230,212);
            LetteringIn(g,Latin,"POCKET COMPUTER",X(330.5f),X(538.9f),Y(531.5f),Y(545.1f),cream,false);
            LetteringIn(g,Latin,model,X(328.8f),X(418.5f),Y(551.7f),Y(565.2f),cream,false);
            LetteringIn(g,Gothic,"Assembler",X(630.8f),X(937.3f),Y(536.1f),Y(566.9f),Color.FromArgb(56,108,196),true);
            using var line=new Pen(Color.FromArgb(214,192,124),L(3.4f));g.DrawLine(line,X(30),Y(583.7f),X(1042),Y(583.7f));
        } else if(g820) {
            // The PC-G820's panel, placed as the G805's (its photo, by the column scale's 0 and 20 and the glass's top):
            // SHARP in cream, POCKET COMPUTER over the model, two lines at the right, a gold line under them.
            // PC-G820 のパネル（写真を G805 と同じく、桁の目盛りの 0・20 とガラスの上端に合わせて置いた）：
            // クリーム色の SHARP、POCKET COMPUTER とその下に型番、右に 2 行、その下に金色の線。
            DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(98.3f),Y(532.7f),X(298.5f),Y(562.6f)),Heavy,Color.FromArgb(214,194,146));
            var cream=Color.FromArgb(234,230,212);
            LetteringIn(g,Latin,"POCKET COMPUTER",X(325.8f),X(532.8f),Y(527.2f),Y(544.9f),cream,true);
            LetteringIn(g,Latin,model,X(325.8f),X(415.7f),Y(547.6f),Y(565.3f),cream,true);
            LetteringIn(g,Latin,"SCIENTIFIC CALCULATIONS",X(656.7f),X(942.7f),Y(525.9f),Y(543.6f),cream,true);
            LetteringIn(g,Latin,"BASIC/CASL/TEXT EDITOR",X(656.7f),X(942.7f),Y(549),Y(566.7f),cream,true);
            using var line=new Pen(Color.FromArgb(214,192,124),L(3.4f));g.DrawLine(line,X(25),Y(585.8f),X(1042),Y(585.8f));
        } else if(g830) {
            // The PC-G830's panel, placed as the G805's (its photo, by the column scale's 0 and 20 and the glass's top):
            // SHARP in gold, POCKET COMPUTER over the model, Assembler in gold with C-LANGUAGE under it, a gold line.
            // PC-G830 のパネル（写真を G805 と同じく、桁の目盛りの 0・20 とガラスの上端に合わせて置いた）：
            // 金色の SHARP、POCKET COMPUTER とその下に型番、金色の Assembler とその下に C-LANGUAGE、金色の線。
            var goldPrint=Color.FromArgb(226,192,124);
            DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(94.3f),Y(535.9f),X(291.5f),Y(566.4f)),Heavy,goldPrint);
            var grey=Color.FromArgb(206,206,200);
            LetteringIn(g,Latin,"POCKET COMPUTER",X(319.4f),X(529.7f),Y(530.3f),Y(548.4f),grey,false);
            LetteringIn(g,Latin,model,X(320.1f),X(410.3f),Y(552.7f),Y(569.5f),grey,false);
            LetteringIn(g,Gothic,"Assembler",X(646.6f),X(937.1f),Y(524.1f),Y(546.5f),goldPrint,true);
            LetteringIn(g,Latin,"C-LANGUAGE",X(710.7f),X(873.7f),Y(554.6f),Y(573.9f),goldPrint,true);
            using var line=new Pen(Color.FromArgb(214,192,124),L(3.4f));g.DrawLine(line,X(25),Y(589.4f),X(1042),Y(589.4f));
        } else {
            DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(100),Y(505),X(298),Y(535)),Heavy);
            LetteringIn(g,Latin,"POCKET COMPUTER",X(325),X(530),Y(519),Y(534),Color.FromArgb(236,236,236),false);
            LetteringIn(g,Latin,model,X(555),X(638),Y(519),Y(534),Color.FromArgb(236,236,236),false);
        }
        var (glass,glassTop,glassBottom)=GlassPanel();
        using(var glassPath=Round(glass,L(5)))using(var greenFill=new LinearGradientBrush(glass,glassTop,glassBottom,90)) {
            g.FillPath(greenFill,glassPath);
            using var inner=new Pen(Color.FromArgb(110,0,0,0),1f);g.DrawPath(inner,glassPath);
        }
        // The column scale above the glass (a number every 5, a dot between) and a dot every 5 below.
        // ガラスの上の桁の目盛り（5桁ごとに数、間に点）と、下の5桁ごとの点。
        using var mark=new SolidBrush(Color.FromArgb(220,220,216));
        for(int col=0;col<24;col++) {
            float x=X(175+col*31.6f+13.2f);
            if(col%5==0) {
                KeyText(g,col.ToString(),new RectangleF(x-L(20),Y(605),L(40),L(20)),L(19),Color.FromArgb(220,220,216),FontStyle.Regular,Latin);
                g.FillEllipse(mark,x-L(3),Y(832)-L(3),L(6),L(6));
            }
            else g.FillEllipse(mark,x-L(3),Y(616)-L(3),L(6),L(6));
        }
        // C-LANGUAGE in gold, slanted; the grille at the top right; CONTRAST; the SYSTEM BUS cover.
        // 金色の斜めの C-LANGUAGE、右上のすき間、CONTRAST、SYSTEM BUS のふた。
        var gold=Color.FromArgb(214,176,72);
        // The PC-G803's Assembler, in the G802's bold round face, measured on its photo against the 2ndF and
        // CLS keys (their centres).
        // PC-G803 の Assembler は G802 と同じ太い丸い書体。写真で 2ndF と CLS のキー（の中心）に対して測った。
        // The PC-G805, G820 and G830 have nothing here (their lettering is on the panel).
        // PC-G805・G820・G830 はここに何もない（文字はパネルの上）。
        if(g803)LetteringIn(g,Gothic,"Assembler",X(1071.6f),X(1374.1f),Y(508.9f),Y(538),Color.FromArgb(206,176,100),true);
        else if(!lit) {
            DrawSlanted(g,"C",RectangleF.FromLTRB(X(1078),Y(482),X(1135),Y(545)),gold);
            DrawSlanted(g,"-LANGUAGE",RectangleF.FromLTRB(X(1140),Y(500),X(1365),Y(540)),gold);
        }
        using(var slot=new SolidBrush(Color.FromArgb(120,0,0,0)))for(float x=1404;x<1580;x+=13.5f)g.FillRectangle(slot,X(x),Y(432),L(7),L(106));
        // The SYSTEM BUS cover reaches over the right edge of the case, a little out of it.
        // SYSTEM BUS のふたは本体の右端を回り込み、少し外へ出ている。
        var plate=P(1600,725,69,445);
        using(var platePath=Corners(plate,L(10),L(4),L(4),L(10))) {
            using var plateFill=new SolidBrush(g803?Color.FromArgb(36,42,49):g805?Color.FromArgb(132,129,122):g820?Color.FromArgb(112,97,64):g830?Color.FromArgb(92,88,84):Color.FromArgb(66,73,88));g.FillPath(plateFill,platePath);
            using var plateRim=new Pen(Color.FromArgb(150,0,0,0),L(2));g.DrawPath(plateRim,platePath);
        }
        // On the G805's light case these are printed dark; on the G820's khaki, a pale tan; on the G830, orange.
        // G805 の明るい本体では暗い色の印字、G820 のカーキ色では薄い黄土色、G830 ではオレンジ色。
        DrawVertical(g,"SYSTEM BUS",new PointF(X(1631),Y(950)),L(20),g805?Color.FromArgb(78,78,74):g820?Color.FromArgb(206,192,156):g830?Color.FromArgb(206,152,74):Color.FromArgb(190,196,206));
        DrawVertical(g,"CONTRAST",new PointF(X(1622),Y(645)),L(14),g805?Color.FromArgb(72,72,68):g820?Color.FromArgb(196,182,146):g830?Color.FromArgb(196,146,72):Color.FromArgb(150,156,166));
        // The marks printed by the keys: after the comma, the point, the plus; the corners round the bracket.
        // キーのそばの印：コンマ・小数点・プラスの右下の四角、かっこのまわりの角。
        using var thin=new Pen(Print,L(1.8f));
        foreach(var (bx,by) in new[]{(876f,1094f),(1282f,1153f),(1482f,1153f)})g.DrawRectangle(thin,X(bx),Y(by),L(9),L(11));
        g.DrawLines(thin,[new PointF(X(1497),Y(790)),new PointF(X(1497),Y(800)),new PointF(X(1507),Y(800))]);
        g.DrawLines(thin,[new PointF(X(1567),Y(800)),new PointF(X(1577),Y(800)),new PointF(X(1577),Y(790))]);
        KeyText(g,"RESET",new RectangleF(X(145),Y(958),L(60),L(20)),L(20),Print,FontStyle.Regular,Latin);
    }
    /// <summary>文字を斜めにして範囲に描く（C-LANGUAGE のロゴ）。</summary>
    static void DrawSlanted(Graphics g,string text,RectangleF area,Color color) {
        var (outline,ink,cap)=OutlineIn(HeavyItalic,text,true);
        using var path=(GraphicsPath)outline.Clone();using var m=new Matrix();
        m.Translate(area.Left,area.Top);m.Scale(area.Width/Math.Max(1,ink.Width*1.12f),area.Height/Math.Max(1,cap.Height));m.Shear(-0.22f,0);m.Translate(-ink.Left+cap.Height*0.22f,-cap.Top);
        path.Transform(m);
        using var brush=new SolidBrush(color);g.FillPath(brush,path);
    }
    /// <summary>文字を縦に（下から上へ読む向きで）中心 at に描く。</summary>
    static void DrawVertical(Graphics g,string text,PointF at,float size,Color color) {
        var state=g.Save();
        g.TranslateTransform(at.X,at.Y);g.RotateTransform(-90);
        KeyText(g,text,new RectangleF(-size*5,-size*0.8f,size*10,size*1.6f),size,color,FontStyle.Regular,Latin);
        g.Restore(state);
    }
    // The PC-G815, measured on its photo (pixels of that photo while PocketLayout.G815Case).
    // PC-G815（写真の画素で測った。PocketLayout.G815 のあいだ X・Y・L・P はこの写真の画素を取る）。
    /// <summary>PC-G815 の本体（外形・黒いパネル・ロゴ・GRAPHIC・ガラス・目盛り・すき間・SYSTEM BUS のふた）を描く。</summary>
    void DrawBodyG815(Graphics g) {
        var face=P(108,478,1582,737);
        using var body=Round(face,L(16));
        using(var shell=new LinearGradientBrush(face,Color.FromArgb(132,136,142),Color.FromArgb(106,110,116),90))g.FillPath(shell,body);
        var outer=g.Clip;
        g.SetClip(body,CombineMode.Intersect);
        using(var tooth=new Pen(Color.FromArgb(60,0,0,0),L(3)))for(float x=125;x<1680;x+=13)g.DrawLine(tooth,X(x),Y(478),X(x),Y(484));
        using(var rim=new Pen(Color.FromArgb(60,255,255,255),L(2)))g.DrawLine(rim,X(108),Y(488),X(1690),Y(488));
        g.Clip=outer;outer.Dispose();
        using(var edge=new Pen(Color.FromArgb(170,0,0,0),1.4f))g.DrawPath(edge,body);
        // The black panel: the lettering, a light line under it, then the glass.
        // 黒いパネル：印字、その下の明るい線、ガラス。
        var panel=PocketLayout.Panel;
        using(var panelPath=Corners(panel,0,L(14),L(14),0)) {
            using var panelFill=new LinearGradientBrush(panel,Color.FromArgb(34,34,38),Color.FromArgb(18,18,22),90);g.FillPath(panelFill,panelPath);
            using var panelRim=new Pen(Color.FromArgb(200,0,0,0),L(2.4f));g.DrawPath(panelRim,panelPath);
        }
        DrawPicture(g,"sharp.png","SHARP",RectangleF.FromLTRB(X(215),Y(575),X(395),Y(605)),Heavy);
        LetteringIn(g,Latin,"POCKET COMPUTER",X(420),X(610),Y(570),Y(586),Color.FromArgb(236,236,236),false);
        LetteringIn(g,Latin,model,X(420),X(497),Y(589),Y(605),Color.FromArgb(236,236,236),false);
        {
            const float W=GraphicLogo.Right-GraphicLogo.Left,H=GraphicLogo.Bottom-GraphicLogo.Top;
            using(var logo=GraphicLogo.Build((x,y)=>new PointF(X(722+(x-GraphicLogo.Left)*256f/W),Y(560+(y-GraphicLogo.Top)*32f/H))))
            using(var white=new SolidBrush(Color.FromArgb(240,244,244)))g.FillPath(white,logo);
            DrawPicture(g,"clanguage.png","C-LANGUAGE",RectangleF.FromLTRB(X(725),Y(594),X(875),Y(611)),Latin);
            using var line=new Pen(Color.FromArgb(200,196,170),L(2.2f));g.DrawLine(line,X(135),Y(622),X(1075),Y(622));
        }
        var (glass,glassTop,glassBottom)=GlassPanel();
        using(var glassPath=Round(glass,L(5)))using(var greenFill=new LinearGradientBrush(glass,glassTop,glassBottom,90)) {
            g.FillPath(greenFill,glassPath);
            using var inner=new Pen(Color.FromArgb(110,0,0,0),1f);g.DrawPath(inner,glassPath);
        }
        using var mark=new SolidBrush(Color.FromArgb(220,220,216));
        for(int col=0;col<24;col++) {
            float x=X(281+col*28.9f+12);
            if(col%5==0) {
                KeyText(g,col.ToString(),new RectangleF(x-L(18),Y(637),L(36),L(18)),L(17),Color.FromArgb(220,220,216),FontStyle.Regular,Latin);
                g.FillEllipse(mark,x-L(2.5f),Y(845)-L(2.5f),L(5),L(5));
            }
            else g.FillEllipse(mark,x-L(2.5f),Y(647)-L(2.5f),L(5),L(5));
        }
        using(var slot=new SolidBrush(Color.FromArgb(110,0,0,0)))for(float x=1398;x<1575;x+=13)g.FillRectangle(slot,X(x),Y(482),L(6),L(96));
        // The SYSTEM BUS cover as on the G813 (the same case): as wide, as low and as far out over the
        // right edge, in the G813's proportions of the case.
        // SYSTEM BUS のふたは G813（同じ本体）と同じ：幅・下端・右端からの出方を、本体に対する G813 の割合にした。
        var plate=P(1631,748,63,415);
        using(var platePath=Corners(plate,L(10),L(4),L(4),L(10))) {
            using var plateFill=new SolidBrush(Color.FromArgb(100,104,110));g.FillPath(plateFill,platePath);
            using var plateRim=new Pen(Color.FromArgb(150,0,0,0),L(2));g.DrawPath(plateRim,platePath);
        }
        DrawVertical(g,"SYSTEM BUS",new PointF(X(1662),Y(955)),L(18),Color.FromArgb(225,228,232));
        DrawVertical(g,"CONTRAST",new PointF(X(1651),Y(655)),L(13),Color.FromArgb(200,204,210));
        using var thin=new Pen(Color.FromArgb(230,230,226),L(1.8f));
        foreach(var (bx,by) in new[]{(919f,1080f),(1304f,1143f),(1494f,1143f)})g.DrawRectangle(thin,X(bx),Y(by),L(8),L(10));
        g.DrawLines(thin,[new PointF(X(1484),Y(798)),new PointF(X(1484),Y(810)),new PointF(X(1494),Y(810))]);
        g.DrawLines(thin,[new PointF(X(1536),Y(810)),new PointF(X(1546),Y(810)),new PointF(X(1546),Y(798))]);
        KeyText(g,"RESET",new RectangleF(X(248),Y(957),L(52),L(18)),L(17),Print,FontStyle.Regular,Latin);
    }
    /// <summary>PC-G815 の ◀ ▶ キーを囲む「PLAY BACK」の枠を描く（上の線は文字のところで切れる）。</summary>
    void DrawTransportFrameG815(Graphics g) {
        using var pen=new Pen(Print,L(2.4f)){LineJoin=LineJoin.Round};
        float left=X(855),right=X(998),top=Y(1094),bottom=Y(1162);
        g.DrawLines(pen,[new PointF(X(866),top),new PointF(left,top),new PointF(left,bottom),new PointF(right,bottom),new PointF(right,top),new PointF(X(988),top)]);
        KeyText(g,"PLAY BACK",new RectangleF(X(868),Y(1084),X(986)-X(868),L(20)),L(19),Print,FontStyle.Regular,Latin);
    }
    /// <summary>PC-G813 の ◀ ▶ キーを囲む「PLAY BACK」の枠を描く（上の線は文字のところで切れる）。</summary>
    void DrawTransportFrameG813(Graphics g) {
        using var pen=new Pen(Print,L(2.6f)){LineJoin=LineJoin.Round};
        float left=X(807),right=X(960),top=Y(1104),bottom=Y(1172);
        g.DrawLines(pen,[new PointF(X(818),top),new PointF(left,top),new PointF(left,bottom),new PointF(right,bottom),new PointF(right,top),new PointF(X(950),top)]);
        KeyText(g,"PLAY BACK",new RectangleF(X(820),Y(1093),X(948)-X(820),L(22)),L(22),Print,FontStyle.Regular,Latin);
    }
    /// <summary>E200 系の ◀ ▶ キーを囲む「PLAY BACK」の枠を描く（上の線は文字のところで切れる）。</summary>
    void DrawTransportFrameE200(Graphics g) {
        using var pen=new Pen(Print,L(2.2f)){LineJoin=LineJoin.Round};
        float left=X(659),right=X(776),top=Y(544),bottom=Y(600);
        g.DrawLines(pen,[new PointF(X(668),top),new PointF(left,top),new PointF(left,bottom),new PointF(right,bottom),new PointF(right,top),new PointF(X(767),top)]);
        KeyText(g,"PLAY BACK",new RectangleF(X(670),Y(536),X(765)-X(670),L(16)),L(15),Print,FontStyle.Regular,Latin);
    }
    /// <summary>◀ ▼ ▶ キーを囲む「PLAY BACK」の枠を描く（▼ のまわりは下だけ囲む）。</summary>
    void DrawTransportFrame(Graphics g) {
        if(PocketLayout.E200){DrawTransportFrameE200(g);return;}
        if(PocketLayout.G813){DrawTransportFrameG813(g);return;}
        if(PocketLayout.G815Case){DrawTransportFrameG815(g);return;}
        using var pen=new Pen(Print,L(2.2f)){LineJoin=LineJoin.Round};
        g.DrawPolygon(pen,[new PointF(X(562),Y(476)),new PointF(X(615),Y(476)),new PointF(X(615),Y(519)),new PointF(X(667),Y(519)),new PointF(X(667),Y(476)),
            new PointF(X(719),Y(476)),new PointF(X(719),Y(538)),new PointF(X(562),Y(538))]);
        KeyText(g,"PLAY BACK",new RectangleF(X(590),Y(521),L(100),L(15)),L(13),Print,FontStyle.Regular,Latin);
    }
    // Faces: the key typeface is a bold sans, slanted on the letter and number keys.
    static readonly FontFamily Narrow=Face("Arial Narrow","Bahnschrift SemiCondensed","Arial"),Heavy=Face("Arial Black","Arial");
    static readonly Color Gold=Color.FromArgb(236,198,112);
    /// <summary>キーの面の色（上・下）。</summary>
    static (Color Upper,Color Lower) KeyColors(int style)=>style switch {
        1=>(Color.FromArgb(196,226,222),Color.FromArgb(146,190,186)),
        3=>(Color.FromArgb(186,230,230),Color.FromArgb(128,192,194)),
        2=>(Color.FromArgb(244,204,124),Color.FromArgb(210,160,78)),
        5=>(Color.FromArgb(236,186,186),Color.FromArgb(198,138,140)),
        6=>(Color.FromArgb(70,72,74),Color.FromArgb(30,31,33)),
        // The E200 series (PC-E220 photo): grey, green, blue, the black letter keys.
        // E200 系（PC-E220 の写真から）：灰色、緑、青、黒い文字のキー。
        10 or 14=>(Color.FromArgb(152,156,164),Color.FromArgb(100,104,112)),
        11=>(Color.FromArgb(104,196,170),Color.FromArgb(32,132,106)),
        12=>(Color.FromArgb(96,134,214),Color.FromArgb(40,72,160)),
        13=>(Color.FromArgb(70,72,80),Color.FromArgb(26,27,31)),
        _=>(Color.FromArgb(84,86,90),Color.FromArgb(40,41,44))
    };
    /// <summary>E200 系の、キーの上の印字の色（薄い茶色）。</summary>
    static readonly Color Tan=Color.FromArgb(214,186,150);
    /// <summary>E200 系で、枠に入れて印字する名前（TEXT・ENG・CASL・STAT・ASMBL）。</summary>
    bool BoxedLegend(string text)=>text is "TEXT" or "ENG" or "STAT" or "ASMBL" or "BASE-n" || text=="C" && (PocketLayout.G813 || PocketLayout.G815Case) || text=="CASL" && model is "PC-E200" or "PC-G801";
    /// <summary>PC-E200・PC-G801・PC-G802・PC-G811（E200 系で、印字が金色、SHIFT・2ndF がクリーム色、ON・OFF がくぼみに入るもの）。</summary>
    /// <summary>キーがどれも暗い色で、SHIFT・2ndF・CLS・BASIC・TEXT は名前だけに色があるもの（PC-G815・PC-G805・PC-G820・PC-G830）。</summary>
    bool DarkKeys=>PocketLayout.G815Case || model is "PC-G805" or "PC-G820" or "PC-G830";
    bool GoldE200=>model is "PC-E200" or "PC-G801" or "PC-G802" or "PC-G811";
    /// <summary>キーの上の印字の色：E220 は薄い茶色、PC-E200 と G813 は金色。</summary>
    Color LegendColor=>PocketLayout.G815Case?Color.FromArgb(226,226,222):model=="PC-G820"?Color.FromArgb(222,184,142):PocketLayout.G813 || GoldE200?Color.FromArgb(226,176,84):Tan;
    /// <summary>枠に入れた印字の地の色（G815 は薄い黄色、ほかは印字の色）。</summary>
    Color BoxColor=>PocketLayout.G815Case?Color.FromArgb(232,224,150):LegendColor;
    // The keys round the cursor are a lighter blue-grey on every model (the photo's faces average 116,122,124).
    // カーソルまわりのキーは全機種とも明るめの青みがかった灰色（写真のキーの面は平均 116,122,124）。
    static readonly (Color Upper,Color Lower) GreyColors=(Color.FromArgb(126,132,134),Color.FromArgb(86,92,95));
    /// <summary>
    /// 灰色のキーか：文字キー側の ↵、↑↓←→、「,」「;」、右上の関数キー（色つきの BASIC・TEXT・2ndF・CLS 以外）。
    /// テンキーの ↵ は黒。
    /// </summary>
    static bool GreyKey(Key k)=>!PocketLayout.CharLcd && (k.Style==9 || MainReturn(k) || k.Id is "," or ";" || FunctionKey(k) && k.Style==0);
    /// <summary>右上の関数キーの区画（写真の x 740 より右、y 300 より上）のキーか。</summary>
    static bool FunctionKey(Key k)=>k.Bounds.X>X(740) && k.Bounds.Bottom<Y(300);
    /// <summary>キーを1つ描く（キーの上の印字を含む）。</summary>
    void DrawKey(Graphics g,Key k) {
        // The key goes down when pressed; what is printed on the case around it does not.
        var at=k.Bounds;var r=at;bool down=pressed.Contains(k.Id);if(down)r.Y+=L(1.6f);
        if(PocketLayout.CharLcd){DrawE200Key(g,k,at,r,down);return;}
        if(k.Style==7) {
            float cx=r.X+r.Width/2,cy=r.Y+r.Height/2,rad=L(5);
            using var rim=new Pen(Color.FromArgb(90,255,255,255),1f);using var hole=new SolidBrush(Color.FromArgb(8,8,10));
            g.FillEllipse(hole,cx-rad,cy-rad,rad*2,rad*2);g.DrawEllipse(rim,cx-rad,cy-rad,rad*2,rad*2);
            return;
        }
        // Above the key: gold, or white (BREAK, 小文字, DEL).
        // On the L-shaped ↵ it is centred over the narrow top part, not the whole key.
        float legendLeft=MainReturn(k)?ReturnTopLeft(at):at.X;
        var legend=RectangleF.FromLTRB(legendLeft-L(16),at.Y-L(16.5f),at.Right+L(16),at.Y-L(2.5f));
        if(k.Shift.Length>0)KeyText(g,k.Shift,legend,L(k.Shift.Length>3?12.5f:14),Gold,FontStyle.Bold,Latin);
        if(k.Lower.Length>0)KeyText(g,k.Lower,legend,L(k.Lower.Length>3?12.5f:14),Print,k.Lower=="BREAK"?FontStyle.Bold:FontStyle.Regular,Latin);
        float radius=L(k.Style==6?6:5);
        using var shape=MainReturn(k)?ReturnShape(r,radius):Round(r,radius);
        // The shadow below, the face, its black rim and a light top edge.
        using(var shadow=(GraphicsPath)shape.Clone()) {
            using var m=new Matrix();m.Translate(0,down?L(1):L(2.6f));shadow.Transform(m);
            using var dark=new SolidBrush(Color.FromArgb(150,0,0,0));g.FillPath(dark,shadow);
        }
        var (upper,lower)=GreyKey(k)?GreyColors:KeyColors(k.Style);
        if(down){upper=Mix(upper,Color.Black,0.25f);lower=Mix(lower,Color.Black,0.25f);}
        using(var gradient=new LinearGradientBrush(r,upper,lower,90))g.FillPath(gradient,shape);
        using(var rim=new Pen(Color.FromArgb(200,0,0,0),1f))g.DrawPath(rim,shape);
        // The light top edge runs only over the top of the face (on the L-shaped ↵, its narrow right part).
        float shineLeft=(MainReturn(k)?ReturnTopLeft(r):r.X)+radius;
        using(var shine=new Pen(Color.FromArgb(70,255,255,255),0.8f))g.DrawLine(shine,shineLeft,r.Y+1,r.Right-radius,r.Y+1);
        if(k.Style==8)return;
        Color ink=k.Style is 1 or 2 or 3 or 5?Color.FromArgb(252,252,250):Color.FromArgb(244,244,240);
        if(k.Style==4){DrawReturnMark(g,k,r);return;}
        if(k.Style==9){DrawArrow(g,k.Label,r);return;}
        bool slanted=k.Label.Length==1 && char.IsLetterOrDigit(k.Label[0]) || k.Label is "π" or "nPr" or "1/x" or "x²" or "yˣ∧" or "R·CM" or "M+";
        var face=k.Label.Length>=4 || k.Style is 1 or 3?Narrow:Latin;
        float size=k.Style==6?L(k.Label.Length>1?17:27):k.Label.Length==1?L(21):L(k.Label.Length>3?15:17);
        KeyText(g,k.Label,r,size,k.Style is 1 or 3 or 2 or 5?Color.FromArgb(235,255,255,255):ink,FontStyle.Bold|(slanted?FontStyle.Italic:0),face);
    }
    /// <summary>E200 系のキーを1つ描く（キーの上の印字を含む）。</summary>
    /// <param name="at">キーの位置（印字の基準）</param>
    /// <param name="r">キーの面（押していれば下がる）</param>
    void DrawE200Key(Graphics g,Key k,RectangleF at,RectangleF r,bool down) {
        if(k.Style==7) {
            float cx=r.X+r.Width/2,cy=r.Y+r.Height/2,rad=L(7);
            using var rim=new Pen(Color.FromArgb(70,255,255,255),1f);using var hole=new SolidBrush(Color.FromArgb(8,8,10));
            g.FillEllipse(hole,cx-rad,cy-rad,rad*2,rad*2);g.DrawEllipse(rim,cx-rad,cy-rad,rad*2,rad*2);
            return;
        }
        // Above the key: tan, in a tan box for the mode names; white for BREAK, 小文字, DEL, −.
        // キーの上：薄い茶色（モードの名前は枠に入れる）。BREAK・小文字・DEL・− は白。
        // The print and the keys' rounding grow with the photo's scale (E220 1, G813 1.45, G815 1.3).
        // 印字やキーの丸みは、写真の縮尺に合わせて大きくする（E220 は 1、G813 は 1.45、G815 は 1.3）。
        float up=PocketLayout.Kind switch {PocketLayout.Family.G813=>1.45f,PocketLayout.Family.G815=>1.3f,_=>1};
        var legend=RectangleF.FromLTRB(at.X-L(14)*up,at.Y-L(19)*up,at.Right+L(14)*up,at.Y-L(3)*up);
        if(k.Shift.Length>0) {
            if(BoxedLegend(k.Shift)) {
                var box=RectangleF.FromLTRB(at.X-L(4)*up,at.Y-L(19)*up,at.Right+L(4)*up,at.Y-L(3)*up);
                using var fill=new SolidBrush(Color.FromArgb(190,BoxColor));g.FillRectangle(fill,box);
                using var frame=new Pen(BoxColor,L(1.6f));
                // The box's sides run down beside the key, as brackets.
                // 枠の左右は、キーの横へ括弧のように下りる。
                g.DrawLines(frame,[new PointF(box.Left,at.Y+at.Height*0.55f),new PointF(box.Left,box.Top),new PointF(box.Right,box.Top),new PointF(box.Right,at.Y+at.Height*0.55f)]);
                KeyText(g,k.Shift,box,L(15)*up,Color.FromArgb(60,52,44),FontStyle.Regular,Latin);
            }
            else KeyText(g,k.Shift,legend,PocketLayout.G813?L(k.Shift.Length>4?19:23):L(k.Shift.Length>4?15:17)*up,LegendColor,FontStyle.Regular,Latin);
        }
        // Kanji (小文字) are set smaller: at the size of the Latin print they stood well above it.
        // 漢字（小文字）は小さめに（欧文の印字と同じ大きさでは、ずっと大きく見えた）。
        float lowerScale=k.Lower.Any(c=>c>255)?0.72f:1;
        // The E200's BREAK sits a little higher, above the recess round ON and OFF.
        // E200 系の BREAK は少し上（ON・OFF のくぼみの枠の外）。
        var lowerArea=legend;if(k.Lower=="BREAK" && PocketLayout.E200)lowerArea.Offset(0,-L(9));
        if(k.Lower.Length>0)KeyText(g,k.Lower,lowerArea,(PocketLayout.G813?L(k.Lower.Length>3?20:23):L(k.Lower.Length>3?15:17)*up)*lowerScale,Print,FontStyle.Regular,Latin);
        float radius=L(k.Style==6?8:6)*(PocketLayout.G813?1.4f:up);
        using var shape=Round(r,radius);
        using(var shadow=(GraphicsPath)shape.Clone()) {
            using var m=new Matrix();m.Translate(0,(down?L(1.5f):L(4))*(PocketLayout.G813?1.4f:up));shadow.Transform(m);
            using var dark=new SolidBrush(Color.FromArgb(170,0,0,0));g.FillPath(dark,shadow);
        }
        var (upper,lower)=k.Style==9?KeyColors(10):k.Style==8?KeyColors(13):k.Style==4?KeyColors(6):KeyColors(k.Style);
        // The PC-E200's TEXT key is a lighter teal than its green BASIC.
        // PC-E200 の TEXT キーは、緑の BASIC より明るい青緑。
        // The G813's SHIFT and 2ndF are a pale cream (the photo), not the G850's orange.
        // G813 の SHIFT・2ndF は薄いクリーム色（写真から）。G850 の橙色ではない。
        if(k.Style==2 && (PocketLayout.G813 || GoldE200))(upper,lower)=(Color.FromArgb(252,242,196),Color.FromArgb(222,204,146));
        // The PC-E200's keys round the letters are a dark grey, nearly the black of the letters (the photos);
        // its R·CM and M+ are black keys with blue print.
        // PC-E200 の文字キーのまわりのキーは、文字キーの黒に近い濃い灰色（写真から）。R·CM・M+ は黒いキーに青い印字。
        if(model=="PC-E200" && k.Style is 9 or 10 or 14)(upper,lower)=(Color.FromArgb(92,94,100),Color.FromArgb(44,45,50));
        if(model is "PC-E200" or "PC-G801" && k.Style==12)(upper,lower)=KeyColors(6);
        // The PC-G815's and G805's keys are all dark; only their names are in colour.
        // PC-G815・G805 のキーはどれも暗い色で、名前だけに色がある。
        if(DarkKeys && k.Style is not (6 or 13 or 4))(upper,lower)=(Color.FromArgb(84,86,92),Color.FromArgb(34,35,39));
        if(down){upper=Mix(upper,Color.Black,0.25f);lower=Mix(lower,Color.Black,0.25f);}
        using(var gradient=new LinearGradientBrush(r,upper,lower,90))g.FillPath(gradient,shape);
        using(var rim=new Pen(Color.FromArgb(200,0,0,0),1f))g.DrawPath(rim,shape);
        using(var shine=new Pen(Color.FromArgb(80,255,255,255),0.8f))g.DrawLine(shine,r.X+radius,r.Y+1,r.Right-radius,r.Y+1);
        if(k.Style==4){DrawE200Return(g,k,r);return;}
        if(DarkKeys && k.Style is 2 or 5 or 11) {
            // SHIFT and 2ndF in yellow, CLS in red, BASIC and TEXT in emerald green (the photos).
            // SHIFT・2ndF は黄色、CLS は赤、BASIC・TEXT はエメラルドグリーン（写真から）。
            // The PC-G820's SHIFT, 2ndF and CLS are white (CLS a little pink), its BASIC and TEXT a blue-green (its photo).
            // PC-G820 の SHIFT・2ndF・CLS は白（CLS は少し赤み）、BASIC・TEXT は青緑（写真から）。
            // The PC-G830's SHIFT and 2ndF are gold, CLS red, BASIC and TEXT green (its photo).
            // PC-G830 の SHIFT・2ndF は金色、CLS は赤、BASIC・TEXT は緑（写真から）。
            var name=model=="PC-G820"?k.Style switch {2=>Color.FromArgb(240,240,234),5=>Color.FromArgb(244,218,216),_=>Color.FromArgb(92,190,182)}
                :model=="PC-G830"?k.Style switch {2=>Color.FromArgb(228,172,84),5=>Color.FromArgb(234,86,102),_=>Color.FromArgb(84,200,132)}
                :k.Style switch {2=>Color.FromArgb(240,222,96),5=>Color.FromArgb(242,112,124),_=>Color.FromArgb(52,196,140)};
            KeyText(g,k.Label,r,PocketLayout.G813?L(k.Label.Length>4?26:24):L(k.Label.Length>4?21:20)*up,name,FontStyle.Bold,Narrow);return;
        }
        if(k.Style==2 && PocketLayout.G813){KeyText(g,k.Label,r,L(k.Label.Length>4?27:25),Color.FromArgb(40,34,24),FontStyle.Bold,Narrow);return;}
        if(k.Style==2 && GoldE200){KeyText(g,k.Label,r,L(k.Label.Length>4?19:18),Color.FromArgb(40,34,24),FontStyle.Bold,Narrow);return;}
        if(k.Style==9){DrawArrow(g,k.Label,r);return;}
        Color ink=k.Style==2?Color.FromArgb(70,56,40):k.Style==12?Color.FromArgb(132,178,246):Color.FromArgb(246,246,242);
        var face=k.Label.Length>=4?Narrow:Latin;
        float size=k.Style==6||k.Style==12?L(k.Label.Length>2?22:k.Label.Length>1?25:32):k.Label.Length==1?L(k.Style==13?26:24):L(k.Label.Length>3?19:21);
        size*=up;
        bool slanted=k.Label is "n!" or "yˣ" or "x²" or "nPr" or "π" or "yˣ∧" or "1/x";
        KeyText(g,k.Label,r,size,ink,FontStyle.Bold|(slanted?FontStyle.Italic:0),face);
    }
    /// <summary>E200 系の ↵ キーの印：E220 は上に (=)、下に ↵。E200 は ↵ だけ（テンキーの ↵ と同じ割合）。</summary>
    void DrawE200Return(Graphics g,Key k,RectangleF r) {
        var mark=r;
        if(k.Label=="(=)") {
            KeyText(g,"(=)",new RectangleF(r.X,r.Y+r.Height*0.06f,r.Width,r.Height*0.22f),L(19),Color.FromArgb(246,246,242),FontStyle.Bold,Latin);
            mark=RectangleF.FromLTRB(r.X,r.Y+r.Height*0.25f,r.Right,r.Bottom);
        }
        // The numeric ↵ of the G850 (PadMark, on a key 48 by 83), stretched to the space.
        // G850 のテンキーの ↵（PadMark、48×83 のキー）の割合で、場所に合わせる。
        var m=PadMark;
        PointF At(float dx,float dy)=>new(mark.X+dx/48f*mark.Width,mark.Y+dy/83f*mark.Height);
        PointF[] arrow=[
            At(m.StemR,m.Top),At(m.StemR,m.BarBottom),At(m.Back,m.BarBottom),At(m.Back,m.HeadBottom),At(m.TipX,m.TipY),
            At(m.Back,m.HeadTop),At(m.Back,m.BarTop),At(m.StemL,m.BarTop),At(m.StemL,m.Top)];
        using var pen=new Pen(Color.FromArgb(240,240,236),L(PocketLayout.G813?3.6f:PocketLayout.G815Case?3.1f:2.6f)){LineJoin=LineJoin.Round};
        g.DrawPolygon(pen,arrow);
    }
    /// <summary>↵ キーの形：上は右側の細い部分、下は2つ分の幅。</summary>
    /// <summary>↵ キーの上の細い部分の左端。</summary>
    static float ReturnTopLeft(RectangleF r)=>r.X+(X(705)-X(676));
    static GraphicsPath ReturnShape(RectangleF r,float radius) {
        float xn=ReturnTopLeft(r),ys=r.Y+(Y(435)-Y(389)),d=radius*2;
        var p=new GraphicsPath();
        p.AddArc(xn,r.Y,d,d,180,90);
        p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.AddArc(r.X,ys,d,d,180,90);
        p.AddLine(r.X+radius,ys,xn,ys);
        p.CloseFigure();
        return p;
    }
    /// <summary>文字のキーの側の ↵（L 字の形）か。</summary>
    static bool MainReturn(Key k)=>!PocketLayout.CharLcd && k.Id=="ENTER" && k.Bounds.X<X(740);
    /// <summary>↵ の印：白い線で縁取った矢印。</summary>
    // Measured on the photo, in pixels from the key's top-left, along the middle of the white line:
    // the stem's left, right and top, the bar's top and bottom, the head's back, top and bottom, and its tip.
    // 写真で測った値（キーの左上からの画素、白い線の中心）：縦棒の左・右・上、横棒の上・下、矢じりの後ろ・上・下、先端。
    static readonly (float StemL,float StemR,float Top,float BarTop,float BarBottom,float Back,float HeadTop,float HeadBottom,float TipX,float TipY)
        MainMark=(38.5f,46.6f,16,51.6f,59.7f,33.5f,44.75f,66.6f,26,55.2f),
        PadMark=(25.8f,35.2f,12,52.3f,65.5f,19,46,74,9.2f,59);
    static void DrawReturnMark(Graphics g,Key k,RectangleF r) {
        var m=MainReturn(k)?MainMark:PadMark;
        PointF At(float dx,float dy)=>new(r.X+L(dx),r.Y+L(dy));
        PointF[] arrow=[
            At(m.StemR,m.Top),At(m.StemR,m.BarBottom),At(m.Back,m.BarBottom),At(m.Back,m.HeadBottom),At(m.TipX,m.TipY),
            At(m.Back,m.HeadTop),At(m.Back,m.BarTop),At(m.StemL,m.BarTop),At(m.StemL,m.Top)];
        using var pen=new Pen(Color.FromArgb(240,240,236),L(1.9f)){LineJoin=LineJoin.Round};
        g.DrawPolygon(pen,arrow);
    }
    /// <summary>カーソルキーの白い三角。</summary>
    static void DrawArrow(Graphics g,string label,RectangleF r) {
        float cx=r.X+r.Width/2,cy=r.Y+r.Height/2,w=L(12),h=L(9);
        PointF[] tri=label switch {
            "▲"=>[new(cx,cy-h),new(cx+w,cy+h),new(cx-w,cy+h)],
            "▼"=>[new(cx-w,cy-h),new(cx+w,cy-h),new(cx,cy+h)],
            "◀"=>[new(cx-w,cy),new(cx+h,cy-w*0.85f),new(cx+h,cy+w*0.85f)],
            _=>[new(cx+w,cy),new(cx-h,cy-w*0.85f),new(cx-h,cy+w*0.85f)]
        };
        using var white=new SolidBrush(Color.FromArgb(244,244,240));g.FillPolygon(white,tri);
    }
    static readonly StringFormat Center=new(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
    /// <summary>文字を範囲の中央に描く（入らなければ縮める）。日本語は日本語の書体で。</summary>
    static void KeyText(Graphics g,string text,RectangleF area,float size,Color color,FontStyle style,FontFamily family) {
        if(text.Any(c=>c>0x2fff && c<0xff00 || c>=0xff61))family=Kana;
        if(!family.IsStyleAvailable(style))style=family.IsStyleAvailable(FontStyle.Bold)?FontStyle.Bold:FontStyle.Regular;
        var font=FontOf(family.Name,size,style);
        var measured=g.MeasureString(text,font,10000,StringFormat.GenericTypographic);
        if(measured.Width>area.Width-1)font=FontOf(family.Name,Math.Max(3,size*(area.Width-1)/measured.Width),style);
        using var brush=new SolidBrush(color);
        g.DrawString(text,font,brush,area,Center);
    }
    /// <summary>テスト用：g に描かせる。</summary>
    internal void TestPaint(Graphics g)=>OnPaint(new PaintEventArgs(g,new Rectangle(0,0,Width,Height)));
    /// <summary>テスト用：clip の範囲だけを描き直すときと同じように、g に描かせる。</summary>
    internal void TestPaint(Graphics g,Rectangle clip) {g.SetClip(clip);OnPaint(new PaintEventArgs(g,clip));g.ResetClip();}
    /// <summary>テスト用：キーを押したときに描き直す範囲（コントロールの座標）。</summary>
    internal Rectangle TestKeyArea(string id) {Arrange();return DeviceArea(KeyArea(Keys.First(k=>k.Id==id)));}
    /// <summary>テスト用：LCD を描き直す範囲（コントロールの座標）。</summary>
    internal Rectangle TestLcdArea() {Arrange();return DeviceArea(LcdRegion());}
    // The LCD with its symbol row, in control pixels, for the manual's close-ups.
    /// <summary>LCD と表示シンボルの範囲（コントロールの座標、マニュアルの画像を切り出すため）。</summary>
    internal Rectangle LcdArea() {
        var r=LcdRegion();
        return Rectangle.Round(new RectangleF(ox+r.X*scale,oy+r.Y*scale,r.Width*scale,r.Height*scale));
    }
    static RectangleF LcdRegion()=>PocketLayout.LcdRegion();
    static RectangleF DotRegion()=>PocketLayout.DotRegion();
    protected override void Dispose(bool disposing) {if(disposing){lcdBitmap.Dispose();chrome?.Dispose();real?.Dispose();}base.Dispose(disposing);}
}
