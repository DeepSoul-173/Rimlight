using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Screen = System.Windows.Forms.Screen;

namespace Rimlight
{
    internal sealed partial class App : Application
    {
        Window win;
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem toggle;
        Settings s;
        readonly Media media = new Media();
        Loopback audio;
        readonly List<Glow> overlays = new List<Glow>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly DispatcherTimer frame = new DispatcherTimer(), save = new DispatcherTimer(), poll = new DispatcherTimer();
        readonly string[] names = {"Album art","Nebula","Lagoon","Sunset","Orchid","Citrus","Custom"};
        readonly Palette[] palettes = {
            new Palette("#59DAFF","#FF79CC"), new Palette("#6759FF","#F854CE"),
            new Palette("#1CF5C5","#2685FF"), new Palette("#FFB04D","#FA335D"),
            new Palette("#BD77FF","#6D5BFC"), new Palette("#D4FA63","#2ADB89"), default(Palette)
        };
        readonly Button[] modes = new Button[4];
        readonly Border[] rings = new Border[7];
        readonly Border[] disks = new Border[7];
        readonly SolidColorBrush liveDot = new SolidColorBrush();
        Palette selected, painted;
        readonly Runner runner=new Runner();
        Color[] spectrum, paintedStops;
        string spectrumKey;
        int builtMode=-1;
        Color[] MultiStops { get { return s.Multi && !s.Mono ? spectrum : null; } }
        readonly Palette starLight=new Palette("#FFF0C1","#8D7958");
        double previous, phase, pulse, testUntil, loudUntil, nextBuild, checkAt;
        bool rebuild=true, locked, quitting, testing, failed;
        Lyrics lyrics;
        int lyricIndex=-2;
        double lyricAt;
        EventWaitHandle reopen;
        RegisteredWaitHandle reopenHandler;
        Mutex mutex;

        [STAThread]
        static int Main(string[] args)
        {
            bool online=args.Contains("--check-online");
            bool check = online || args.Contains("--check");
            try
            {
                RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                var app = new App { ShutdownMode=ShutdownMode.OnExplicitShutdown, testing=check };
                if (online)
                {
                    int resultOnline=RunOnlineChecks();
                    if(args.Contains("--check-embed")) app.CheckEmbed();
                    return resultOnline;
                }
                if (check) return app.RunChecks();
                bool first;
                app.mutex = new Mutex(true, @"Local\Rimlight.Mutex.1",out first);
                app.reopen = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Rimlight.Open.1");
                if (!first) { app.reopen.Set(); return 0; }
                app.Initialize();
                app.reopenHandler=ThreadPool.RegisterWaitForSingleObject(app.reopen,
                    (o,t) => app.Dispatcher.BeginInvoke(new Action(app.Open)),null,-1,false);
                app.Start();
                int result=app.Run();
                app.mutex.ReleaseMutex();
                return result;
            }
            catch (Exception ex)
            {
                if (check) File.AppendAllText("check.log",ex.ToString());
                else MessageBox.Show(ex.Message,"Rimlight",MessageBoxButton.OK,MessageBoxImage.Error);
                return 1;
            }
        }

        T Get<T>(string name) where T:FrameworkElement { return (T)win.FindName(name); }
        Button Btn(string name) { return Get<Button>(name); }
        TextBlock Text(string name) { return Get<TextBlock>(name); }
        static SolidColorBrush Brush(string hex) { return new SolidColorBrush(Palette.Parse(hex)); }

