using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Drawing = System.Drawing;
using Imaging = System.Drawing.Imaging;

namespace Rimlight
{
    internal sealed class Visuals
    {
        readonly Canvas canvas;
        readonly RadialGradientBrush a,b;
        readonly System.Windows.Shapes.Path[] traces=new System.Windows.Shapes.Path[12];
        readonly Rectangle[] bars=new Rectangle[92];
        readonly double[] history=new double[92];
        readonly LinearGradientBrush ink;
        readonly Random rand=new Random(9827);
        int mode=-1;
        internal bool Night;
        bool prevNight;
        readonly Border cloudA,cloudB;
        double position;
        internal Visuals(Window window)
        {
            canvas=(Canvas)window.FindName("Swirl");
            a=Cloud(.66); b=Cloud(.72);
            cloudA=(Border)window.FindName("CloudA"); cloudB=(Border)window.FindName("CloudB");
            cloudA.Background=a; cloudB.Background=b;
            a.Center=a.GradientOrigin=new Point(.15,.20);
            b.Center=b.GradientOrigin=new Point(.85,.95);
            ink=new LinearGradientBrush(Colors.LightBlue,Colors.Pink,0);
            for(int i=0;i<traces.Length;i++)
            {
                traces[i]=new System.Windows.Shapes.Path { Stroke=ink, StrokeThickness=1.7, Opacity=.10+.15*i/traces.Length };
                canvas.Children.Add(traces[i]);
            }
            for(int i=0;i<bars.Length;i++)
            {
                bars[i]=new Rectangle { Width=9, RadiusX=4.5, RadiusY=4.5, Opacity=.68 };
                Canvas.SetLeft(bars[i],i*1440.0/bars.Length+3);
                canvas.Children.Add(bars[i]);
            }
            for(int i=0;i<58;i++)
            {
                double r=.8+rand.NextDouble()*2.5;
                var speck=new Ellipse { Width=r,Height=r,Fill=Brushes.White,Opacity=.08+rand.NextDouble()*.3 };
                Canvas.SetLeft(speck,rand.NextDouble()*1440);
                Canvas.SetTop(speck,rand.NextDouble()*810);
                canvas.Children.Add(speck);
            }
        }

        static RadialGradientBrush Cloud(double radius)
        {
            return new RadialGradientBrush(Colors.Transparent,Colors.Transparent)
                { RadiusX=radius,RadiusY=radius*1.3 };
        }

        internal void ColorsFor(Palette pair,Color[] stops)
        {
            a.GradientStops[0].Color=stops==null ? pair.A : stops[0];
            b.GradientStops[0].Color=stops==null ? pair.B : stops[3];
            ink.GradientStops.Clear();
            Color[] gradient=stops ?? new[]{pair.A,pair.B};
            for(int i=0;i<gradient.Length;i++)
                ink.GradientStops.Add(new GradientStop(gradient[i],i/(double)(gradient.Length-1)));
            for(int i=0;i<bars.Length;i++)
            {
                double t=i/(double)(bars.Length-1);
                bars[i].Fill=new SolidColorBrush(stops==null ? Palette.Mix(pair.A,pair.B,t) : Spectrum.At(stops,t*5/6));
            }
        }

