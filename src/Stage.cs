using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Screen=System.Windows.Forms.Screen;

namespace Rimlight
{
    internal sealed partial class App
    {
        struct Input { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input info);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,int flags);
        Window stage;
        Visuals visuals;
        RunningLight stageLight;
        double lightPhase=.28;
        static readonly string[] routes={"Rim","Ribbon","Both"};
        void CycleLight()
        {
            if(!s.On || !s.Sweep) { if(!s.Sweep) s.LightRoute=0; s.On=true; s.Sweep=true; }
            else if(s.LightRoute==2) s.Sweep=false;
            else s.LightRoute++;
            if(s.Sweep && s.RunGain==0) s.RunGain=80;
            Changed(); RevealDock();
        }
        GifLoop gif;
        Constellation stars;
        MediaElement film;
        bool idleOpened, mediaDialog;
        double mistTime, lastMistFrame;
        double dockUntil, checkIdle, drawAt, quietSince;
        long shownMinute=-1;
        int stageIndex=-4, stageWord=-2;
        bool genuine;
        List<Lyrics.Cue> cues;
        readonly List<Run> runs=new List<Run>();
        static readonly Brush Later=Brush("#91FFFFFF");
        static readonly Brush Sung=Brush("#D1FFFFFF");
        static readonly Brush FocusWord=Brush("#FFF3B3");
        static readonly Brush ActiveChoice=Brush("#6E5C94");
        static readonly Brush NormalChoice=Brush("#990F0D1B");

        T OnStage<T>(string name) where T:FrameworkElement { return (T)stage.FindName(name); }
        Button Control(string name) { return OnStage<Button>(name); }
        TextBlock Label(string name) { return OnStage<TextBlock>(name); }
        bool StageActive { get { return stage!=null && stage.IsVisible && stage.WindowState!=WindowState.Minimized; } }
        bool Reading { get { return StageActive || (win.IsVisible && Get<Grid>("Words").IsVisible); } }

        internal static bool Due(int minutes,uint idleMs,bool playing,bool full)
        {
            return minutes>0 && playing && !full && idleMs>=minutes*60000L;
        }

        Screen StageScreen()
        {
            return Screen.AllScreens.FirstOrDefault(d=>d.DeviceName==s.Display) ?? Screen.PrimaryScreen;
        }

        void CheckIdle(double now)
        {
            if(Sleeping || quitting || testing || (stage==null && s.On && s.Mode==3 && s.CaptureMode!=0) || s.IdleMinutes==0 || mediaDialog || now<checkIdle) return;
            checkIdle=now+2;
            if(stage!=null)
            {
                if(media.Playing) quietSince=now;
                else if(idleOpened && now-quietSince>45) stage.Close();
                return;
            }
            if(!media.Playing) return;
            var input=new Input {Size=8};
            if(!GetLastInputInfo(ref input)) return;
            uint elapsed=unchecked((uint)Environment.TickCount-input.Tick);
            if(elapsed>=s.IdleMinutes*60000L && Due(s.IdleMinutes,elapsed,media.Playing,Glow.IsFull(StageScreen().Bounds)))
                EnterStage(true);
        }

