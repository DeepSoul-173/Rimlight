using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.Graphics.Capture;

namespace Rimlight
{
    internal enum SourceKind { Display,Window,Video,Area,Auto }

    internal sealed class CaptureSource : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point screen);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,int kind);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out Bounds rect,int size);
        struct Bounds { public int Left,Top,Right,Bottom; }

        internal readonly SourceKind Kind;
        readonly IntPtr window;
        internal IntPtr Handle { get { return window; } }
        internal string Player;
        internal bool Lost { get { return closed || failed || !IsWindow(window); } }
        readonly GraphicsCaptureItem item;
        readonly RectangleF crop;
        readonly Rectangle area;
        WindowFrames stream;
        ScreenColors colors;
        volatile bool closed;
        bool failed;
        double next;
        internal string Status { get; private set; }
        internal bool Changed { get; private set; }

        internal static Rectangle FrameRect(IntPtr window)
        {
            Bounds b;
            if(DwmGetWindowAttribute(window,9,out b,16)!=0 && !GetWindowRect(window,out b))
                throw new InvalidOperationException("The selected window is no longer available.");
            return Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom);
        }

        internal static RectangleF Relative(Rectangle bounds,Rectangle selection)
        {
            if(!bounds.Contains(selection) || selection.Width<32 || selection.Height<24)
                throw new InvalidOperationException("Drag inside a single video window. Use Area for a fixed part of the desktop.");
            return new RectangleF((selection.Left-bounds.Left)/(float)bounds.Width,
                (selection.Top-bounds.Top)/(float)bounds.Height,
                selection.Width/(float)bounds.Width,selection.Height/(float)bounds.Height);
        }

        internal static CaptureSource Pick(SourceKind kind,Rectangle selection)
        {
            if(kind==SourceKind.Area) return new CaptureSource(selection);
            var center=new Point(selection.X+selection.Width/2,selection.Y+selection.Height/2);
            var hwnd=GetAncestor(WindowFromPoint(center),2);
            uint pid;
            GetWindowThreadProcessId(hwnd,out pid);
            if(hwnd==IntPtr.Zero || pid==0 || pid==(uint)System.Diagnostics.Process.GetCurrentProcess().Id || !IsWindowVisible(hwnd))
                throw new InvalidOperationException("Select a visible browser or player window.");
            var bounds=FrameRect(hwnd);
            return new CaptureSource(hwnd,kind,kind==SourceKind.Video ? Relative(bounds,selection) : new RectangleF(0,0,1,1));
        }

        internal CaptureSource(IntPtr target,SourceKind kind,RectangleF part)
        {
            Kind=kind; window=target; crop=part;
            item=WindowFrames.Select(target);
            item.Closed+=Closed;
        }
        internal CaptureSource(Rectangle fixedArea)
        {
            Kind=SourceKind.Area; area=fixedArea;
        }

        void Closed(GraphicsCaptureItem sender,object args) { closed=true; }

        internal ScreenColors Read(Settings options,bool saving,double now)
        {
            Changed=false;
            if(failed) return null;
            if(item!=null)
            {
                if(closed || !IsWindow(window))
                {
                    Stop(); Status="Window closed"; return null;
                }
                if(!IsWindowVisible(window) || IsIconic(window))
                {
                    Stop(); Status="Window hidden"; return null;
                }
            }
            try
            {
                if(colors==null) colors=new ScreenColors(area,-1);
                colors.Response=.14+.008*options.Response;
                colors.Reach=options.Reach; colors.Vibrance=options.Vibrance;
                if(item==null)
                {
                    if(now>=next)
                    {
                        if(!colors.Capture()) throw new InvalidOperationException();
                        Changed=colors.Change>2;
                        next=now+(Changed ? (saving ? .095 : .045) : (saving ? .42 : .18));
                    }
                    Status="Area sync";
                }
                else
                {
                    if(Kind==SourceKind.Auto && !VideoFinder.StillMatches(window,Player))
                    {
                        Stop(); Status="Waiting for video"; closed=true; return null;
                    }
                    if(stream==null)
                    {
                        stream=new WindowFrames(item,crop,saving);
                        if(Kind==SourceKind.Auto) stream.Video=new VideoRegion();
                    }
                    Changed=stream.Read(colors,saving,now);
                    if(stream.Resized) { Stop(); Status="Resizing video"; return null; }
                    if(!stream.Ready) { Status="Waiting for video"; return null; }
                    Status=Kind==SourceKind.Auto ? Player+" sync" : Kind==SourceKind.Video ? "Video sync" : "Window sync";
                }
                return colors;
            }
            catch(Exception)
            {
                Stop(); failed=true; Status="Reselect source"; return null;
            }
        }

        internal void Stop()
        {
            if(stream!=null) { stream.Dispose(); stream=null; }
            if(colors!=null) { colors.Dispose(); colors=null; }
            next=0;
        }
        public void Dispose()
        {
            Stop();
            if(item!=null) item.Closed-=Closed;
        }
    }

    // The overlay is translucent. It never takes a desktop screenshot.
    internal sealed class SourcePicker : Form
    {
        readonly SourceKind kind;
        readonly string prompt;
        Point start;
        bool dragging;
        Rectangle region;
        internal Rectangle Selection { get; private set; }

        internal SourcePicker(SourceKind source)
        {
            kind=source;
            prompt=(kind==SourceKind.Window ? "Click a player or browser window" :
                kind==SourceKind.Video ? "Drag around the video inside one window" :
                "Drag to select a fixed screen area")+"    ·    Esc to cancel";
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            ShowInTaskbar=false;
            TopMost=true;
            Bounds=SystemInformation.VirtualScreen;
            DoubleBuffered=true;
            Opacity=.54;
            BackColor=Color.FromArgb(9,8,22);
            Cursor=kind==SourceKind.Window ? Cursors.Hand : Cursors.Cross;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds=SystemInformation.VirtualScreen;
            Activate();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.KeyCode==Keys.Escape) DialogResult=DialogResult.Cancel;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left) { DialogResult=DialogResult.Cancel; return; }
            start=Cursor.Position; dragging=true; Capture=true;
        }
        internal static Rectangle Between(Point a,Point b)
        {
            return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(!dragging || kind==SourceKind.Window) return;
            region=Between(start,Cursor.Position);
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(!dragging || e.Button!=MouseButtons.Left) return;
            dragging=false; Capture=false;
            var area=Between(start,Cursor.Position);
            if(kind==SourceKind.Window) area=new Rectangle(start,new Size(1,1));
            else if(area.Width<32 || area.Height<24) { region=Rectangle.Empty; Invalidate(); return; }
            Selection=area;
            DialogResult=DialogResult.OK;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            if(!region.IsEmpty && region.Width>0 && region.Height>0)
            {
                var r=RectangleToClient(region);
                using(var pen=new Pen(Color.Cyan,4)) g.DrawRectangle(pen,r);
                g.DrawString(region.Width+" × "+region.Height,SystemFonts.CaptionFont,Brushes.White,r.X+6,r.Y+5);
            }
            foreach(var display in Screen.AllScreens)
            {
                var rect=RectangleToClient(display.Bounds);
                var font=SystemFonts.CaptionFont;
                var size=TextRenderer.MeasureText(prompt,font);
                var box=new Rectangle(rect.Left+(rect.Width-size.Width)/2-18,rect.Top+34,size.Width+36,size.Height+24);
                g.FillRectangle(Brushes.Black,box);
                TextRenderer.DrawText(g,prompt,font,box,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }
        }
    }
}
