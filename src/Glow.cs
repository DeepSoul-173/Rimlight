using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Rimlight
{
    // A top-down, premultiplied BGRA bitmap per edge. The top and bottom own the corners.
    internal sealed class Strip : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public int Size, Width, Height;
            public short Planes, Bits;
            public int Compression, ImageSize, Xppm, Yppm, Used, Important;
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend { public byte Op, Flags, Alpha, Format; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr source);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header header, int usage, out IntPtr bits, IntPtr section, int offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr target, ref Point origin, ref Size size, IntPtr source, ref Point offset, int key, ref Blend blend, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);

        readonly IntPtr dc, bitmap, original, pixels;
        readonly int side, depth, length, total, start, repeats, topInset, screenHeight;
        readonly bool left, right;
        readonly byte[] fade;
        readonly int[] color, profile;
        readonly Settings settings;
        System.Windows.Media.Color[] rampStops;
        readonly int[] ramp=new int[1024];
        Palette tint;
        readonly int[] slots;
        Point origin;
        Size size;
        bool visible;

        internal Strip(Rectangle screen, int side, int d, int rim, Settings options)
        {
            this.side = side;
            depth = d;
            int w = screen.Width, h = screen.Height;
            bool horizontal = side % 2 == 0;
            int top = (options.Edges & 1)!=0 ? d : 0;
            topInset=top; screenHeight=h;
            int bottom = (options.Edges & 4)!=0 ? d : 0;
            left = (options.Edges & 8)!=0;
            right = (options.Edges & 2)!=0;
            repeats = options.Repeats;
            length = horizontal ? w : h - top - bottom;
            total = 2 * (w + h);
            start = new int[] { 0, w+top, w+h, 2*w+h+bottom }[side];
            origin = new Point(screen.Left + (side == 1 ? w-d : 0),
                screen.Top + (horizontal ? (side == 0 ? 0 : h-d) : top));
            size = horizontal ? new Size(w,d) : new Size(d,length);
            color = new int[length];
            slots=new int[length];
            for(int i=0;i<length;i++)
                slots[i]=(int)((long)(start+(side<2 ? i : length-1-i))*1024*repeats/total);
            settings=options;
            profile=new int[length];
            // Quantize falloff once. Painting then costs a table read per pixel.
            fade=new byte[d*33];
            for(int level=0;level<=32;level++)
            {
                double energy=level/31.0;
                double alpha=level==32 ? 1 : 1-options.AutoPower*.01*(1-energy);
                double spread=level==32 ? 1 : 1-options.AutoDepth*.008*(1-energy);
                for (int i=0; i<d; i++)
                {
                    int distance = Math.Max(0,i-rim+1);
                    double t = (double)distance / ((d-rim+1)*spread);
                    double falloff = 6.25 - .05*options.Softness;
                    fade[level*d+i]=(byte)Math.Round(255*alpha*(.76*Math.Pow(Math.Max(0,1-t),falloff)+.24*Math.Exp(-distance/1.9)));
                }
            }
            var header = new Header { Size=40, Width=size.Width, Height=-size.Height, Planes=1, Bits=32 };
            dc = CreateCompatibleDC(IntPtr.Zero);
            bitmap = CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) { DeleteDC(dc); throw new InvalidOperationException("Cannot allocate glow surface."); }
            original = SelectObject(dc, bitmap);
            // WS_EX_LAYERED | TRANSPARENT | NOACTIVATE | TOOLWINDOW | TOPMOST
            CreateHandle(new CreateParams { Style=unchecked((int)0x80000000), ExStyle=0x080800A8,
                X=origin.X, Y=origin.Y, Width=size.Width, Height=size.Height });
        }

        static int Lift(int channel,double amount)
        {
            return Math.Min(255,(int)(channel+(155+channel*.6)*amount));
        }

        static int Premultiply(int rgb, int a)
        {
            return (a << 24) | ((((rgb & 0xff00ff) * (a+1)) >> 8) & 0xff00ff)
                | ((((rgb & 0xff00) * (a+1)) >> 8) & 0xff00);
        }

        internal unsafe int Pixel(int x,int y) { return ((int*)pixels)[y*size.Width+x]; }

        internal unsafe void Paint(Palette p,double phase,double strength,ScreenColors screen,Runner runner,System.Windows.Media.Color[] stops)
        {
            if(screen==null && (tint.A!=p.A || tint.B!=p.B || rampStops!=stops))
            {
                for(int i=0;i<1024;i++)
                {
                    var c=stops==null ? Palette.Mix(p.A,p.B,.5-.5*Math.Cos(i*Math.PI/512)) : Spectrum.At(stops,i/1024.0);
                    ramp[i]=(c.R<<16)|(c.G<<8)|c.B;
                }
                tint=p; rampStops=stops;
            }
            int offset=(int)(phase*512/Math.PI);
            for(int i=0;i<length;i++)
            {
                if(screen==null)
                {
                    color[i]=ramp[(slots[i]+offset)&1023];
                    profile[i]=32*depth;
                }
                else
                {
                    var c=screen.At(side,side%2==0 ? (double)i/length : (double)(i+topInset)/screenHeight);
                    color[i]=(c.R<<16)|(c.G<<8)|c.B;
                    profile[i]=(int)(ScreenColors.Energy(c)*31+.5)*depth;
                }
                if(runner!=null && runner.Active)
                {
                    double t=(start+(side<2 ? i : length-1-i))/(double)total;
                    double k=runner.Light(t,settings.Reverse);
                    if(runner.Sweeping && screen==null)
                        profile[i]=(int)(Math.Min(1,.16+k*1.5)*31)*depth;
                    if(k>0)
                    {
                        int rgb=color[i];
                        int r=Lift(rgb>>16,k),g=Lift((rgb>>8)&255,k),b=Lift(rgb&255,k);
                        color[i]=(r<<16)|(g<<8)|b;
                        profile[i]=Math.Max(profile[i],(int)(k*31)*depth);
                    }
                }
            }
            int* data = (int*)pixels;
            if (side % 2 == 0)
            {
                for (int y=0; y<depth; y++)
                {
                    int* row = data + (side == 0 ? y : depth-1-y) * length;
                    for (int x=0; x<y; x++)
                    {
                        row[x] = left ? Premultiply(color[0], fade[profile[0]+x]) : Premultiply(color[x], fade[profile[x]+y]);
                        row[length-1-x] = right ? Premultiply(color[length-1], fade[profile[length-1]+x]) : Premultiply(color[length-1-x], fade[profile[length-1-x]+y]);
                    }
                    for (int x=y; x<length-y; x++) row[x] = Premultiply(color[x], fade[profile[x]+y]);
                }
            }
            else
            {
                for (int y=0; y<length; y++)
                {
                    int* row = data + y * depth;
                    for (int x=0; x<depth; x++)
                        row[x] = Premultiply(color[y], fade[profile[y]+(side == 1 ? depth-1-x : x)]);
                }
            }
            if(strength<=0) return;
            var blend = new Blend { Alpha=(byte)Math.Round(255 * Math.Min(1, strength)), Format=1 };
            var zero = new Point();
            if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref origin, ref size, dc, ref zero, 0, ref blend, 2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            if (!visible) { Raise(); visible=true; }
        }

        internal void Raise() { SetWindowPos(Handle, new IntPtr(-1), 0,0,0,0, 0x53); }
        internal void Hide() { if (visible) ShowWindow(Handle, 0); visible=false; }
        public void Dispose()
        {
            DestroyHandle();
            SelectObject(dc,original);
            DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    internal sealed class Glow : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, int flags);
        struct Rect { public int Left, Top, Right, Bottom; }
        readonly List<Strip> strips = new List<Strip>();
        readonly Rectangle bounds;
        bool shown;
        ScreenColors sampler;
        readonly int sampleDepth;
        readonly Settings settings;
        bool wasMoving;
        System.Windows.Media.Color[] lastStops;
        double sampleAt;
        internal bool SampleFailed;
        Palette last;
        double angle, power;
        internal Glow(Screen screen, Settings options)
        {
            settings=options; bounds = screen.Bounds;
            uint dx, dy;
            if (GetDpiForMonitor(MonitorFromPoint(bounds.Location, 2), 0, out dx, out dy) != 0) dx=96;
            int width=options.Spread+options.Rim;
            if(options.Mode==3) width+=(int)(options.Spread*options.AutoDepth*.005);
            int rim=(int)Math.Round(options.Rim*dx/96.0);
            int depth = Math.Min(Math.Min(bounds.Width, bounds.Height)/3, Math.Max(3,(int)(width*dx/96)));
            sampleDepth=depth;
            try { for (int i=0; i<4; i++) if ((options.Edges & (1<<i))!=0) strips.Add(new Strip(bounds,i,depth,Math.Min(depth-1,rim),options)); }
            catch { Dispose(); throw; }
        }

        internal void CheckForeground(bool hideFullscreen)
        {
            bool full=hideFullscreen && IsFull(bounds);
            obscured = full;
            if (shown && !full) foreach (var s in strips) s.Raise();
        }

        internal static bool IsFull(Rectangle bounds)
        {
            IntPtr hwnd = GetForegroundWindow();
            Rect r;
            bool full = false;
            if (hwnd != IntPtr.Zero && hwnd != GetShellWindow() && GetWindowRect(hwnd, out r)
                && r.Left <= bounds.Left && r.Top <= bounds.Top && r.Right >= bounds.Right && r.Bottom >= bounds.Bottom)
            {
                var name = new System.Text.StringBuilder(128);
                GetClassName(hwnd, name, 128);
                full = name.ToString() != "WorkerW" && name.ToString() != "Progman";
            }
            return full;
        }

        bool obscured;
        internal void Draw(Palette p, double phase, double strength, double screenTime=-1,bool saving=false,Runner runner=null,System.Windows.Media.Color[] stops=null,ScreenColors input=null,bool refreshed=false)
        {
            if (obscured || strength < .002)
            {
                if (shown) foreach (var s in strips) s.Hide();
                shown=false;
                return;
            }
            bool moving=runner!=null && runner.Active;
            bool animate=moving || wasMoving;
            if(input!=null)
            {
                if(shown && !refreshed && !animate && power==strength) return;
            }
            else if(screenTime>=0)
            {
                if(sampler==null) sampler=new ScreenColors(bounds,sampleDepth);
                if(!shown || screenTime>=sampleAt)
                {
                    sampler.Response=.14+.008*settings.Response;
                    sampler.Reach=settings.Reach; sampler.Vibrance=settings.Vibrance;
                    bool failed=SampleFailed;
                    SampleFailed=!sampler.Capture();
                    bool stable=!SampleFailed && !failed && sampler.Change<=2 && shown;
                    sampleAt=screenTime+(stable || SampleFailed ? (saving ? .42 : .18) : (saving ? .095 : .045));
                    if(stable && power==strength && !animate) return;
                }
                else if(!animate && power==strength) return;
                if(SampleFailed)
                {
                    if(shown) foreach(var s in strips) s.Hide();
                    shown=false; return;
                }
            }
            else if(sampler!=null)
            {
                sampler.Dispose(); sampler=null; shown=false; SampleFailed=false;
            }
            else if (shown && !animate && lastStops==stops && (Math.Abs(phase-angle)<(saving ? .038 : .023) || (stops==null && p.A==p.B))
                && Math.Abs(strength-power)<.006 && p.A==last.A && p.B==last.B) return;
            foreach (var s in strips) s.Paint(p,phase,strength,input ?? sampler,runner,stops);
            wasMoving=moving; lastStops=stops;
            angle=phase; power=strength; last=p; shown=true;
        }
        public void Dispose() { if(sampler!=null) sampler.Dispose(); foreach (var s in strips) s.Dispose(); strips.Clear(); }
    }
}
