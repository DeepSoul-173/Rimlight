using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rimlight
{
    // Render a pair of fine, twisting ribbons into the player backdrop on palette changes.
    internal static class Artwork
    {
        static double Glow(double distance, double width)
        {
            double d = distance/width;
            return 1/(1+d*d);
        }
        internal static ImageBrush Make(Palette pair,Color[] stops)
        {
            const int w=832, h=376;
            var buf = new byte[w*h*4];
            var rng = new Random(34);
            for (int x=0; x<w; x++)
            {
                double u = x/(double)w;
                double mid = 175 - 42*Math.Cos(u*7.4-1) + 16*Math.Sin(u*14);
                double other = 159 + 51*Math.Sin(u*7-1.7) - 34*Math.Sin(u*12.4);
                double gap = 48*Math.Sin(u*9.4+.6) + 22*Math.Cos(u*4+2);
                Color c = stops!=null ? Spectrum.At(stops,u*5/6) : Palette.Mix(pair.A,pair.B,.5-.5*Math.Cos(u*3.8-.35));
                Color d = stops!=null ? Spectrum.At(stops,.5+u*5/6) : Palette.Mix(pair.B,pair.A,u);
                for (int y=0; y<h; y++)
                {
                    double v = (double)y/h;
                    double envelope = 1 - Math.Min(1,Math.Max(0,(v-.52)*2.42));
                    double t = (y-mid)/(Math.Abs(gap)+4);
                    double ridge = Math.Max(0,1-Math.Abs(t));
                    double light = .12*Glow(y-mid,128) + .35*Glow(y-mid-gap,21)
                        + .40*Glow(y-mid+gap,8) + .35*ridge
                        + .18*Glow(y-mid,40) + .22*Glow(y-mid-gap,3);
                    double secondary = .28*Glow(y-other,21)+.22*Glow(y-other,5);
                    double white = .4*Glow(y-mid+gap,1.4)+.25*Glow(y-other,1.2);
                    double star = rng.NextDouble() < .001 ? .45*rng.NextDouble() : 0;
                    double baseValue = 12 + 4*rng.NextDouble() + (white+star)*255*envelope;
                    double gain = envelope * (.82 + .2*Math.Sin(u*11));
                    int i = (x+y*w)*4;
                    buf[i] = (byte)Math.Min(255,baseValue+14+gain*(c.B*light+d.B*secondary));
                    buf[i+1] = (byte)Math.Min(255,baseValue+gain*(c.G*light+d.G*secondary));
                    buf[i+2] = (byte)Math.Min(255,baseValue+2+gain*(c.R*light+d.R*secondary));
                    buf[i+3] = 255;
                }
            }
            var picture = new DrawingVisual();
            using (var dc=picture.RenderOpen())
            {
                dc.DrawImage(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,buf,w*4),new Rect(0,0,w,h));
                var gradient = new LinearGradientBrush(pair.A,pair.B,0);
                gradient.GradientStops.Insert(1,new GradientStop(Palette.Mix(pair.A,pair.B,.5),.5));
                if(stops!=null)
                {
                    gradient.GradientStops.Clear();
                    for(int i=0;i<stops.Length;i++) gradient.GradientStops.Add(new GradientStop(stops[i],i/5.0));
                }
                for (int n=0; n<54; n++)
                {
                    var path = new StreamGeometry();
                    using (var ctx=path.Open())
                    {
                        double t = (n-26.5)/26.5;
                        for (int x=0; x<=w; x+=4)
                        {
                            double u = (double)x/w;
                            double y = 175 - 42*Math.Cos(u*7.4-1) + 16*Math.Sin(u*14)
                                + t*(48*Math.Sin(u*9.4+.6) + 22*Math.Cos(u*4+2))
                                + 17*(1-t*t)*Math.Sin(u*14+t*2);
                            if (x==0) ctx.BeginFigure(new Point(x,y),false,false);
                            else ctx.LineTo(new Point(x,y),true,true);
                        }
                    }
                    dc.PushOpacity(.12+.27*Math.Pow(n/53.0,4));
                    dc.DrawGeometry(null,new Pen(gradient,1.12),path);
                    dc.Pop();
                }
            }
            var image = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            image.Render(picture);
            image.Freeze();
            var brush = new ImageBrush(image) { Stretch=Stretch.UniformToFill };
            brush.Freeze();
            return brush;
        }
    }
}
