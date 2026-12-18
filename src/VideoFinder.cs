using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Rimlight
{
    internal static class VideoFinder
    {
        delegate bool Visit(IntPtr window,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,IntPtr data);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder title,int length);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder chars,int count);
        static readonly Regex YouTube=new Regex(@"\s[-–—]\sYouTube(?:\s+[-–—]|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly HashSet<string> Browsers=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "chrome","msedge","firefox","brave","opera","vivaldi","chromium","librewolf","zen","opera_gx","arc"
        };
        internal static string Player(string process,string title)
        {
            if(String.Equals(process,"vlc",StringComparison.OrdinalIgnoreCase)) return "VLC";
            return Browsers.Contains(process) && YouTube.IsMatch(title) ? "YouTube" : null;
        }

        static string Title(IntPtr window)
        {
            var title=new StringBuilder(1024);
            GetWindowText(window,title,title.Capacity);
            return title.ToString();
        }

        internal static bool StillMatches(IntPtr window,string player)
        {
            return player!="YouTube" || YouTube.IsMatch(Title(window));
        }

        internal static IntPtr Find(IntPtr current,bool rotate,string playingTitle,out string name)
        {
            IntPtr best=IntPtr.Zero,front=GetForegroundWindow();
            string selected=null;
            int highest=-100;
            EnumWindows((window,data)=>{
                try
                {
                    int cloaked;
                    if(!IsWindowVisible(window) || IsIconic(window) ||
                        (DwmGetWindowAttribute(window,14,out cloaked,4)==0 && cloaked!=0)) return true;
                    // Restrict title inspection to browser and VLC window classes.
                    var buffer=new StringBuilder(128);
                    GetClassName(window,buffer,buffer.Capacity);
                    string type=buffer.ToString();
                    if(!type.StartsWith("Chrome_WidgetWin") && type!="MozillaWindowClass" &&
                        !type.StartsWith("Qt") && type.IndexOf("VLC",StringComparison.OrdinalIgnoreCase)<0) return true;
                    string title=Title(window);
                    if(!YouTube.IsMatch(title) && title.IndexOf("VLC",StringComparison.OrdinalIgnoreCase)<0) return true;
                    uint pid;
                    GetWindowThreadProcessId(window,out pid);
                    string player;
                    using(var process=Process.GetProcessById((int)pid)) player=Player(process.ProcessName,title);
                    if(player==null) return true;
                    var r=CaptureSource.FrameRect(window);
                    if(r.Width<180 || r.Height<105) return true;
                    int score=window==front ? 12 : 0;
                    if(!String.IsNullOrWhiteSpace(playingTitle) && title.IndexOf(playingTitle,StringComparison.OrdinalIgnoreCase)>=0)
                        score+=6;
                    if(window==current) score+=rotate ? -30 : 4;
                    if(score>highest) { highest=score;best=window;selected=player; }
                }
                catch(Exception) { /* A candidate may close during enumeration. */ }
                return true;
            },IntPtr.Zero);
            name=selected;
            return best;
        }
    }
}
