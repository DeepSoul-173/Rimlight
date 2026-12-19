using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rimlight
{
    internal sealed partial class App
    {
        readonly string[] tabs={"Edges","Colors","Motion","Guide","Effects"};
        readonly string[] edgeNames={"TopEdge","RightEdge","BottomEdge","LeftEdge"};
        readonly Border[] editorRings=new Border[7], editorDisks=new Border[7];
        Palette[] defaults;
        bool updating;
        Palette lastEditor;
        int lastIndex=-1;
        int tab;
        static string Hex(Color c) { return String.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B); }

        void SelectTab(int target)
        {
            tab=target;
            for(int i=0;i<tabs.Length;i++)
            {
                string page=i==0 ? "Edge" : i==1 ? "Color" : tabs[i];
                Get<FrameworkElement>(page+"Page").Visibility=tab==i ? Visibility.Visible : Visibility.Collapsed;
                Btn("Tab"+tabs[i]).Background=Brush(i==tab ? "#51436E" : "#282834");
            }
        }

        void OpenEditor(int target)
        {
            SelectTab(target);
            Page("Preferences");
        }

        void BuildEditor()
        {
            defaults=(Palette[])palettes.Clone();
            defaults[6]=new Palette("#87FFAE","#4095FF");
            for(int i=0;i<4;i++)
            {
                int index=i;
                Btn("Tab"+tabs[i]).Click+=(o,e)=>SelectTab(index);
                Btn(edgeNames[i]).Click+=(o,e)=>
                {
                    int next=s.Edges^(1<<index);
                    if(next==0) return;
                    s.Edges=next;
                    RebuildSoon(); Changed();
                };
            }
            Btn("OpenEffects").Click+=(o,e)=>OpenEditor(4);
            Btn("TabEffects").Click+=(o,e)=>SelectTab(4);
            Btn("StartSync").Click+=(o,e)=>{ s.Mode=3; s.On=true; testUntil=0; checkAt=0; Changed(); };
            BindSlider("Reach",s.Reach,v=>s.Reach=(int)v);
            BindSlider("Vibrance",s.Vibrance,v=>s.Vibrance=(int)v);
            BindSlider("AutoPower",s.AutoPower,v=>{ s.AutoPower=(int)v; RebuildSoon(); });
            BindSlider("AutoDepth",s.AutoDepth,v=>{ s.AutoDepth=(int)v; RebuildSoon(); });
            BindSlider("RunSpeed",s.RunSpeed,v=>s.RunSpeed=(int)v);
            BindSlider("TrailWidth",s.TrailWidth,v=>s.TrailWidth=(int)v);
            BindSlider("RunGain",s.RunGain,v=>s.RunGain=(int)v);
            BindSlider("TrailCount",s.TrailCount,v=>s.TrailCount=(int)v);
            BindSlider("StarSpeed",s.StarSpeed,v=>s.StarSpeed=(int)v);
            BindSlider("Halo",s.Halo,v=>s.Halo=(int)v);
            BindSlider("Shade",s.Shade,v=>s.Shade=(int)v);
            BindFlag("StarArt",s.StarArt,v=>s.StarArt=v);
            BindFlag("DesktopSweep",s.DesktopSweep,v=>s.DesktopSweep=v);
            BindFlag("EnhanceArt",s.EnhanceArt,v=>s.EnhanceArt=v);
            BindSlider("FocusBlur",s.FocusBlur,v=>s.FocusBlur=(int)v);
            BindFlag("Sweep",s.Sweep,v=>s.Sweep=v);
            BindFlag("OnlineArt",s.OnlineArt,v=>s.OnlineArt=v);
            BindSlider("Smoke",s.Smoke,v=>s.Smoke=(int)v);
            BindSlider("CoverLight",s.CoverLight,v=>s.CoverLight=(int)v);
            BindFlag("Runner",s.Runner,v=>s.Runner=v);
            BindFlag("Multi",s.Multi,v=>{ s.Multi=v; if(v) s.Mono=false; });
            BindFlag("ShiftStars",s.ShiftStars,v=>s.ShiftStars=v);
            for(int i=0;i<6;i++)
            {
                int slot=i;
                Btn("Stop"+i).Click+=(o,e)=>
                {
                    using(var picker=new System.Windows.Forms.ColorDialog { FullOpen=true,
                        Color=System.Drawing.ColorTranslator.FromHtml(s.Spectrum[slot]) })
                    {
                        if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK) return;
                        s.Spectrum[slot]=String.Format("#{0:X2}{1:X2}{2:X2}",picker.Color.R,picker.Color.G,picker.Color.B);
                        Changed();
                    }
                };
                if(i<3) Btn("Route"+i).Click+=(o,e)=>{ s.Sweep=true; s.LightRoute=slot; Changed(); };
                if(i<4) Btn("Theme"+i).Click+=(o,e)=>{ s.StarTheme=slot; Changed(); };
            }
            BindSlider("Rim",s.Rim,v=>{ s.Rim=(int)v; RebuildSoon(); });
            BindSlider("Depth",s.Spread,v=>{ s.Spread=(int)v; RebuildSoon(); });
            BindSlider("Softness",s.Softness,v=>{ s.Softness=(int)v; RebuildSoon(); });
            BindSlider("PowerLevel",s.Intensity,v=>s.Intensity=(int)v);
            BindSlider("Speed",s.Speed,v=>s.Speed=(int)v);
            BindSlider("Reaction",s.Reaction,v=>s.Reaction=(int)v);
            BindSlider("Smoothing",s.Smoothing,v=>s.Smoothing=(int)v);
            BindSlider("Angle",s.Angle,v=>s.Angle=(int)v);
            BindSlider("Repeats",s.Repeats,v=>{ s.Repeats=(int)v; RebuildSoon(); });
            BindSlider("Response",s.Response,v=>s.Response=(int)v);
            BindFlag("Eco",s.Eco,v=>s.Eco=v);
            BindFlag("Reverse",s.Reverse,v=>s.Reverse=v);
            Btn("Customize").Click+=(o,e)=>OpenEditor(0);
            Btn("Swap").Click+=(o,e)=>SetPair(Hex(palettes[s.Palette].B),Hex(palettes[s.Palette].A));
            Btn("RestorePair").Click+=(o,e)=>{ s.Pairs[s.Palette]=null; Changed(); };
            Btn("ApplyHex").Click+=(o,e)=>
            {
                string a=Get<TextBox>("HexA").Text.Trim(), b=Get<TextBox>("HexB").Text.Trim();
                string rule="^#?[0-9a-fA-F]{6}$";
                if(!Regex.IsMatch(a,rule) || !Regex.IsMatch(b,rule))
                {
                    Text("ColorHint").Text="Enter six hex digits per color, such as #81D4FF.";
                    return;
                }
                SetPair("#"+a.TrimStart('#'),"#"+b.TrimStart('#'));
            };
            Btn("Reset").Click+=(o,e)=>
            {
                if(MessageBox.Show(win,"Restore all lighting, palette, display and lyric settings?","Reset defaults",
                    MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes) ResetAll();
            };
            SelectTab(0);
        }

        void ResetAll()
        {
            bool lyricsEnabled=s.AutoLyrics, videoEnabled=s.AutoVideo;
            ClearSource();
            s=new Settings { OnlineArt=s.OnlineArt, AutoLyrics=lyricsEnabled, AutoVideo=videoEnabled }; lastIndex=-1;
            phase=0; testUntil=0; pulse=0;
            UpdateDisplay();
            Changed();
        }

        void RebuildSoon()
        {
            rebuild=true; failed=false;
            nextBuild=clock.Elapsed.TotalSeconds+.08;
        }

        void SetPair(string a,string b)
        {
            s.Multi=false;
            if(s.Palette==0) s.Palette=6;
            s.Pairs[s.Palette]=(a+b).ToUpperInvariant();
            Changed();
        }

        void Range(string name,double value,string unit)
        {
            Get<Slider>(name).Value=value;
            if(unit!=null) Text(name+"Value").Text=value+unit;
        }

        void RefreshEditor()
        {
            updating=true;
            try
            {
                Btn("StartSync").Content=s.Mode==3 && s.On ? "✓  Screen sync on" : "Use screen sync";
                Range("Reach",s.Reach,"%");
                Range("Vibrance",s.Vibrance,"%");
                Range("AutoPower",s.AutoPower,"%");
                Range("AutoDepth",s.AutoDepth,"%");
                Range("RunSpeed",s.RunSpeed,"%");
                Range("TrailWidth",s.TrailWidth,"%");
                Range("RunGain",s.RunGain,"%");
                Range("TrailCount",s.TrailCount,"");
                Range("StarSpeed",s.StarSpeed,"%");
                Get<CheckBox>("StarArt").IsChecked=s.StarArt;
                Get<CheckBox>("DesktopSweep").IsChecked=s.DesktopSweep;
                Get<CheckBox>("EnhanceArt").IsChecked=s.EnhanceArt;
                Range("FocusBlur",s.FocusBlur,"%");
                Get<CheckBox>("Sweep").IsChecked=s.Sweep;
                Get<CheckBox>("OnlineArt").IsChecked=s.OnlineArt;
                Range("Smoke",s.Smoke,"%");
                Range("CoverLight",s.CoverLight,"%");
                Range("Halo",s.Halo,"%");
                Range("Shade",s.Shade,"%");
                Get<CheckBox>("Runner").IsChecked=s.Runner;
                Get<CheckBox>("Multi").IsChecked=s.Multi;
                Get<CheckBox>("ShiftStars").IsChecked=s.ShiftStars;
                for(int i=0;i<6;i++)
                {
                    Btn("Stop"+i).Background=new SolidColorBrush(spectrum[i]);
                    if(i<3) Btn("Route"+i).Background=Brush(s.Sweep && i==s.LightRoute ? "#51436E" : "#282834");
                    if(i<4) Btn("Theme"+i).Background=Brush(i==s.StarTheme ? "#51436E" : "#282834");
                }
                Range("Intensity",s.Intensity,"%"); Range("PowerLevel",s.Intensity,"%");
                Range("Spread",s.Spread," px"); Range("Depth",s.Spread," px");
                Range("Gain",s.Gain,"%"); Range("Rim",s.Rim," px");
                Range("Softness",s.Softness,"%"); Range("Speed",s.Speed,"%");
                Range("Reaction",s.Reaction,"%"); Range("Smoothing",s.Smoothing,"%");
                Range("Angle",s.Angle,"°"); Range("Repeats",s.Repeats,"×");
                Range("Response",s.Response,"%");
                Get<CheckBox>("Eco").IsChecked=s.Eco;
                Range("Offset",s.Offset,null);
                Get<CheckBox>("Reverse").IsChecked=s.Reverse;
                Get<CheckBox>("Mono").IsChecked=s.Mono;
                Get<CheckBox>("OnlyMusic").IsChecked=s.OnlyMusic;
                Get<CheckBox>("HideFull").IsChecked=s.HideFull;
                for(int i=0;i<4;i++)
                {
                    var b=Btn(edgeNames[i]);
                    bool on=(s.Edges&(1<<i))!=0;
                    b.Background=Brush(on ? "#51436E" : "#282834");
                    b.Foreground=Brush(on ? "#F9F5FF" : "#ABAABA");
                    b.Content=(on ? "✓  " : "")+edgeNames[i].Replace("Edge","");
                }
                for(int i=0;i<7;i++)
                {
                    editorRings[i].BorderBrush=rings[i].BorderBrush;
                    editorDisks[i].Background=disks[i].Background;
                }
                var pair=palettes[s.Palette];
                Text("EditingName").Text=names[s.Palette];
                Get<Border>("Gradient").Background=new LinearGradientBrush(selected.A,selected.B,0);
                Btn("ColorA").Background=new SolidColorBrush(pair.A);
                Btn("ColorB").Background=new SolidColorBrush(pair.B);
                if(lastIndex!=s.Palette || lastEditor.A!=pair.A || lastEditor.B!=pair.B)
                {
                    lastEditor=pair; lastIndex=s.Palette;
                    Get<TextBox>("HexA").Text=Hex(pair.A);
                    Get<TextBox>("HexB").Text=Hex(pair.B);
                }
                Btn("RestorePair").IsEnabled=s.Pairs[s.Palette]!=null;
                Text("ColorHint").Text=s.Palette==0 ? "Editing album colors saves a copy in Custom." :
                    "Click a color chip to pick a shade, or enter hex values and apply.";
            }
            finally { updating=false; }
        }
    }
}
