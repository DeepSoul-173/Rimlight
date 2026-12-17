using System;
using System.Windows.Media;

namespace Rimlight
{
    internal static class Spectrum
    {
        internal static Color At(Color[] stops,double t)
        {
            double x=(t-Math.Floor(t))*stops.Length;
            int i=Math.Min(stops.Length-1,(int)x);
            return Palette.Mix(stops[i],stops[(i+1)%stops.Length],x-i);
        }
    }

    // One traveling highlight. Detect attacks relative to recent output, so a sustained
    // loud note doesn't retrigger the trail every frame.
    internal sealed class Runner
    {
        double average, last, hit=-10, position;
        internal double Strength, Width;
        internal bool Active { get { return Strength>.01; } }
        internal void Update(Settings s,double now,double dt,double level,bool enabled)
        {
            if(!enabled || !s.Runner)
            {
                average=last=Strength=0; hit=-10; return;
            }
            if(now-hit>.19 && level>.08 && level>average*1.12 && level-last>.035)
            {
                hit=now;
                Strength=Math.Min(1,.45+level)*s.RunGain*.01;
            }
            else Strength*=Math.Exp(-dt*2.25);
            last=level;
            average+=(level-average)*(1-Math.Exp(-dt*3.2));
            position+=dt*(.14+s.RunSpeed*.009)*(s.Reverse ? -1 : 1);
            position-=Math.Floor(position);
            Width=s.TrailWidth*.01;
        }

        internal double Light(double t,bool reverse)
        {
            double d=reverse ? t-position : position-t;
            d-=Math.Floor(d);
            if(d>=Width) return 0;
            double u=d/Width;
            return Strength*Math.Min(1,u*12)*(1-u)*(1-u);
        }
    }
}
