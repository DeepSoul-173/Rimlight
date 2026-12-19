using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rimlight
{
    // Separable Catmull-Rom with a small overshoot allowance. Cache only four
    // horizontal rows so a 2K cover never needs a full floating point buffer.
    internal static class CoverScale
    {
        struct Tap
        {
            internal int A,B,C,D;
            double a,b,c,d;
            internal Tap(int at,int input,int output)
            {
                double x=(at+.5)*input/output-.5;
                int i=(int)Math.Floor(x);
                double t=x-i, u=1-t;
                A=Math.Max(0,i-1); B=Math.Max(0,i);
                C=Math.Min(input-1,i+1); D=Math.Min(input-1,i+2);
                a=-.5*t*u*u; d=-.5*t*t*u;
                b=u-a*2+d; c=t+a-d*2;
            }
            internal byte Mix(int x,int y,int z,int w)
            {
                int v=(int)(x*a+y*b+z*c+w*d+.5);
                int low=Math.Min(y,z),high=Math.Max(y,z);
                return (byte)Math.Max(0,Math.Min(255,Math.Max(low-5,Math.Min(high+5,v))));
            }
        }

        internal static BitmapSource Enlarge(BitmapSource source,int limit,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            int w=source.PixelWidth,h=source.PixelHeight;
            double scale=Math.Min(4,Math.Min(2048,limit)/(double)Math.Max(w,h));
            if(scale<=1.04) return source;
            int width=Math.Max(1,(int)Math.Round(w*scale)), height=Math.Max(1,(int)Math.Round(h*scale));
            var input=new FormatConvertedBitmap(source,PixelFormats.Pbgra32,null,0);
            var taps=new Tap[width];
            for(int x=0;x<width;x++) taps[x]=new Tap(x,w,width);
            var dest=new byte[width*height*4];
            var scan=new byte[w*4];
            var rows=new byte[4][];
            for(int k=0;k<4;k++) rows[k]=new byte[width*4];
            int ready=-1;
            for(int y=0;y<height;y++)
            {
                token.ThrowIfCancellationRequested();
                var t=new Tap(y,h,height);
                while(ready<t.D)
                {
                    ready++;
                    input.CopyPixels(new System.Windows.Int32Rect(0,ready,w,1),scan,w*4,0);
                    var row=rows[ready&3];
                    for(int x=0;x<width;x++)
                    {
                        var q=taps[x];
                        for(int j=0;j<4;j++)
                            row[4*x+j]=q.Mix(scan[4*q.A+j],scan[4*q.B+j],scan[4*q.C+j],scan[4*q.D+j]);
                    }
                }
                var a=rows[t.A&3]; var b=rows[t.B&3]; var c=rows[t.C&3]; var d=rows[t.D&3];
                int start=y*width*4;
                for(int x=0;x<width*4;x+=4)
                {
                    byte alpha=t.Mix(a[x+3],b[x+3],c[x+3],d[x+3]);
                    dest[start+x+3]=alpha;
                    for(int i=x;i<x+3;i++) dest[start+i]=Math.Min(alpha,t.Mix(a[i],b[i],c[i],d[i]));
                }
            }
            var result=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,dest,width*4);
            result.Freeze();
            return result;
        }
    }

    internal sealed partial class App
    {
        BitmapSource originalArt,largeArt;
        CancellationTokenSource scaleRequest;
        int scaleLimit;

        void ClearScale()
        {
            if(scaleRequest!=null) { scaleRequest.Cancel(); scaleRequest.Dispose(); scaleRequest=null; }
            originalArt=largeArt=null; scaleLimit=0;
        }

        void PrepareArt(BitmapSource art)
        {
            int target=art==null || !s.EnhanceArt ? 0 : Math.Min(Saving ? 1152 : 2048,StageScreen().Bounds.Width);
            if(art==originalArt && scaleLimit==target) return;
            ClearScale();
            originalArt=art; scaleLimit=target;
            if(target==0 || Math.Max(art.PixelWidth,art.PixelHeight)*1.04>=target || testing) return;
            scaleRequest=new CancellationTokenSource();
            ScaleLater(art,target,scaleRequest.Token);
        }

        async void ScaleLater(BitmapSource source,int target,CancellationToken token)
        {
            try
            {
                await Task.Delay(180,token);
                var result=await Task.Run(()=>CoverScale.Enlarge(source,target,token),token);
                if(token.IsCancellationRequested || stage==null || originalArt!=source || !ArtScene) return;
                largeArt=result;
                var image=OnStage<Image>("BackdropArt");
                image.Source=result;
                // Keep opacity continuous when the higher resolution version arrives.
            }
            catch(Exception) { /* The original is already on screen, including during skips. */ }
        }
    }
}
