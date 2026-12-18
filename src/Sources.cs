using System;
using System.Windows;
using Forms=System.Windows.Forms;

namespace Rimlight
{
    internal sealed partial class App
    {
        CaptureSource capture;
        bool picking;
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
                (s.CaptureMode==0 ? "64 zones" : capture==null ? "Select again" : "Click to reselect") :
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
            if(kind!=SourceKind.Display)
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
            ClearSource(); capture=next; s.CaptureMode=(int)kind;
            s.On=true; s.Mode=3; testUntil=0; checkAt=0;
            RebuildSoon(); Changed();
        }
    }
}
