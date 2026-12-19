using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Rimlight
{
    internal sealed partial class App
    {
        readonly Dictionary<string,LyricResult> lyricCache=new Dictionary<string,LyricResult>();
        readonly Dictionary<string,string> videoCache=new Dictionary<string,string>();
        CancellationTokenSource lookup;
        Song song;
        string identity, videoId;
        bool local;
        double lastDuration;
        string lyricSource;
        readonly TranslateTransform lineShift=new TranslateTransform();

        void SetupPlayer()
        {
            Get<StackPanel>("Synced").RenderTransform=lineShift;
            BindCommand("LyricPlay",0);
            BindFlag("AutoLyrics",s.AutoLyrics,v=>{s.AutoLyrics=v; local=false; RestartSearch();});
            BindFlag("AutoVideo",s.AutoVideo,v=>{s.AutoVideo=v; RestartSearch();});
            Btn("Retry").Click+=(o,e)=>
            {
                if(song==null) return;
                if(s.AutoLyrics) { local=false; lyricCache.Remove(song.Key); }
                if(s.AutoVideo) videoCache.Remove(song.Key);
                RestartSearch();
            };
            Btn("Watch").Click+=(o,e)=>
            {
                if(song==null || !song.Valid) return;
                try
                {
                    Process.Start(new ProcessStartInfo(Online.WatchUrl(song,videoId)) { UseShellExecute=true });
                }
                catch(Exception ex) { MessageBox.Show(win,ex.Message,"Rimlight"); }
            };
            Get<Grid>("Words").IsVisibleChanged+=(o,e)=>RestartSearch();
        }

        void UpdateSong()
        {
            Btn("LyricPlay").Content=Btn("Play").Content;
            Btn("LyricPlay").IsEnabled=media.Available;
            string next=media.Identity;
            if(song!=null && next==identity && Math.Abs(lastDuration-media.Duration)<1) return;
            lastDuration=media.Duration;
            bool keep=local && (identity==null || identity==next);
            identity=next;
            local=keep;
            song=new Song(media.Title,media.Artist,media.Duration);
            RestartSearch();
        }

        void CancelSearch()
        {
            if(lookup==null) return;
            lookup.Cancel();
            lookup.Dispose();
            lookup=null;
        }

        void RestartSearch()
        {
            CancelSearch();
            if(quitting || song==null || Sleeping || !Reading) return;
            lyricAt=0;
            var track=song;
            videoId=null;
            Btn("Retry").IsEnabled=track.Valid && (s.AutoLyrics || s.AutoVideo);
            bool needWords=false, needVideo=false;
            if(!local)
            {
                if(!s.AutoLyrics || (StageActive && !s.Stars && (s.LyricStyle==2 || PocketScene))) Message("Offline","Open a local LRC file","Turn on Auto lyrics for online matching.");
                else if(!track.Valid) Message("LRCLIB","Waiting for a song","The player needs to share a title and artist.");
                else
                {
                    LyricResult result;
                    if(lyricCache.TryGetValue(track.Key,out result)) ShowResult(result);
                    else { needWords=true; Message("LRCLIB","Finding lyrics…",""); }
                }
            }
            if(!track.Valid) VideoButton("No track",false,"Waiting for a song");
            else if(!s.AutoVideo || (StageActive && !VideoScene)) VideoButton("Video off",false,"Enable Auto video to check Wikidata");
            else if(videoCache.TryGetValue(track.Key,out videoId)) ShowVideo(videoId);
            else { needVideo=true; VideoButton("Finding video…",false,"Checking Wikidata"); }
            if(testing || (!needWords && !needVideo)) return;
            lookup=new CancellationTokenSource();
            if (needWords) LoadWords(track,lookup.Token);
            if(needVideo) LoadVideo(track,lookup.Token);
        }

        async void LoadWords(Song track,CancellationToken token)
        {
            try
            {
                await Task.Delay(350,token);
                var result=await Online.LyricsFor(track,token);
                if(token.IsCancellationRequested || track!=song || local) return;
                if(lyricCache.Count>=8) lyricCache.Clear();
                lyricCache[track.Key]=result;
                ShowResult(result);
            }
            catch(Exception)
            {
                if(!token.IsCancellationRequested && track==song && !local)
                    Message("LRCLIB unavailable","Couldn’t load lyrics","Retry or open a local LRC file.");
            }
        }

        async void LoadVideo(Song track,CancellationToken token)
        {
            try
            {
                await Task.Delay(450,token);
                var id=await Online.VideoFor(track,token);
                if(token.IsCancellationRequested || track!=song) return;
                if(videoCache.Count>=64) videoCache.Clear();
                videoCache[track.Key]=id;
                ShowVideo(id);
            }
            catch(Exception)
            {
                if(!token.IsCancellationRequested && track==song)
                    VideoButton("Search YouTube",true,"Wikidata unavailable. Search for the official music video in your browser.");
            }
        }

        void VideoButton(string label,bool enabled,string tip)
        {
            if(VideoScene)
            {
                Control("OpenVideo").Content=label;
                Control("OpenVideo").IsEnabled=enabled;
                if(videoId==null)
                    ClipMessage(!s.AutoVideo ? "Enable Auto video in Lyrics to find videos." :
                        label=="No track" ? "Waiting for the song title and artist" :
                        enabled ? "No video match available for this song." : "Looking for this song’s music video…");
                else OpenClip(videoId);
            }
            Btn("Watch").Content=label;
            Btn("Watch").IsEnabled=enabled;
            Btn("Watch").ToolTip=tip;
        }
        void ShowVideo(string id)
        {
            videoId=id;
            if(id!=null) VideoButton("▶  Watch video",true,"Open the music video linked on Wikidata in YouTube");
            else VideoButton("Search YouTube",true,"No matching video link. Search for the official music video in your browser.");
        }

        void Message(string source,string title,string hint)
        {
            lyrics=null;
            stageIndex=-4;
            lyricIndex=-2;
            Text("LyricsState").Text=source;
            Get<StackPanel>("Synced").Visibility=Visibility.Visible;
            Get<ScrollViewer>("Reader").Visibility=Visibility.Collapsed;
            Text("Plain").Text=Text("Before").Text="";
            Text("Line").Text=title;
            Text("After").Text=hint;
        }

        void ShowResult(LyricResult result)
        {
            if(result.Timed!=null) SetLyrics(result.Timed,"LRCLIB");
            else if(result.Instrumental) Message("LRCLIB","Instrumental","No vocal lines for this track.");
            else if(!String.IsNullOrWhiteSpace(result.Plain))
            {
                Message("LRCLIB  ·  Untimed lyrics","","");
                ShowPlain(result.Plain);
            }
            else Message("LRCLIB","No matching lyrics","Try a local LRC file for this version.");
        }

        void ShowPlain(string text)
        {
            Get<StackPanel>("Synced").Visibility=Visibility.Collapsed;
            Get<ScrollViewer>("Reader").Visibility=Visibility.Visible;
            Text("Plain").Text=text.Trim();
            Get<ScrollViewer>("Reader").ScrollToTop();
        }

        void SetLyrics(Lyrics lines,string source)
        {
            Message(source,"…","");
            lyrics=lines;
            lyricSource=source;
            lyricAt=0;
        }

        static string ClockText(double seconds)
        {
            return ((int)seconds/60)+":"+((int)seconds%60).ToString("00");
        }

        void TrackTime(double now)
        {
            if(now<lyricAt || !Reading) return;
            lyricAt=now+(media.Playing ? .075 : .35);
            double position=media.Seconds();
            Text("Elapsed").Text=ClockText(position);
            Text("Length").Text=media.Duration>0 ? ClockText(media.Duration) : "–:––";
            Get<Border>("Played").Width=media.Duration>0 ?
                Get<Border>("TimeBar").ActualWidth*Math.Min(1,position/media.Duration) : 0;
            if(lyrics==null) { if(StageActive) StageTime(position); return; }
            if(!media.HasTimeline || !media.Available)
            {
                if(lyricIndex!=-3)
                {
                    lyricIndex=-3;
                    Text("LyricsState").Text=lyricSource+"  ·  No player timing";
                    ShowPlain(String.Join("\n",lyrics.Lines.ConvertAll(x=>x.Value)));
                }
                if(StageActive) StageTime(position);
                return;
            }
            DisplayLine(position+s.Offset);
            if(StageActive) StageTime(position);
        }

        void DisplayLine(double position)
        {
            int index=lyrics.Find(position);
            if(lyricIndex==index) return;
            lyricIndex=index;
            Get<ScrollViewer>("Reader").Visibility=Visibility.Collapsed;
            Get<StackPanel>("Synced").Visibility=Visibility.Visible;
            Text("LyricsState").Text=lyricSource+"  ·  Synced";
            Text("Before").Text=lyrics.At(index-1);
            string line=lyrics.At(index);
            Text("Line").Text=String.IsNullOrWhiteSpace(line) ? "♪" : line;
            Text("After").Text=lyrics.At(index+1);
            if(!testing && SystemParameters.ClientAreaAnimation)
            {
                var duration=TimeSpan.FromMilliseconds(180);
                lineShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(9,0,duration)
                    { EasingFunction=new QuadraticEase { EasingMode=EasingMode.EaseOut } });
                Text("Line").BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,duration));
            }
        }
    }
}
