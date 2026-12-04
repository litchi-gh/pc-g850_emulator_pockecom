// Traces a white logo off a photo into a white image with an alpha channel: the photo is
// turned level, blurred a little against the grain of the case, and each pixel's brightness
// between the case and the print becomes its opacity. Used by tools/make_logo.ps1.
// 写真から白い印刷のロゴを取り出し、白の透過画像にする（傾きを直し、ケースのざらつきを少しぼかし、明るさを不透明度にする）。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class TraceLogo
{
    /// <summary>明るさの代わりに「赤さ」（R から G・B の平均を引いた値）を使う（赤い印刷のロゴのため）。</summary>
    public static bool Red;
    static float[] Luma(Bitmap b) {
        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var bytes=new byte[data.Stride*b.Height];Marshal.Copy(data.Scan0,bytes,0,bytes.Length);b.UnlockBits(data);
        var l=new float[b.Width*b.Height];
        for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){int i=y*data.Stride+x*4;l[y*b.Width+x]=Red?bytes[i+2]-(bytes[i]+bytes[i+1])/2f:0.114f*bytes[i]+0.587f*bytes[i+1]+0.299f*bytes[i+2];}
        return l;
    }
    /// <summary>Lowest and highest row with print in the columns x0..x1 of the region (for measuring the tilt).</summary>
    public static string Extent(string path,int x0,int x1,int y0,int y1,float threshold) {
        using var b=new Bitmap(path);
        using var c=b.Clone(new Rectangle(0,0,b.Width,b.Height),PixelFormat.Format32bppArgb);
        var l=Luma(c);int top=-1,bottom=-1;
        for(int y=y0;y<y1;y++){int n=0;for(int x=x0;x<x1;x++)if(l[y*c.Width+x]>threshold)n++;if(n>(x1-x0)/2){if(top<0)top=y;bottom=y;}}
        return $"{top} {bottom}";
    }
    /// <summary>Turns the region level by angle degrees, scales it by scale, and writes the print as white with alpha.</summary>
    public static string Run(string path,string output,int x,int y,int w,int h,float angle,float scale,float dark,float light,int blur) {
        using var src=new Bitmap(path);
        int ow=(int)(w*scale),oh=(int)(h*scale);
        using var level=new Bitmap(ow,oh,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(level)) {
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.SmoothingMode=SmoothingMode.HighQuality;
            g.ScaleTransform(scale,scale);
            g.TranslateTransform(w/2f,h/2f);g.RotateTransform(-angle);g.TranslateTransform(-(x+w/2f),-(y+h/2f));
            g.DrawImage(src,0,0,src.Width,src.Height);
        }
        var l=Luma(level);
        // A box blur, twice, against the speckle of the textured case.
        for(int pass=0;pass<2 && blur>0;pass++) {
            var t=new float[l.Length];
            for(int yy=0;yy<oh;yy++)for(int xx=0;xx<ow;xx++){float s=0;int n=0;for(int d=-blur;d<=blur;d++){int q=xx+d;if(q<0||q>=ow)continue;s+=l[yy*ow+q];n++;}t[yy*ow+xx]=s/n;}
            for(int yy=0;yy<oh;yy++)for(int xx=0;xx<ow;xx++){float s=0;int n=0;for(int d=-blur;d<=blur;d++){int q=yy+d;if(q<0||q>=oh)continue;s+=t[q*ow+xx];n++;}l[yy*ow+xx]=s/n;}
        }
        // Opacity from brightness; then the box round what is there.
        var alpha=new byte[l.Length];int minX=ow,minY=oh,maxX=-1,maxY=-1;
        for(int i=0;i<l.Length;i++) {
            float a=Math.Clamp((l[i]-dark)/(light-dark),0,1);
            a=a*a*(3-2*a);alpha[i]=(byte)(a*255);
        }
        // Only the band of rows the lettering fills: specks of the case above and below go.
        // 字のある行の帯だけを残す（上下のケースのざらつきの点を消す）。
        var rows=new int[oh];
        for(int i=0;i<l.Length;i++)if(alpha[i]>128)rows[i/ow]++;
        int band0=Array.FindIndex(rows,n=>n>ow/20),band1=Array.FindLastIndex(rows,n=>n>ow/20);
        for(int i=0;i<l.Length;i++){int yy=i/ow;if(yy<band0-2||yy>band1+2)alpha[i]=0;}
        for(int i=0;i<l.Length;i++)if(alpha[i]>128){int xx=i%ow,yy=i/ow;minX=Math.Min(minX,xx);maxX=Math.Max(maxX,xx);minY=Math.Min(minY,yy);maxY=Math.Max(maxY,yy);}
        int bx=Math.Max(0,minX-2),by=Math.Max(0,minY-2),bw=Math.Min(ow-1,maxX+2)-bx+1,bh=Math.Min(oh-1,maxY+2)-by+1;
        using var outBmp=new Bitmap(bw,bh,PixelFormat.Format32bppArgb);
        var od=outBmp.LockBits(new Rectangle(0,0,bw,bh),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        var ob=new byte[od.Stride*bh];
        for(int yy=0;yy<bh;yy++)for(int xx=0;xx<bw;xx++){int i=yy*od.Stride+xx*4;ob[i]=255;ob[i+1]=255;ob[i+2]=255;ob[i+3]=alpha[(by+yy)*ow+bx+xx];}
        Marshal.Copy(ob,0,od.Scan0,ob.Length);outBmp.UnlockBits(od);
        outBmp.Save(output,ImageFormat.Png);
        return $"{bw}x{bh} (ink {minX},{minY}-{maxX},{maxY})";
    }
}
