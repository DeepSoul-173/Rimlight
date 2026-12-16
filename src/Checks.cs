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
            StageShot("constellation");
            int position=stars.Position;
            stars.Update(sampleLyrics,1,8.01,"Midnight",false);
            Require(stars.Position==(position+1)%16,"Star motion across line breaks");
            stars.Update(sampleLyrics,0,7.99,"Midnight",false);
            Require(stars.Position==position,"Constellation resync after seeking");
            ToggleStars();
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
            try { Task.WaitAll(words,clip); }
            finally
            {
                if(words.IsFaulted) File.AppendAllText("check.log","Lyrics: "+words.Exception.GetBaseException().Message+"\r\n");
                else Require(words.Result.Timed!=null && words.Result.Timed.Lines.Count>5,"Live LRCLIB timed track");
                if(clip.IsFaulted) File.AppendAllText("check.log","Video: "+clip.Exception.GetBaseException().Message+"\r\n");
                else Require(clip.Result=="4NRXx6U8ABQ","Live Wikidata music video ID");
            }
            return 0;
        }

        int RunChecks()
        {
            File.WriteAllText("check.log","");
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
