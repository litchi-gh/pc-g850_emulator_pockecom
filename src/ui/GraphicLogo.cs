// SPDX-License-Identifier: GPL-2.0-or-later
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PokeCom;

/// <summary>
/// 「GRAPHIC」のロゴの形。接写の写真（画素、x 10〜269・y 87〜117）で、写真に重ねて確かめながら写し取った輪郭。
/// 字ごとに外形と空き（穴）を持ち、交互塗りで穴をあける。tools/TraceLogo の overlay で写真と重ねて確かめる。
/// </summary>
internal static class GraphicLogo
{
    /// <summary>写真の上での範囲（画素）。</summary>
    internal const float Left=10,Top=87.5f,Right=269,Bottom=117;
    /// <summary>角を丸めた多角形の点（corner[i] が点 i の丸みの半径。0 なら角のまま）。</summary>
    static PointF[] Rounded((float X,float Y,float R)[] pts) {
        var list=new List<PointF>();
        for(int i=0;i<pts.Length;i++) {
            var (x,y,r)=pts[i];
            if(r<=0){list.Add(new(x,y));continue;}
            var prev=pts[(i+pts.Length-1)%pts.Length];var next=pts[(i+1)%pts.Length];
            float ax=prev.X-x,ay=prev.Y-y,bx=next.X-x,by=next.Y-y;
            float la=MathF.Sqrt(ax*ax+ay*ay),lb=MathF.Sqrt(bx*bx+by*by);
            float rr=Math.Min(r,Math.Min(la,lb)/2);
            var p0=new PointF(x+ax/la*rr,y+ay/la*rr);var p1=new PointF(x+bx/lb*rr,y+by/lb*rr);
            // A quadratic curve from p0 to p1 with the corner as its control point.
            for(int k=0;k<=6;k++) {
                float t=k/6f,u=1-t;
                list.Add(new(u*u*p0.X+2*u*t*x+t*t*p1.X,u*u*p0.Y+2*u*t*y+t*t*p1.Y));
            }
        }
        return list.ToArray();
    }
    const float r=1.2f;
    // The outlines and the counters, letter by letter (x, y, the corner's radius).
    static readonly (float,float,float)[][] Outlines=[
        // G: a slot open to the right, and the square counter below it beside the spur
        // (the counter turns right under the spur, which stands on the bottom bar only at the right)
        [(10,88,6),(45,88,r),(45,95,0),(18.8f,95,1),(18.8f,110,1),(36,110,1),(36,106.3f,0.5f),(27.4f,106.3f,0),(27.4f,99,0),(45,99,0),(45,117,r),(10,117,6)],
        // R: the bowl, the leg down to the right, and the slot running out through the stem to the left
        [(47.5f,88,r),(84.6f,88,r),(84.6f,104.9f,r),(83,106.4f,0),(90.3f,117,r),(80.5f,117,r),(76.5f,106.4f,0),(56.5f,106.4f,0),(56.5f,117,r),(47.5f,117,r),(47.5f,99,0),(77,99,1),(77,95,1),(47.5f,95,0)],
        // A: upright on the left, slanted on the right only; the notch between the legs follows the right leg
        [(92,117,r),(93.9f,88,2.5f),(106.4f,88,r),(129.3f,117,r),(119.3f,117,0),(112.7f,110.4f,0.5f),(101.1f,110.4f,0.5f),(101.1f,117,0)],
        // P: its slot runs out through the stem to the left
        [(133.5f,88,r),(170,88,r),(170,106,r),(141.8f,106,0),(141.8f,117,r),(133.5f,117,r),(133.5f,99,0),(162,99,1),(162,95,1),(133.5f,95,0)],
        // H
        [(174.4f,88,r),(183.8f,88,r),(183.8f,99,0),(206,99,0),(206,88,r),(216,88,r),(216,117,r),(206,117,r),(206,106,0),(183.8f,106,0),(183.8f,117,r),(174.4f,117,r)],
        // I
        [(219,88,r),(229,88,r),(229,117,r),(219,117,r)],
        // C
        [(232,87.5f,6),(269,87.5f,r),(269,94,r),(242.5f,94,1.5f),(242.5f,109,1.5f),(269,109,r),(269,116,r),(232,116,6)],
    ];
    static readonly (float,float,float)[][] Holes=[
        // A: the counter
        [(101.1f,105,0.5f),(101.1f,97.6f,0.5f),(108.5f,105,0.5f)],
    ];
    /// <summary>ロゴの形を、map で写真の画素から描く座標にして作る。</summary>
    internal static GraphicsPath Build(Func<float,float,PointF> map) {
        var path=new GraphicsPath(FillMode.Alternate);
        foreach(var shape in Outlines.Concat(Holes))path.AddPolygon(Rounded(shape).Select(p=>map(p.X,p.Y)).ToArray());
        return path;
    }
}