        void Initialize()
        {
            s=testing ? new Settings() : Settings.Read();
            using (var xaml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                win=(Window)XamlReader.Load(xaml);
            MainWindow=win;
            var work=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((work.Height-12)/win.Height,(work.Width-12)/win.Width));
            if (scale<1)
            {
                ((FrameworkElement)win.Content).LayoutTransform=new ScaleTransform(scale,scale);
                win.Width*=scale;
                win.Height*=scale;
            }
            win.Closing+=(o,e)=>{ if (!quitting) { e.Cancel=true; win.Hide(); } };
            Get<Grid>("TitleBar").MouseLeftButtonDown+=(o,e)=>{ if (e.LeftButton==System.Windows.Input.MouseButtonState.Pressed) win.DragMove(); };
            Get<System.Windows.Shapes.Ellipse>("Led").Fill=liveDot;
            Btn("Full").Click+=(o,e)=>EnterStage(false);
            Btn("Idle").Click+=(o,e)=>ChooseIdle();
            win.PreviewKeyDown+=(o,e)=>{ if(e.Key==System.Windows.Input.Key.F11) { EnterStage(false); e.Handled=true; } };
            Btn("Close").Click+=(o,e)=>win.Hide();
            Btn("Settings").Click+=(o,e)=>Page(Get<Grid>("Preferences").IsVisible ? "Main" : "Preferences");
            Btn("Done").Click+=(o,e)=>Page("Main");
            Btn("Back").Click+=(o,e)=>Page("Main");
            Btn("Lyrics").Click+=(o,e)=>Page("Words");
            Btn("Quit").Click+=(o,e)=>Quit();
            Btn("Monitor").Click+=(o,e)=>ChooseDisplay();
            Btn("Test").Click+=(o,e)=>
            {
                testUntil=clock.Elapsed.TotalSeconds<testUntil ? 0 : clock.Elapsed.TotalSeconds+6;
                Frame();
            };
            Btn("ColorA").Click+=(o,e)=>Pick(true);
            Btn("ColorB").Click+=(o,e)=>Pick(false);
            Btn("Load").Click+=(o,e)=>ReadLyrics();
            BindCommand("Prev",-1); BindCommand("Play",0); BindCommand("Next",1);
            BindCommand("Rewind",-15); BindCommand("Forward",15);
            BindFlag("Power",s.On,v=>s.On=v);
            BindFlag("OnlyMusic",s.OnlyMusic,v=>s.OnlyMusic=v);
            BindFlag("Mono",s.Mono,v=>{s.Mono=v; if(v) s.Multi=false;});
            BindFlag("HideFull",s.HideFull,v=>s.HideFull=v);
            BindSlider("Intensity",s.Intensity,v=>s.Intensity=(int)v);
            BindSlider("Gain",s.Gain,v=>s.Gain=(int)v);
            BindSlider("Spread",s.Spread,v=>{ s.Spread=(int)v; rebuild=true; nextBuild=clock.Elapsed.TotalSeconds+.08; });
            BindSlider("Offset",s.Offset,v=>s.Offset=v);
            SetupPlayer();
            BuildChoices();
            SetupSources();
            BuildEditor();
            media.Changed+=RefreshPlayer;
            RefreshPlayer();
            UpdateDisplay();
            SetStatus("Ready",false);
            save.Interval=TimeSpan.FromMilliseconds(450);
            save.Tick+=(o,e)=>{ save.Stop(); SaveSettings(); };
        }

        void BindCommand(string name, int command)
        {
            Btn(name).Click+=async (o,e)=>
            {
                if (!await media.Control(command))
                    MessageBox.Show(win,"The current media player did not accept this command.","Rimlight");
                await media.Poll();
            };
        }

        void BindFlag(string name, bool initial, Action<bool> set)
        {
            var c=Get<CheckBox>(name);
            c.IsChecked=initial;
            c.Click+=(o,e)=>{ set(c.IsChecked==true); checkAt=0; Changed(); };
        }

        void BindSlider(string name,double initial,Action<double> set)
        {
            var c=Get<Slider>(name);
            c.Value=initial;
            set(c.Value);
            c.ValueChanged+=(o,e)=>{ if (!updating) { set(c.Value); Changed(); } };
        }

        void Page(string name)
        {
            foreach (string page in new[]{"Main","Words","Preferences"})
                Get<FrameworkElement>(page).Visibility=page==name ? Visibility.Visible : Visibility.Collapsed;
        }

