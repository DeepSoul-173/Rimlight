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
        readonly int[] color;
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
            fade = new byte[d];
            for (int i=0; i<d; i++)
            {
                int distance = Math.Max(0,i-rim+1);
                double t = (double)distance / (d-rim+1);
                double falloff = 6.25 - .05*options.Softness;
                fade[i] = (byte)Math.Round(255 * (.76 * Math.Pow(1-t, falloff) + .24 * Math.Exp(-distance / 1.9)));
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

        static int Premultiply(int rgb, int a)
        {
            return (a << 24) | ((((rgb & 0xff00ff) * (a+1)) >> 8) & 0xff00ff)
                | ((((rgb & 0xff00) * (a+1)) >> 8) & 0xff00);
        }

        internal unsafe void Paint(Palette p, double phase, double strength,ScreenColors screen)
        {
            if(screen==null)
            {
                if(tint.A!=p.A || tint.B!=p.B)
                {
                    for(int i=0;i<1024;i++)
                    {
                        var c=Palette.Mix(p.A,p.B,.5-.5*Math.Cos(i*Math.PI/512));
                        ramp[i]=(c.R<<16)|(c.G<<8)|c.B;
                    }
                    tint=p;
                }
                int offset=(int)(phase*512/Math.PI);
                for(int i=0;i<length;i++) color[i]=ramp[(slots[i]+offset)&1023];
            }
            else
            {
                for(int i=0;i<length;i++)
                {
                    var c=screen.At(side,side%2==0 ? (double)i/length : (double)(i+topInset)/screenHeight);
                    color[i]=(c.R<<16)|(c.G<<8)|c.B;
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
                        row[x] = left ? Premultiply(color[0], fade[x]) : Premultiply(color[x], fade[y]);
                        row[length-1-x] = right ? Premultiply(color[length-1], fade[x]) : Premultiply(color[length-1-x], fade[y]);
                    }
                    for (int x=y; x<length-y; x++) row[x] = Premultiply(color[x], fade[y]);
                }
            }
            else
            {
                for (int y=0; y<length; y++)
                {
                    int* row = data + y * depth;
                    for (int x=0; x<depth; x++)
                        row[x] = Premultiply(color[y], fade[side == 1 ? depth-1-x : x]);
                }
            }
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
        double sampleAt;
        internal bool SampleFailed;
        Palette last;
        double angle, power;
        internal Glow(Screen screen, Settings options)
        {
            bounds = screen.Bounds;
            uint dx, dy;
            if (GetDpiForMonitor(MonitorFromPoint(bounds.Location, 2), 0, out dx, out dy) != 0) dx=96;
            int width=options.Spread+options.Rim;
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
        internal void Draw(Palette p, double phase, double strength, double screenTime=-1,bool saving=false,int response=67)
        {
            if (obscured || strength < .002)
            {
                if (shown) foreach (var s in strips) s.Hide();
                shown=false;
                return;
            }
            if(screenTime>=0)
            {
                if(shown && screenTime<sampleAt) return;
                if(sampler==null) sampler=new ScreenColors(bounds,sampleDepth);
                sampler.Response=.14+.008*response;
                bool failed=SampleFailed;
                SampleFailed=!sampler.Capture();
                bool unchanged=!SampleFailed && !failed && sampler.Change<=2 && shown && power==strength;
                sampleAt=screenTime+(unchanged || SampleFailed ? (saving ? .42 : .2) : (saving ? .095 : .045));
                if(unchanged) return;
                if(SampleFailed) strength=0;
            }
            else if(sampler!=null)
            {
                sampler.Dispose(); sampler=null; shown=false; SampleFailed=false;
            }
            else if (shown && (Math.Abs(phase-angle)<(saving ? .038 : .023) || p.A==p.B)
                && Math.Abs(strength-power)<.006 && p.A==last.A && p.B==last.B) return;
            foreach (var s in strips) s.Paint(p,phase,strength,sampler);
            angle=phase; power=strength; last=p; shown=true;
        }
        public void Dispose() { if(sampler!=null) sampler.Dispose(); foreach (var s in strips) s.Dispose(); strips.Clear(); }
    }
}
