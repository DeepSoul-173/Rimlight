using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Rimlight
{
    // A fixed pool of stars is reused for each new word, including after a seek.
    internal sealed class Constellation
    {
        const int Count=7;
        readonly Canvas field;
        readonly TextBlock[] labels=new TextBlock[Count];
        readonly Path[] points=new Path[Count];
        readonly Line[] links=new Line[Count-1];
        readonly Canvas marker=new Canvas { Width=92, Height=92, IsHitTestVisible=false };
        readonly TranslateTransform move=new TranslateTransform();
        readonly TranslateTransform shiftLabel=new TranslateTransform();
        readonly ScaleTransform grow=new ScaleTransform();
        readonly SolidColorBrush bright=new SolidColorBrush(Color.FromRgb(255,246,220));
        readonly SolidColorBrush[] colors=new SolidColorBrush[Count];
        readonly RadialGradientBrush haloBrush=new RadialGradientBrush(Colors.Gold,Colors.Transparent);
        internal Palette EdgePalette;
        internal int TrailCount=Count;
        internal void Tint(Settings s,Color[] stops,Palette pair,double time,double beat)
        {
            if(TrailCount!=s.TrailCount) { TrailCount=s.TrailCount; lastWord=-999; }
            double shift=s.ShiftStars ? time*s.StarSpeed*.00038+Position*.084+beat*.043 : 0;
            for(int i=0;i<Count;i++)
            {
                double t=shift+(Count-1-i)*.143;
                Color c=s.StarTheme==1 ? Spectrum.At(stops,t) : Palette.Mix(pair.A,pair.B,.5-.5*Math.Cos(t*Math.PI*2));
                colors[i].Color=Palette.Mix(c,Colors.White,s.StarArt && i!=Count-1 ? .54 : .23);
            }
            var focus=colors[Count-1].Color;
            EdgePalette=new Palette(focus,colors[Count-4].Color);
            bright.Color=focus;
            var shadow=(DropShadowEffect)labels[Count-1].Effect;
            shadow.Color=focus; shadow.Opacity=s.Halo*.01;
            haloBrush.GradientStops[0].Color=Color.FromArgb((byte)(s.Halo*(s.ShiftStars ? 2+beat*.55 : 2)),focus.R,focus.G,focus.B);
            haloBrush.GradientStops[1].Color=Color.FromArgb(0,focus.R,focus.G,focus.B);
        }
        readonly TextBlock note;
        readonly List<Lyrics.Cue> trail=new List<Lyrics.Cue>();
        Lyrics source;
        int lastLine=-999, lastWord=-999, baseIndex;
        readonly Dictionary<int,int> starts=new Dictionary<int,int>();
        internal Point Focus { get; private set; }
        internal int Position { get; private set; }
        bool exact;
        bool showing;
        string fallback;
        // Points stay away from the clock, the playback dock and the long edges.
        readonly Point[] locations={
            new Point(364,405),new Point(496,514),new Point(623,359),new Point(756,461),
            new Point(931,318),new Point(1075,442),new Point(905,560),new Point(714,533),
            new Point(554,298),new Point(395,328),new Point(580,462),new Point(794,300),
            new Point(950,419),new Point(1110,297),new Point(762,385),new Point(575,553)
        };

        internal Constellation(Canvas canvas,TextBlock status)
        {
            field=canvas; note=status;
            for(int i=0;i<Count;i++) colors[i]=new SolidColorBrush(Colors.White);
            var rand=new Random(97);
            for(int i=0;i<86;i++)
            {
                double d=rand.NextDouble()*1.8+.6;
                var dot=new Ellipse { Width=d,Height=d,Opacity=.14+rand.NextDouble()*.39,Fill=colors[i%Count] };
                Canvas.SetLeft(dot,rand.NextDouble()*1440); Canvas.SetTop(dot,rand.NextDouble()*810);
                canvas.Children.Add(dot);
            }
            var shape=Geometry.Parse("M 0,-10 C 1,-2 2,-1 9,0 C 2,1 1,2 0,10 C -1,2 -2,1 -9,0 C -2,-1 -1,-2 0,-10 Z");
            shape.Freeze();
            for(int i=0;i<Count-1;i++)
            {
                links[i]=new Line { Stroke=colors[i],StrokeThickness=1.8 };
                field.Children.Add(links[i]);
            }
            for(int i=0;i<Count;i++)
            {
                points[i]=new Path { Data=shape,Fill=colors[i] };
                labels[i]=new TextBlock { Foreground=colors[i],TextAlignment=TextAlignment.Center,
                    FontSize=17,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis };
                field.Children.Add(points[i]); field.Children.Add(labels[i]);
            }
            var active=labels[Count-1];
            active.FontWeight=FontWeights.Bold; active.Foreground=Brushes.White;
            var transforms=new TransformGroup();
            transforms.Children.Add(grow); transforms.Children.Add(shiftLabel);
            active.RenderTransform=transforms; active.RenderTransformOrigin=new Point(.5,0);
            active.Effect=new DropShadowEffect { Color=Color.FromRgb(255,222,176),BlurRadius=20,ShadowDepth=0,Opacity=.54 };
            var halo=new Ellipse { Width=80,Height=80,Fill=haloBrush };
            Canvas.SetLeft(halo,6); Canvas.SetTop(halo,6); marker.Children.Add(halo);
            var ring=new Ellipse { Width=54,Height=54,Stroke=bright,StrokeThickness=1.3,Opacity=.8 };
            Canvas.SetLeft(ring,19); Canvas.SetTop(ring,19); marker.Children.Add(ring);
            var flare=new Path { Data=shape,Fill=Brushes.White,RenderTransform=new ScaleTransform(4.5,4.5) };
            Canvas.SetLeft(flare,46); Canvas.SetTop(flare,46); marker.Children.Add(flare);
            marker.RenderTransform=move;
            field.Children.Add(marker);
        }

        static void Animate(System.Windows.Media.Animation.Animatable target,DependencyProperty property,
            double from,double to,bool animate)
        {
            target.BeginAnimation(property,null);
            target.SetValue(property,to);
            if(!animate) return;
            target.BeginAnimation(property,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(200))
                { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
        }

        internal void Update(Lyrics data,int index,double time,string title,bool animate)
        {
            if(data==null || index<0 || index>=data.Lines.Count || String.IsNullOrWhiteSpace(data.At(index)))
            {
                if(!showing && fallback==title) return;
                HideTrail();
                SetCurrent(new Point(720,395),title,false);
                note.Text="NOW PLAYING"; fallback=title; showing=false; source=null;
                return;
            }
            if(source!=data || index!=lastLine)
            {
                if(source!=data) { showing=false; starts.Clear(); }
                if(!starts.TryGetValue(index,out baseIndex)) baseIndex=(index*5)%locations.Length;
                trail.Clear(); source=data; lastLine=index; lastWord=-999;
                for(int k=Math.Max(0,index-3);k<=index;k++)
                {
                    bool real;
                    var words=data.WordsAt(k,out real);
                    if(k==index) exact=real;
                    trail.AddRange(words);
                    if(k==index) { starts[index+1]=(baseIndex+words.Count)%locations.Length; baseIndex-=trail.Count-words.Count; }
                }
            }
            int current=trail.FindLastIndex(c=>c.Start<=time);
            if(current==lastWord) return;
            lastWord=current;
            if(current<0)
            {
                HideTrail(); SetCurrent(new Point(720,395),"♪",false); return;
            }
            note.Text=exact ? "WORD SYNC" : "ESTIMATED WORDS";
            int n=Math.Min(TrailCount,current+1);
            // Older words retain their coordinates as the next line appears.
            int end=((baseIndex+current)%locations.Length+locations.Length)%locations.Length;
            Position=end;
            HideTrail();
            links[Count-2].BeginAnimation(Line.X2Property,null);
            links[Count-2].BeginAnimation(Line.Y2Property,null);
            for(int i=1;i<n;i++)
            {
                int slot=Count-1-i;
                Point p=locations[(end+locations.Length-i)%locations.Length];
                Point next=locations[(end+locations.Length-i+1)%locations.Length];
                var label=labels[slot]; var spark=points[slot]; var link=links[slot];
                double opacity=1-i*.076;
                label.Text=trail[current-i].Text.Trim(); label.Width=146; label.Opacity=opacity;
                Canvas.SetLeft(label,p.X-73); Canvas.SetTop(label,p.Y+11);
                Canvas.SetLeft(spark,p.X); Canvas.SetTop(spark,p.Y); spark.Opacity=opacity;
                link.X1=p.X; link.Y1=p.Y; link.X2=next.X; link.Y2=next.Y; link.Opacity=opacity*.76;
                label.Visibility=spark.Visibility=link.Visibility=Visibility.Visible;
            }
            if(n>1 && animate && showing)
            {
                var head=links[Count-2];
                var endPoint=locations[end];
                head.BeginAnimation(Line.X2Property,new DoubleAnimation(move.X+46,endPoint.X,TimeSpan.FromMilliseconds(200))
                    { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
                head.BeginAnimation(Line.Y2Property,new DoubleAnimation(move.Y+46,endPoint.Y,TimeSpan.FromMilliseconds(200))
                    { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
            }
            SetCurrent(locations[end],trail[current].Text.Trim(),animate && showing);
            showing=true;
        }

        void HideTrail()
        {
            for(int i=0;i<Count-1;i++)
                labels[i].Visibility=links[i].Visibility=points[i].Visibility=Visibility.Collapsed;
            points[Count-1].Visibility=Visibility.Collapsed;
        }

        void SetCurrent(Point p,string text,bool animate)
        {
            var label=labels[Count-1];
            Focus=p;
            label.Text=text;
            label.FontSize=text.Length<9 ? 60 : text.Length<17 ? 46 : 31;
            label.Width=520;
            Canvas.SetLeft(label,p.X-260);
            Canvas.SetTop(label,p.Y+32);
            Animate(move,TranslateTransform.XProperty,move.X,p.X-46,animate);
            Animate(move,TranslateTransform.YProperty,move.Y,p.Y-46,animate);
            Animate(shiftLabel,TranslateTransform.XProperty,(move.X+46-p.X)*.36,0,animate);
            Animate(shiftLabel,TranslateTransform.YProperty,(move.Y+46-p.Y)*.36,0,animate);
            Animate(grow,ScaleTransform.ScaleXProperty,.77,1,animate);
            Animate(grow,ScaleTransform.ScaleYProperty,.77,1,animate);
        }
    }
}
