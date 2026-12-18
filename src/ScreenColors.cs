using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Color = System.Windows.Media.Color;

namespace Rimlight
{
    // The only retained data is a small color grid and the smoothed colors for each zone.
    internal sealed class ScreenColors : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,
            IntPtr source,int left,int top,int width,int height,int op);
        const int W=128,H=80,Zones=16;
        readonly Bitmap sample=new Bitmap(W,H,PixelFormat.Format32bppRgb);
        readonly Color[,] colors=new Color[4,Zones];
        readonly Rectangle bounds;
        readonly int margin;
        bool ready;
        internal ScreenColors(Rectangle area,int depth)
        {
            bounds=area;
            margin=depth<0 ? 0 : Math.Min(Math.Min(area.Width,area.Height)/5,depth+2);
        }

        internal double Response=.46;
        internal int Reach=35, Vibrance=65;
        // Reuse twelve hue bins and one neutral bin across all 64 regions.
        readonly double[] weights=new double[13], reds=new double[13], greens=new double[13], blues=new double[13];
        internal int Change;
        internal bool Capture()
        {
            IntPtr desktop=GetDC(IntPtr.Zero);
            if(desktop==IntPtr.Zero) return false;
            try
            {
                using(var drawing=Graphics.FromImage(sample))
                {
                    IntPtr dc=drawing.GetHdc();
                    try
                    {
                        // Stay inside the glow and omit CAPTUREBLT to avoid feeding light back into itself.
                        if(!StretchBlt(dc,0,0,W,H,desktop,bounds.X+margin,bounds.Y+margin,
                            bounds.Width-2*margin,bounds.Height-2*margin,0x00CC0020)) return false;
                    }
                    finally { drawing.ReleaseHdc(dc); }
                }
            }
            finally { ReleaseDC(IntPtr.Zero,desktop); }
            Update(sample);
            return true;
        }

        internal unsafe void UpdatePixels(byte[] pixels)
        {
            if(pixels.Length!=4*W*H) throw new ArgumentException("Unexpected capture grid");
            fixed(byte* data=pixels) Analyze(data,W*4);
        }

        internal unsafe void Update(Bitmap source)
        {
            if(source.Width!=W || source.Height!=H) throw new ArgumentException("Invalid sample size");
            var data=source.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try { Analyze((byte*)data.Scan0,data.Stride); }
            finally { source.UnlockBits(data); }
        }

        unsafe void Analyze(byte* data,int stride)
        {
            Change=0;
            for(int edge=0;edge<4;edge++)
            for(int z=0;z<Zones;z++)
            {
                bool across=(edge&1)==0;
                int span=(across ? W : H)/Zones;
                int layers=(across ? H : W)*Reach/100;
                Array.Clear(weights,0,13);
                double sum=0,r=0,g=0,b=0;
                int best=0;
                for(int d=0;d<layers;d++)
                for(int i=0;i<span;i++)
                {
                    int along=z*span+i;
                    int x=across ? along : edge==1 ? W-1-d : d;
                    int y=across ? (edge==0 ? d : H-1-d) : along;
                    byte* p=data+y*stride+x*4;
                    int red=p[2], green=p[1], blue=p[0];
                    int peak=Math.Max(red,Math.Max(green,blue));
                    if(peak<=9) continue;
                    int c=peak-Math.Min(red,Math.Min(green,blue));
                    int bin=12;
                    if(c>12)
                    {
                        double hue=peak==red ? (green-blue)/(double)c :
                            peak==green ? 2+(blue-red)/(double)c : 4+(red-green)/(double)c;
                        bin=(int)(hue*2+12.5)%12;
                    }
                    double k=peak*(1+c/26.0)*(layers-.72*d);
                    if(weights[bin]==0) reds[bin]=greens[bin]=blues[bin]=0;
                    reds[bin]+=red*k; greens[bin]+=green*k; blues[bin]+=blue*k;
                    weights[bin]+=k;
                    if(weights[bin]>weights[best]) best=bin;
                    r+=red*k; g+=green*k; b+=blue*k; sum+=k;
                }
                Color target=Color.FromRgb(0,0,0);
                if(sum>0)
                {
                    // Keep highlights local without turning opposite hues into gray.
                    double mix=.84*Vibrance/100, a=(1-mix)/sum, h=mix/weights[best];
                    r=r*a+reds[best]*h; g=g*a+greens[best]*h; b=b*a+blues[best]*h;
                    double peak=Math.Max(r,Math.Max(g,b));
                    double scale=Math.Min(255/peak,1+Vibrance*.0065);
                    target=Color.FromRgb(Enhance(r,peak,scale),Enhance(g,peak,scale),Enhance(b,peak,scale));
                }
                var last=colors[edge,z];
                var diff=Math.Max(Math.Abs(last.R-target.R),Math.Max(Math.Abs(last.G-target.G),Math.Abs(last.B-target.B)));
                Change=Math.Max(Change,diff);
                if(!ready || diff>2) colors[edge,z]=ready ? Palette.Mix(last,target,Math.Max(Response,1.0/Math.Max(1,diff))) : target;
            }
            ready=true;
        }

        byte Enhance(double component,double peak,double scale)
        {
            return (byte)Math.Min(255,Math.Max(0,(component-(peak-component)*Vibrance*.006)*scale));
        }

        internal static double Energy(Color c)
        {
            int high=Math.Max(c.R,Math.Max(c.G,c.B)), low=Math.Min(c.R,Math.Min(c.G,c.B));
            return Math.Min(1,(high-.27*low)/230);
        }

        internal Color At(int edge,double t)
        {
            double z=Math.Max(0,Math.Min(Zones-1,t*Zones-.5));
            int i=(int)z;
            return Palette.Mix(colors[edge,i],colors[edge,Math.Min(i+1,Zones-1)],z-i);
        }

        public void Dispose() { sample.Dispose(); }
    }
}
