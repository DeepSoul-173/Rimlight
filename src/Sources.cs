using System;
using System.Windows;
using Forms=System.Windows.Forms;

namespace Rimlight
{
    internal sealed partial class App
    {
        CaptureSource capture;
        bool picking;
        double nextScan,waitingSince;
        IntPtr lastForeground;
        bool AutoSource { get { return s.CaptureMode==(int)SourceKind.Auto; } }

        void FindVideo(double now)
        {
            if(capture!=null && capture.Lost) ClearSource();
            if(now<nextScan) return;
            nextScan=now+(Saving ? 1.4 : .7);
            IntPtr foreground=VideoFinder.GetForegroundWindow();
            if(capture!=null && now-waitingSince<.7 && lastForeground==foreground) return;
            lastForeground=foreground;
            string player;
            bool rotate=capture!=null && now-waitingSince>4;
            if(capture!=null && now-waitingSince<3.5 && capture.Status=="Waiting for video") return;
            var current=capture==null ? IntPtr.Zero : capture.Handle;
            var window=VideoFinder.Find(current,rotate,media.Playing ? media.Title : null,out player);
            if(window==current) return;
            ClearSource();
            if(window==IntPtr.Zero) return;
            try
            {
                capture=new CaptureSource(window,SourceKind.Auto,new System.Drawing.RectangleF(0,0,1,1)) {Player=player};
                waitingSince=now;
            }
            catch(Exception) { nextScan=now+3; }
        }
        SourcePicker picker;
        void SetupSources()
        {
            foreach(SourceKind kind in Enum.GetValues(typeof(SourceKind)))
            {
                var chosen=kind;
                Btn("Source"+kind).Click+=(o,e)=>PickSource(chosen);
            }
        }

        void RefreshSources()
        {
            bool screen=s.Mode==3;
            Text("PaletteLabel").Text=screen ? "Capture source" : "Color palette";
            Text("PaletteName").Text=screen ?
                (AutoSource ? "YouTube or VLC" : s.CaptureMode==0 ? "64 zones" : capture==null ? "Select again" : "Click to reselect") :
                s.Multi ? "Six colors" : names[s.Palette];
            Get<FrameworkElement>("Sources").Visibility=screen ? Visibility.Visible : Visibility.Collapsed;
            Get<FrameworkElement>("Swatches").Visibility=screen ? Visibility.Collapsed : Visibility.Visible;
            foreach(SourceKind kind in Enum.GetValues(typeof(SourceKind)))
                Btn("Source"+kind).Background=Brush((int)kind==s.CaptureMode ? "#51436E" : "#282834");
        }

        void ClearSource()
        {
            if(capture!=null) { capture.Dispose(); capture=null; }
        }

        void PickSource(SourceKind kind)
        {
            if(picking) return;
            CaptureSource next=null;
            if(kind!=SourceKind.Display && kind!=SourceKind.Auto)
            {
                picking=true; mediaDialog=true; testUntil=0;
                try
                {
                    win.Hide();
                    Frame();
                    using(picker=new SourcePicker(kind))
                    {
                        if(picker.ShowDialog()!=Forms.DialogResult.OK || quitting || Sleeping) return;
                        picker.Hide();
                        next=CaptureSource.Pick(kind,picker.Selection);
                    }
                }
                catch(Exception ex)
                {
                    if(!quitting && !Sleeping) MessageBox.Show(ex is InvalidOperationException ? ex.Message :
                        "Windows could not capture that window. Try Area for visible, unprotected video.","Rimlight");
                    return;
                }
                finally
                {
                    picker=null; picking=false; mediaDialog=false;
                    if(!quitting && (next==null || kind!=SourceKind.Area)) Open();
                }
            }
            ClearSource(); nextScan=0; capture=next; s.CaptureMode=(int)kind;
            s.On=true; s.Mode=3; testUntil=0; checkAt=0;
            RebuildSoon(); Changed();
        }
    }
}
