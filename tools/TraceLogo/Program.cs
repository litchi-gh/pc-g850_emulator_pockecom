// tools/TraceLogo: makes the lettering pictures in src/desktop/Assets.
//   extent <photo> x0 x1 y0 y1 threshold          rows with print in columns x0..x1 (to measure a tilt)
//   trace <photo> <out.png> x y w h angle scale dark light blur
//                                                  the white print of a photo as white with alpha
//   text <out.png> <font> <text> <height>          text in a bold face as white with alpha, cropped to its ink
//   overlay <photo> <out.png> x y w h zoom          the GRAPHIC outline (src/ui/GraphicLogo.cs) in red over the photo
// 写真から白い印刷のロゴを取り出す・書体で文字を描く（src/desktop/Assets の絵を作る）。
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
var f=CultureInfo.InvariantCulture;
// A last argument "red" traces red print (by redness, not brightness).
// 最後の引数が "red" なら、赤い印刷を（明るさでなく赤さで）取り出す。
if(args.Length>0 && args[^1]=="red"){TraceLogo.Red=true;args=args[..^1];}
int I(int i)=>int.Parse(args[i],f);float F(int i)=>float.Parse(args[i],f);
switch(args[0]) {
case "extent":Console.WriteLine(TraceLogo.Extent(args[1],I(2),I(3),I(4),I(5),F(6)));break;
case "trace":Console.WriteLine(TraceLogo.Run(args[1],args[2],I(3),I(4),I(5),I(6),F(7),F(8),F(9),F(10),I(11)));break;
case "overlay": {
    int x=I(3),y=I(4),w=I(5),h=I(6),z=I(7);
    using var photo=new Bitmap(args[1]);
    using var b=new Bitmap(w*z,h*z*2+8,PixelFormat.Format32bppArgb);
    using(var g=Graphics.FromImage(b)) {
        g.Clear(Color.White);
        g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
        // Above: the photo with the outline in red. Below: the photo with the shape filled, half see-through.
        for(int half=0;half<2;half++) {
            float top=half*(h*z+8);
            g.DrawImage(photo,new RectangleF(0,top,w*z,h*z),new RectangleF(x,y,w,h),GraphicsUnit.Pixel);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using var path=PokeCom.GraphicLogo.Build((px,py)=>new PointF((px-x)*z,(py-y)*z+top));
            if(half==0){using var pen=new Pen(Color.Red,1.4f);g.DrawPath(pen,path);}
            else{using var fill=new SolidBrush(Color.FromArgb(110,255,0,0));g.FillPath(fill,path);}
            g.SmoothingMode=SmoothingMode.None;
        }
    }
    b.Save(args[2],ImageFormat.Png);
    break;
}
case "text": {
    float height=F(4);
    using var family=new FontFamily(args[2]);
    using var path=new GraphicsPath();
    path.AddString(args[3],family,(int)FontStyle.Bold,height,PointF.Empty,StringFormat.GenericTypographic);
    var ink=path.GetBounds();
    using var m=new Matrix();m.Translate(2-ink.X,2-ink.Y);path.Transform(m);
    using var b=new Bitmap((int)Math.Ceiling(ink.Width)+4,(int)Math.Ceiling(ink.Height)+4,PixelFormat.Format32bppArgb);
    using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPath(Brushes.White,path);}
    b.Save(args[1],ImageFormat.Png);
    Console.WriteLine($"{b.Width}x{b.Height}");
    break;
}
}
