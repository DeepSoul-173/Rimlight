using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Forms;

namespace Rimlight
{
    internal sealed partial class App
    {
        static void Require(bool ok, string name)
        {
            if (!ok) throw new Exception("Failed: "+name);
            File.AppendAllText("check.log","PASS  "+name+Environment.NewLine);
        }

        void Snapshot(string name)
        {
            var root=(FrameworkElement)win.Content;
            root.Measure(new Size(win.Width,win.Height));
            root.Arrange(new Rect(0,0,win.Width,win.Height));
            root.UpdateLayout();
            var image=new RenderTargetBitmap((int)win.Width,(int)win.Height,96,96,PixelFormats.Pbgra32);
            image.Render(root);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var f=File.Create(name+".png")) png.Save(f);
        }

        void StageShot(string name)
        {
            var root=(FrameworkElement)stage.Content;
            root.Measure(new Size(1440,810));
            root.Arrange(new Rect(0,0,1440,810));
            root.UpdateLayout();
            var image=new RenderTargetBitmap(1440,810,96,96,PixelFormats.Pbgra32);
            image.Render(root);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using(var f=File.Create(name+".png")) png.Save(f);
        }

        void CheckMovie(string path)
        {
            s.Backdrop=Path.GetFullPath(path);
            stage.ShowActivated=false;
            stage.ShowInTaskbar=false;
            stage.Left=SystemParameters.VirtualScreenLeft-2000;
            stage.Top=SystemParameters.VirtualScreenTop-1100;
            stage.Show();
            SetScene(2);
            bool opened=false; int loops=0;
            var loop=new DispatcherFrame();
            var timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(9) };
            timeout.Tick+=(o,e)=>loop.Continue=false;
            if(film!=null)
            {
                film.MediaOpened+=(o,e)=>opened=film.IsMuted && film.Volume==0 && film.HasVideo;
                film.MediaEnded+=(o,e)=>{ if(++loops==2) loop.Continue=false; };
                film.MediaFailed+=(o,e)=>loop.Continue=false;
            }
            timeout.Start();
            Dispatcher.PushFrame(loop);
            timeout.Stop();
            Require(opened && loops==2 && s.Scene==2,"Local muted video opens and loops");
        }

        void CheckEmbed()
        {
            Initialize();
            EnterStage(false);
            stage.ShowActivated=false;
            stage.ShowInTaskbar=false;
            stage.Left=SystemParameters.VirtualScreenLeft-2000;
            stage.Top=SystemParameters.VirtualScreenTop-1100;
            stage.Show();
            SetScene(4);
            var loop=new DispatcherFrame();
            var deadline=DateTime.UtcNow.AddSeconds(26);
            var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
            timer.Tick+=(o,e)=>{
                if(clipReady || browser==null || DateTime.UtcNow>deadline) loop.Continue=false;
            };
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
            OpenClip("4NRXx6U8ABQ");
            timer.Start();
            Dispatcher.PushFrame(loop);
            timer.Stop();
            try
            {
                Require(clipReady && browser!=null && browser.CoreWebView2.IsMuted,
                    "Muted YouTube player ready without autoplay"+(clipReady ? "" : " / "+Label("VideoState").Text));
                SetScene(0);
                Require(browser==null && clipId==null,"Release embedded player on scene change");
            }
            finally { stage.Close(); }
        }

        void CheckStage()
        {
            using(var sample=new System.Drawing.Bitmap(128,80,System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            using(var g=System.Drawing.Graphics.FromImage(sample))
            using(var match=new ScreenColors(Screen.PrimaryScreen.Bounds,24))
            {
                g.FillRectangle(System.Drawing.Brushes.Red,0,0,64,80);
                g.FillRectangle(System.Drawing.Brushes.Blue,64,0,64,80);
                match.Update(sample);
                Require(match.At(3,.5).R>240 && match.At(1,.5).B>240 && match.At(0,.2).R>240 && match.At(2,.8).B>240,"Spatial screen mapping on all four edges");
                match.Update(sample);
                Require(match.Change==0,"No redraw for a static picture");
                match.Response=1;
                g.Clear(System.Drawing.Color.Black);
                g.FillRectangle(System.Drawing.Brushes.OrangeRed,0,20,64,8);
                g.FillRectangle(System.Drawing.Brushes.DarkBlue,64,20,64,8);
                match.Reach=15; match.Update(sample);
                Require(match.At(0,.25).R==0,"Narrow sampling excludes distant colors");
                match.Reach=40; match.Update(sample);
                Require(match.At(0,.25).R>245 && match.At(0,.75).B>140 && match.At(2,.25).R==0,
                    "Wide sampling reaches past letterboxing and preserves edge position");
                Require(ScreenColors.Energy(match.At(0,.25))>ScreenColors.Energy(match.At(0,.75)) &&
                    ScreenColors.Energy(match.At(2,.25))==0,"Bright, dim and black zones have distinct energy");
                var area=new System.Drawing.Rectangle(0,0,640,360);
                using(var strip=new Strip(area,0,80,1,new Settings { AutoPower=100,AutoDepth=100 }))
                {
                    strip.Paint(selected,0,0,match,null,null);
                    int hot=strip.Pixel(160,0), cool=strip.Pixel(480,0);
                    Require((hot>>16&255)>230 && (cool&255)>0 && (hot>>24&255)>(cool>>24&255),
                        "Rendered edge preserves local hue and modulates intensity");
                    Require((strip.Pixel(160,28)>>24&255)>(strip.Pixel(480,28)>>24&255) && strip.Pixel(160,79)==0,
                        "Adaptive falloff reaches deeper on highlights and fades to clear");
                    strip.Paint(selected,0,0,null,null,spectrum);
                    int still=strip.Pixel(80,0);
                    var spark=new Runner();
                    spark.Update(new Settings{Runner=true},.09,.09,.9,true);
                    strip.Paint(selected,0,0,null,spark,spectrum);
                    Require(still!=strip.Pixel(80,0),"Running highlight changes the rendered six-color edge");
                }
                g.Clear(System.Drawing.Color.Gray);
                g.FillRectangle(System.Drawing.Brushes.Teal,16,0,8,18);
                match.Vibrance=0; match.Update(sample); var plain=match.At(0,20.0/128);
                match.Vibrance=85; match.Update(sample); var vivid=match.At(0,20.0/128);
                Require(vivid.G-vivid.R>plain.G-plain.R && match.At(0,.8).R==match.At(0,.8).G,
                    "Boost local chroma and preserve neutrals");
            }
            Require(Due(3,180001,true,false) && !Due(3,179900,true,false) && !Due(3,180001,false,false) &&
                !Due(3,185000,true,true) && !Due(0,300000,true,false),"Idle timer and playback gates");
            EnterStage(false);
            lyrics.AddWordTimings("lines:\n  - text: 'We follow the lights'\n    start_ms: 8000\n    words:\n      - text: 'We '\n        start_ms: 8000\n      - text: 'follow '\n        start_ms: 8460\n      - text: 'the '\n        start_ms: 9010\n      - text: 'lights'\n        start_ms: 9300");
            StageLyrics(8.8);
            Require(genuine && stageWord==1 && runs.Count==4,"Lyricsfile word timestamps");
            Label("Clock").Text="10:24 PM";
            Label("Time").Text=Label("CardTime").Text="0:08"; Label("End").Text="3:00";
            OnStage<System.Windows.Controls.Border>("CardFill").Width=23;
            Label("NightTime").Text="22:24"; Label("Date").Text="Wed, 16 Dec";
            OnStage<System.Windows.Controls.Border>("Fill").Width=52;
            visuals.Render(0,3,.48);
            StageShot("fullscreen");
            Require(OnStage<System.Windows.Controls.StackPanel>("Dock").ActualWidth<=1440,"All player buttons fit in the regular layout");
            ToggleEdges();
            SetScene(1);
            for(int i=0;i<64;i++) visuals.Render(1,i/20.0,.45+.4*Math.Sin(i*.45));
            StageShot("pulse");
            Require(!s.On && s.Scene==1,"Music visuals with edge light off");
            s.Classic=true;
            SetScene(0);UpdateStage();StageLyrics(8.8);
            visuals.Render(0,1,.33);
            StageShot("album");
            ToggleStars();
            var sampleLyrics=new Lyrics(new[]{"[00:01.00]Follow the stars all the way home","[00:08.00]Good night"});
            stars.Update(sampleLyrics,0,7.99,"Midnight",false);
            Require(s.Stars && OnStage<System.Windows.Controls.Grid>("Starlight").Visibility==Visibility.Visible,"Constellation mode with recent words");
            var star=stars.EdgePalette.A;
            TintStars(7.99);
            Require(stars.EdgePalette.A!=star,"Adaptive star colors change with playback");
            StageShot("constellation");
            CheckArt(sampleLyrics);
            s.ShiftStars=false; s.TrailCount=3;
            TintStars(7.99); star=stars.EdgePalette.A; TintStars(126);
            stars.Update(sampleLyrics,0,7.99,"Midnight",false);
            Require(stars.TrailCount==3 && star==stars.EdgePalette.A,"Fixed star colors and adjustable word count");
            int position=stars.Position;
            stars.Update(sampleLyrics,1,8.01,"Midnight",false);
            Require(stars.Position==(position+1)%16,"Star motion across line breaks");
            stars.Update(sampleLyrics,0,7.99,"Midnight",false);
            Require(stars.Position==position,"Constellation resync after seeking");
            ToggleStars();
            SetScene(4); ShowVideo(null);
            Require(VideoScene && browser==null && Label("VideoState").Text.Contains("No video"),"No unrelated video on a missing match");
            StageShot("autovideo");
            SetScene(3);
            var args=Environment.GetCommandLineArgs();
            int testMovie=Array.IndexOf(args,"--test-video");
            if(testMovie>0 && testMovie+1<args.Length) CheckMovie(args[testMovie+1]);
            stage.Close();
            // A tiny two-frame, black-and-white GIF with 100 ms per frame.
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".gif");
            try
            {
                File.WriteAllBytes(path,new byte[]{
                    71,73,70,56,57,97,1,0,1,0,128,0,0,0,0,0,255,255,255,
                    33,249,4,0,10,0,0,0,44,0,0,0,0,1,0,1,0,0,2,2,68,1,0,
                    33,249,4,0,10,0,0,0,44,0,0,0,0,1,0,1,0,0,2,2,76,1,0,59});
                using(var loop=new GifLoop(path))
                {
                    var px=new byte[4];
                    loop.Advance(0);loop.Image.CopyPixels(px,4,0);byte first=px[0];
                    loop.Advance(.2);loop.Image.CopyPixels(px,4,0);
                    Require(px[0]!=first,"GIF advances to second frame");
                    loop.Advance(.4);loop.Image.CopyPixels(px,4,0);
                    Require(px[0]==first,"GIF loops");
                }
            }
            finally { if(File.Exists(path)) File.Delete(path); }
            ResetAll();
        }

        void CheckArt(Lyrics sample)
        {
            var id="9b905cac-df8d-4942-bc4e-4fe0f2ed635f";
            var row="{\"recordings\":[{\"title\":\"Midnight\",\"length\":180000,\"artist-credit\":[{\"name\":\"Sample\"}],\"releases\":[{\"status\":\"Official\",\"release-group\":{\"id\":\""+id+"\",\"primary-type\":\"Album\"}}]}]}";
            Require(System.Linq.Enumerable.FirstOrDefault(Covers.Candidates(new Song("Midnight","Sample",180),row))==Guid.Parse(id),"Match the recording to a release group");
            Require(!System.Linq.Enumerable.Any(Covers.Candidates(new Song("Midnight","Other",180),row)) &&
                !System.Linq.Enumerable.Any(Covers.Candidates(new Song("Midnight","Sample",230),row)),"Reject other artists and versions");
            Require(!Covers.Archive(new Uri("https://archive.org.example.com/")) && !Covers.Archive(new Uri("http://archive.org/")) &&
                Covers.Archive(new Uri("https://ia801.archive.org/")),"Restrict artwork redirects");
            var art=new DrawingVisual();
            using(var dc=art.RenderOpen())
            {
                var sky=new LinearGradientBrush(Palette.Parse("#251A72"),Palette.Parse("#FF9274"),90);
                sky.GradientStops.Insert(1,new GradientStop(Palette.Parse("#AE52AF"),.39));
                dc.DrawRectangle(sky,null,new Rect(0,0,320,320));
                dc.DrawEllipse(Brush("#FFE3B9"),null,new Point(99,139),53,53);
                dc.DrawGeometry(Brush("#8044A1"),null,Geometry.Parse("M0,160 L42,145 103,178 192,146 253,174 320,110 320,320 0,320Z"));
                dc.DrawGeometry(Brush("#392273"),null,Geometry.Parse("M0,131 L77,196 132,187 174,208 265,160 320,181 320,320 0,320Z"));
                dc.DrawGeometry(Brush("#111139"),null,Geometry.Parse("M0,190 L97,230 181,213 237,224 320,201 320,320 0,320Z"));
            }
            var source=new RenderTargetBitmap(320,320,96,96,PixelFormats.Pbgra32);
            source.Render(art);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(source));
            using(var memory=new MemoryStream()) { png.Save(memory); media.Art=Media.Decode(memory.ToArray()); }
            media.Extracted=Palette.FromArt(media.Art);
            Require(NeedsCover(null) && !NeedsCover(media.Art),"Prefer existing square artwork");
            var detailed=CoverScale.Enlarge(media.Art,1280,CancellationToken.None);
            Require(media.Art.PixelWidth==320 && detailed.PixelWidth==1280 && detailed.PixelHeight==1280 && detailed.IsFrozen,"Fourfold cover scaling with frozen output");
            Require(CoverScale.Enlarge(detailed,1024,CancellationToken.None)==detailed,"Retain native resolution for large covers");
            var full=new PngBitmapEncoder(); full.Frames.Add(BitmapFrame.Create(detailed));
            using(var buffer=new MemoryStream())
            {
                full.Save(buffer);
                Require(Media.Decode(buffer.ToArray()).PixelWidth==1280,"High-resolution source survives decoding");
            }
            var stop=new CancellationTokenSource();
            stop.Cancel();
            try { CoverScale.Enlarge(media.Art,960,stop.Token); throw new Exception("Stale cover job ran"); }
            catch(OperationCanceledException) { Require(true,"Cancel stale artwork on track change"); }
            stop.Dispose();
            s.StarTheme=2;
            UpdateStage();
            largeArt=detailed; UpdateArt();
            Require(OnStage<System.Windows.Controls.Image>("BackdropArt").Source==detailed,"Enhanced artwork reaches the player");
            stars.Update(sample,0,7.99,"Midnight",false); TintStars(7.99); FocusArt();
            Require(softMask!=null && smoke!=null && CoverColors.A==media.Extracted.Value.A,"Adaptive album backdrop with lyric focus");
            smoke.Draw(5,CoverColors,.58,.4);
            var frame=new int[384*216];
            smoke.Image.CopyPixels(frame,384*4,0);
            smoke.Draw(7,CoverColors,.68,.65);
            var next=new int[frame.Length];
            smoke.Image.CopyPixels(next,384*4,0);
            Require(!System.Linq.Enumerable.SequenceEqual(frame,next),"Smoke moves with playback");
            s.On=true; s.Sweep=true; s.LightRoute=2; UpdateStage();
            stageLight.Frame(s,CoverColors,.313,.61,true);
            StageShot("cover-stars");
            CheckLights();
            s.On=false;
            stageLight.Frame(s,CoverColors,.4,.5,true);
            Require(stageLight.Visibility==Visibility.Collapsed,"Master edge switch hides both running paths");
            s.FocusBlur=0; UpdateArt();
            Require(softMask.GradientStops[0].Color.A==255,"Zero lyric blur keeps sharp foreground");
            s.FocusBlur=40; UpdateArt();
            stars.Update(sample,1,8.1,"Midnight",true);
            FocusArt();
            Require(stars.Focus.X>0 && Math.Abs(softMask.Center.X-stars.Focus.X/1440)<.001,
                "Animated star and soft-focus target follow the next lyric");
            stars.Update(sample,0,7.99,"Midnight",false);
            Require(OnStage<System.Windows.Controls.StackPanel>("Dock").ActualWidth<=1440,"Full-screen controls fit");
            ToggleArt();
            Require(s.Stars && !ArtScene && smoke==null && OnStage<System.Windows.Controls.Image>("BackdropArt").Source==null,"Dark Constellation releases the artwork and smoke");
            ToggleArt();
            Control("ReturnCover").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(PocketScene && ArtScene && softMask==null,"Return to compact cover");
            media.Duration=180; StageTime(54);
            smoke.Draw(6,CoverColors,.3,.5);
            StageShot("compact");
            Require(OnStage<System.Windows.Controls.Border>("PocketArt").Background is ImageBrush &&
                OnStage<System.Windows.Controls.Border>("Thumb").Background is ImageBrush,"Compact and return button display the cover");
            Control("ExpandCover").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(s.Stars && softMask!=null,"Expand compact artwork back to stars");
            var sweep=new Runner();
            sweep.Update(s,1,.1,0,true,true);
            Require(sweep.Active && sweep.Sweeping && sweep.Light(.86,false)>0,"Continuous sweep between beats");
            sweep.Update(s,2,.1,.8,false,true);
            Require(!sweep.Active && !sweep.Sweeping,"Edge off overrides artwork sweep");
            s.Compact=false; s.Classic=true; s.StarTheme=1;
            media.Duration=0; media.Art=null; media.Extracted=null;
            UpdateStage();
            Require(softMask==null && OnStage<System.Windows.Controls.Image>("SoftArt").Source==null,"No previous art on a missing cover");
        }

        void CheckLights()
        {
            var light=new RunningLight();
            var config=new Settings { Intensity=90, LightRoute=0, Sweep=true };
            var size=new Size(640,360);
            Func<double,int[]> render=position=>{
                light.Frame(config,selected,position,.4,true);
                light.Measure(size); light.Arrange(new Rect(size)); light.UpdateLayout();
                var frame=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);
                frame.Render(light);
                var pixels=new int[640*360];
                frame.CopyPixels(pixels,640*4,0);
                return pixels;
            };
            // Perimeter is 2000 units. Check the same moving highlight on all four sides.
            var top=render(.18); var right=render(.42); var bottom=render(.68); var left=render(.92);
            Require(((uint)top[320]>>24)>170 && ((uint)bottom[320]>>24)<5,"Running light leaves the top edge");
            Require(((uint)right[639+180*640]>>24)>170 && ((uint)bottom[320+359*640]>>24)>170 && ((uint)left[180*640]>>24)>170,
                "Running light travels clockwise across the other three edges");
            config.Edges=14;
            Require(render(.18)[320]==0,"Running light respects disabled edges");
            config.LightRoute=1;
            var ribbon=render(.65);
            Require(ribbon[320]==0 && Array.Exists(ribbon,p=>p!=0),"Ribbon crosses the screen without a rim");
            config.LightRoute=2; config.Reverse=true; config.Edges=15;
            Require(((uint)render(.14)[320]>>24)>170,"Reverse the running light");
            s.LightRoute=2; s.On=true; s.Sweep=true;
            CycleLight(); Require(!s.Sweep && s.On,"Run off preserves standard edge light");
            CycleLight(); Require(s.Sweep && s.LightRoute==0,"Restore Rim from the dock");
            CycleLight(); CycleLight(); Require(s.LightRoute==2,"Cycle through Ribbon and Both");
        }

        static unsafe void CheckMeter()
        {
            var meter=new Meter();
            var samples=new float[4800];
            for(int i=0;i<samples.Length;i++) samples[i]=(float)(Math.Sin(2*Math.PI*85*i/48000)*.5);
            fixed(float* ptr=samples)
            {
                double value=meter.Analyze(new IntPtr(ptr),4800,1,32,true,48000);
                Require(value>.7 && meter.Update(0,0,1)<.01,"Bass attack and silent decay");
            }
        }

        static int RunOnlineChecks()
        {
            File.WriteAllText("check.log","");
            var song=new Song("Blinding Lights","The Weeknd",200);
            var words=Task.Run(()=>Online.LyricsFor(song,CancellationToken.None));
            var clip=Task.Run(()=>Online.VideoFor(song,CancellationToken.None));
            var cover=Task.Run(()=>Covers.Find(song,CancellationToken.None));
            try { Task.WaitAll(words,clip,cover); }
            finally
            {
                if(cover.IsFaulted) File.AppendAllText("check.log","Artwork: "+cover.Exception.GetBaseException().Message+"\r\n");
                else Require(cover.Result!=null && cover.Result.IsFrozen,"Live song lookup and Cover Art Archive match");
                if(words.IsFaulted) File.AppendAllText("check.log","Lyrics: "+words.Exception.GetBaseException().Message+"\r\n");
                else Require(words.Result.Timed!=null && words.Result.Timed.Lines.Count>5,"Live LRCLIB timed track");
                if(clip.IsFaulted) File.AppendAllText("check.log","Video: "+clip.Exception.GetBaseException().Message+"\r\n");
                else Require(clip.Result=="4NRXx6U8ABQ","Live Wikidata music video ID");
            }
            return 0;
        }

        static ScreenColors WaitForColors(CaptureSource source,Settings options,Func<ScreenColors,bool> condition)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<3500)
            {
                System.Windows.Forms.Application.DoEvents();
                var colors=source.Read(options,false,timer.Elapsed.TotalSeconds);
                if(colors!=null && condition(colors)) return colors;
                Thread.Sleep(45);
            }
            throw new Exception("Capture timeout / "+source.Status);
        }

        static void CheckDetection()
        {
            Require(VideoFinder.Player("chrome","Demo - YouTube - Google Chrome")=="YouTube" &&
                VideoFinder.Player("msedge","Demo - YouTube — Microsoft Edge")=="YouTube" &&
                VideoFinder.Player("firefox","Demo - YouTube — Mozilla Firefox")=="YouTube" &&
                VideoFinder.Player("vlc","Movie - VLC media player")=="VLC","Recognize supported browser players and VLC");
            Require(VideoFinder.Player("notepad","Demo - YouTube - Google Chrome")==null &&
                VideoFinder.Player("chrome","YouTube - Google Chrome")==null &&
                VideoFinder.Player("msedge","Other page - Microsoft Edge")==null,"Reject other windows and YouTube home");
            var tracker=new VideoRegion();
            byte[] pixels=new byte[128*80*4];
            for(int i=0;i<128*80;i++) pixels[4*i+1]=255;
            tracker.Observe(pixels,0);
            for(int i=0;i<28;i++) pixels[i*4+1]=0;
            tracker.Observe(pixels,.2);
            Require(!tracker.Active(.2),"Ignore small control and cursor changes");
            for(int frame=0;frame<4;frame++)
            {
                for(int y=15;y<65;y++)
                for(int x=10;x<90;x++)
                {
                    int p=(y*128+x)*4;
                    pixels[p+1]=0;
                    pixels[p+(x<50 ? 2 : 0)]=(byte)(frame%2==0 ? 175 : 255);
                }
                // Simultaneous moving recommendation tile must not widen the crop.
                for(int y=20;y<32;y++)
                for(int x=105;x<119;x++) pixels[(y*128+x)*4]=(byte)(frame%2*200);
                tracker.Observe(pixels,.5+.2*frame);
                if(frame==0) Require(!tracker.Active(.5),"Reject a single page transition");
            }
            Require(tracker.Active(1.2) && tracker.Bounds==new System.Drawing.Rectangle(10,15,80,50),
                "Find the main video and exclude a moving sidebar tile");
            using(var colors=new ScreenColors(System.Drawing.Rectangle.Empty,-1))
            {
                colors.UpdatePixels(tracker.Crop(pixels));
                Require(colors.At(3,.5).R>225 && colors.At(1,.5).B>225 && colors.At(2,.7).G<15,
                    "Adaptive glow uses only video pixels on all sides");
            }
            Require(!tracker.Active(7),"Release stale lighting after motion stops");
            for(int i=0;i<8;i++)
            {
                for(int p=0;p<pixels.Length;p+=4) pixels[p+1]=(byte)(i%2*255);
                tracker.Observe(pixels,8+i*.22);
            }
            Require(tracker.Bounds==new System.Drawing.Rectangle(0,0,128,80),"Reacquire full-screen playback");
        }

        static void CheckWindowSource()
        {
            var options=new Settings { Mode=3,Response=100 };
            var region=SourcePicker.Between(new System.Drawing.Point(-100,300),new System.Drawing.Point(-500,100));
            var relative=CaptureSource.Relative(new System.Drawing.Rectangle(-700,0,800,400),region);
            Require(WindowFrames.Project(relative,1600,800)==new System.Drawing.Rectangle(400,200,800,400),
                "Reverse drag and proportional crop across negative monitor coordinates");
            bool rejected=false;
            try { CaptureSource.Relative(region,new System.Drawing.Rectangle(-120,120,100,100)); }
            catch(InvalidOperationException) { rejected=true; }
            Require(rejected,"Reject a crop extending beyond one window");
            using(var player=new Form { FormBorderStyle=FormBorderStyle.None, ShowInTaskbar=false,
                StartPosition=FormStartPosition.Manual, Bounds=new System.Drawing.Rectangle(160,160,320,180),
                BackColor=System.Drawing.Color.Lime, TopMost=true })
            using(var cover=new Form { FormBorderStyle=FormBorderStyle.None, ShowInTaskbar=false,
                StartPosition=FormStartPosition.Manual, Bounds=player.Bounds, BackColor=System.Drawing.Color.Magenta, TopMost=true })
            {
                bool swap=false;
                player.Paint+=(o,e)=>{
                    int w=player.ClientSize.Width,h=player.ClientSize.Height;
                    e.Graphics.FillRectangle(swap ? System.Drawing.Brushes.Blue : System.Drawing.Brushes.Red,w/4,h/4,w/4,h/2);
                    e.Graphics.FillRectangle(swap ? System.Drawing.Brushes.Red : System.Drawing.Brushes.Blue,w/2,h/4,w/4,h/2);
                };
                player.Text="Sample - YouTube - Google Chrome";
                player.Show(); player.Refresh();
                using(var browser=new CaptureSource(player.Handle,SourceKind.Auto,
                    new System.Drawing.RectangleF(0,0,1,1)){Player="YouTube"})
                {
                    Require(VideoFinder.StillMatches(player.Handle,"YouTube"),"Accept a YouTube browser title");
                    player.Text="Other tab - Google Chrome";
                    Require(browser.Read(options,false,0)==null && browser.Lost,"Stop before reading a different browser tab");
                }
                System.Windows.Forms.Application.DoEvents();
                var video=new System.Drawing.Rectangle(240,205,160,90);
                var crop=CaptureSource.Relative(CaptureSource.FrameRect(player.Handle),video);
                Func<ScreenColors,bool> redBlue=c=>c.At(3,.5).R>235 && c.At(3,.5).G<20 && c.At(3,.5).B<20 &&
                    c.At(1,.5).B>235 && c.At(1,.5).G<20 && c.At(1,.5).R<20;
                using(var area=new CaptureSource(video))
                {
                    WaitForColors(area,options,redBlue);
                    Require(true,"Fixed area samples only the selected desktop region");
                }
                using(var whole=new CaptureSource(player.Handle,SourceKind.Window,new System.Drawing.RectangleF(0,0,1,1)))
                {
                    WaitForColors(whole,options,c=>c.At(3,.5).G>230 && c.At(1,.5).G>230);
                    Require(true,"Whole window includes player surroundings");
                }
                using(var source=new CaptureSource(player.Handle,SourceKind.Video,crop))
                {
                    cover.Show();cover.Refresh();
                    WaitForColors(source,options,redBlue);
                    Require(true,"Window crop excludes the green border and a covering window");
                    swap=true; player.Bounds=new System.Drawing.Rectangle(230,175,400,216);player.Refresh();
                    WaitForColors(source,options,c=>c.At(3,.5).B>235 && c.At(1,.5).R>235);
                    Require(true,"Crop follows a moved, resized window and changing video colors");
                    player.WindowState=FormWindowState.Minimized;
                    System.Windows.Forms.Application.DoEvents();
                    Require(source.Read(options,false,0)==null,"Minimized player does not sample the desktop");
                    player.WindowState=FormWindowState.Normal; swap=false;player.Refresh();
                    WaitForColors(source,options,redBlue);
                    Require(true,"Resume the original window after restore");
                    player.Close();
                    Require(player.IsDisposed,"Captured test window closed");
                    Require(source.Read(options,false,0)==null,"Closed source cannot fall back to desktop colors");
                }
            }
        }

        int RunChecks()
        {
            File.WriteAllText("check.log","");
            CheckDetection();
            CheckWindowSource();
            CheckMeter();
            var test=new Lyrics(new[]{"[01:04.02]Last","[00:02.5][00:04.239]First"});
            Require(test.Find(2)==-1 && test.Find(2.5)==0 && test.At(test.Find(65))=="Last" && test.Find(4.24)==1,"Timed lyric parsing");
            var source=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,190,255, 225,0,0,255},8);
            var palette=Palette.FromArt(source);
            Require(Math.Abs(palette.A.R-palette.B.R)>200 && Math.Abs(palette.A.B-palette.B.B)>200,"Album color separation");
            Initialize();
            Snapshot("panel");
            OpenEditor(0); Snapshot("preferences");
            SelectTab(1); Snapshot("colors");
            SelectTab(2); Snapshot("motion");
            SelectTab(3); Snapshot("guide");
            SelectTab(4); Snapshot("effects");
            s.Multi=true; Refresh(); Page("Main"); Snapshot("spectrum"); OpenEditor(4);
            Get<System.Windows.Controls.ScrollViewer>("EffectsPage").ScrollToEnd(); Snapshot("effects2");
            Get<System.Windows.Controls.Slider>("Reach").Value=47;
            Btn("StartSync").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(s.Mode==3 && s.On && s.Reach==47,"Screen sync shortcut and sampling controls");
            Page("Main"); Snapshot("capture");
            Require(Get<FrameworkElement>("Sources").Visibility==Visibility.Visible &&
                Get<FrameworkElement>("Swatches").Visibility==Visibility.Collapsed,"Expose source selection under Screen sync");
            Btn("SourceAuto").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            var reloaded=json.Deserialize<Settings>(json.Serialize(s));
            Require(AutoSource && s.Mode==3 && s.On && reloaded.CaptureMode==(int)SourceKind.Auto,"Enable and remember automatic detection");
            Snapshot("autodetect");
            s.CaptureMode=(int)SourceKind.Video; RefreshSources();
            Require(Text("PaletteName").Text=="Select again","Require explicit source selection on restart");
            Btn("SourceDisplay").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(s.CaptureMode==0 && capture==null,"Switch back to whole display");
            var testRunner=new Runner();
            s.Runner=true;
            testRunner.Update(s,.05,.05,0,true);
            Require(!testRunner.Active,"No running highlights in silence");
            testRunner.Update(s,.1,.05,.8,true);
            Require(testRunner.Active && testRunner.Light(.04,false)>testRunner.Light(.5,false),"Beat triggers localized moving light");
            for(int i=0;i<60;i++) testRunner.Update(s,.15+i*.05,.05,.8,true);
            Require(!testRunner.Active,"Sustained volume does not repeatedly trigger a beat");
            Require(Spectrum.At(spectrum,0)==Spectrum.At(spectrum,1) && Spectrum.At(spectrum,.5)==spectrum[3],"Six-stop color ramp wraps cleanly");
            ResetAll();
            SetPair("#FF1000","#005533");
            Require(s.Palette==6 && Hex(selected.A)=="#FF1000","Album edits saved as custom");
            Get<System.Windows.Controls.Slider>("Depth").Value=75;
            Require(s.Spread==75 && Get<System.Windows.Controls.Slider>("Spread").Value==75,"Synchronized sliders");
            Btn("RightEdge").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(s.Edges==13,"Independent edge selection");
            ResetAll();
            Require(s.Edges==15 && s.Palette==0 && s.Pairs[6]==null,"Restore defaults");
            Page("Words");
            var track=new Song("Sample - Midnight (Official Music Video)","SampleVEVO",180);
            Require(track.Title=="Midnight" && track.Artist=="Sample","Clean up player and video titles");
            string data="[{\"trackName\":\"Midnight\",\"artistName\":\"Sample\",\"duration\":203,\"syncedLyrics\":\"[00:00]Wrong\"},"+
                "{\"trackName\":\"Midnight\",\"artistName\":\"Another\",\"duration\":180,\"syncedLyrics\":\"[00:00]Other\"},"+
                "{\"trackName\":\"Midnight\",\"artistName\":\"Sample\",\"duration\":180,"+
                "\"syncedLyrics\":\"[00:05]The city falls quiet\\n[00:08]We follow the lights\\n[00:11]All the way home\"}]";
            var match=Online.Match(track,data);
            Require(match.Timed!=null && match.Timed.At(1)=="We follow the lights","Reject wrong artists and durations");
            Require(Online.VideoId("{\"results\":{\"bindings\":[{\"video\":{\"value\":\"bad/url.com\"},\"rank\":{\"value\":\"1\"}}]}}")==null,
                "Reject non-video IDs");
            ShowResult(match); DisplayLine(11.4); DisplayLine(8.8);
            Require(lyricIndex==1 && Text("Before").Text==match.Timed.At(0),"Seek backward and resync");
            ShowVideo("4NRXx6U8ABQ");
            Text("TrackName").Text="Midnight"; Text("Artist").Text="Sample";
            Text("Elapsed").Text="0:08"; Text("Length").Text="3:00";
            Snapshot("lyrics");
            CheckStage();
            ShowResult(new LyricResult { Plain="Untimed" });
            Require(lyrics==null && Text("Plain").Text=="Untimed","Plain text fallback");
            ShowResult(new LyricResult { Instrumental=true });
            Require(Text("Line").Text=="Instrumental","Instrumental result");
            ShowVideo(null);
            Require(videoId==null && Btn("Watch").Content.ToString()=="Search YouTube","Distinguish search from direct playback");
            Require(rings.Length==7 && modes.Length==4 && s.Spread==54,"Panel layout and defaults");
            for(int i=0;i<4;i++)
            {
                modes[i].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                Require(s.Mode==i,"Select motion "+i);
            }
            for(int edges=1;edges<=15;edges++)
            {
                s.Edges=edges;
                using(var glow=new Glow(Screen.PrimaryScreen,s))
                {
                    glow.Draw(selected,.5,.006);
                    glow.Draw(selected,1,0);
                }
            }
            ResetAll();
            Require(true,"All 15 edge combinations create, draw, hide and dispose");
            using(var g=new Glow(Screen.PrimaryScreen,s))
            {
                g.Draw(selected,0,.01,0);
                Require(!g.SampleFailed,"Capture and draw screen colors");
            }
            var pump=new DispatcherFrame();
            var timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(5) };
            timeout.Tick+=(o,e)=>pump.Continue=false;
            timeout.Start();
            using(var loop=new Loopback { Enabled=true })
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
                var task=media.Poll();
                var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(100) };
                timer.Tick+=(o,e)=>{ if(task.IsCompleted && (loop.Connected || loop.Error!=null)) pump.Continue=false; };
                timer.Start();
                Dispatcher.PushFrame(pump);
                timer.Stop(); timeout.Stop();
                File.AppendAllText("check.log","WASAPI: "+(loop.Connected ? "connected" : loop.Error ?? "timeout")+
                    "\r\nMedia session API: "+(media.Ready && media.Error==null ? "connected" : media.Error ?? "timeout")+
                    "\r\nDisplays: "+Screen.AllScreens.Length+"\r\n");
                if(!loop.Connected || !media.Ready || media.Error!=null) return 2;
            }
            return 0;
        }
    }
}