        internal void Render(int scene,double t,double energy)
        {
            if(scene>=2) return;
            if(mode!=scene || prevNight!=Night)
            {
                prevNight=Night; mode=scene;
                cloudA.Opacity=Night ? .08 : .42;
                cloudB.Opacity=Night ? .11 : .34;
                for(int i=0;i<traces.Length;i++)
                {
                    traces[i].Opacity=Night ? .36+.47*i/traces.Length : .15+.14*i/traces.Length;
                    traces[i].StrokeThickness=Night ? (i%4==0 ? 4 : 1.7) : 1.7;
                }
                foreach(var path in traces) path.Visibility=scene==0 ? Visibility.Visible : Visibility.Collapsed;
                foreach(var bar in bars) bar.Visibility=scene==1 ? Visibility.Visible : Visibility.Collapsed;
            }
            if(scene==1)
            {
                Array.Copy(history,0,history,1,history.Length-1);
                history[0]=energy;
                for(int i=0;i<bars.Length;i++)
                {
                    int k=Math.Abs(i-bars.Length/2);
                    double sample=history[k]*.72+energy*.28;
                    double height=9+(18+215*sample)*(.24+.76*Math.Abs(Math.Cos(t*3-i*.23)));
                    bars[i].Height=height;
                    Canvas.SetBottom(bars[i],0);
                }
                return;
            }
            position=.72*position+.28*energy;
            double breath=Math.Sin(t*.85), wave=Math.Cos(t*.68);
            for(int j=0;j<traces.Length;j++)
            {
                double band=j/(double)traces.Length;
                var curve=new StreamGeometry();
                using(var c=curve.Open())
                {
                    if(Night)
                    {
                        // Mirrored splines fold around the clock and lyric stack.
                        double spread=240+band*120+position*46+breath*26;
                        double bend=120*wave+band*60, tip=207+band*18+breath*9;
                        c.BeginFigure(new Point(720,tip),false,false);
                        for(int sign=1;sign>=-1;sign-=2)
                        {
                            double x=720+sign*spread;
                            if(sign==1)
                            {
                                c.BezierTo(new Point(720+bend,275),new Point(x+110,80+band*245),new Point(x,389),true,true);
                                c.BezierTo(new Point(x-34,560),new Point(720+120*band,560+bend),new Point(720,900-tip),true,true);
                            }
                            else
                            {
                                c.BezierTo(new Point(720-120*band,560+bend),new Point(x+34,560),new Point(x,389),true,true);
                                c.BezierTo(new Point(x-110,80+band*245),new Point(720-bend,275),new Point(720,tip),true,true);
                            }
                        }
                    }
                    else
                    {
                        double mid=580+80*Math.Sin(t*.54+band*1.9)+position*36;
                        c.BeginFigure(new Point(-10,620+100*wave),false,false);
                        c.BezierTo(new Point(330,880-180*band),new Point(420,390+180*band),new Point(720,mid),true,true);
                        c.BezierTo(new Point(980,mid+120*wave),new Point(1220,790-180*breath),new Point(1450,560+band*185),true,true);
                    }
                }
                curve.Freeze();
                traces[j].Data=curve;
            }
        }
    }

    internal sealed class GifLoop : IDisposable
    {
        Drawing.Image source;
        Drawing.Bitmap frame;
        readonly int count;
        readonly byte[] delays;
        readonly WriteableBitmap image;
        int index;
        double next;
        internal BitmapSource Image { get { return image; } }

        internal GifLoop(string path)
        {
            try
            {
                if(new FileInfo(path).Length>80000000) throw new IOException("Choose a GIF smaller than 80 MB.");
                source=Drawing.Image.FromFile(path);
                if(source.Width* (long)source.Height>8500000) throw new IOException("Choose a GIF up to 8 megapixels.");
                count=source.GetFrameCount(Imaging.FrameDimension.Time);
                if(count<2) throw new IOException("Choose an animated GIF with at least two frames.");
                try { delays=source.GetPropertyItem(0x5100).Value; } catch(ArgumentException) { delays=null; }
                double factor=Math.Min(1,1600.0/Math.Max(source.Width,source.Height));
                frame=new Drawing.Bitmap(Math.Max(1,(int)(source.Width*factor)),Math.Max(1,(int)(source.Height*factor)),Imaging.PixelFormat.Format32bppPArgb);
                image=new WriteableBitmap(frame.Width,frame.Height,96,96,PixelFormats.Pbgra32,null);
            }
            catch { Dispose(); throw; }
        }

        internal void Advance(double now)
        {
            if(now<next) return;
            source.SelectActiveFrame(Imaging.FrameDimension.Time,index);
            using(var g=Drawing.Graphics.FromImage(frame))
            {
                g.Clear(Drawing.Color.Transparent);
                g.DrawImage(source,0,0,frame.Width,frame.Height);
            }
            var rect=new Drawing.Rectangle(0,0,frame.Width,frame.Height);
            var bits=frame.LockBits(rect,Imaging.ImageLockMode.ReadOnly,frame.PixelFormat);
            try { image.WritePixels(new Int32Rect(0,0,frame.Width,frame.Height),bits.Scan0,bits.Stride*frame.Height,bits.Stride); }
            finally { frame.UnlockBits(bits); }
            int delay=delays!=null && delays.Length>=4*(index+1) ? BitConverter.ToInt32(delays,index*4) : 10;
            next=now+Math.Max(.03,delay*.01);
            index=(index+1)%count;
        }
        public void Dispose()
        {
            if(source!=null) source.Dispose();
            if(frame!=null) frame.Dispose();
        }
    }
}
