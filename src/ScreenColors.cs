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
            margin=Math.Min(Math.Min(area.Width,area.Height)/5,depth+2);
        }

        internal double Response=.46;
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

        internal unsafe void Update(Bitmap source)
        {
            if(source.Width!=W || source.Height!=H) throw new ArgumentException("Invalid sample size");
            Change=0;
            var data=source.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try
            {
                for(int edge=0;edge<4;edge++)
                for(int z=0;z<Zones;z++)
                {
                    bool across=(edge&1)==0;
                    int span=(across ? W : H)/Zones;
                    double r=0,g=0,b=0,n=0;
                    // Look past dark letterboxing, with a bias toward saturated pixels nearest this edge.
                    for(int d=0;d<14;d++)
                    for(int i=0;i<span;i++)
                    {
                        int along=z*span+i;
                        int x=across ? along : edge==1 ? W-1-d : d;
                        int y=across ? (edge==0 ? d : H-1-d) : along;
                        byte* p=(byte*)data.Scan0+y*data.Stride+x*4;
                        double peak=Math.Max(p[2],Math.Max(p[0],p[1]));
                        double chroma=peak-Math.Min(p[2],Math.Min(p[0],p[1]));
                        double k=(.035+peak/255.0)*(1+chroma/48.0)*(14-d);
                        r+=p[2]*k; g+=p[1]*k; b+=p[0]*k; n+=k;
                    }
                    r/=n; g/=n; b/=n;
                    double gray=(r+g+b)/3;
                    var c=Color.FromRgb(Enhance(r,gray),Enhance(g,gray),Enhance(b,gray));
                    var last=colors[edge,z];
                    var diff=Math.Max(Math.Abs(last.R-c.R),Math.Max(Math.Abs(last.G-c.G),Math.Abs(last.B-c.B)));
                    Change=Math.Max(Change,diff);
                    if(!ready || diff>2) colors[edge,z]=ready ? Palette.Mix(last,c,Response) : c;
                }
                ready=true;
            }
            finally { source.UnlockBits(data); }
        }

        static byte Enhance(double component,double gray)
        {
            return (byte)Math.Min(255,Math.Max(0,component*1.18+(component-gray)*.44));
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