        void BuildChoices()
        {
            string[] titles={"Music sync","Drift","Static","Screen sync"};
            string[] icons={"\uE9D9","\uE81E","\uEA3A","\uE7F4"};
            for (int i=0;i<4;i++)
            {
                int index=i;
                var group=new StackPanel { Orientation=Orientation.Horizontal };
                if(i==1 || i==2) group.Children.Add(new TextBlock { Text=icons[i],FontFamily=new FontFamily("Segoe MDL2 Assets"),
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,1,8,0) });
                group.Children.Add(new TextBlock { Text=titles[i],FontSize=13,FontWeight=FontWeights.SemiBold });
                modes[i]=new Button { Content=group,Padding=new Thickness(2),ToolTip=i==3 ? "Match colors around each edge of the screen" : titles[i] };
                modes[i].Click+=(o,e)=>{ s.Mode=index; checkAt=0; testUntil=0; Changed(); };
                Get<Panel>("Modes").Children.Add(modes[i]);
            }
            BuildSwatches("Swatches",rings,disks);
            BuildSwatches("EditorSwatches",editorRings,editorDisks);
        }

        void BuildSwatches(string name,Border[] rings,Border[] disks)
        {
            var grid=Get<Grid>(name);
            for (int i=0;i<7;i++)
            {
                int index=i;
                var disk=disks[i]=new Border { Width=34,Height=34,CornerRadius=new CornerRadius(17) };
                if (i==0 || i==6)
                    disk.Child=new TextBlock { Text=i==0 ? "\uE93C" : "\uE70F", FontSize=16,
                        Foreground=Brush("#171721"), FontFamily=new FontFamily("Segoe MDL2 Assets"),
                        VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center };
                var ring=rings[i]=new Border { Width=44,Height=44,CornerRadius=new CornerRadius(22),
                    BorderThickness=new Thickness(2),Child=disk };
                var button=new Button { Content=ring,Padding=new Thickness(0),ToolTip=i==6 ? "Edit custom colors" : names[i] };
                System.Windows.Automation.AutomationProperties.SetName(button,names[i]);
                button.Click+=(o,e)=>{ s.Palette=index; s.Multi=false; Changed(); if(index==6) OpenEditor(1); };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
                Grid.SetColumn(button,2*i);
                grid.Children.Add(button);
                if (i<6) grid.ColumnDefinitions.Add(new ColumnDefinition());
            }
        }

        void Pick(bool first)
        {
            using (var picker=new Forms.ColorDialog { FullOpen=true, Color=System.Drawing.ColorTranslator.FromHtml(Hex(first ? palettes[s.Palette].A : palettes[s.Palette].B)) })
            {
                if (picker.ShowDialog()!=Forms.DialogResult.OK) return;
                string hex=String.Format("#{0:X2}{1:X2}{2:X2}",picker.Color.R,picker.Color.G,picker.Color.B);
                var old=palettes[s.Palette];
                SetPair(first ? hex : Hex(old.A),first ? Hex(old.B) : hex);
            }
        }

        void RefreshPlayer()
        {
            Text("TrackName").Text=String.IsNullOrWhiteSpace(media.Title) ? "System audio" : media.Title;
            Text("Artist").Text=String.IsNullOrWhiteSpace(media.Artist) ?
                (media.Available ? "Windows media" : "Play music in any app") : media.Artist;
            Get<StackPanel>("Transport").Visibility=media.Available ? Visibility.Visible : Visibility.Collapsed;
            Btn("Play").Content=media.Playing ? "\uE769" : "\uE768";
            Btn("Forward").IsEnabled=Btn("Rewind").IsEnabled=media.Available;
            Text("Note").Visibility=media.Art==null ? Visibility.Visible : Visibility.Collapsed;
            Get<Border>("Cover").Background=media.Art==null ? (Brush)Brush("#20FFFFFF") : new ImageBrush(media.Art) { Stretch=Stretch.UniformToFill };
            UpdateSong();
            Refresh();
        }

