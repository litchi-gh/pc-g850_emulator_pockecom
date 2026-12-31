// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/avalonia/PocketView.cs (2026-12-02, commit c1f356e) for the layers, the mouse
// and the LCD; the cases, the keys and the legends are src/desktop/PocketSurface.cs's, drawn with Avalonia.
// 重ねた絵・マウス・LCD は E500 の PocketView から、ケース・キー・表示シンボルは src/desktop/PocketSurface.cs の描き方を Avalonia に移したもの。
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Key=PokeCom.PocketLayout.Key;
namespace PokeCom;

/// <summary>
/// 本体の絵（ケース・キー・LCD・表示シンボル）と、キーのクリック。Windows 版の PocketSurface と同じ絵を描く。
/// 重ねた3枚（ケース、表示シンボル、LCD のドット）からなり、変わった1枚だけを描き直す。
/// </summary>
internal sealed class PocketView : Panel
{
    /// <summary>表示するエミュレーションコア（LCD と表示シンボルを読む）。</summary>
    internal Core? Core;
    /// <summary>キーがクリックされたときに、キーの Id を知らせる。</summary>
    internal event Action<string,KeyModifiers>? KeyClicked;
    /// <summary>クリックしたキーからボタンを離したときに、キーの Id と押していたミリ秒を知らせる。</summary>
    internal event Action<string,long>? KeyReleased;
    /// <summary>ボタンで押しているキーの Id と押した時刻（Environment.TickCount64。なければ null）。</summary>
    (string Id,long At)? pressedKey;
    /// <summary>キーのない所（画面だけの表示ではどこでも）のダブルクリックと、ドラッグの始まり。</summary>
    internal event Action? BackgroundDoubleClicked;
    internal event Action<PointerPressedEventArgs>? BackgroundDragged;
    /// <summary>枠のない表示で、絵の端をつかんで大きさを変え始めたこと。</summary>
    internal event Action<WindowEdge,PointerPressedEventArgs>? EdgeDragged;
    /// <summary>絵の端をつかんで大きさを変えられるか（枠のない表示のとき true）。</summary>
    internal bool Resizable;
    /// <summary>今の外観のキーの一覧。</summary>
    internal List<Key> Keys {get;}=[];
    readonly HashSet<string> pressed=[];
    readonly LcdMotion motion=new();
    readonly Layer caseLayer,symbolLayer,dotLayer;
    internal double Zoom=1,Ox,Oy;
    /// <summary>外観（HardwareSettings の外観の名前）。</summary>
    string model="PC-G850V";
    bool realLcd,screenOnly;
    int contrast=LcdGlass.DefaultContrast;
    static double CanvasWidth=>PocketLayout.CanvasWidth;
    static Rect LcdRegion=>Paint.Of(PocketLayout.LcdRegion());
    static Rect DotRegion=>Paint.Of(PocketLayout.DotRegion());
    (Color Lit,Color Unlit,Color Off) Colours {get{var c=LcdGlass.Colors(contrast,realLcd);return (Paint.Of(c.Lit),Paint.Of(c.Unlit),Paint.Of(c.Off));}}
    internal bool RealLcd=>realLcd;
    internal int Contrast=>contrast;
    /// <summary>表示している部分の大きさ（仮想の座標）と、周りの余白（左右・上下それぞれの合計）。</summary>
    internal Size ShownSize=>screenOnly?LcdRegion.Size:new Size(CanvasWidth,400);
    internal double Border=>screenOnly?0:12;

    /// <summary>絵の1枚：描く処理を受け取り、それだけを描く。</summary>
    sealed class Layer(Action<DrawingContext> draw) : Control {
        public override void Render(DrawingContext context)=>draw(context);
    }
    internal PocketView() {
        Focusable=true;Background=Brushes.Transparent;ClipToBounds=true;
        caseLayer=new(DrawCase){IsHitTestVisible=false};symbolLayer=new(DrawSymbolLayer){IsHitTestVisible=false};dotLayer=new(DrawDots){IsHitTestVisible=false};
        RenderOptions.SetBitmapInterpolationMode(dotLayer,BitmapInterpolationMode.None);
        Children.AddRange([caseLayer,symbolLayer,dotLayer]);
        SetKeys();
    }
    void SetKeys(){Keys.Clear();Keys.AddRange(PocketLayout.KeysOf(model));}
    /// <summary>外観を切り替える。系統（PC-G850 系・E200 系・G813・G815）が変われば、キーの並びと LCD の大きさも変わる。</summary>
    internal void SetModel(string value) {
        if(!HardwareSettings.Known(value))throw new ArgumentException("Unknown appearance");
        if(model==value && PocketLayout.Kind==HardwareSettings.FamilyOf(value))return;
        model=value;PocketLayout.SetFamily(HardwareSettings.FamilyOf(value));
        pressed.Clear();SetKeys();Redraw();
    }
    internal void SetLcd(bool real,int value){realLcd=real;contrast=Math.Clamp(value,0,100);Redraw();}
    internal void SetAfterimage(bool on,bool real=false)=>motion.SetAfterimage(on,real);
    /// <summary>試験用：いま描いているドットの濃さ（0〜255）。</summary>
    internal byte[] TestShade=>motion.Shade;
    internal void SetScreenOnly(bool value){if(screenOnly==value)return;screenOnly=value;Redraw();}
    /// <summary>全部を描き直す。</summary>
    internal void Redraw(){InvalidateArrange();InvalidateCase();symbolLayer.InvalidateVisual();dotLayer.InvalidateVisual();}
    internal void SetPressed(string id,bool down){if(down?pressed.Add(id):pressed.Remove(id))InvalidateCase();}
    internal void ReleaseKeys(){if(pressed.Count==0)return;pressed.Clear();InvalidateCase();}
    /// <summary>ケースの絵を描き直すたびに増える数（録画がケースの絵を描き直すかを決める）。</summary>
    internal int CaseVersion {get;private set;}
    void InvalidateCase(){CaseVersion++;caseLayer.InvalidateVisual();}

    protected override Size MeasureOverride(Size available) {
        foreach(var c in Children)c.Measure(available);
        return new Size(double.IsInfinity(available.Width)?0:available.Width,double.IsInfinity(available.Height)?0:available.Height);
    }
    protected override Size ArrangeOverride(Size size) {
        var was=(Zoom,Ox,Oy);
        (Zoom,Ox,Oy)=Fit(size);
        foreach(var c in Children)c.Arrange(new Rect(size));
        if(was!=(Zoom,Ox,Oy)){InvalidateCase();symbolLayer.InvalidateVisual();dotLayer.InvalidateVisual();}
        return size;
    }
    /// <summary>その大きさに絵が収まる倍率と位置（ArrangeOverride の決め方）。</summary>
    (double Zoom,double Ox,double Oy) Fit(Size size) {
        if(screenOnly) {
            var region=LcdRegion;
            double zoom=Math.Max(0.01,Math.Min(size.Width/region.Width,size.Height/region.Height));
            return (zoom,(size.Width-region.Width*zoom)/2-region.X*zoom,(size.Height-region.Height*zoom)/2-region.Y*zoom);
        }
        double fit=Math.Max(0.01,Math.Min((size.Width-12)/CanvasWidth,(size.Height-12)/400));
        return (fit,(size.Width-CanvasWidth*fit)/2,(size.Height-400*fit)/2);
    }
    // Copied from PockeCom_PC-E500/Emulator/src/avalonia/PocketView.cs (RenderFrame, 2026-12-27).
    /// <summary>録画の1コマ：見えているのと同じ絵（ケースか画面だけか）を、その大きさに収めて描く。</summary>
    /// <remarks>ウィンドウの絵とは別のビットマップで LCD を描くので、ウィンドウの表示は変わらない。UI スレッドから呼ぶ。</remarks>
    /// <param name="body">true ならケースの1枚、false なら表示シンボルと LCD のドットを描く</param>
    internal void RenderFrame(DrawingContext g,Size size,bool body) {
        var was=(Zoom,Ox,Oy);
        (Zoom,Ox,Oy)=Fit(size);frameSize=size;
        try {
            if(body)DrawCase(g);
            else{DrawSymbolLayer(g);DrawDots(g);}
        }
        finally{frameSize=null;(Zoom,Ox,Oy)=was;}
    }
    /// <summary>録画の1コマを描いている間だけ、その大きさ（ほかは null）。</summary>
    Size? frameSize;
    Rect ToView(Rect r)=>new(Ox+r.X*Zoom,Oy+r.Y*Zoom,r.Width*Zoom,r.Height*Zoom);
    /// <summary>LCD と表示シンボルの範囲（コントロールの座標）。</summary>
    internal Rect LcdArea=>ToView(LcdRegion);

