using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Rimlight
{
    internal sealed partial class App
    {
        const string Origin="https://com.github.deepsoul-173.rimlight/";
        WebView2 browser;
        string clipId;
        bool clipReady, wasPlaying;
        double clipAt, clipTime, deadline;
        bool VideoScene { get { return stage!=null && !s.Stars && s.Scene==4; } }
        bool ClassicLayout { get { return s.Classic || VideoScene; } }

        void CloseClip()
        {
            clipReady=false; clipId=null;
            var old=browser; browser=null;
            if(old==null) return;
            if(stage!=null) OnStage<Grid>("VideoHost").Children.Clear();
            old.Dispose();
        }

        void ClipMessage(string status)
        {
            CloseClip();
            if(VideoScene) Label("VideoState").Text=status;
        }

        async void OpenClip(string id)
        {
            if(!VideoScene || !s.AutoVideo || !StageActive || id==clipId || id==null) return;
            CloseClip();
            if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z")) return;
            clipId=id;
            var host=OnStage<Grid>("VideoHost");
            Label("VideoState").Text="Loading YouTube…";
            var view=new WebView2();
            browser=view;
            deadline=clock.Elapsed.TotalSeconds+22;
            try
            {
                var options=new CoreWebView2EnvironmentOptions();
                // Avoid publishing a second transport session over the original song.
                options.AdditionalBrowserArguments="--disable-features=HardwareMediaKeyHandling,MediaSessionService";
                var env=await CoreWebView2Environment.CreateAsync(null,
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rimlight","Video"),options);
                if(browser!=view) return;
                host.Children.Add(view);
                await view.EnsureCoreWebView2Async(env);
                if(browser!=view) return;
                var core=view.CoreWebView2;
                core.IsMuted=true;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsStatusBarEnabled=false;
                core.PermissionRequested+=(o,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(o,e)=>e.Cancel=true;
                core.NewWindowRequested+=(o,e)=>
                {
                    e.Handled=true;
                    Uri url;
                    if(e.IsUserInitiated && Uri.TryCreate(e.Uri,UriKind.Absolute,out url) && url.Scheme=="https" &&
                        (url.Host=="youtube.com" || url.Host.EndsWith(".youtube.com") || url.Host=="youtu.be"))
                    {
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true}); }
                        catch(Exception) {}
                    }
                };
                core.NavigationStarting+=(o,e)=>e.Cancel=e.Uri!=Origin;
                string html;
                using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Embed.html")))
                    html=reader.ReadToEnd().Replace("VIDEO_ID_HERE",id);
                var bytes=Encoding.UTF8.GetBytes(html);
                core.AddWebResourceRequestedFilter(Origin,CoreWebView2WebResourceContext.Document);
                core.WebResourceRequested+=(o,e)=>{
                    if(e.Request.Uri==Origin) e.Response=env.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK",
                        "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
                };
                core.WebMessageReceived+=(o,e)=>
                {
                    if(browser!=view || e.Source!=Origin) return;
                    string msg;
                    try { msg=e.TryGetWebMessageAsString(); } catch(Exception) { return; }
                    if(msg=="ready") { clipReady=true; clipAt=-100; FollowClip(); }
                    else if(msg.StartsWith("error")) Dispatcher.BeginInvoke(new Action(()=>{
                        if(browser==view) ClipMessage("YouTube playback unavailable. Try the browser link below.");
                    }));
                };
                core.Navigate(Origin);
            }
            catch(Exception)
            {
                if(browser==view) ClipMessage("Couldn’t load WebView2. Try the browser link below.");
            }
        }

        void FollowClip()
        {
            if(browser==null) return;
            double now=clock.Elapsed.TotalSeconds;
            if(!clipReady)
            {
                if(now>deadline) ClipMessage("Video took too long to load. Try the browser link below.");
                return;
            }
            bool play=media.Playing && StageActive && stage.IsActive && !Sleeping;
            if(wasPlaying==play && clipAt>=0 && (!play || now-clipAt<.75)) return;
            double time=media.Seconds();
            bool seek=clipAt<0 || Math.Abs(time-clipTime-(wasPlaying ? now-clipAt : 0))>2;
            if(seek || play!=wasPlaying)
            {
                try
                {
                    browser.CoreWebView2.PostWebMessageAsJson(String.Format(CultureInfo.InvariantCulture,
                        "{{\"play\":{0},\"time\":{1:F2},\"seek\":{2}}}",play ? "true":"false",time,seek ? "true":"false"));
                }
                catch(Exception) { ClipMessage("Player disconnected. Select Auto video to try again."); }
            }
            clipAt=now; clipTime=time; wasPlaying=play;
        }
    }
}
