using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Rimlight
{
    public sealed class Settings
    {
        public bool On = true, HideFull = true, OnlyMusic, Mono;
        public int Intensity = 68, Spread = 54, Gain = 50, Mode, Palette;
        public string Display = "primary";
        public double Offset;
        public int Edges=15, Rim=1, Softness=55, Speed=45, Reaction=68, Smoothing=35, Angle=0, Repeats=1;
        public bool Reverse, Eco, Classic, Stars;
        public int CaptureMode;
        public int Response=67, Reach=35, Vibrance=65, AutoPower=88, AutoDepth=75;
        public bool Compact, StarArt=true, Sweep=true, OnlineArt;
        public bool DesktopSweep, EnhanceArt=true;
        public int LightRoute=2, FocusBlur=40;
        public int Smoke=68, CoverLight=55;
        public bool Runner, Multi, ShiftStars=true;
        public int RunSpeed=55, TrailWidth=18, RunGain=80, TrailCount=7, StarSpeed=45, Halo=72, StarTheme=1;
        public string[] Spectrum=DefaultSpectrum();
        public int Shade=50;
        static string[] DefaultSpectrum() { return new[]{"#36F3DD","#469AFF","#AC74FF","#FF5BA6","#FFB13C","#BBFF60"}; }
        public int IdleMinutes=3, Scene, LyricStyle;
        public string Backdrop="";
        public bool AutoLyrics=true, AutoVideo=true;
        public string[] Pairs = new string[7];
        static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rimlight","settings.json");

        internal static Settings Read()
        {
            try
            {
                if (!File.Exists(FileName)) return new Settings();
                var v = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FileName));
                if (v==null) return new Settings();
                if (v.Edges<1 || v.Edges>15) v.Edges=15;
                if (v.Pairs==null || v.Pairs.Length!=7) v.Pairs=new string[7];
                for(int i=0;i<7;i++)
                    if(!Regex.IsMatch(v.Pairs[i]??"","^#[0-9a-fA-F]{6}#[0-9a-fA-F]{6}$")) v.Pairs[i]=null;
                if(v.IdleMinutes<0 || v.IdleMinutes>30) v.IdleMinutes=3;
                if(v.CaptureMode<0 || v.CaptureMode>4) v.CaptureMode=0;
                if(v.LightRoute<0 || v.LightRoute>2) v.LightRoute=2;
                v.FocusBlur=Math.Min(100,Math.Max(0,v.FocusBlur));
                v.Smoke=Math.Min(100,Math.Max(0,v.Smoke));
                v.CoverLight=Math.Min(100,Math.Max(0,v.CoverLight));
                if(v.Scene<0 || v.Scene>5) v.Scene=0;
                if(v.Spectrum==null || v.Spectrum.Length!=6 || Array.Exists(v.Spectrum,c=>!Regex.IsMatch(c??"","^#[0-9a-fA-F]{6}$")))
                    v.Spectrum=DefaultSpectrum();
                if(v.StarTheme<0 || v.StarTheme>3) v.StarTheme=1;
                if(v.LyricStyle<0 || v.LyricStyle>2) v.LyricStyle=0;
                if (v.Mode>=0 && v.Mode<=3 && v.Palette>=0 && v.Palette<=6) return v;
            }
            catch (Exception) {}
            return new Settings();
        }

        internal void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllText(FileName+".tmp",new JavaScriptSerializer().Serialize(this));
            if (File.Exists(FileName)) File.Replace(FileName+".tmp",FileName,null);
            else File.Move(FileName+".tmp",FileName);
        }
    }

    internal sealed partial class Lyrics
    {
        internal readonly List<KeyValuePair<double,string>> Lines = new List<KeyValuePair<double,string>>();
        internal Lyrics(IEnumerable<string> input)
        {
            var time = new Regex(@"\[(\d{1,3}):(\d\d)(?:[.:](\d{1,3}))?\]");
            foreach (var line in input)
            {
                string text = time.Replace(line,"").Trim();
                foreach (Match stamp in time.Matches(line))
                {
                    double seconds = 60*int.Parse(stamp.Groups[1].Value) + int.Parse(stamp.Groups[2].Value)
                        + int.Parse(stamp.Groups[3].Value.PadRight(3,'0'))/1000.0;
                    Lines.Add(new KeyValuePair<double,string>(seconds,text));
                }
            }
            Lines.Sort((a,b) => a.Key.CompareTo(b.Key));
        }
        internal int Find(double seconds)
        {
            int left=0,right=Lines.Count;
            while(left<right)
            {
                int mid=left+(right-left)/2;
                if(Lines[mid].Key<=seconds) left=mid+1;
                else right=mid;
            }
            return left-1;
        }
        internal string At(int i) { return i<0 || i>=Lines.Count ? "" : Lines[i].Value; }
    }
}