    // --- The mouse -------------------------------------------------------------
    Key? KeyAt(Point at) {
        if(screenOnly)return null;
        var p=new System.Drawing.PointF((float)((at.X-Ox)/Zoom),(float)((at.Y-Oy)/Zoom));
        foreach(var k in Keys)if(k.Bounds.Contains(p))return k;
        return null;
    }
    /// <summary>表示している絵の範囲。本体だけならケースの外形、画面だけなら全体。</summary>
    Rect PictureArea=>screenOnly?new Rect(Bounds.Size):ToView(Paint.Of(PocketLayout.Body));
    /// <summary>点が絵のどの端にあるか（端でなければ null）。キーの上は端にしない。</summary>
    internal WindowEdge? EdgeAt(Point p) {
        if(!Resizable)return null;
        var r=PictureArea;if(!r.Contains(p) || KeyAt(p) is not null)return null;
        double g=Math.Max(3,Math.Min(8,6*Zoom)),c=g*2;
        bool l=p.X<r.Left+g,rt=p.X>=r.Right-g,t=p.Y<r.Top+g,b=p.Y>=r.Bottom-g;
        bool lc=p.X<r.Left+c,rc=p.X>=r.Right-c,tc=p.Y<r.Top+c,bc=p.Y>=r.Bottom-c;
        if((t&&lc)||(l&&tc))return WindowEdge.NorthWest;
        if((t&&rc)||(rt&&tc))return WindowEdge.NorthEast;
        if((b&&lc)||(l&&bc))return WindowEdge.SouthWest;
        if((b&&rc)||(rt&&bc))return WindowEdge.SouthEast;
        return l?WindowEdge.West:rt?WindowEdge.East:t?WindowEdge.North:b?WindowEdge.South:null;
    }
    static readonly Cursor Hand=new(StandardCursorType.Hand);
    static readonly Dictionary<WindowEdge,Cursor> Edges=new() {
        [WindowEdge.West]=new(StandardCursorType.LeftSide),[WindowEdge.East]=new(StandardCursorType.RightSide),[WindowEdge.North]=new(StandardCursorType.TopSide),[WindowEdge.South]=new(StandardCursorType.BottomSide),
        [WindowEdge.NorthWest]=new(StandardCursorType.TopLeftCorner),[WindowEdge.NorthEast]=new(StandardCursorType.TopRightCorner),[WindowEdge.SouthWest]=new(StandardCursorType.BottomLeftCorner),[WindowEdge.SouthEast]=new(StandardCursorType.BottomRightCorner)
    };
    (PointerPressedEventArgs Args,Point At)? dragFrom;
    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        base.OnPointerPressed(e);
        Focus();
        if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
        var at=e.GetPosition(this);
        if(KeyAt(at) is Key k){dragFrom=null;pressedKey=(k.Id,Environment.TickCount64);KeyClicked?.Invoke(k.Id,e.KeyModifiers);e.Handled=true;return;}
        if(e.ClickCount%2==0){dragFrom=null;BackgroundDoubleClicked?.Invoke();return;}
        if(EdgeAt(at) is WindowEdge edge){EdgeDragged?.Invoke(edge,e);return;}
        dragFrom=(e,at);
    }
    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        var at=e.GetPosition(this);
        Cursor=KeyAt(at) is not null?Hand:EdgeAt(at) is WindowEdge edge?Edges[edge]:null;
        // Past a small distance, so that a double-click still reads as one.
        if(dragFrom is {} from && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && (Math.Abs(at.X-from.At.X)>4 || Math.Abs(at.Y-from.At.Y)>4)) {
            dragFrom=null;BackgroundDragged?.Invoke(from.Args);
        }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);dragFrom=null;
        if(pressedKey is {} key){pressedKey=null;KeyReleased?.Invoke(key.Id,Environment.TickCount64-key.At);}
    }

    // --- The LCD ---------------------------------------------------------------
    /// <summary>表示シンボルの点灯ビット（LcdGlass.Legends の Bit）。</summary>
    uint Symbols=>Core?.Symbols??0;
    readonly byte[] shown=new byte[LcdSize.W*LcdSize.H];
    uint shownSymbols;
    bool shownAny;
    /// <summary>LCD を読み直したあとに呼ぶ：ドットか表示シンボルが変わっていれば、それだけを描き直させる。</summary>
    internal void UpdateLcd() {
        if(Core is null)return;
        motion.Settle(Core.Cycles/(double)Core.ClockHz,Core.Duty,Core.Scan);
        var symbols=Symbols;
        if(!shownAny || symbols!=shownSymbols){shownSymbols=symbols;symbolLayer.InvalidateVisual();}
        if(shownAny && !motion.OffsetsChanged && motion.Shade.AsSpan().SequenceEqual(shown))return;
        motion.Shade.CopyTo(shown,0);shownAny=true;
        dotLayer.InvalidateVisual();
    }
    WriteableBitmap? picture,framePicture;
    /// <summary>ドットの濃さから LCD の絵のピクセルを作るもの（frameReal は録画の1コマ用）。</summary>
    readonly RealLcd real=new(),frameReal=new();
    // The pixels are worked out at the screen's own resolution and drawn one to
    // one: scaled by the system, the gaps between the dots would come out uneven.
    /// <summary>LCD のドットを、画面の実際のピクセルで作って等倍で描く（標準の表示も、ドットの縁をピクセルに合わせる）。</summary>
    void DrawDots(DrawingContext g) {
        var (lit,unlit,_)=Colours;
        if(Core is null) {
            using(g.PushTransform(Transform))Paint.TextAt(g,PokeCom.L.T("ROMを開いてください","Open a ROM"),DotRegion.X+6,DotRegion.Y+10,12,lit);
            return;
        }
        double scaling=frameSize is null?TopLevel.GetTopLevel(this)?.RenderScaling??1:1;
        var lcd=frameSize is null?real:frameReal;
        ref var bitmap=ref frameSize is null?ref picture:ref framePicture;
        var area=ToView(DotRegion);
        var r=new PixelRect((int)Math.Round(area.X*scaling),(int)Math.Round(area.Y*scaling),Math.Max(1,(int)Math.Round(area.Width*scaling)),Math.Max(1,(int)Math.Round(area.Height*scaling)));
        bool spaced=realLcd && PokeCom.RealLcd.Fits(r.Width,r.Height);
        var drawLit=System.Drawing.Color.FromArgb(lit.R,lit.G,lit.B);var drawUnlit=System.Drawing.Color.FromArgb(unlit.A,unlit.R,unlit.G,unlit.B);
        bool changed=lcd.Update(r.Width,r.Height,drawLit,drawUnlit,spaced,motion.Shade,motion.Slides);
        if(bitmap is null || bitmap.PixelSize!=r.Size){bitmap?.Dispose();bitmap=new WriteableBitmap(r.Size,new Vector(96,96),PixelFormat.Bgra8888,AlphaFormat.Premul);changed=true;}
        if(changed) {
            using var frame=bitmap.Lock();
            for(int y=0;y<r.Height;y++)Marshal.Copy(lcd.Argb,y*r.Width,frame.Address+y*frame.RowBytes,r.Width);
        }
        g.DrawImage(bitmap,new Rect(0,0,r.Width,r.Height),new Rect(r.X/scaling,r.Y/scaling,r.Width/scaling,r.Height/scaling));
    }
    Matrix Transform=>Matrix.CreateScale(Zoom,Zoom)*Matrix.CreateTranslation(Ox,Oy);
    /// <summary>LCD の表示シンボル（RUN・PRO・2ndF・CAPS・BUSY・BATT など）を、点灯していれば濃く、消えていれば薄く描く。</summary>
    void DrawSymbolLayer(DrawingContext g) {
        var (lit,_,off)=Colours;uint bits=Symbols;
        using var _t=g.PushTransform(Transform);
        double cap=LcdGlass.Cap;
        foreach(var s in LcdGlass.Legends) {
            var color=(bits>>s.Bit&1)!=0?lit:off;
            if(s.Boxed) {
                // A solid block with the name cut out of it (BATT, M). BATT is a battery: the
                // block has a terminal on its left, 0.1 of its height wide and 0.4 of it tall.
                // 塗った四角に名前を抜く。BATT は電池の形で、左に端子（高さの 0.1 の幅・0.4 の高さ）がつく。
                var block=Paint.Solid(color);
                double left=s.Left-cap*0.3,height=cap*1.7;
                g.FillRectangle(block,new Rect(left,s.Middle-height/2,s.Right-s.Left+cap*0.6,height));
                if(s.Name=="BATT")g.FillRectangle(block,new Rect(left-height*0.1,s.Middle-height*0.2,height*0.1+0.5,height*0.4));
                Paint.Lettering(g,s.Name,s.Left,s.Right,s.Middle-cap/2,s.Middle+cap/2,Paint.Of(LcdGlass.Glass),false);
            }
            else Paint.Lettering(g,s.Name,s.Left,s.Right,s.Middle-cap/2,s.Middle+cap/2,color,false);
        }
    }

    // --- The case ----------------------------------------------------------------
    // PocketLayout's photo pixels to the virtual coordinates, as PocketSurface takes them.
    // 写真の画素を仮想の座標にする（PocketSurface と同じ）。
    static double L(double pixels)=>PocketLayout.L((float)pixels);
    static double X(double px)=>PocketLayout.X((float)px);
    static double Y(double py)=>PocketLayout.Y((float)py);
    static Rect P(double x,double y,double w,double h)=>Paint.Of(PocketLayout.P((float)x,(float)y,(float)w,(float)h));
    static Rect LTRB(double left,double top,double right,double bottom)=>new(left,top,right-left,bottom-top);
    static Color Rgb(byte r,byte g,byte b)=>Color.FromRgb(r,g,b);
    static Color Argb(byte a,byte r,byte g,byte b)=>Color.FromArgb(a,r,g,b);
    static readonly Color White=Colors.White,Black=Colors.Black,Print=Rgb(236,236,232);
    static Color Mix(Color a,Color b,double t)=>Paint.Mix(a,b,t);
    static void Line(DrawingContext g,IPen pen,double x0,double y0,double x1,double y1)=>g.DrawLine(pen,new Point(x0,y0),new Point(x1,y1));
    static void Polyline(DrawingContext g,IPen pen,params Point[] points)=>g.DrawGeometry(null,pen,Paint.Lines(false,points));
    /// <summary>角ごとに丸みの違う四角形（左上・右上・右下・左下）。</summary>
    static RoundedRect Corners(Rect r,double tl,double tr,double br,double bl)=>new(r,new CornerRadius(tl,tr,br,bl));
    /// <summary>楕円の弧（角度は x 軸から時計回りの度、GDI の DrawArc と同じ）。</summary>
    static void Arc(DrawingContext g,IPen pen,Rect box,double start,double sweep) {
        Point At(double degrees){double a=degrees*Math.PI/180;return new(box.Center.X+box.Width/2*Math.Cos(a),box.Center.Y+box.Height/2*Math.Sin(a));}
        var shape=new StreamGeometry();
        using(var s=shape.Open()){s.BeginFigure(At(start),false);s.ArcTo(At(start+sweep),new Size(box.Width/2,box.Height/2),0,sweep>180,SweepDirection.Clockwise);s.EndFigure(false);}
        g.DrawGeometry(null,pen,shape);
    }
    /// <summary>ガラス（ガラスの範囲で上から下へのグラデーション、角を丸め、内側に細い縁）。</summary>
    static void Glass(DrawingContext g,double radius) {
        var (glass,top,bottom)=GlassPanel;
        g.DrawRectangle(Paint.Gradient(glass,top,bottom),Paint.Pen(Argb(110,0,0,0),1),new RoundedRect(glass,radius));
    }
    static (Rect Rect,Color Top,Color Bottom) GlassPanel {get{var p=PocketLayout.GlassPanel();return (Paint.Of(p.Rect),Paint.Of(p.Top),Paint.Of(p.Bottom));}}
    void DrawCase(DrawingContext g) {
        using var _t=g.PushTransform(Transform);
        if(screenOnly) {
            // The glass alone, square and out to the edges.
            var (glass,top,bottom)=GlassPanel;
            var view=frameSize??Bounds.Size;
            g.FillRectangle(Paint.Gradient(glass,top,bottom),new Rect(-Ox/Zoom,-Oy/Zoom,view.Width/Zoom,view.Height/Zoom));
            return;
        }
        DrawBody(g);
        DrawTransportFrame(g);
        foreach(var k in Keys)DrawKey(g,k);
    }
    /// <summary>外観ごとの色：本体の上・下、液晶のまわりのパネル、右端の部品。G850・G850S は灰色に黒いパネル、V・VS は紺（写真から取った色）。</summary>
    (Color Top,Color Bottom,Color Panel,Color End) BodyColors()=>model switch {
        "PC-G850"=>(Rgb(112,114,110),Rgb(84,86,83),Rgb(16,16,16),Rgb(92,94,91)),
        "PC-G850S"=>(Rgb(116,118,114),Rgb(88,90,87),Rgb(18,18,18),Rgb(96,98,95)),
        "PC-G850VS"=>(Rgb(50,54,74),Rgb(34,37,52),Rgb(40,41,48),Rgb(38,41,56)),
        _=>(Rgb(58,63,88),Rgb(40,44,64),Rgb(52,54,62),Rgb(44,48,66))
    };
    /// <summary>本体（外形・上ぶた・右端の部品・左の出っ張り・パネル・ロゴと型番・ガラス・行の目印・桁の目盛り・ケースの印）を描く。</summary>
    void DrawBody(DrawingContext g) {
        if(PocketLayout.E200){DrawBodyE200(g);return;}
        if(PocketLayout.G813){DrawBodyG813(g);return;}
        if(PocketLayout.G815Case){DrawBodyG815(g);return;}
        var (top,bottom,panelColor,endColor)=BodyColors();
        // The left side: the cover over the terminals (y 161-452). Drawn before the case, so only the
        // edge standing out of the case shows; the case runs straight past it.
        // 左側面：端子のフタ（y 161〜452）。本体より先に描き、本体の縁から外に出た部分だけが見える。
        var side=LTRB(X(86),Y(161),X(98),Y(452));
        Paint.Rounded(g,Paint.Gradient(side,Mix(bottom,White,0.14),Mix(bottom,Black,0.25),true),Paint.Pen(Argb(170,0,0,0),1.4),side,L(5));
        // The case: the face, and the end piece to the right of the ridge at x 1070.
        var face=P(90,43,1027,514);
        var body=Corners(face,L(34),L(24),L(20),L(26));
        g.DrawRectangle(Paint.Gradient(face,top,bottom),null,body);
        var end=P(1072,43,45,514);
        using(g.PushClip(body)) {
            g.FillRectangle(Paint.Gradient(end,Mix(endColor,White,0.06),Mix(endColor,Black,0.2),true),end);
            g.FillRectangle(Paint.Gradient(P(1064,50,10,10),Argb(60,255,255,255),Argb(0,255,255,255),true),P(1066,58,8,480));
            var seam=Paint.Pen(Argb(150,0,0,0),1);
            Line(g,seam,X(1065),Y(60),X(1065),Y(540));
            Line(g,seam,X(1074),Y(210),X(1117),Y(210));Line(g,seam,X(1074),Y(492),X(1117),Y(492));
            // The top cover: a lighter band across the top, down to the groove above the panel.
            var cover=P(90,43,980,43);
            g.FillRectangle(Paint.Gradient(cover,Argb(56,255,255,255),Argb(14,255,255,255)),cover);
            Line(g,Paint.Pen(Argb(200,0,0,0),L(3)),PocketLayout.Panel.X,Y(85),X(1064),Y(85));
            Line(g,Paint.Pen(Argb(80,255,255,255),1),X(125),Y(45),X(1040),Y(45));
        }
        g.DrawRectangle(null,Paint.Pen(Argb(170,0,0,0),1.4),body);
        // The panel round the glass: square on the left, rounded on the right, with a dark rim.
        g.DrawRectangle(Paint.Solid(panelColor),Paint.Pen(Argb(220,0,0,0),L(2.6)),Corners(Paint.Of(PocketLayout.Panel),0,L(16),L(16),0));
        // Lettering measured on a PC-G850V; another model name is set in the same lettering.
        Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(160),Y(109.5),X(295),Y(129.5)),Paint.Heavy);
        string plate="POCKET COMPUTER "+model;
        double measured=Paint.InkWidth(Paint.Latin,"POCKET COMPUTER PC-G850V"),ratio=measured>0?Paint.InkWidth(Paint.Latin,plate)/measured:1;
        Paint.LetteringIn(g,Paint.Latin,plate,X(312),X(312)+L(205)*ratio,Y(120.5),Y(132),White,false);
        DrawGraphicLogo(g,532,97.3,145.5,16.6,White);
        Paint.DrawPicture(g,"clanguage.png","C-LANGUAGE",LTRB(X(546),Y(119.6),X(661.2),Y(132.9)),Paint.Latin);
        Glass(g,L(3));
        // The marks beside each line of text, and the column scale under the glass.
        var mark=Paint.Solid(Print);
        for(int row=0;row<6;row++) {
            double y=Y(156+23.3*row)-L(1.7);
            g.FillRectangle(mark,new Rect(X(129),y,L(18),L(3.4)));g.FillRectangle(mark,new Rect(X(690),y,L(18),L(3.4)));
        }
        var dots=DotRegion;double dotW=dots.Width/LcdSize.W;
        for(int col=0;col<24;col++) {
            double x=dots.X+(col*6+2.5)*dotW;
            if(col%5==0)Paint.KeyText(g,col.ToString(),new Rect(x-L(14),Y(300),L(28),L(14)),L(12),Print,false,Paint.Latin);
            else g.DrawEllipse(mark,null,new Rect(x-L(1.7),Y(307)-L(1.7),L(3.4),L(3.4)));
        }
        // Printed on the case: the line over OFF and ON, the kana marks.
        Polyline(g,Paint.Pen(Print,L(1.6)),new(X(957),Y(131)),new(X(957),Y(117)),new(X(1003),Y(117)));
        var thin=Paint.Pen(Print,L(1.3));
        Polyline(g,thin,new(X(1000),Y(298)),new(X(1000),Y(288)),new(X(1007),Y(288)));
        Polyline(g,thin,new(X(1047),Y(296)),new(X(1054),Y(296)),new(X(1054),Y(286)));
        foreach(var (bx,by) in new[]{(866.0,508.0),(992.0,508.0),(609.0,458.0)})g.DrawRectangle(null,thin,new Rect(X(bx),Y(by),L(7),L(8)));
        Paint.KeyText(g,"RESET",new Rect(X(140),Y(468),L(56),L(15)),L(13),Print,false,Paint.Latin);
    }
    // The GRAPHIC logo: the shape traced over a close-up of the case (GraphicLogo), laid at x, y, w, h of the photo.
    // GRAPHIC のロゴ：接写に重ねて写し取った形（GraphicLogo）を、写真の x・y・幅・高さの所に置く。
    static void DrawGraphicLogo(DrawingContext g,double x,double y,double w,double h,Color color) {
        const float W=GraphicLogo.Right-GraphicLogo.Left,H=GraphicLogo.Bottom-GraphicLogo.Top;
        using var path=GraphicLogo.Build((px,py)=>new System.Drawing.PointF((float)X(x+(px-GraphicLogo.Left)*w/W),(float)Y(y+(py-GraphicLogo.Top)*h/H)));
        var shape=new StreamGeometry();
        using(var s=shape.Open()) {
            s.SetFillRule(FillRule.EvenOdd);
            foreach(var polygon in path.Polygons) {
                s.BeginFigure(new Point(polygon[0].X,polygon[0].Y),true);
                foreach(var p in polygon.Skip(1))s.LineTo(new Point(p.X,p.Y));
                s.EndFigure(true);
            }
        }
        g.DrawGeometry(Paint.Solid(color),null,shape);
    }
    // The E200 series, measured on a PC-E220 photo (pixels of that photo; X, Y, L, P take them while
    // PocketLayout.E200). The photo leans a little; the case is drawn square.
    // E200 系（PC-E220 の写真の画素で測った）。写真は少し斜めなので、外形は四角に直す。
    /// <summary>E200 系の外観ごとの色：本体の上・下、ロゴの帯、ひだ、右のロゴ。E220 は黒、E200 は灰色。</summary>
    (Color Top,Color Bottom,Color Band,Color Ribs,Color Logo) E200Colors()=>model=="PC-E200"
        ?(Rgb(128,128,126),Rgb(96,96,95),Rgb(125,125,123),Rgb(150,150,148),Rgb(224,66,56))
        :model=="PC-G801"?(Rgb(114,114,113),Rgb(86,86,86),Rgb(112,112,111),Rgb(132,132,131),Rgb(226,226,222))
        :model=="PC-G802"?(Rgb(52,54,60),Rgb(30,31,36),Rgb(36,37,42),Rgb(140,142,150),Rgb(206,176,100))
        :model=="PC-G811"?(Rgb(52,54,60),Rgb(30,31,36),Rgb(36,37,42),Rgb(140,142,150),Rgb(124,170,222))
        :(Rgb(56,59,68),Rgb(32,33,39),Rgb(44,46,54),Rgb(150,154,164),Rgb(204,172,142));
    /// <summary>E200 系の本体（外形・ひだ・ロゴの帯・液晶の枠・ガラス・目盛り・行の目印）を描く。</summary>
    void DrawBodyE200(DrawingContext g) {
        var (top,bottom,band,ribs,logo)=E200Colors();
        var face=P(28,22,1317,608);
        var body=Corners(face,L(34),L(46),L(30),L(30));
        g.DrawRectangle(Paint.Gradient(face,top,bottom),null,body);
        using(g.PushClip(body)) {
            // The ribbed strip along the top, and the logo band under it.
            // 上の縁のひだと、その下のロゴの帯。
            var strip=P(108,30,1172,27);
            bool grey=model is "PC-E200" or "PC-G801";
            g.FillRectangle(Paint.Solid(grey?Mix(band,Black,0.12):Mix(band,Black,0.3)),strip);
            var rib=new Pen(Paint.Gradient(strip,ribs,Mix(ribs,Black,grey?0.3:0.6)),L(3.2));
            for(double x=111;x<1278;x+=6.3)Line(g,rib,X(x),strip.Top+L(2),X(x),strip.Bottom-L(2));
            var logoBand=P(108,57,1172,66);
            g.FillRectangle(Paint.Solid(band),logoBand);
            Line(g,Paint.Pen(Argb(170,0,0,0),L(2)),logoBand.Left,logoBand.Top,logoBand.Right,logoBand.Top);
            Line(g,Paint.Pen(Argb(70,255,255,255),L(1.4)),logoBand.Left,logoBand.Bottom,logoBand.Right,logoBand.Bottom);
            // The step down to the lower case, just under the logo band.
            // 下のケースへの段（ロゴの帯のすぐ下）。
            Line(g,Paint.Pen(Argb(150,0,0,0),L(2.4)),X(28),Y(126),X(1345),Y(126));
            Line(g,Paint.Pen(Argb(40,255,255,255),L(1.2)),X(28),Y(128.5),X(1345),Y(128.5));
        }
        g.DrawRectangle(null,Paint.Pen(Argb(170,0,0,0),1.4),body);
        // Lettering: SHARP, the model, and the logo at the right.
        // 印字：SHARP、型番、右のロゴ。
        Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(138),Y(80),X(294),Y(101)),Paint.Heavy);
        Paint.LetteringIn(g,Paint.Latin,"POCKET COMPUTER",X(324),X(484),Y(86),Y(97),White,false);
        Paint.LetteringIn(g,Paint.Latin,model,X(502),X(569),Y(86),Y(97),White,false);
        if(model=="PC-E200")Paint.DrawPicture(g,"programfile.png","PROGRAM FILE",LTRB(X(885),Y(78),X(1258),Y(106.4)),Paint.Heavy,logo);
        else if(model=="PC-G801") {
            Paint.LetteringIn(g,Paint.Latin,"SCIENTIFIC  CALCULATIONS",X(1062.6),X(1224.1),Y(70),Y(77.4),logo,false);
            Paint.LetteringIn(g,Paint.Latin,"BASIC / CASL / TEXT  EDITOR",X(1062.6),X(1224.1),Y(81.4),Y(89),logo,false);
            Paint.LetteringIn(g,Paint.Latin,"MACHINE  LANGUAGE  MONITOR",X(1041.3),X(1224.1),Y(93.4),Y(101),logo,false);
        }
        else if(model is "PC-G802" or "PC-G811")Paint.LetteringIn(g,Paint.Gothic,"Assembler",X(941),X(1247),Y(76),Y(105),logo,true);
        else Paint.LetteringIn(g,Paint.Gothic,"ENGINEER SOFTWARE & ASSEMBLER",X(769),X(1260),Y(79),Y(94),logo,false);
        // The dark window round the glass, the three dots at its left.
        // ガラスのまわりの暗い枠と、その左の3つの点。
        g.DrawRectangle(Paint.Solid(26,22,24),Paint.Pen(Argb(60,255,255,255),L(1.4)),new RoundedRect(Paint.Of(PocketLayout.Panel),L(14)));
        foreach(double y in new[]{222.0,248.0,275.0}) {
            var box=new Rect(X(63),Y(y-4),L(8),L(8));
            g.DrawEllipse(Paint.Solid(14,14,16),null,box);
            Arc(g,Paint.Pen(Argb(70,255,255,255),L(1)),box,200,120);
        }
        Glass(g,L(3));
        // The column scale above the glass (a number every 5, a dot between), the marks beside the four lines.
        // ガラスの上の桁の目盛り（5桁ごとに数、間に点）と、4行の横の目印。
        var markColor=Rgb(200,200,196);var mark=Paint.Solid(markColor);
        for(int col=0;col<24;col++) {
            double x=X(173+col*24.5+10.2);
            if(col%5==0)Paint.KeyText(g,col.ToString(),new Rect(x-L(14),Y(164),L(28),L(14)),L(13),markColor,false,Paint.Latin);
            else g.DrawEllipse(mark,null,new Rect(x-L(2),Y(172)-L(2),L(4),L(4)));
        }
        var thin=Paint.Pen(Argb(70,200,200,196),L(1));
        for(int row=0;row<4;row++) {
            double y=Y(209+27.5*row);
            Line(g,thin,X(114),y,X(143),y);
            g.FillRectangle(mark,new Rect(X(143),y-L(1.6),L(11),L(3.2)));g.FillRectangle(mark,new Rect(X(772),y-L(1.6),L(11),L(3.2)));
        }
        // The PC-E200's ON and OFF sit in a dark recess together.
        // PC-E200 の ON と OFF は、いっしょに暗いくぼみに入っている。
        if(GoldE200)g.DrawRectangle(Paint.Solid(Argb(70,0,0,0)),Paint.Pen(Argb(50,255,255,255),L(1.2)),new RoundedRect(P(91,372,56,110),L(6)));
        // RESET over its hole, clear of the recess's rim (x 147) and of A's print.
        // RESET は穴の上に。くぼみの縁（x 147）にも A の印字にもかからない幅に収める。
        Paint.KeyText(g,"RESET",LTRB(X(148),Y(426),X(191),Y(442)),L(13),Print,false,Paint.Latin);
    }
    /// <summary>PC-G813 の本体（外形・黒いパネル・ロゴ・ガラス・目盛り・C-LANGUAGE・すき間・SYSTEM BUS のふた）を描く。G803・G805・G820・G830 は色違い。</summary>
    void DrawBodyG813(DrawingContext g) {
        var face=P(0,418,1665,810);
        var body=new RoundedRect(face,L(18));
        bool g803=model=="PC-G803",g805=model=="PC-G805",g820=model=="PC-G820",g830=model=="PC-G830",lit=g805 || g820 || g830;
        var (shellTop,shellBottom)=g803?(Rgb(46,54,62),Rgb(32,38,45)):g805?(Rgb(158,154,145),Rgb(122,119,114))
            :g820?(Rgb(140,123,86),Rgb(106,93,58)):g830?(Rgb(110,105,101),Rgb(84,80,77)):(Rgb(92,102,122),Rgb(70,77,92));
        g.DrawRectangle(Paint.Gradient(face,shellTop,shellBottom),null,body);
        using(g.PushClip(body)) {
            // The serrated top edge.
            // 上の縁のぎざぎざ。
            var tooth=Paint.Pen(Argb(70,0,0,0),L(3));
            for(double x=20;x<1650;x+=14)Line(g,tooth,X(x),Y(418),X(x),Y(424));
            Line(g,Paint.Pen(Argb(60,255,255,255),L(2)),X(0),Y(428),X(1665),Y(428));
        }
        g.DrawRectangle(null,Paint.Pen(Argb(170,0,0,0),1.4),body);
        // The black panel round the logo and the glass, its fine ribs at the left and below.
        // ロゴとガラスのまわりの黒いパネル。左と下に細いすじ。
        var panel=Paint.Of(PocketLayout.Panel);
        g.DrawRectangle(Paint.Gradient(panel,Rgb(40,40,46),Rgb(22,22,26)),Paint.Pen(Argb(200,0,0,0),L(2.4)),Corners(panel,L(6),L(14),L(14),L(6)));
        // The PC-G805's, G820's and G830's panels are plain black, with no ribs (their photos).
        // PC-G805・G820・G830 のパネルはすじのない黒（写真から）。
        if(!lit) {
            var rib=Paint.Pen(Argb(60,255,255,255),L(1));
            for(double y=560;y<852;y+=6)Line(g,rib,X(12),Y(y),X(160),Y(y));
            for(double y=824;y<852;y+=6)Line(g,rib,X(160),Y(y),X(1040),Y(y));
        }
        var cream=Rgb(234,230,212);var goldLine=Paint.Pen(Rgb(214,192,124),L(3.4));
        if(g805) {
            // The lettering just above the glass: SHARP in cream, POCKET COMPUTER over the model, Assembler in blue, a gold line.
            // ガラスのすぐ上の文字：クリーム色の SHARP、POCKET COMPUTER とその下に型番、青い Assembler、金色の線。
            Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(101.9),Y(537.8),X(300.8),Y(565.2)),Paint.Heavy,Rgb(214,194,146));
            Paint.LetteringIn(g,Paint.Latin,"POCKET COMPUTER",X(330.5),X(538.9),Y(531.5),Y(545.1),cream,false);
            Paint.LetteringIn(g,Paint.Latin,model,X(328.8),X(418.5),Y(551.7),Y(565.2),cream,false);
            Paint.LetteringIn(g,Paint.Gothic,"Assembler",X(630.8),X(937.3),Y(536.1),Y(566.9),Rgb(56,108,196),true);
            Line(g,goldLine,X(30),Y(583.7),X(1042),Y(583.7));
        } else if(g820) {
            Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(98.3),Y(532.7),X(298.5),Y(562.6)),Paint.Heavy,Rgb(214,194,146));
            Paint.LetteringIn(g,Paint.Latin,"POCKET COMPUTER",X(325.8),X(532.8),Y(527.2),Y(544.9),cream,true);
            Paint.LetteringIn(g,Paint.Latin,model,X(325.8),X(415.7),Y(547.6),Y(565.3),cream,true);
            Paint.LetteringIn(g,Paint.Latin,"SCIENTIFIC CALCULATIONS",X(656.7),X(942.7),Y(525.9),Y(543.6),cream,true);
            Paint.LetteringIn(g,Paint.Latin,"BASIC/CASL/TEXT EDITOR",X(656.7),X(942.7),Y(549),Y(566.7),cream,true);
            Line(g,goldLine,X(25),Y(585.8),X(1042),Y(585.8));
        } else if(g830) {
            var goldPrint=Rgb(226,192,124);
            Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(94.3),Y(535.9),X(291.5),Y(566.4)),Paint.Heavy,goldPrint);
            var grey=Rgb(206,206,200);
            Paint.LetteringIn(g,Paint.Latin,"POCKET COMPUTER",X(319.4),X(529.7),Y(530.3),Y(548.4),grey,false);
            Paint.LetteringIn(g,Paint.Latin,model,X(320.1),X(410.3),Y(552.7),Y(569.5),grey,false);
            Paint.LetteringIn(g,Paint.Gothic,"Assembler",X(646.6),X(937.1),Y(524.1),Y(546.5),goldPrint,true);
            Paint.LetteringIn(g,Paint.Latin,"C-LANGUAGE",X(710.7),X(873.7),Y(554.6),Y(573.9),goldPrint,true);
            Line(g,goldLine,X(25),Y(589.4),X(1042),Y(589.4));
        } else {
            Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(100),Y(505),X(298),Y(535)),Paint.Heavy);
            Paint.LetteringIn(g,Paint.Latin,"POCKET COMPUTER",X(325),X(530),Y(519),Y(534),Rgb(236,236,236),false);
            Paint.LetteringIn(g,Paint.Latin,model,X(555),X(638),Y(519),Y(534),Rgb(236,236,236),false);
        }
        Glass(g,L(5));
        // The column scale above the glass (a number every 5, a dot between) and a dot every 5 below.
        // ガラスの上の桁の目盛り（5桁ごとに数、間に点）と、下の5桁ごとの点。
        var markColor=Rgb(220,220,216);var mark=Paint.Solid(markColor);
        for(int col=0;col<24;col++) {
            double x=X(175+col*31.6+13.2);
            if(col%5==0) {
                Paint.KeyText(g,col.ToString(),new Rect(x-L(20),Y(605),L(40),L(20)),L(19),markColor,false,Paint.Latin);
                g.DrawEllipse(mark,null,new Rect(x-L(3),Y(832)-L(3),L(6),L(6)));
            }
            else g.DrawEllipse(mark,null,new Rect(x-L(3),Y(616)-L(3),L(6),L(6)));
        }
        // C-LANGUAGE in gold, slanted (the G803 has Assembler there; the G805, G820 and G830 nothing);
        // the grille at the top right; the SYSTEM BUS cover over the right edge; CONTRAST.
        // 金色の斜めの C-LANGUAGE（G803 は Assembler、G805・G820・G830 は何もない）、右上のすき間、右端を回り込む SYSTEM BUS のふた、CONTRAST。
        var gold=Rgb(214,176,72);
        if(g803)Paint.LetteringIn(g,Paint.Gothic,"Assembler",X(1071.6),X(1374.1),Y(508.9),Y(538),Rgb(206,176,100),true);
        else if(!lit) {
            Paint.LetteringIn(g,Paint.Heavy,"C",X(1078),X(1135),Y(482),Y(545),gold,true,0.22);
            Paint.LetteringIn(g,Paint.Heavy,"-LANGUAGE",X(1140),X(1365),Y(500),Y(540),gold,true,0.22);
        }
        var slot=Paint.Solid(Argb(120,0,0,0));
        for(double x=1404;x<1580;x+=13.5)g.FillRectangle(slot,new Rect(X(x),Y(432),L(7),L(106)));
        var plate=P(1600,725,69,445);
        g.DrawRectangle(Paint.Solid(g803?Rgb(36,42,49):g805?Rgb(132,129,122):g820?Rgb(112,97,64):g830?Rgb(92,88,84):Rgb(66,73,88)),Paint.Pen(Argb(150,0,0,0),L(2)),Corners(plate,L(10),L(4),L(4),L(10)));
        // On the G805's light case these are printed dark; on the G820's khaki, a pale tan; on the G830, orange.
        // G805 の明るい本体では暗い色の印字、G820 のカーキ色では薄い黄土色、G830 ではオレンジ色。
        Paint.Vertical(g,"SYSTEM BUS",new Point(X(1631),Y(950)),L(20),g805?Rgb(78,78,74):g820?Rgb(206,192,156):g830?Rgb(206,152,74):Rgb(190,196,206));
        Paint.Vertical(g,"CONTRAST",new Point(X(1622),Y(645)),L(14),g805?Rgb(72,72,68):g820?Rgb(196,182,146):g830?Rgb(196,146,72):Rgb(150,156,166));
        // The marks printed by the keys: after the comma, the point, the plus; the corners round the bracket.
        // キーのそばの印：コンマ・小数点・プラスの右下の四角、かっこのまわりの角。
        var thin=Paint.Pen(Print,L(1.8));
        foreach(var (bx,by) in new[]{(876.0,1094.0),(1282.0,1153.0),(1482.0,1153.0)})g.DrawRectangle(null,thin,new Rect(X(bx),Y(by),L(9),L(11)));
        Polyline(g,thin,new(X(1497),Y(790)),new(X(1497),Y(800)),new(X(1507),Y(800)));
        Polyline(g,thin,new(X(1567),Y(800)),new(X(1577),Y(800)),new(X(1577),Y(790)));
        Paint.KeyText(g,"RESET",new Rect(X(145),Y(958),L(60),L(20)),L(20),Print,false,Paint.Latin);
    }
    /// <summary>PC-G815 の本体（外形・黒いパネル・ロゴ・GRAPHIC・ガラス・目盛り・すき間・SYSTEM BUS のふた）を描く。</summary>
    void DrawBodyG815(DrawingContext g) {
        var face=P(108,478,1582,737);
        var body=new RoundedRect(face,L(16));
        g.DrawRectangle(Paint.Gradient(face,Rgb(132,136,142),Rgb(106,110,116)),null,body);
        using(g.PushClip(body)) {
            var tooth=Paint.Pen(Argb(60,0,0,0),L(3));
            for(double x=125;x<1680;x+=13)Line(g,tooth,X(x),Y(478),X(x),Y(484));
            Line(g,Paint.Pen(Argb(60,255,255,255),L(2)),X(108),Y(488),X(1690),Y(488));
        }
        g.DrawRectangle(null,Paint.Pen(Argb(170,0,0,0),1.4),body);
        // The black panel: the lettering, a light line under it, then the glass.
        // 黒いパネル：印字、その下の明るい線、ガラス。
        var panel=Paint.Of(PocketLayout.Panel);
        g.DrawRectangle(Paint.Gradient(panel,Rgb(34,34,38),Rgb(18,18,22)),Paint.Pen(Argb(200,0,0,0),L(2.4)),Corners(panel,0,L(14),L(14),0));
        Paint.DrawPicture(g,"sharp.png","SHARP",LTRB(X(215),Y(575),X(395),Y(605)),Paint.Heavy);
        Paint.LetteringIn(g,Paint.Latin,"POCKET COMPUTER",X(420),X(610),Y(570),Y(586),Rgb(236,236,236),false);
        Paint.LetteringIn(g,Paint.Latin,model,X(420),X(497),Y(589),Y(605),Rgb(236,236,236),false);
        DrawGraphicLogo(g,722,560,256,32,Rgb(240,244,244));
        Paint.DrawPicture(g,"clanguage.png","C-LANGUAGE",LTRB(X(725),Y(594),X(875),Y(611)),Paint.Latin);
        Line(g,Paint.Pen(Rgb(200,196,170),L(2.2)),X(135),Y(622),X(1075),Y(622));
        Glass(g,L(5));
        var markColor=Rgb(220,220,216);var mark=Paint.Solid(markColor);
        for(int col=0;col<24;col++) {
            double x=X(281+col*28.9+12);
            if(col%5==0) {
                Paint.KeyText(g,col.ToString(),new Rect(x-L(18),Y(637),L(36),L(18)),L(17),markColor,false,Paint.Latin);
                g.DrawEllipse(mark,null,new Rect(x-L(2.5),Y(845)-L(2.5),L(5),L(5)));
            }
            else g.DrawEllipse(mark,null,new Rect(x-L(2.5),Y(647)-L(2.5),L(5),L(5)));
        }
        var slot=Paint.Solid(Argb(110,0,0,0));
        for(double x=1398;x<1575;x+=13)g.FillRectangle(slot,new Rect(X(x),Y(482),L(6),L(96)));
        // The SYSTEM BUS cover as on the G813 (the same case).
        // SYSTEM BUS のふたは G813（同じ本体）と同じ。
        g.DrawRectangle(Paint.Solid(100,104,110),Paint.Pen(Argb(150,0,0,0),L(2)),Corners(P(1631,748,63,415),L(10),L(4),L(4),L(10)));
        Paint.Vertical(g,"SYSTEM BUS",new Point(X(1662),Y(955)),L(18),Rgb(225,228,232));
        Paint.Vertical(g,"CONTRAST",new Point(X(1651),Y(655)),L(13),Rgb(200,204,210));
        var thin=Paint.Pen(Rgb(230,230,226),L(1.8));
        foreach(var (bx,by) in new[]{(919.0,1080.0),(1304.0,1143.0),(1494.0,1143.0)})g.DrawRectangle(null,thin,new Rect(X(bx),Y(by),L(8),L(10)));
        Polyline(g,thin,new(X(1484),Y(798)),new(X(1484),Y(810)),new(X(1494),Y(810)));
        Polyline(g,thin,new(X(1536),Y(810)),new(X(1546),Y(810)),new(X(1546),Y(798)));
        Paint.KeyText(g,"RESET",new Rect(X(248),Y(957),L(52),L(18)),L(17),Print,false,Paint.Latin);
    }
    /// <summary>◀ ▶ キーを囲む「PLAY BACK」の枠（上の線は文字のところで切れる）。G850 系は ◀ ▼ ▶ のまわりで、▼ は下だけ囲む。</summary>
    void DrawTransportFrame(DrawingContext g) {
        void Open(double width,double left,double right,double top,double bottom,double gapLeft,double gapRight,Rect text,double size) {
            Polyline(g,Paint.RoundPen(Print,L(width)),new(X(gapLeft),top),new(left,top),new(left,bottom),new(right,bottom),new(right,top),new(X(gapRight),top));
            Paint.KeyText(g,"PLAY BACK",text,L(size),Print,false,Paint.Latin);
        }
        if(PocketLayout.E200){Open(2.2,X(659),X(776),Y(544),Y(600),668,767,new Rect(X(670),Y(536),X(765)-X(670),L(16)),15);return;}
        if(PocketLayout.G813){Open(2.6,X(807),X(960),Y(1104),Y(1172),818,950,new Rect(X(820),Y(1093),X(948)-X(820),L(22)),22);return;}
        if(PocketLayout.G815Case){Open(2.4,X(855),X(998),Y(1094),Y(1162),866,988,new Rect(X(868),Y(1084),X(986)-X(868),L(20)),19);return;}
        g.DrawGeometry(null,Paint.RoundPen(Print,L(2.2)),Paint.Lines(true,new(X(562),Y(476)),new(X(615),Y(476)),new(X(615),Y(519)),new(X(667),Y(519)),new(X(667),Y(476)),
            new(X(719),Y(476)),new(X(719),Y(538)),new(X(562),Y(538))));
        Paint.KeyText(g,"PLAY BACK",new Rect(X(590),Y(521),L(100),L(15)),L(13),Print,false,Paint.Latin);
    }
    static readonly Color Gold=Rgb(236,198,112);
    /// <summary>キーの面の色（上・下）。</summary>
    static (Color Upper,Color Lower) KeyColors(int style)=>style switch {
        1=>(Rgb(196,226,222),Rgb(146,190,186)),
        3=>(Rgb(186,230,230),Rgb(128,192,194)),
        2=>(Rgb(244,204,124),Rgb(210,160,78)),
        5=>(Rgb(236,186,186),Rgb(198,138,140)),
        6=>(Rgb(70,72,74),Rgb(30,31,33)),
        // The E200 series (PC-E220 photo): grey, green, blue, the black letter keys.
        // E200 系（PC-E220 の写真から）：灰色、緑、青、黒い文字のキー。
        10 or 14=>(Rgb(152,156,164),Rgb(100,104,112)),
        11=>(Rgb(104,196,170),Rgb(32,132,106)),
        12=>(Rgb(96,134,214),Rgb(40,72,160)),
        13=>(Rgb(70,72,80),Rgb(26,27,31)),
        _=>(Rgb(84,86,90),Rgb(40,41,44))
    };
    /// <summary>E200 系の、キーの上の印字の色（薄い茶色）。</summary>
    static readonly Color Tan=Rgb(214,186,150);
    /// <summary>E200 系で、枠に入れて印字する名前（TEXT・ENG・CASL・STAT・ASMBL）。</summary>
    bool BoxedLegend(string text)=>text is "TEXT" or "ENG" or "STAT" or "ASMBL" or "BASE-n" || text=="C" && (PocketLayout.G813 || PocketLayout.G815Case) || text=="CASL" && model is "PC-E200" or "PC-G801";
    /// <summary>キーがどれも暗い色で、SHIFT・2ndF・CLS・BASIC・TEXT は名前だけに色があるもの（PC-G815・PC-G805・PC-G820・PC-G830）。</summary>
    bool DarkKeys=>PocketLayout.G815Case || model is "PC-G805" or "PC-G820" or "PC-G830";
    /// <summary>PC-E200・PC-G801・PC-G802・PC-G811（E200 系で、印字が金色、SHIFT・2ndF がクリーム色、ON・OFF がくぼみに入るもの）。</summary>
    bool GoldE200=>model is "PC-E200" or "PC-G801" or "PC-G802" or "PC-G811";
    /// <summary>キーの上の印字の色：E220 は薄い茶色、PC-E200 と G813 は金色。</summary>
    Color LegendColor=>PocketLayout.G815Case?Rgb(226,226,222):model=="PC-G820"?Rgb(222,184,142):PocketLayout.G813 || GoldE200?Rgb(226,176,84):Tan;
    /// <summary>枠に入れた印字の地の色（G815 は薄い黄色、ほかは印字の色）。</summary>
    Color BoxColor=>PocketLayout.G815Case?Rgb(232,224,150):LegendColor;
    // The keys round the cursor are a lighter blue-grey on every model (the photo's faces average 116,122,124).
    // カーソルまわりのキーは全機種とも明るめの青みがかった灰色。
    static readonly (Color Upper,Color Lower) GreyColors=(Rgb(126,132,134),Rgb(86,92,95));
    /// <summary>灰色のキーか：文字キー側の ↵、↑↓←→、「,」「;」、右上の関数キー（色つきの BASIC・TEXT・2ndF・CLS 以外）。</summary>
    static bool GreyKey(Key k)=>!PocketLayout.CharLcd && (k.Style==9 || MainReturn(k) || k.Id is "," or ";" || FunctionKey(k) && k.Style==0);
    /// <summary>右上の関数キーの区画（写真の x 740 より右、y 300 より上）のキーか。</summary>
    static bool FunctionKey(Key k)=>k.Bounds.X>X(740) && k.Bounds.Bottom<Y(300);
    /// <summary>キーの面と影を描く（影は shadow だけ下にずらした同じ形）。</summary>
    static void Face(DrawingContext g,Geometry shape,Rect r,double shadow,byte shade,Color upper,Color lower) {
        using(g.PushTransform(Matrix.CreateTranslation(0,shadow)))g.DrawGeometry(Paint.Solid(Argb(shade,0,0,0)),null,shape);
        g.DrawGeometry(Paint.Gradient(r,upper,lower),Paint.Pen(Argb(200,0,0,0),1),shape);
    }
    /// <summary>キーを1つ描く（キーの上の印字を含む）。押したときに下がるのはキーだけ。</summary>
    void DrawKey(DrawingContext g,Key k) {
        var at=Paint.Of(k.Bounds);bool down=pressed.Contains(k.Id);var r=down?at.Translate(new Vector(0,L(1.6))):at;
        if(PocketLayout.CharLcd){DrawE200Key(g,k,at,r,down);return;}
        if(k.Style==7) {
            double rad=L(5);
            g.DrawEllipse(Paint.Solid(8,8,10),Paint.Pen(Argb(90,255,255,255),1),r.Center,rad,rad);
            return;
        }
        // Above the key: gold, or white (BREAK, 小文字, DEL). On the L-shaped ↵ it is centred over the narrow top part.
        // キーの上：金色か白（BREAK・小文字・DEL）。L 字の ↵ では、上の細い部分の中央に置く。
        double legendLeft=MainReturn(k)?ReturnTopLeft(at):at.X;
        var legend=LTRB(legendLeft-L(16),at.Y-L(16.5),at.Right+L(16),at.Y-L(2.5));
        if(k.Shift.Length>0)Paint.KeyText(g,k.Shift,legend,L(k.Shift.Length>3?12.5:14),Gold,true,Paint.Latin);
        if(k.Lower.Length>0)Paint.KeyText(g,k.Lower,legend,L(k.Lower.Length>3?12.5:14),Print,k.Lower=="BREAK",Paint.Latin);
        double radius=L(k.Style==6?6:5);
        Geometry shape=MainReturn(k)?ReturnShape(r,radius):new RectangleGeometry(r,radius,radius);
        var (upper,lower)=GreyKey(k)?GreyColors:KeyColors(k.Style);
        if(down){upper=Mix(upper,Black,0.25);lower=Mix(lower,Black,0.25);}
        // The shadow below, the face, its black rim and a light top edge (over the top of the face only).
        // 下の影、面、黒い縁、上の明るい縁（面の上だけ）。
        Face(g,shape,r,down?L(1):L(2.6),150,upper,lower);
        double shineLeft=(MainReturn(k)?ReturnTopLeft(r):r.X)+radius;
        Line(g,Paint.Pen(Argb(70,255,255,255),0.8),shineLeft,r.Y+1,r.Right-radius,r.Y+1);
        if(k.Style==8)return;
        var ink=k.Style is 1 or 2 or 3 or 5?Rgb(252,252,250):Rgb(244,244,240);
        if(k.Style==4){DrawReturnMark(g,k,r);return;}
        if(k.Style==9){DrawArrow(g,k.Label,r);return;}
        bool slanted=k.Label.Length==1 && char.IsLetterOrDigit(k.Label[0]) || k.Label is "π" or "nPr" or "1/x" or "x²" or "yˣ∧" or "R·CM" or "M+";
        var face=k.Label.Length>=4 || k.Style is 1 or 3?Paint.Narrow:Paint.Latin;
        double size=k.Style==6?L(k.Label.Length>1?17:27):k.Label.Length==1?L(21):L(k.Label.Length>3?15:17);
        Paint.KeyText(g,k.Label,r,size,k.Style is 1 or 3 or 2 or 5?Argb(235,255,255,255):ink,true,face,slanted);
    }
    /// <summary>E200 系・G813・G815 のキーを1つ描く（キーの上の印字を含む）。</summary>
    /// <param name="at">キーの位置（印字の基準）</param>
    /// <param name="r">キーの面（押していれば下がる）</param>
    void DrawE200Key(DrawingContext g,Key k,Rect at,Rect r,bool down) {
        if(k.Style==7) {
            double rad=L(7);
            g.DrawEllipse(Paint.Solid(8,8,10),Paint.Pen(Argb(70,255,255,255),1),r.Center,rad,rad);
            return;
        }
        // Above the key: tan, in a tan box for the mode names; white for BREAK, 小文字, DEL, −.
        // The print and the keys' rounding grow with the photo's scale (E220 1, G813 1.45, G815 1.3).
        // キーの上：薄い茶色（モードの名前は枠に入れる）。BREAK・小文字・DEL・− は白。印字やキーの丸みは写真の縮尺に合わせる。
        double up=PocketLayout.Kind switch {PocketLayout.Family.G813=>1.45,PocketLayout.Family.G815=>1.3,_=>1};
        var legend=LTRB(at.X-L(14)*up,at.Y-L(19)*up,at.Right+L(14)*up,at.Y-L(3)*up);
        if(k.Shift.Length>0) {
            if(BoxedLegend(k.Shift)) {
                var box=LTRB(at.X-L(4)*up,at.Y-L(19)*up,at.Right+L(4)*up,at.Y-L(3)*up);
                g.FillRectangle(Paint.Solid(Argb(190,BoxColor.R,BoxColor.G,BoxColor.B)),box);
                // The box's sides run down beside the key, as brackets.
                // 枠の左右は、キーの横へ括弧のように下りる。
                Polyline(g,Paint.Pen(BoxColor,L(1.6)),new(box.Left,at.Y+at.Height*0.55),new(box.Left,box.Top),new(box.Right,box.Top),new(box.Right,at.Y+at.Height*0.55));
                Paint.KeyText(g,k.Shift,box,L(15)*up,Rgb(60,52,44),false,Paint.Latin);
            }
            else Paint.KeyText(g,k.Shift,legend,PocketLayout.G813?L(k.Shift.Length>4?19:23):L(k.Shift.Length>4?15:17)*up,LegendColor,false,Paint.Latin);
        }
        // Kanji (小文字) are set smaller; the E200's BREAK sits a little higher, above the recess round ON and OFF.
        // 漢字（小文字）は小さめに。E200 系の BREAK は少し上（ON・OFF のくぼみの枠の外）。
        double lowerScale=k.Lower.Any(c=>c>255)?0.72:1;
        var lowerArea=k.Lower=="BREAK" && PocketLayout.E200?legend.Translate(new Vector(0,-L(9))):legend;
        if(k.Lower.Length>0)Paint.KeyText(g,k.Lower,lowerArea,(PocketLayout.G813?L(k.Lower.Length>3?20:23):L(k.Lower.Length>3?15:17)*up)*lowerScale,Print,false,Paint.Latin);
        double radius=L(k.Style==6?8:6)*(PocketLayout.G813?1.4:up);
        var (upper,lower)=k.Style==9?KeyColors(10):k.Style==8?KeyColors(13):k.Style==4?KeyColors(6):KeyColors(k.Style);
        // The G813's and the gold E200s' SHIFT and 2ndF are a pale cream (the photos), not the G850's orange.
        // G813 と金色の E200 系の SHIFT・2ndF は薄いクリーム色（写真から）。
        if(k.Style==2 && (PocketLayout.G813 || GoldE200))(upper,lower)=(Rgb(252,242,196),Rgb(222,204,146));
        // The PC-E200's keys round the letters are a dark grey; its R·CM and M+ are black keys with blue print.
        // PC-E200 の文字キーのまわりのキーは濃い灰色。R·CM・M+ は黒いキーに青い印字。
        if(model=="PC-E200" && k.Style is 9 or 10 or 14)(upper,lower)=(Rgb(92,94,100),Rgb(44,45,50));
        if(model is "PC-E200" or "PC-G801" && k.Style==12)(upper,lower)=KeyColors(6);
        // The PC-G815's and G805's keys are all dark; only their names are in colour.
        // PC-G815・G805 のキーはどれも暗い色で、名前だけに色がある。
        if(DarkKeys && k.Style is not (6 or 13 or 4))(upper,lower)=(Rgb(84,86,92),Rgb(34,35,39));
        if(down){upper=Mix(upper,Black,0.25);lower=Mix(lower,Black,0.25);}
        Face(g,new RectangleGeometry(r,radius,radius),r,(down?L(1.5):L(4))*(PocketLayout.G813?1.4:up),170,upper,lower);
        Line(g,Paint.Pen(Argb(80,255,255,255),0.8),r.X+radius,r.Y+1,r.Right-radius,r.Y+1);
        if(k.Style==4){DrawE200Return(g,k,r);return;}
        if(DarkKeys && k.Style is 2 or 5 or 11) {
            // SHIFT and 2ndF in yellow, CLS in red, BASIC and TEXT in emerald green (the photos); the G820 and G830 their own.
            // SHIFT・2ndF は黄色、CLS は赤、BASIC・TEXT はエメラルドグリーン（写真から）。G820・G830 はそれぞれの色。
            var name=model=="PC-G820"?k.Style switch {2=>Rgb(240,240,234),5=>Rgb(244,218,216),_=>Rgb(92,190,182)}
                :model=="PC-G830"?k.Style switch {2=>Rgb(228,172,84),5=>Rgb(234,86,102),_=>Rgb(84,200,132)}
                :k.Style switch {2=>Rgb(240,222,96),5=>Rgb(242,112,124),_=>Rgb(52,196,140)};
            Paint.KeyText(g,k.Label,r,PocketLayout.G813?L(k.Label.Length>4?26:24):L(k.Label.Length>4?21:20)*up,name,true,Paint.Narrow);return;
        }
        if(k.Style==2 && PocketLayout.G813){Paint.KeyText(g,k.Label,r,L(k.Label.Length>4?27:25),Rgb(40,34,24),true,Paint.Narrow);return;}
        if(k.Style==2 && GoldE200){Paint.KeyText(g,k.Label,r,L(k.Label.Length>4?19:18),Rgb(40,34,24),true,Paint.Narrow);return;}
        if(k.Style==9){DrawArrow(g,k.Label,r);return;}
        var ink=k.Style==2?Rgb(70,56,40):k.Style==12?Rgb(132,178,246):Rgb(246,246,242);
        var face=k.Label.Length>=4?Paint.Narrow:Paint.Latin;
        double size=k.Style==6||k.Style==12?L(k.Label.Length>2?22:k.Label.Length>1?25:32):k.Label.Length==1?L(k.Style==13?26:24):L(k.Label.Length>3?19:21);
        size*=up;
        bool slanted=k.Label is "n!" or "yˣ" or "x²" or "nPr" or "π" or "yˣ∧" or "1/x";
        Paint.KeyText(g,k.Label,r,size,ink,true,face,slanted);
    }
    /// <summary>E200 系の ↵ キーの印：E220 は上に (=)、下に ↵。E200 は ↵ だけ（テンキーの ↵ と同じ割合）。</summary>
    static void DrawE200Return(DrawingContext g,Key k,Rect r) {
        var mark=r;
        if(k.Label=="(=)") {
            Paint.KeyText(g,"(=)",new Rect(r.X,r.Y+r.Height*0.06,r.Width,r.Height*0.22),L(19),Rgb(246,246,242),true,Paint.Latin);
            mark=LTRB(r.X,r.Y+r.Height*0.25,r.Right,r.Bottom);
        }
        // The numeric ↵ of the G850 (PadMark, on a key 48 by 83), stretched to the space.
        // G850 のテンキーの ↵（PadMark、48×83 のキー）の割合で、場所に合わせる。
        var m=PadMark;
        Point At(double dx,double dy)=>new(mark.X+dx/48*mark.Width,mark.Y+dy/83*mark.Height);
        g.DrawGeometry(null,Paint.RoundPen(Rgb(240,240,236),L(PocketLayout.G813?3.6:PocketLayout.G815Case?3.1:2.6)),Paint.Lines(true,
            At(m.StemR,m.Top),At(m.StemR,m.BarBottom),At(m.Back,m.BarBottom),At(m.Back,m.HeadBottom),At(m.TipX,m.TipY),
            At(m.Back,m.HeadTop),At(m.Back,m.BarTop),At(m.StemL,m.BarTop),At(m.StemL,m.Top)));
    }
    /// <summary>↵ キーの上の細い部分の左端。</summary>
    static double ReturnTopLeft(Rect r)=>r.X+(X(705)-X(676));
    /// <summary>↵ キーの形：上は右側の細い部分、下は2つ分の幅。</summary>
    static Geometry ReturnShape(Rect r,double radius) {
        double xn=ReturnTopLeft(r),ys=r.Y+(Y(435)-Y(389));var corner=new Size(radius,radius);
        var shape=new StreamGeometry();
        using(var s=shape.Open()) {
            s.BeginFigure(new Point(xn,r.Y+radius),true);
            s.ArcTo(new Point(xn+radius,r.Y),corner,0,false,SweepDirection.Clockwise);
            s.LineTo(new Point(r.Right-radius,r.Y));s.ArcTo(new Point(r.Right,r.Y+radius),corner,0,false,SweepDirection.Clockwise);
            s.LineTo(new Point(r.Right,r.Bottom-radius));s.ArcTo(new Point(r.Right-radius,r.Bottom),corner,0,false,SweepDirection.Clockwise);
            s.LineTo(new Point(r.X+radius,r.Bottom));s.ArcTo(new Point(r.X,r.Bottom-radius),corner,0,false,SweepDirection.Clockwise);
            s.LineTo(new Point(r.X,ys+radius));s.ArcTo(new Point(r.X+radius,ys),corner,0,false,SweepDirection.Clockwise);
            s.LineTo(new Point(xn,ys));
            s.EndFigure(true);
        }
        return shape;
    }
    /// <summary>文字のキーの側の ↵（L 字の形）か。</summary>
    static bool MainReturn(Key k)=>!PocketLayout.CharLcd && k.Id=="ENTER" && k.Bounds.X<X(740);
    // Measured on the photo, in pixels from the key's top-left, along the middle of the white line:
    // the stem's left, right and top, the bar's top and bottom, the head's back, top and bottom, and its tip.
    // 写真で測った値（キーの左上からの画素、白い線の中心）：縦棒の左・右・上、横棒の上・下、矢じりの後ろ・上・下、先端。
    static readonly (double StemL,double StemR,double Top,double BarTop,double BarBottom,double Back,double HeadTop,double HeadBottom,double TipX,double TipY)
        MainMark=(38.5,46.6,16,51.6,59.7,33.5,44.75,66.6,26,55.2),
        PadMark=(25.8,35.2,12,52.3,65.5,19,46,74,9.2,59);
    /// <summary>↵ の印：白い線で縁取った矢印。</summary>
    static void DrawReturnMark(DrawingContext g,Key k,Rect r) {
        var m=MainReturn(k)?MainMark:PadMark;
        Point At(double dx,double dy)=>new(r.X+L(dx),r.Y+L(dy));
        g.DrawGeometry(null,Paint.RoundPen(Rgb(240,240,236),L(1.9)),Paint.Lines(true,
            At(m.StemR,m.Top),At(m.StemR,m.BarBottom),At(m.Back,m.BarBottom),At(m.Back,m.HeadBottom),At(m.TipX,m.TipY),
            At(m.Back,m.HeadTop),At(m.Back,m.BarTop),At(m.StemL,m.BarTop),At(m.StemL,m.Top)));
    }
    /// <summary>カーソルキーの白い三角。</summary>
    static void DrawArrow(DrawingContext g,string label,Rect r) {
        double cx=r.X+r.Width/2,cy=r.Y+r.Height/2,w=L(12),h=L(9);
        Point[] tri=label switch {
            "▲"=>[new(cx,cy-h),new(cx+w,cy+h),new(cx-w,cy+h)],
            "▼"=>[new(cx-w,cy-h),new(cx+w,cy-h),new(cx,cy+h)],
            "◀"=>[new(cx-w,cy),new(cx+h,cy-w*0.85),new(cx+h,cy+w*0.85)],
            _=>[new(cx+w,cy),new(cx-h,cy-w*0.85),new(cx-h,cy+w*0.85)]
        };
        g.DrawGeometry(Paint.Solid(244,244,240),null,Paint.Lines(true,tri));
    }
}