        void EnterStage(bool automatic)
        {
            if(Sleeping || quitting) return;
            if(stage!=null) { stage.Activate(); return; }
            if(!testing) RenderOptions.ProcessRenderMode=RenderMode.Default;
            idleOpened=automatic;
            quietSince=clock.Elapsed.TotalSeconds;
            using(var xaml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Stage.xaml"))
                stage=(Window)XamlReader.Load(xaml);
            visuals=new Visuals(stage);
            stageLight=new RunningLight();
            OnStage<Grid>("LightLayer").Children.Add(stageLight);
            shownMinute=-1;
            stageIndex=-4;
            checkAt=0; drawAt=0;
            stage.Deactivated+=(o,e)=>FollowClip();
            stage.Closed+=(o,e)=>
            {
                CloseClip();
                if(gif!=null) { gif.Dispose(); gif=null; }
                if(film!=null) { film.Close(); film=null; }
                if(!testing) RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
                ReleaseCover(); ClearScale(); smoke=null; softMask=null; stage=null; stageLight=null; visuals=null; stars=null; runs.Clear(); cues=null;
                checkAt=0; checkIdle=clock.Elapsed.TotalSeconds+3;
                RestartSearch();
            };
            stage.MouseMove+=(o,e)=>RevealDock();
            stage.PreviewKeyDown+=async (o,e)=>
            {
                if(e.Key==Key.Escape || e.Key==Key.F11) { stage.Close(); e.Handled=true; return; }
                RevealDock();
                if(e.Key==Key.V) { SetScene(4); e.Handled=true; }
                if(e.Key==Key.R && !e.IsRepeat) { CycleLight(); e.Handled=true; }
                if(e.Key==Key.P) { ShowCompact(); e.Handled=true; }
                if(e.Key==Key.A) { ToggleArt(); e.Handled=true; }
                if(e.Key==Key.C) { ToggleStars(); e.Handled=true; }
                if(e.Key==Key.E) { ToggleEdges(); e.Handled=true; }
                if(e.Key==Key.Space) { e.Handled=true; await media.Control(0); }
            };
            Control("Leave").Click+=(o,e)=>stage.Close();
            Control("RunMode").Click+=(o,e)=>CycleLight();
            Control("Edges").Click+=(o,e)=>ToggleEdges();
            Control("Previous").Click+=async (o,e)=>await media.Control(-1);
            Control("Toggle").Click+=async (o,e)=>await media.Control(0);
            Control("Skip").Click+=async (o,e)=>await media.Control(1);
            Control("PlayTrack").Click+=async (o,e)=>await media.Control(0);
            Control("BackTrack").Click+=async (o,e)=>await media.Control(-1);
            Control("NextTrack").Click+=async (o,e)=>await media.Control(1);
            Control("Layout").Click+=(o,e)=>{ if(s.Stars) ToggleStars(); else if(VideoScene) SetScene(0); else CycleLayout(); };
            Control("ArtMode").Click+=(o,e)=>ToggleArt();
            Control("ExpandCover").Click+=(o,e)=>ToggleStars();
            Control("ReturnCover").Click+=(o,e)=>ShowCompact();
            Control("Compact").Click+=(o,e)=>ShowCompact();
            Control("PocketPlay").Click+=async (o,e)=>await media.Control(0);
            Control("PocketNext").Click+=async (o,e)=>await media.Control(1);
            Control("PocketBack").Click+=async (o,e)=>await media.Control(-1);
            Control("Stars").Click+=(o,e)=>ToggleStars();
            Control("Aura").Click+=(o,e)=>SetScene(0);
            Control("Beat").Click+=(o,e)=>SetScene(1);
            Control("OnlineClip").Click+=(o,e)=>SetScene(4);
            Control("OpenVideo").Click+=(o,e)=>Btn("Watch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control("Night").Click+=(o,e)=>SetScene(3);
            Control("Choose").Click+=(o,e)=>ChooseLoop();
            Control("Style").Click+=(o,e)=>
            {
                if(s.Stars) { ToggleStars(); return; }
                s.LyricStyle=(s.LyricStyle+1)%3; stageIndex=-4; Changed();
                RestartSearch();
            };
            RevealDock();
            if(!s.Stars) SetScene(s.Scene);
            else UpdateStage();
            if(testing) return;
            var bounds=StageScreen().Bounds;
            var handle=new WindowInteropHelper(stage).EnsureHandle();
            SetWindowPos(handle,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x14);
            stage.Show();
            SetWindowPos(handle,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x40);
            stage.Activate();
            UpdateArt(); RestartSearch();
        }

        void RevealDock()
        {
            dockUntil=clock.Elapsed.TotalSeconds+5;
            OnStage<StackPanel>("Dock").Visibility=Visibility.Visible;
            stage.Cursor=null;
        }

        void CycleLayout()
        {
            if(s.Compact) s.Compact=false;
            else if(s.Classic) { s.Compact=true; s.Classic=false; }
            else s.Classic=true;
            Changed(); drawAt=0; RestartSearch();
        }

        void ToggleArt()
        {
            if(s.Stars) { s.StarArt=!s.StarArt; Changed(); }
            else { SetScene(5); Changed(); }
            RevealDock();
        }

        void ToggleStars()
        {
            CloseClip();
            s.Stars=!s.Stars;
            if(s.Stars)
            {
                if(film!=null) { film.Close(); OnStage<Grid>("FilmLayer").Children.Clear(); film=null; }
                if(gif!=null) { gif.Dispose(); gif=null; }
                OnStage<Image>("Animated").Source=null;
            }
            else SetScene(s.Scene);
            Changed(); RestartSearch(); RevealDock();
        }

        void ToggleEdges()
        {
            s.On=!s.On; testUntil=0; Changed();
        }

        void ChooseLoop()
        {
            var dlg=new OpenFileDialog { Filter="Animated GIF or video|*.gif;*.mp4;*.wmv;*.m4v",Title="Choose a looping background" };
            mediaDialog=true;
            try
            {
                if(dlg.ShowDialog(stage)==true && stage!=null)
                {
                    s.Backdrop=dlg.FileName;
                    SetScene(2);
                }
            }
            finally { mediaDialog=false; if(stage!=null) RevealDock(); }
        }

        void LoopError()
        {
            s.Backdrop="";
            SetScene(0);
            if(!idleOpened && !testing) MessageBox.Show(stage,"Could not open this loop. Try an animated GIF or an H.264 MP4.","Rimlight");
        }

        void SetScene(int scene)
        {
            bool leaving=s.Stars || VideoScene || scene==4;
            CloseClip();
            s.Stars=false;
            s.Scene=scene;
            if(gif!=null) { gif.Dispose(); gif=null; }
            if(film!=null)
            {
                var old=film; film=null; old.Close();
                OnStage<Grid>("FilmLayer").Children.Clear();
            }
            var animated=OnStage<Image>("Animated");
            animated.Source=null;
            OnStage<Grid>("Sky").Visibility=scene<2 ? Visibility.Visible : Visibility.Collapsed;
            OnStage<Border>("Shade").Visibility=scene==2 ? Visibility.Visible : Visibility.Collapsed;
            if(scene==2)
            {
                try
                {
                    var uri=new Uri(s.Backdrop,UriKind.Absolute);
                    if(!uri.IsFile || uri.IsUnc || !File.Exists(s.Backdrop)) throw new IOException();
                    string ext=Path.GetExtension(s.Backdrop).ToLowerInvariant();
                    if(ext==".gif")
                    {
                        gif=new GifLoop(s.Backdrop); gif.Advance(clock.Elapsed.TotalSeconds);
                        animated.Source=gif.Image;
                    }
                    else if(ext==".mp4" || ext==".wmv" || ext==".m4v")
                    {
                        var movie=new MediaElement { IsMuted=true, Volume=0, LoadedBehavior=MediaState.Manual,
                            UnloadedBehavior=MediaState.Close, Stretch=Stretch.UniformToFill };
                        film=movie;
                        movie.MediaEnded+=(o,e)=>{ if(stage!=null && film==movie) { movie.Position=TimeSpan.Zero; movie.Play(); } };
                        movie.MediaFailed+=(o,e)=>{ if(stage!=null && film==movie) LoopError(); };
                        OnStage<Grid>("FilmLayer").Children.Add(movie);
                        movie.Source=uri; movie.Play();
                    }
                    else throw new IOException();
                }
                catch(Exception) { LoopError(); return; }
            }
            string[] names={"Aura","Beat","Choose","Night","OnlineClip"};
            for(int i=0;i<names.Length;i++) Control(names[i]).Background=i==scene ? ActiveChoice : NormalChoice;
            if(scene<2) visuals.Render(scene,0,0);
            drawAt=0;
            UpdateStage();
            if(leaving && stage.IsVisible) RestartSearch();
            if(!testing && stage.IsVisible) { save.Stop(); save.Start(); }
        }

        void UpdateStage()
        {
            if(stage==null) return;
            var player=OnStage<Grid>("Player");
            player.Width=VideoScene ? 530 : 396;
            player.Margin=new Thickness(VideoScene ? 56 : 126,0,0,0);
            OnStage<StackPanel>("VideoPanel").Visibility=VideoScene ? Visibility.Visible : Visibility.Collapsed;
            OnStage<Border>("Album").Visibility=VideoScene ? Visibility.Collapsed : Visibility.Visible;
            visuals.Night=!ClassicLayout;
            visuals.ColorsFor(selected,MultiStops);
            OnStage<Border>("Shade").Opacity=s.Shade*.01;
            OnStage<Border>("Shade").Background=Brush("#020711");
            OnStage<Grid>("Classic").Visibility=ClassicLayout ? Visibility.Visible : Visibility.Collapsed;
            OnStage<Grid>("Cards").Visibility=ClassicLayout ? Visibility.Collapsed : Visibility.Visible;
            Control("Layout").Content=VideoScene ? "Back to player" : s.Classic ? "Layout • Album" : "Layout • Night";
            var first=Palette.Mix(Palette.Parse("#19152E"),selected.A,.39);
            var last=Palette.Mix(Palette.Parse("#38173F"),selected.B,.50);
            OnStage<Border>("LyricCard").Background=new LinearGradientBrush(first,last,65) {Opacity=.90};
            Label("Song").Text=Text("TrackName").Text;
            Label("Performer").Text=Text("Artist").Text;
            Control("Toggle").Content=Btn("Play").Content;
            Control("Toggle").IsEnabled=Control("Previous").IsEnabled=Control("Skip").IsEnabled=media.Available;
            Control("RunMode").Content="Run • "+(s.On && s.Sweep ? routes[s.LightRoute] : "Off");
            Control("RunMode").Background=s.Sweep && s.On ? ActiveChoice : NormalChoice;
            Control("Edges").Content=s.On ? "Edge light on" : "Edge light off";
            Control("Edges").Background=s.On ? ActiveChoice : NormalChoice;
            Control("Style").Content=new[]{"Word sync","Line sync","Clock"}[s.LyricStyle];
            OnStage<Grid>("Fallback").Visibility=media.Art==null ? Visibility.Visible : Visibility.Collapsed;
            OnStage<Border>("Album").Background=media.Art==null ?
                Get<Border>("Artwork").Background : Get<Border>("Cover").Background;
            OnStage<Border>("MiniArt").Background=OnStage<Border>("Album").Background;
            Label("CardSong").Text=Label("Song").Text;
            Control("PlayTrack").Content=Control("Toggle").Content;
            Control("BackTrack").IsEnabled=Control("NextTrack").IsEnabled=Control("PlayTrack").IsEnabled=media.Available;
            if(s.Stars && stars==null) stars=new Constellation(OnStage<Canvas>("StarField"),Label("StarStatus"));
            OnStage<Grid>("Starlight").Visibility=s.Stars ? Visibility.Visible : Visibility.Collapsed;
            Control("Stars").Background=s.Stars ? ActiveChoice : NormalChoice;
            Control("Style").Visibility=s.Stars ? Visibility.Collapsed : Visibility.Visible;
            if(s.Stars)
            {
                TintStars(media.Seconds());
                foreach(var item in new[]{"Classic","Cards","Sky"}) OnStage<Grid>(item).Visibility=Visibility.Collapsed;
                OnStage<Border>("Shade").Visibility=Visibility.Collapsed;
                foreach(var item in new[]{"Aura","Beat","Choose","Night","OnlineClip"}) Control(item).Background=NormalChoice;
                Control("Layout").Content="Back to player";
            }
            Control("Compact").Visibility=PocketScene || s.Stars ? Visibility.Collapsed : Visibility.Visible;
            UpdatePocket();
            UpdateArt();
            stageIndex=-4; lyricAt=0;
        }

        void RenderStage(double now)
        {
            if(!StageActive || Sleeping || mediaDialog) return;
            var dock=OnStage<StackPanel>("Dock");
            if(now>=dockUntil && dock.IsVisible && !dock.IsMouseOver && stage.IsActive)
            {
                dock.Visibility=Visibility.Hidden;
                stage.Cursor=Cursors.None;
            }
            DateTime date=DateTime.Now;
            if(shownMinute!=date.Ticks/TimeSpan.TicksPerMinute)
            {
                shownMinute=date.Ticks/TimeSpan.TicksPerMinute;
                Label("Clock").Text=Label("LargeTime").Text=date.ToString("t");
                Label("Today").Text=date.ToString("dddd, d MMMM");
                Label("Date").Text=date.ToString("ddd, d MMM");
                Label("PocketTime").Text=Label("StarClock").Text=Label("NightTime").Text=date.ToString("HH:mm");
                Label("PocketDate").Text=Label("StarDate").Text=date.ToString("ddd d MMM");
            }
            if(now<drawAt) return;
            if(smoke!=null)
            {
                bool moving=media.Playing && SystemParameters.ClientAreaAnimation;
                if(moving) mistTime+=Math.Min(.12,now-lastMistFrame)*(.88+pulse*.42);
                lastMistFrame=now;
                if(drawAt==0 || moving)
                    smoke.Draw(mistTime,CoverColors,pulse,s.Stars ? stars.Focus.X/1440 : .5);
                drawAt=now+(moving ? (Saving ? .075 : .028) : .25);
            }
            if(s.Stars || ArtScene) return;
            if(s.Scene<2 && !media.Playing && pulse<.015) { drawAt=now+.25; visuals.Render(s.Scene,now,0); return; }
            drawAt=now+(s.Scene==2 ? .03 : s.Scene==3 ? .5 : Saving ? .083 : .048);
            if(gif!=null)
            {
                try { gif.Advance(now); }
                catch(Exception) { LoopError(); }
            }
            else if(s.Scene<2) visuals.Render(s.Scene,now,pulse);
        }

        void TintStars(double time)
        {
            stars.Tint(s,spectrum,s.StarTheme==0 ? starLight : s.StarTheme==2 ? CoverColors : selected,time,pulse);
        }

        void StageTime(double time)
        {
            Label("PocketElapsed").Text=Label("CardTime").Text=Label("Time").Text=ClockText(time);
            OnStage<Border>("CardFill").Width=media.Duration>0 ? 482*Math.Min(1,time/media.Duration) : 0;
            Label("PocketEnd").Text=Label("End").Text=media.Duration>0 ? ClockText(media.Duration) : "–:––";
            OnStage<Border>("Fill").Width=media.Duration>0 ? 1164*Math.Min(1,time/media.Duration) : 0;
            if(PocketScene)
            {
                OnStage<Border>("PocketFill").Width=media.Duration>0 ? 264*Math.Min(1,time/media.Duration) : 0;
                return;
            }
            if(s.Stars)
            {
                stars.Update(lyrics,lyricIndex,time+s.Offset,Label("Song").Text,AnimateArt);
                TintStars(time);
                FocusArt();
            }
            else StageLyrics(time+s.Offset);
        }

        void StageLyrics(double time)
        {
            bool plain=Get<ScrollViewer>("Reader").Visibility==Visibility.Visible;
            bool timed=lyrics!=null && lyricIndex>=-1 && !plain;
            bool hide=s.LyricStyle==2 || (!plain && !timed);
            OnStage<StackPanel>("NoWords").Visibility=hide ? Visibility.Visible : Visibility.Collapsed;
            OnStage<ScrollViewer>("Scroll").Visibility=!hide && plain ? Visibility.Visible : Visibility.Collapsed;
            OnStage<StackPanel>("Verses").Visibility=!hide && !plain ? Visibility.Visible : Visibility.Collapsed;
            Label("Clock").Visibility=hide ? Visibility.Hidden : Visibility.Visible;
            Label("CardLine").Visibility=plain && !hide ? Visibility.Collapsed : Visibility.Visible;
            OnStage<ScrollViewer>("CardScroll").Visibility=plain && !hide ? Visibility.Visible : Visibility.Collapsed;
            if(hide)
            {
                Label("CardTitle").Text=s.LyricStyle==2 ? "NOW PLAYING" : Text("LyricsState").Text;
                Label("CardLine").Text=Label("Song").Text;
                Label("Incoming").Text=Label("Performer").Text;
                Label("CardSong").Text=media.Playing ? "Now playing" : "Rimlight";
                return;
            }
            Label("CardSong").Text=Label("Song").Text;
            if(plain)
            {
                if(Label("Untimed").Text!=Text("Plain").Text)
                {
                    Label("CardPlain").Text=Label("Untimed").Text=Text("Plain").Text;
                    Label("CardTitle").Text=Text("LyricsState").Text;
                    Label("Incoming").Text=Label("Performer").Text;
                    OnStage<ScrollViewer>("CardScroll").ScrollToTop();
                    OnStage<ScrollViewer>("Scroll").ScrollToTop();
                }
                return;
            }
            if(stageIndex!=lyricIndex)
            {
                stageIndex=lyricIndex; stageWord=-2; runs.Clear();
                Label("Past").Text=lyrics.At(stageIndex-1);
                Label("Future").Text=lyrics.At(stageIndex+1);
                Label("Incoming").Text=String.IsNullOrWhiteSpace(Label("Future").Text) ? Label("Performer").Text : Label("Future").Text;
                var line=Label(ClassicLayout ? "Current" : "CardLine");
                line.Inlines.Clear();
                cues=lyrics.WordsAt(stageIndex,out genuine);
                string value=lyrics.At(stageIndex);
                line.FontSize=value.Length>95 ? 32 : value.Length>58 ? 40 : 51;
                if(!ClassicLayout) line.FontSize=value.Length>80 ? 25 : value.Length>48 ? 30 : 35;
                if(s.LyricStyle==1 || cues.Count==0 || cues.Count>150)
                {
                    line.Text=String.IsNullOrWhiteSpace(value) ? "♪" : value;
                    Label("Timing").Text="LINE SYNC";
                }
                else
                {
                    Label("Timing").Text=genuine ? "WORD SYNC" : "ESTIMATED WORDS";
                    foreach(var cue in cues)
                    {
                        var run=new Run(cue.Text) {Foreground=Later};
                        line.Inlines.Add(run); runs.Add(run);
                    }
                }
                Label("CardTitle").Text=Label("Timing").Text;
                if(!testing && !Saving && SystemParameters.ClientAreaAnimation)
                    line.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(170)));
            }
            if(runs.Count==0) return;
            int current=cues.FindLastIndex(c=>c.Start<=time);
            if(current==stageWord) return;
            stageWord=current;
            for(int i=0;i<runs.Count;i++)
                runs[i].Foreground=i==current ? FocusWord : i<current ? Sung : Later;
        }
    }
}