        void Refresh()
        {
            palettes[0]=media.Extracted ?? new Palette("#5ADFFF","#FF79D5");
            for(int i=1;i<7;i++)
            {
                string pair=s.Pairs[i];
                palettes[i]=pair==null ? defaults[i] : new Palette(pair.Substring(0,7),pair.Substring(7));
            }
            if(builtMode!=s.Mode) { builtMode=s.Mode; RebuildSoon(); }
            string key=String.Concat(s.Spectrum);
            if(spectrumKey!=key) { spectrumKey=key; spectrum=Array.ConvertAll(s.Spectrum,Palette.Parse); }
            RefreshSources();
            Text("EdgeState").Text=s.On ? "Edge light on" : "Edge light off";
            Btn("Test").IsEnabled=s.On;
            if(!s.On) testUntil=0;
            Btn("Idle").Content=s.IdleMinutes==0 ? "Off  ▾" : "After "+s.IdleMinutes+" min  ▾";
            Text("Delay").Text=s.Offset.ToString("+0.0;-0.0;0.0")+" s";
            for(int i=0;i<modes.Length;i++)
            {
                modes[i].Background=i==s.Mode ? Brush("#413857") : Brushes.Transparent;
                modes[i].Foreground=i==s.Mode ? Brush("#E3D8FF") : Brush("#B8B7C6");
            }
            for(int i=0;i<rings.Length;i++)
            {
                rings[i].BorderBrush=!s.Multi && i==s.Palette ? Brushes.White : Brushes.Transparent;
                disks[i].Background=new LinearGradientBrush(palettes[i].A,palettes[i].B,45);
            }
            selected=palettes[s.Palette];
            if(s.Mono) selected=new Palette(selected.A,selected.A);
            if(painted.A!=selected.A || painted.B!=selected.B || paintedStops!=MultiStops)
            {
                Get<Border>("Artwork").Background=Artwork.Make(selected,MultiStops);
                paintedStops=MultiStops;
                painted=selected;
            }
            Get<CheckBox>("Power").IsChecked=s.On;
            if(toggle!=null) toggle.Checked=s.On;
            RefreshEditor();
            if(stage!=null) UpdateStage();
        }

        void Changed()
        {
            Refresh();
            if(!testing) { save.Stop(); save.Start(); if(audio!=null && !quitting) { nextPanel=0; Frame(); } }
        }

        void SaveSettings()
        {
            try { s.Save(); }
            catch (Exception e) { Text("Status").Text="Could not save settings"; Text("Status").ToolTip=e.Message; }
        }

        void ChooseIdle()
        {
            var menu=new ContextMenu();
            foreach(int minutes in new[]{0,1,3,5,10,15,30})
            {
                int value=minutes;
                var item=new MenuItem { Header=value==0 ? "Off" : "After "+value+" min of music and inactivity",IsChecked=value==s.IdleMinutes };
                item.Click+=(o,e)=>{ s.IdleMinutes=value; Changed(); };
                menu.Items.Add(item);
            }
            menu.PlacementTarget=Btn("Idle");
            menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;
            menu.IsOpen=true;
        }

        void ChooseDisplay()
        {
            var menu=new ContextMenu();
            AddDisplay(menu,"primary","Primary display");
            AddDisplay(menu,"all","All displays");
            int i=0;
            foreach(var screen in Screen.AllScreens)
                AddDisplay(menu,screen.DeviceName,"Display "+(++i)+"   ·   "+screen.Bounds.Width+" × "+screen.Bounds.Height);
            menu.PlacementTarget=Btn("Monitor");
            menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;
            menu.IsOpen=true;
        }

        void AddDisplay(ContextMenu menu,string id,string title)
        {
            var item=new MenuItem { Header=title, IsChecked=s.Display==id };
            item.Click+=(o,e)=>{ s.Display=id; UpdateDisplay(); Changed(); };
            menu.Items.Add(item);
        }

        void UpdateDisplay()
        {
            var screens=Screen.AllScreens;
            int index=Array.FindIndex(screens,x=>x.DeviceName==s.Display);
            Text("DisplayName").Text=s.Display=="all" ? "All displays" : index<0 ? "Primary display" : "Display "+(index+1);
            rebuild=true; failed=false;
        }

