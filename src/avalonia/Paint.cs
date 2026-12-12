// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/avalonia/Paint.cs (2026-12-02, commit c1f356e), with what the PC-G850's
// cases need besides (faces by name, centred key text, pictures, slanted and upright lettering), drawn as
// src/desktop/PocketSurface.cs draws them with GDI+.
// PC-G850 のケースに要るもの（名前で選ぶ書体、キーの中央の文字、文字の絵、斜め・縦の文字）を足した。描き方は src/desktop/PocketSurface.cs の GDI+ と同じ。
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using DrawingColor=System.Drawing.Color;
using RectangleF=System.Drawing.RectangleF;
namespace PokeCom;

/// <summary>本体の絵を描くための小さな道具（色・角丸・グラデーション・文字・文字の絵）。</summary>
internal static class Paint
{
    internal static Color Of(DrawingColor c)=>Color.FromArgb(c.A,c.R,c.G,c.B);
    internal static Rect Of(RectangleF r)=>new(r.X,r.Y,r.Width,r.Height);
    static readonly Dictionary<Color,IImmutableSolidColorBrush> brushes=[];
    internal static IBrush Solid(Color c) {
        if(!brushes.TryGetValue(c,out var brush))brushes[c]=brush=new Avalonia.Media.Immutable.ImmutableSolidColorBrush(c);
        return brush;
    }
    internal static IBrush Solid(byte r,byte g,byte b)=>Solid(Color.FromRgb(r,g,b));
    internal static IBrush Solid(byte a,byte r,byte g,byte b)=>Solid(Color.FromArgb(a,r,g,b));
    internal static IPen Pen(Color c,double width)=>new Pen(Solid(c),width);
    internal static IPen Pen(byte r,byte g,byte b,double width)=>Pen(Color.FromRgb(r,g,b),width);
    internal static IPen Pen(byte a,byte r,byte g,byte b,double width)=>Pen(Color.FromArgb(a,r,g,b),width);
    /// <summary>線の角を丸めたペン（PLAY BACK の枠、↵ の印）。</summary>
    internal static IPen RoundPen(Color c,double width)=>new Pen(Solid(c),width,lineJoin:PenLineJoin.Round);
    /// <summary>範囲 r の上から下（または左から右）への2色のグラデーション。範囲の外は折り返す。</summary>
    internal static IBrush Gradient(Rect r,Color from,Color to,bool across=false)=>new LinearGradientBrush {
        StartPoint=new RelativePoint(r.TopLeft,RelativeUnit.Absolute),
        EndPoint=new RelativePoint(across?r.TopRight:r.BottomLeft,RelativeUnit.Absolute),
        SpreadMethod=GradientSpreadMethod.Reflect,
        GradientStops={new GradientStop(from,0),new GradientStop(to,1)}
    };
    internal static void Rounded(DrawingContext g,IBrush? fill,IPen? pen,Rect r,double radius)=>g.DrawRectangle(fill,pen,new RoundedRect(r,radius));
    /// <summary>色 a から b へ t だけ寄せた色（a の透明度のまま）。</summary>
    internal static Color Mix(Color a,Color b,double t)=>Color.FromArgb(a.A,(byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
    /// <summary>点を順につないだ線（closed なら閉じた多角形）の形。</summary>
    internal static Geometry Lines(bool closed,params Point[] points) {
        var shape=new StreamGeometry();
        using(var s=shape.Open()){s.BeginFigure(points[0],closed);foreach(var p in points.Skip(1))s.LineTo(p);s.EndFigure(closed);}
        return shape;
    }
    // The faces Windows has, then the ones Ubuntu has: Liberation Sans has Arial's
    // own widths, and Noto Sans CJK is the Japanese face of the desktop. macOS has
    // Arial and the Hiragino faces.
    // Windows の書体、次に Ubuntu の書体。macOS には Arial とヒラギノがある。
    internal static readonly FontFamily Latin=new("Arial, Liberation Sans, Noto Sans, DejaVu Sans, Ubuntu Sans"),
        Kana=new("Yu Gothic UI, Hiragino Sans, Hiragino Kaku Gothic ProN, Noto Sans CJK JP, Noto Sans JP, IPAexGothic, IPAGothic, Takao Pゴシック, Droid Sans Fallback"),
        // The faces of the keys and the logos (PocketSurface's Narrow, Heavy, Gothic), each with what Linux has instead.
        // キーとロゴの書体（PocketSurface の Narrow・Heavy・Gothic）。Linux にあるもので代える。
        Narrow=new("Arial Narrow, Liberation Sans Narrow, Bahnschrift SemiCondensed, DejaVu Sans Condensed, Arial, Liberation Sans"),
        Heavy=new("Arial Black, Liberation Sans, Arial, DejaVu Sans"),
        Gothic=new("Century Gothic, URW Gothic, TeX Gyre Adventor, Arial, Liberation Sans");
    /// <summary>ウィンドウの文字の書体（日本語を持つもの）。</summary>
    internal static readonly FontFamily Ui=new("Yu Gothic UI, Hiragino Sans, Hiragino Kaku Gothic ProN, Noto Sans CJK JP, Noto Sans JP, IPAPGothic, Ubuntu Sans, Ubuntu, Noto Sans, DejaVu Sans");
    /// <summary>書体の太さ（Arial Black の代わりは、いちばん太いものにする）。</summary>
    static FontWeight Weight(FontFamily family,bool bold)=>!bold?FontWeight.Normal:family==Heavy?FontWeight.Black:FontWeight.Bold;
    static Typeface Face(FontFamily family,bool bold,bool italic=false)=>new(family,italic?FontStyle.Italic:FontStyle.Normal,Weight(family,bold));
    static Typeface Face(string text,bool bold)=>Face(text.Any(c=>c>255)?Kana:Latin,bold);
    static FormattedText Form(string text,double size,Typeface face,IBrush? brush)=>new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,size,brush);
    static FormattedText Form(string text,double size,bool bold,IBrush? brush)=>Form(text,size,Face(text,bold),brush);
    static readonly Dictionary<(string,bool,double),double> widths=[];
    /// <summary>文字を描く。width を指定すると、その幅の中央に置き、入らなければ縮める。</summary>
    internal static void TextAt(DrawingContext g,string text,double x,double y,double size,Color color,bool bold=false,double width=0) {
        if(!widths.TryGetValue((text,bold,size),out double measured))widths[(text,bold,size)]=measured=Form(text,size,bold,null).Width;
        double actual=width>0 && measured>width-3?size*(width-3)/measured:size;
        var form=Form(text,Math.Max(4,actual),bold,Solid(color));
        // Centred in a box a line and a half high, as the Windows program does.
        g.DrawText(form,width>0?new Point(x+(width-form.Width)/2,y+(size*1.5-form.Height)/2):new Point(x,y));
    }
    static readonly Dictionary<(FontFamily,bool,bool),double> keyWidths=[];
    // Key text as PocketSurface's KeyText: centred in the area, shrunk when wider than it;
    // Japanese in the Japanese face.
    // キーの文字（PocketSurface の KeyText と同じ）：範囲の中央に置き、入らなければ縮める。日本語は日本語の書体。
    /// <summary>文字を範囲の中央に描く（入らなければ縮める）。</summary>
    internal static void KeyText(DrawingContext g,string text,Rect area,double size,Color color,bool bold,FontFamily family,bool italic=false) {
        if(text.Length==0)return;
        if(text.Any(c=>c>0x2fff && c<0xff00 || c>=0xff61))family=Kana;
        var face=Face(family,bold,italic);
        double measured=Form(text,size,face,null).Width;
        if(measured>area.Width-1)size=Math.Max(3,size*(area.Width-1)/measured);
        var form=Form(text,size,face,Solid(color));
        g.DrawText(form,new Point(area.X+(area.Width-form.Width)/2,area.Y+(area.Height-form.Height)/2));
    }
    static readonly Dictionary<(FontFamily,string,bool),(Geometry Path,Rect Ink,Rect Cap)?> outlines=[];
    static readonly Dictionary<(FontFamily,string,bool,double,double,double,double,double),Geometry?> placed=[];
    /// <summary>書体 family の、文字の外形・インクの範囲・大文字 H の範囲（外形を作れなければ null）。</summary>
    static (Geometry Path,Rect Ink,Rect Cap)? Outline(FontFamily family,string text,bool bold) {
        if(outlines.TryGetValue((family,text,bold),out var known))return known;
        var face=Face(family,bold);
        var path=Form(text,100,face,Brushes.Black).BuildGeometry(default);
        var capital=Form("H",100,face,Brushes.Black).BuildGeometry(default);
        (Geometry,Rect,Rect)? made=path is null || capital is null || path.Bounds.Width<=0 || capital.Bounds.Height<=0?null:(path,path.Bounds,capital.Bounds);
        return outlines[(family,text,bold)]=made;
    }
    static (Geometry Path,Rect Ink,Rect Cap)? Outline(string text,bool bold)=>Outline(text.Any(c=>c>255)?Kana:Latin,text,bold);
    /// <summary>書体 family の text のインクの幅（大きさ 100 のとき。外形がなければ 0）。</summary>
    internal static double InkWidth(FontFamily family,string text,bool bold=false)=>Outline(family,text,bold)?.Ink.Width??0;
    /// <summary>text のインクの幅が、measured の何倍か（別の型番を同じ字幅で描くため）。</summary>
    internal static double InkRatio(string text,string measured,bool bold)=>Outline(text,bold) is {} a && Outline(measured,bold) is {} b && b.Ink.Width>0?a.Ink.Width/b.Ink.Width:1;
    /// <summary>実機で測った範囲に、文字の外形がぴったり収まるように描く（横に伸ばして合わせる）。</summary>
    internal static void Lettering(DrawingContext g,string text,double left,double right,double top,double bottom,Color color,bool bold=true)=>
        LetteringIn(g,text.Any(c=>c>255)?Kana:Latin,text,left,right,top,bottom,color,bold);
    /// <summary>書体 family で、測った範囲に文字の外形がぴったり収まるように描く。shear なら斜めにする（C-LANGUAGE のロゴ）。</summary>
    internal static void LetteringIn(DrawingContext g,FontFamily family,string text,double left,double right,double top,double bottom,Color color,bool bold=true,double shear=0) {
        var key=(family,text,bold,left,right,top,bottom,shear);
        if(!placed.TryGetValue(key,out var path)) {
            if(Outline(family,text,bold) is {} o && o.Ink.Width>0 && o.Ink.Height>0 && o.Cap.Height>0) {
                path=o.Path.Clone();
                // As PocketSurface's DrawSlanted: the ink a little narrower, leaning right by the shear.
                // PocketSurface の DrawSlanted と同じく、インクを少し狭め、右へ傾ける。
                double wide=shear>0?o.Ink.Width*1.12:o.Ink.Width;
                path.Transform=new MatrixTransform(Matrix.CreateTranslation(-o.Ink.Left+o.Cap.Height*shear,-o.Cap.Top)*new Matrix(1,0,-shear,1,0,0)*
                    Matrix.CreateScale((right-left)/wide,(bottom-top)/o.Cap.Height)*Matrix.CreateTranslation(left,top));
            }
            placed[key]=path;
        }
        if(path is null) {
            double size=(bottom-top)/0.72;
            TextAt(g,text,left,(top+bottom)/2-size*0.75,size,color,bold,right-left);
            return;
        }
        g.DrawGeometry(Solid(color),null,path);
    }
    static readonly Dictionary<(string,Color?),Bitmap?> pictures=[];
    // White pictures with alpha (SHARP, C-LANGUAGE, PROGRAM FILE). A colour is the white times the colour,
    // made once for each colour (as the Windows program's colour matrix does).
    // 白と透明度の絵（SHARP・C-LANGUAGE・PROGRAM FILE）。色をつけるときは白に色を掛けた絵を、色ごとに一度だけ作る（Windows 版の色の行列と同じ）。
    /// <summary>埋め込んだ文字の絵（tint なら白にその色を掛けたもの。絵がなければ null）。</summary>
    static unsafe Bitmap? Picture(string name,Color? tint) {
        if(pictures.TryGetValue((name,tint),out var known))return known;
        using var stream=typeof(Paint).Assembly.GetManifestResourceStream(name);
        if(stream is null)return pictures[(name,tint)]=null;
        if(tint is not Color c)return pictures[(name,tint)]=new Bitmap(stream);
        var picture=WriteableBitmap.Decode(stream);
        using(var frame=picture.Lock()) {
            // Each channel is scaled alone, so it is the same with the alpha premultiplied or not; only red and blue may swap.
            // 成分ごとに掛けるので、透明度を掛けてあってもなくても同じ。赤と青の並びだけが形式で違う。
            bool bgra=frame.Format!=PixelFormat.Rgba8888;
            byte first=bgra?c.B:c.R,third=bgra?c.R:c.B;
            for(int y=0;y<frame.Size.Height;y++) {
                byte* p=(byte*)frame.Address+y*frame.RowBytes;
                for(int x=0;x<frame.Size.Width;x++,p+=4){p[0]=(byte)(p[0]*first/255);p[1]=(byte)(p[1]*c.G/255);p[2]=(byte)(p[2]*third/255);}
            }
        }
        return pictures[(name,tint)]=picture;
    }
    /// <summary>文字の絵を範囲に描く（絵がなければ書体で描く）。tint は白の代わりに塗る色。</summary>
    internal static void DrawPicture(DrawingContext g,string name,string text,Rect area,FontFamily fallback,Color? tint=null) {
        if(Picture(name,tint) is not Bitmap picture){LetteringIn(g,fallback,text,area.Left,area.Right,area.Top,area.Bottom,tint??Colors.White);return;}
        using(g.PushRenderOptions(new RenderOptions{BitmapInterpolationMode=BitmapInterpolationMode.HighQuality}))g.DrawImage(picture,area);
    }
    /// <summary>文字を縦に（下から上へ読む向きで）中心 at に描く。</summary>
    internal static void Vertical(DrawingContext g,string text,Point at,double size,Color color) {
        using(g.PushTransform(Matrix.CreateRotation(-Math.PI/2)*Matrix.CreateTranslation(at.X,at.Y)))
            KeyText(g,text,new Rect(-size*5,-size*0.8,size*10,size*1.6),size,color,false,Latin);
    }
}
