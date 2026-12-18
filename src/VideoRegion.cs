using System;
using System.Drawing;

namespace Rimlight
{
    // Operate on the existing downsampled window. History is short, bounded and local.
    internal sealed class VideoRegion
    {
        const int W=128,H=80;
        readonly byte[] last=new byte[W*H*4], history=new byte[W*H], output=new byte[W*H*4];
        readonly int[] rows=new int[H], columns=new int[W];
        Rectangle pending;
        int confirmations;
        double next,expires,firstSeen;
        bool initialized;
        internal Rectangle Bounds { get; private set; }
        internal bool Active(double now) { return !Bounds.IsEmpty && now<expires; }

        // Keep the strongest contiguous band. Gaps of a few cells inside a shot are common.
        static void Band(int[] values,out int left,out int right)
        {
            int max=0;
            foreach(int n in values) max=Math.Max(max,n);
            int floor=Math.Max(3,max/7),start=0,previous=-9,score=0,best=0;
            left=right=0;
            for(int i=0;i<values.Length;i++)
            {
                if(values[i]<floor) continue;
                if(i-previous>5) { start=i; score=0; }
                previous=i; score+=values[i];
                if(score>best) { best=score; left=start; right=i+1; }
            }
        }

        internal static bool Similar(Rectangle a,Rectangle b)
        {
            var overlap=Rectangle.Intersect(a,b);
            return overlap.Width*overlap.Height>.72*Math.Max(a.Width*a.Height,b.Width*b.Height);
        }

        internal void Observe(byte[] grid,double now)
        {
            if(now<next) return;
            next=now+.12;
            if(!initialized)
            {
                Buffer.BlockCopy(grid,0,last,0,last.Length);
                initialized=true; return;
            }
            Array.Clear(rows,0,H); Array.Clear(columns,0,W);
            int changes=0;
            for(int i=0;i<W*H;i++)
            {
                int k=i*4;
                int delta=Math.Abs(grid[k]-last[k])+Math.Abs(grid[k+1]-last[k+1])+Math.Abs(grid[k+2]-last[k+2]);
                if(delta>=42) { history[i]=6;changes++; }
                else if(history[i]>0) history[i]--;
                if(history[i]>0) { rows[i/W]++; columns[i%W]++; }
            }
            Buffer.BlockCopy(grid,0,last,0,last.Length);
            if(changes<50) return;
            int x,y,r,b;
            Band(columns,out x,out r); Band(rows,out y,out b);
            if(r-x<19 || b-y<15 || (r-x)*(b-y)<670) return;
            // Recompute rows in the chosen span to exclude sidebar previews and page chrome.
            Array.Clear(rows,0,H);
            for(int j=0;j<H;j++)
                for(int i=x;i<r;i++) if(history[j*W+i]>0) rows[j]++;
            Band(rows,out y,out b);
            if(b-y<15 || (r-x)*(b-y)<670) return;
            var found=Rectangle.FromLTRB(x,y,r,b);
            if(Active(now) && Similar(Bounds,found))
            {
                expires=now+5;
                // Keep the full frame through a shot where only part of the picture moves.
                if(found.Width*found.Height<=Bounds.Width*Bounds.Height*1.12) return;
            }
            if(!Similar(pending,found) || now-firstSeen>3)
            {
                pending=found; confirmations=1; firstSeen=now; return;
            }
            if(++confirmations<2) return;
            Bounds=found; expires=now+5; pending=Rectangle.Empty; confirmations=0;
        }

        internal byte[] Crop(byte[] grid)
        {
            // Exclude one more cell on each side to avoid resampling the page boundary.
            var rect=Rectangle.Inflate(Bounds,-1,-1);
            if(rect.Width<=0 || rect.Height<=0) throw new InvalidOperationException("No video detected.");
            for(int y=0;y<H;y++)
            {
                int row=(rect.Y+y*rect.Height/H)*W;
                for(int x=0;x<W;x++)
                {
                    int from=(row+rect.X+x*rect.Width/W)*4,to=(y*W+x)*4;
                    output[to]=grid[from]; output[to+1]=grid[from+1]; output[to+2]=grid[from+2]; output[to+3]=255;
                }
            }
            return output;
        }
    }
}
