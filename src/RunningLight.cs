using System;
using System.Windows;
using System.Windows.Media;

namespace Rimlight
{
    // Draw in the player itself, even if the capture overlay has no video source.
    // A repeating gradient uses one perimeter coordinate for all four edges.
    internal sealed class RunningLight : FrameworkElement
    {
        readonly LinearGradientBrush[] beams=new LinearGradientBrush[5];
        readonly LinearGradientBrush[] fade=new LinearGradientBrush[4];
        readonly Pen[] pens=new Pen[5];
        readonly PathGeometry path=new PathGeometry();
        readonly PathFigure curve=new PathFigure();
        readonly BezierSegment left=new BezierSegment(),right=new BezierSegment();
        readonly double[] weights={.035,.065,.12,.28,1};
        double phase,depth,rim;
        int edges,route;
        bool reverse;
        internal RunningLight()
        {
            IsHitTestVisible=false;
            ClipToBounds=true;
            for(int i=0;i<beams.Length;i++)
            {
                beams[i]=new LinearGradientBrush { MappingMode=BrushMappingMode.Absolute, SpreadMethod=GradientSpreadMethod.Repeat };
                for(int j=0;j<6;j++) beams[i].GradientStops.Add(new GradientStop());
            }
            for(int i=0;i<4;i++)
            {
                var axis=i%2==0 ? new Point(0,1) : new Point(1,0);
                bool flipped=i==1 || i==2;
                var mask=new LinearGradientBrush { StartPoint=flipped ? axis : new Point(), EndPoint=flipped ? new Point() : axis };
                mask.GradientStops.Add(new GradientStop(Alpha(Colors.Black,.86),0));
                mask.GradientStops.Add(new GradientStop(Alpha(Colors.Black,.38),.11));
                mask.GradientStops.Add(new GradientStop(Alpha(Colors.Black,.115),.35));
                mask.GradientStops.Add(new GradientStop(Colors.Transparent,1));
                mask.Freeze();
                fade[i]=mask;
            }
            for(int i=0;i<pens.Length;i++) pens[i]=new Pen(beams[4],1);
            curve.Segments.Add(left); curve.Segments.Add(right); path.Figures.Add(curve);
            Visibility=Visibility.Collapsed;
        }

        static Color Alpha(Color c,double a)
        {
            return Color.FromArgb((byte)Math.Min(255,255*a),c.R,c.G,c.B);
        }

        internal void Frame(Settings s,Palette pair,double position,double pulse,bool enabled)
        {
            if(!s.On || !s.Sweep || !enabled || s.Intensity==0 || s.RunGain==0)
            {
                Visibility=Visibility.Collapsed;
                return;
            }
            Visibility=Visibility.Visible;
            phase=position; reverse=s.Reverse; route=s.LightRoute; edges=s.Edges;
            double energy=Math.Min(1,s.Intensity*.01*s.RunGain*.01*(1.58+.65*pulse));
            depth=12+s.Spread*(1.05+.38*pulse);
            rim=1.8+s.Rim*.78+pulse*1.8;
            double length=s.TrailWidth*.015;
            Color tint=Palette.Mix(pair.A,pair.B,.5-.5*Math.Cos(position*Math.PI*2));
            var hot=Palette.Mix(tint,Colors.White,.87);
            for(int i=0;i<beams.Length;i++)
            {
                var stops=beams[i].GradientStops;
                stops[0].Color=Alpha(pair.B,0);
                stops[1].Offset=1-length; stops[1].Color=Alpha(pair.B,0);
                stops[2].Offset=1-length*.55; stops[2].Color=Alpha(pair.B,.46*energy);
                stops[3].Offset=1-length*.18; stops[3].Color=Alpha(tint,.94*energy);
                stops[4].Offset=1-length*.065; stops[4].Color=Alpha(hot,Math.Min(1,energy*1.38));
                stops[5].Offset=1; stops[5].Color=Alpha(tint,0);
            }
            InvalidateVisual();
        }

        void Align(int index,double start,double span,bool vertical)
        {
            double period=reverse ? -span : span;
            double head=phase*span-start;
            var b=beams[index];
            b.StartPoint=vertical ? new Point(0,head-period) : new Point(head-period,0);
            b.EndPoint=vertical ? new Point(0,head) : new Point(head,0);
        }

        static Rect Band(int side,double w,double h,double d)
        {
            return side%2==0 ? new Rect(0,side==0 ? 0 : h-d,w,d) : new Rect(side==1 ? w-d : 0,0,d,h);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight,total=2*(w+h);
            if(w<2 || h<2) return;
            if(route!=1)
            {
                Align(0,0,total,false);
                Align(1,w,total,true);
                Align(2,-(2*w+h),-total,false);
                Align(3,-total,-total,true);
                for(int side=0;side<4;side++)
                {
                    if((edges&(1<<side))==0) continue;
                    dc.PushOpacityMask(fade[side]);
                    dc.DrawRectangle(beams[side],null,Band(side,w,h,depth+rim));
                    dc.Pop();
                    dc.DrawRectangle(beams[side],null,Band(side,w,h,rim));
                }
            }
            if(route!=0)
            {
                double drift=Math.Sin(phase*2*Math.PI);
                double y=h*(.55+.11*drift);
                curve.StartPoint=new Point(-6,h*.72);
                left.Point1=new Point(.18*w,h*(.73-.22*drift));
                left.Point2=new Point(.22*w,h*(.09+.15*drift));
                left.Point3=new Point(w*.5,y);
                right.Point1=new Point(.78*w,2*y-left.Point2.Y);
                right.Point2=new Point(.84*w,h*(.21+.22*drift));
                right.Point3=new Point(w+6,h*.36);
                Align(4,0,w*1.04,false);
                for(int i=0;i<pens.Length;i++)
                {
                    pens[i].Thickness=i==4 ? rim*.86 : depth*.72*Math.Pow(.44,i);
                    dc.PushOpacity(weights[i]*.86); dc.DrawGeometry(null,pens[i],path); dc.Pop();
                }
            }
        }
    }
}
