using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Threading;

namespace Rimlight
{
    internal sealed partial class App
    {
        static readonly Guid ConsoleDisplayState = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");
        [DllImport("user32.dll",SetLastError=true)]
        static extern IntPtr RegisterPowerSettingNotification(IntPtr window,ref Guid setting,int flags);
        [DllImport("user32.dll")]
        static extern bool UnregisterPowerSettingNotification(IntPtr handle);
        IntPtr powerSubscription;
        bool displayOff;
        bool Sleeping { get { return locked || displayOff; } }

        void MonitorPower()
        {
            var source=(HwndSource)PresentationSource.FromVisual(win);
            if(source==null) return;
            source.AddHook(PowerMessage);
            var setting=ConsoleDisplayState;
            powerSubscription=RegisterPowerSettingNotification(source.Handle,ref setting,0);
        }
        IntPtr PowerMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if(msg==0x218 && wParam.ToInt32()==0x8013 && lParam!=IntPtr.Zero &&
                (Guid)Marshal.PtrToStructure(lParam,typeof(Guid))==ConsoleDisplayState && Marshal.ReadInt32(lParam,16)>=4)
            {
                bool off=Marshal.ReadInt32(lParam,20)==0;
                Dispatcher.BeginInvoke(new Action(()=>
                {
                    if(quitting || displayOff==off) return;
                    displayOff=off;
                    if(off)
                    {
                        if(picker!=null) picker.Close();
                        CancelSearch();
                        if(stage!=null) stage.Close();
                    }
                    else { UpdateDisplay(); RestartSearch(); }
                    Frame();
                }));
            }
            return IntPtr.Zero;
        }
    }
}
