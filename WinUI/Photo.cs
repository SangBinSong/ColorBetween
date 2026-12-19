using System.Runtime.InteropServices.WindowsRuntime;
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ColorBetween;

// Capture is handled separately. These bitmap operations are for static previews only.
sealed record Photo(int W,int H,byte[] Pixels)
{
    public static Photo Read(Stream stream){
        using var image=Image.FromStream(stream);
        double scale=Math.Min(1,Math.Min(1400d/image.Width,1000d/image.Height));
        using var bmp=new Bitmap(image,Math.Max(1,(int)Math.Round(image.Width*scale)),Math.Max(1,(int)Math.Round(image.Height*scale)));
        return FromBitmap(bmp);
    }
    public static Photo FromBitmap(Bitmap bmp){
        var rect=new Rectangle(0,0,bmp.Width,bmp.Height);
        var data=bmp.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var pixels=new byte[bmp.Width*bmp.Height*4];
        try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{bmp.UnlockBits(data);}
        for(int i=3;i<pixels.Length;i+=4)pixels[i]=255;
        return new Photo(bmp.Width,bmp.Height,pixels);
    }
    public static WriteableBitmap Thumbnail(int n){
        if(n==3){
            using var bmp=new Bitmap(180,88);
            using var g=Graphics.FromImage(bmp);
            g.Clear(Color.FromArgb(38,60,66));using var line=new Pen(Color.SteelBlue,12);
            g.DrawBezier(line,0,78,60,88,120,0,180,12);
            for(int i=0;i<6;i++)g.FillEllipse(i%2==0?Brushes.DarkKhaki:Brushes.IndianRed,22+24*i,15+i%3*20,12,12);
            return FromBitmap(bmp).ImageSource();
        }
        using var file=global::Program.Resource(n.ToString());
        using var src=Image.FromStream(file);
        using var small=new Bitmap(src,200,200*src.Height/src.Width);
        return FromBitmap(small).ImageSource();
    }
    public static Photo Sample(int n){
        if(n==3){
            using var bmp=new Bitmap(1000,600);using var g=Graphics.FromImage(bmp);
            g.Clear(Color.FromArgb(38,60,66));g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var grid=new Pen(Color.FromArgb(65,90,95));
            for(int i=0;i<1000;i+=50){g.DrawLine(grid,i,0,i,600);g.DrawLine(grid,0,i,1000,i);}
            using var river=new Pen(Color.SteelBlue,58);g.DrawBezier(river,0,440,380,500,610,40,1000,130);
            using var route=new Pen(Color.Gray,10);g.DrawLines(route,new Point[]{new(10,50),new(400,370),new(700,370),new(960,560)});
            using var a=new SolidBrush(Pair.Parse("#ae6348"));using var b=new SolidBrush(Pair.Parse("#848047"));
            var rng=new Random(35);
            for(int i=0;i<18;i++){
                int x=45+i%6*155+rng.Next(65),y=50+i/6*175+rng.Next(65);
                g.FillEllipse(rng.Next(2)==0?a:b,x,y,48,48);g.DrawEllipse(Pens.White,x,y,48,48);
            }
            return FromBitmap(bmp);
        }
        using var stream=global::Program.Resource(n.ToString());return Read(stream);
    }
    public Color Pixel(int i)=>Color.FromArgb(Pixels[i+2],Pixels[i+1],Pixels[i]);
    public (Photo image,int count) Process(Settings s,int mode,bool simulate,CancellationToken token){
        var result=new byte[Pixels.Length];
        var filter=new Filter(s);int changed=0;
        Parallel.For(0,H,new ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=Math.Max(1,Environment.ProcessorCount/2)},y=>{
            int n=0;
            for(int i=y*W*4;i<(y+1)*W*4;i+=4){
                var a=Pixel(i);var b=mode==0?a:filter.Apply(a);
                if(a.ToArgb()!=b.ToArgb())n++;
                if(mode==2)b=a.ToArgb()!=b.ToArgb()?Color.White:Color.FromArgb(30,38,48);
                if(simulate&&s.preset!=0)b=Filter.Sim(b,s.preset,s.severity);
                result[i]=b.B;result[i+1]=b.G;result[i+2]=b.R;result[i+3]=255;
            }
            Interlocked.Add(ref changed,n);
        });
        return (new Photo(W,H,result),changed);
    }
    public WriteableBitmap ImageSource(){
        var result=new WriteableBitmap(W,H);
        using var stream=result.PixelBuffer.AsStream();stream.Write(Pixels);result.Invalidate();return result;
    }
}