        void CreateOverlays()
        {
            DropOverlays();
            var screens=Screen.AllScreens;
            bool fallback=!screens.Any(x=>x.DeviceName==s.Display);
            foreach (var screen in screens)
                if (s.Display=="all" || screen.DeviceName==s.Display || (fallback && screen.Primary))
                    overlays.Add(new Glow(screen,s));
            rebuild=false;
            checkAt=0;
        }

        void DropOverlays() { foreach(var g in overlays) g.Dispose(); overlays.Clear(); }

        void Open()
        {
            if(!win.IsVisible) win.Show();
            win.WindowState=WindowState.Normal;
            win.Activate();
        }

        void Start()
        {
            audio=new Loopback();
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Open Rimlight",null,(o,e)=>Open());
            toggle=new Forms.ToolStripMenuItem("Edge lighting") { Checked=s.On };
            toggle.Click+=(o,e)=>ToggleEdges();
            menu.Items.Add("Screen sync",null,(o,e)=>{ s.Mode=3; s.On=true; checkAt=0; Changed(); });
            menu.Items.Add("Auto detect YouTube / VLC",null,(o,e)=>PickSource(SourceKind.Auto));
            menu.Items.Add("Full-screen music",null,(o,e)=>EnterStage(false));
            menu.Items.Add(toggle);
            menu.Items.Add("Quit",null,(o,e)=>Quit());
            tray=new Forms.NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                Text="Rimlight",ContextMenuStrip=menu,Visible=true };
            tray.MouseClick+=(o,e)=>{ if(e.Button==Forms.MouseButtons.Left) Open(); };
            SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
            SystemEvents.SessionSwitch+=SessionChanged;
            SessionEnding+=(o,e)=>Quit();
            poll.Interval=TimeSpan.FromMilliseconds(750);
            poll.Tick+=async (o,e)=>
            {
                bool panel=win.IsVisible || StageActive;
                if(!Sleeping && (panel || s.IdleMinutes>0 || (s.On && (s.Palette==0 || s.OnlyMusic))))
                    await media.Poll();
                var interval=TimeSpan.FromMilliseconds(Sleeping ? 6000 : panel ? 850 : Saving ? 4000 : 2300);
                if(poll.Interval!=interval) poll.Interval=interval;
            };
            poll.Start();
            frame.Interval=TimeSpan.FromMilliseconds(33);
            frame.Tick+=(o,e)=>Frame();
            frame.Start();
            Open();
            MonitorPower();
            Dispatcher.BeginInvoke(new Action(PollNow));
        }

        async void PollNow() { await media.Poll(); }
        void DisplaysChanged(object o,EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(()=>{
                if(capture!=null && capture.Kind==SourceKind.Area) ClearSource();
                UpdateDisplay(); RefreshSources();
            }));
        }
        void SessionChanged(object o,SessionSwitchEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(()=>
            {
                if(e.Reason==SessionSwitchReason.SessionLock) { locked=true; if(picker!=null) picker.Close(); CancelSearch(); Frame(); if(stage!=null) stage.Close(); }
                if(e.Reason==SessionSwitchReason.SessionUnlock) { locked=false; UpdateDisplay(); RestartSearch(); }
            }));
        }

        void SetStatus(string status,bool active)
        {
            if (Text("Status").Text!=status) Text("Status").Text=status;
            liveDot.Color=active ? Color.FromRgb(117,241,201) : Color.FromRgb(180,176,197);
        }

        bool onBattery;
        bool Saving { get { return s.Eco || onBattery; } }
        double checkPower, nextPanel;
        void Frame()
        {
            double now=clock.Elapsed.TotalSeconds;
            double dt=Math.Min(.2,now-previous);
            previous=now;
            bool demo=now<testUntil;
            if(now>=checkPower)
            {
                onBattery=Forms.SystemInformation.PowerStatus.PowerLineStatus==Forms.PowerLineStatus.Offline;
                checkPower=now+12;
            }
            CheckIdle(now);
            bool show=StageActive && !Sleeping;
            bool sweep=show && s.Sweep && s.On && s.RunGain>0 && s.Intensity>0;
            bool continuous=!show && s.DesktopSweep && s.RunGain>0 && s.Intensity>0;
            bool reactive=sweep || (show && ((ArtScene && s.Smoke>0) || (s.Stars ? s.ShiftStars : s.Scene<2)));
            bool enabled=s.On && !Sleeping && !picking;
            audio.Saver=Saving;
            audio.Enabled=(enabled && (s.Mode==0 || s.OnlyMusic || s.Runner || continuous)) || reactive;
            if(audio.Level>.025) loudUntil=now+1.3;
            bool active=enabled && (!s.OnlyMusic || demo || media.Playing || now<loudUntil);
            double amount=demo ? Math.Exp(-((6-testUntil+now)%.5)*7) :
                s.Mode!=0 && !reactive && !s.Runner && !continuous ? 0 : Math.Min(1,audio.Level*(.35+s.Gain*.024));
            runner.Update(s,now,dt,amount,active,continuous && SystemParameters.ClientAreaAnimation);
            pulse+=(amount-pulse)*(1-Math.Exp(-dt*(amount>pulse ? 60-s.Smoothing*.48 : 21-s.Smoothing*.17)));
            if(show)
            {
                if(sweep && active && SystemParameters.ClientAreaAnimation)
                {
                    lightPhase+=dt*(.043+s.RunSpeed*.002)*(1+pulse*.84)*(s.Reverse ? -1 : 1);
                    lightPhase-=Math.Floor(lightPhase);
                }
                var hue=ArtScene && (media.Art!=null || onlineCover!=null) ? CoverColors :
                    s.Stars && stars!=null ? stars.EdgePalette : selected;
                stageLight.Frame(s,hue,lightPhase,pulse,active);
            }
            if(s.Mode==2 && !demo) phase=0;
            else if(active) phase+=dt*((s.Mode==1 ? .45 : .20)+pulse*.9)*(s.Speed/45.0)*(s.Reverse ? -1 : 1);
            double power=s.Intensity/100.0;
            if(s.Mode==0 || demo) power=Math.Min(1,power*(1+s.Reaction/100.0*(1.5*pulse-.70)));
            if(sweep && s.LightRoute!=1 && s.Mode!=3) power*=.48;
            if(!active) power=0;
            bool specific=s.Mode==3 && s.CaptureMode!=0;
            if(!enabled && overlays.Count>0) { DropOverlays(); rebuild=true; }
            try
            {
                if(capture!=null && (!active || !specific || demo || power<.002))
                {
                    if(AutoSource) ClearSource(); else capture.Stop();
                }
                if(active && rebuild && now>=nextBuild && !failed) CreateOverlays();
                if(now>=checkAt)
                {
                    foreach(var g in overlays) g.CheckForeground(s.HideFull && !demo && !show && s.Mode!=3);
                    checkAt=now+(Saving ? 1.5 : .85);
                }
                bool artEdges=show && ArtScene && s.Mode!=3 && (media.Art!=null || onlineCover!=null);
                bool starEdges=show && s.Stars && stars!=null && s.Mode!=3;
                var edgePalette=artEdges ? CoverColors : starEdges ? stars.EdgePalette : selected;
                ScreenColors input=null;
                if(specific && !demo)
                {
                    if(active && power>=.002)
                    {
                        if(AutoSource) FindVideo(now);
                        if(capture!=null) input=capture.Read(s,Saving,now);
                        if(AutoSource && input!=null) waitingSince=now;
                    }
                    if(input==null) power=0;
                }
                foreach(var g in overlays)
                    g.Draw(edgePalette,phase+s.Angle*Math.PI/180,power,s.Mode==3 && !demo ? now : -1,
                        Saving,runner,starEdges || artEdges ? null : MultiStops,input,input!=null && capture.Changed);
            }
            catch(Exception ex)
            {
                failed=true; DropOverlays(); Text("Status").ToolTip=ex.Message;
            }
            if(browser!=null) FollowClip();
            if(show) RenderStage(now);
            if(!Sleeping && (show || win.IsVisible)) TrackTime(now);
            if(!show && win.IsVisible && now>=nextPanel)
            {
                nextPanel=now+(Saving ? .25 : .13);
                bool missing=audio.Enabled && !audio.Connected && audio.Error!=null;
                string status=failed ? "Display unavailable" : demo ? "Test pulse" : !enabled ? "Lighting off" :
                    missing ? "Waiting for audio device" : !active ? "Waiting for playback" :
                    specific ? (capture==null ? (AutoSource ? "Finding video" : "Pick a source") : capture.Status ?? "Waiting for video") :
                    s.Mode==3 ? (overlays.Any(g=>g.SampleFailed) ? "Screen unavailable" : "Screen sync") :
                    s.Mode==0 ? (now<loudUntil ? "Audio active" : "Listening") : s.Mode==1 ? "Drifting" : "Static";
                SetStatus(status,active && !missing && !failed && power>0);
                string caption=demo ? "Stop test" : "Test glow";
                if((string)Btn("Test").Content!=caption) Btn("Test").Content=caption;
                double light=enabled ? .87+.13*pulse : .55;
                var backdrop=Get<Border>("Artwork");
                if(Math.Abs(backdrop.Opacity-light)>.035) backdrop.Opacity=light;
            }
            int delay=Sleeping ? 1250 : !active ? 360 : runner.Sweeping ? (Saving ? 80 : 33) : s.Runner && (runner.Active || now<loudUntil || demo) ? (Saving ? 80 : 33) : s.Runner && !demo && s.Mode==2 ? 90 : s.Mode==3 && !demo ? (Saving ? 100 : 50) :
                s.Mode==2 && !demo ? 360 : Saving ? 80 : (s.Mode==0 && now>loudUntil && !demo ? 120 : 40);
            if(specific && !demo && (capture==null || power<.002) && !Sleeping)
                delay=AutoSource ? (capture==null ? 350 : 85) : 180;
            if(show && smoke!=null && media.Playing && SystemParameters.ClientAreaAnimation) delay=Math.Min(delay,Saving ? 100 : 40);
            if(!Sleeping && Reading) delay=Math.Min(delay,show && !s.Stars && s.Scene<3 ? (Saving ? 85 : 50) : (media.Playing ? 90 : 300));
            if(sweep && active && SystemParameters.ClientAreaAnimation) delay=Math.Min(delay,Saving ? 66 : 20);
            if(frame.Interval.TotalMilliseconds!=delay) frame.Interval=TimeSpan.FromMilliseconds(delay);
        }

        void ReadLyrics()
        {
            var dlg=new OpenFileDialog { Filter="Timed lyrics (*.lrc)|*.lrc",Title="Open local lyrics" };
            if(dlg.ShowDialog(win)!=true) return;
            try
            {
                if(new FileInfo(dlg.FileName).Length>1000000) throw new IOException("Choose a file under 1 MB.");
                var lines=new Lyrics(File.ReadLines(dlg.FileName));
                if(lines.Lines.Count==0) throw new IOException("No timed lines found. Use [mm:ss.xx] timestamps.");
                local=true; SetLyrics(lines,"Local LRC");
            }
            catch(Exception ex) { MessageBox.Show(win,ex.Message,"Rimlight"); }
        }

        void Quit()
        {
            if(quitting) return;
            quitting=true;
            if(picker!=null) picker.Close();
            if(stage!=null) stage.Close();
            CancelSearch();
            frame.Stop(); poll.Stop(); save.Stop();
            if(powerSubscription!=IntPtr.Zero) UnregisterPowerSettingNotification(powerSubscription);
            SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
            SystemEvents.SessionSwitch-=SessionChanged;
            if(reopenHandler!=null) reopenHandler.Unregister(null);
            ClearSource();
            DropOverlays();
            tray.Visible=false; tray.Dispose();
            audio.Dispose();
            SaveSettings();
            Shutdown();
        }


    }
}
