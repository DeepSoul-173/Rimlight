using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;

namespace Rimlight
{
    internal sealed partial class App
    {
        bool ArtScene { get { return s.Stars ? s.StarArt : s.Scene==5; } }
        void ShowCompact()
        {
            s.Compact=true; s.Classic=false;
            SetScene(5); Changed(); RestartSearch(); RevealDock();
        }

        bool PocketScene { get { return s.Compact && !s.Stars && !VideoScene; } }
        Smoke smoke;
        CancellationTokenSource artRequest;
        string artKey;
        BitmapSource onlineCover;
        Palette? onlineColors;
        Palette CoverColors { get { return onlineColors ?? media.Extracted ?? selected; } }

        void ReleaseCover()
        {
            if(artRequest!=null) { artRequest.Cancel(); artRequest.Dispose(); artRequest=null; }
            artKey=null; onlineCover=null; onlineColors=null;
        }

        internal static bool NeedsCover(BitmapSource art)
        {
            return art==null || art.PixelWidth>art.PixelHeight*1.28;
        }

        bool AnimateArt { get { return !Saving && !testing && SystemParameters.ClientAreaAnimation; } }
        RadialGradientBrush softMask;
        Point focusPoint;
        void FocusArt()
        {
            if(softMask==null || !s.Stars || stars.Focus==focusPoint || stars.Focus.X<=0) return;
            focusPoint=stars.Focus;
            var next=new Point(focusPoint.X/1440,focusPoint.Y/810);
            var old=softMask.Center;
            foreach(var property in new[]{RadialGradientBrush.CenterProperty,RadialGradientBrush.GradientOriginProperty})
            {
                softMask.BeginAnimation(property,null);
                softMask.SetValue(property,next);
                if(AnimateArt)
                    softMask.BeginAnimation(property,new PointAnimation(old,next,TimeSpan.FromMilliseconds(520))
                        { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
            }
        }

        static void FadeIn(UIElement element,double opacity)
        {
            element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,opacity,TimeSpan.FromMilliseconds(640))
                { EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut },FillBehavior=FillBehavior.Stop });
        }

        void UpdateArt()
        {
            var wanted=ArtScene && s.OnlineArt && NeedsCover(media.Art) && song!=null && song.Valid && StageActive && !Sleeping && !testing
                ? song.Key : null;
            if(wanted!=artKey)
            {
                ReleaseCover();
                if(wanted!=null)
                {
                    artKey=wanted;
                    artRequest=new CancellationTokenSource();
                    FindCover(song,artRequest.Token);
                }
            }
            var art=onlineCover ?? media.Art;
            if(!ArtScene) art=null;
            var pair=CoverColors;
            var layer=OnStage<Grid>("ArtLayer");
            layer.Visibility=ArtScene ? Visibility.Visible : Visibility.Collapsed;
            var image=OnStage<Image>("BackdropArt");
            var soft=OnStage<Image>("SoftArt");
            var field=OnStage<Canvas>("StarField");
            bool compactStart=PocketScene && image.Opacity>0;
            bool changed=originalArt!=art;
            PrepareArt(art);
            image.Source=largeArt ?? art;
            bool enteringStars=softMask==null && s.Stars && art!=null;
            if(changed)
            {
                soft.Source=art==null ? null : new TransformedBitmap(art,new ScaleTransform(22.0/art.PixelWidth,22.0/art.PixelWidth));
                if(art!=null && AnimateArt) FadeIn(layer,1);
            }
            image.Opacity=PocketScene ? 0 : s.CoverLight*(s.Stars ? .006 : .009);
            soft.Opacity=PocketScene ? Math.Min(1,s.CoverLight*.011) : s.Stars ? s.CoverLight*.006 : 0;
            if(compactStart && AnimateArt) FadeIn(OnStage<Grid>("Pocket"),1);
            if(enteringStars)
            {
                softMask=new RadialGradientBrush(Colors.Transparent,Colors.Black) { RadiusX=.46, RadiusY=.56 };
                softMask.GradientStops.Insert(1,new GradientStop(Colors.Transparent,.24));
                focusPoint=new Point(-1,-1);
                image.OpacityMask=softMask;
                FocusArt();
                if(AnimateArt) { FadeIn(image,image.Opacity); FadeIn(field,1); }
            }
            if(softMask!=null && s.Stars)
            {
                // Keep the current lyric readable without blurring the entire cover.
                double strength=s.FocusBlur*.01;
                var center=Color.FromArgb((byte)(255*(1-strength)),0,0,0);
                softMask.GradientStops[0].Color=softMask.GradientStops[1].Color=center;
                softMask.RadiusX=.22+.28*strength;
                softMask.RadiusY=.26+.35*strength;
            }
            if(!s.Stars || art==null)
            {
                softMask=null; image.OpacityMask=null;
                image.BeginAnimation(UIElement.OpacityProperty,null);
            }
            Control("ReturnCover").Visibility=ArtScene && s.Stars ? Visibility.Visible : Visibility.Collapsed;
            OnStage<Border>("Wash").Background=new LinearGradientBrush(pair.A,pair.B,32)
                { Opacity=ArtScene ? s.CoverLight*(art==null ? .004 : .0019) : 0 };
            Control("ArtMode").Background=ArtScene ? ActiveChoice : NormalChoice;
            Control("ArtMode").Content=s.Stars ? (s.StarArt ? "Cover on" : "Cover off") : "Cover";
            Control("ArtMode").ToolTip=s.Stars ? "Toggle the artwork and smoke (A)" : "Expand the song cover behind the player (A)";
            if(art!=null)
            {
                OnStage<Grid>("Fallback").Visibility=Visibility.Collapsed;
                var cover=OnStage<Border>("Album").Background as ImageBrush;
                if(cover==null || cover.ImageSource!=art)
                    OnStage<Border>("Album").Background=OnStage<Border>("MiniArt").Background=new ImageBrush(art) { Stretch=Stretch.UniformToFill };
            }
            OnStage<Border>("PocketArt").Background=OnStage<Border>("Album").Background;
            OnStage<Border>("Thumb").Background=OnStage<Border>("PocketArt").Background;
            var mist=OnStage<Image>("Mist");
            if(ArtScene && s.Smoke>0)
            {
                if(smoke==null) smoke=new Smoke();
                mist.Source=smoke.Image;
                mist.Opacity=s.Smoke*.01;
                drawAt=0;
            }
            else { mist.Source=null; smoke=null; }
        }

        async void FindCover(Song track,CancellationToken token)
        {
            try
            {
                await Task.Delay(700,token);
                var image=await Task.Run(()=>Covers.Find(track,token),token);
                if(token.IsCancellationRequested || stage==null || !ArtScene || song==null || song.Key!=track.Key || image==null) return;
                onlineColors=Palette.FromArt(image);
                onlineCover=image;
                UpdateStage();
            }
            catch(Exception) { /* Leave the player artwork or the built-in gradient in place. */ }
        }

        void UpdatePocket()
        {
            OnStage<Grid>("Pocket").Visibility=PocketScene ? Visibility.Visible : Visibility.Collapsed;
            if(!PocketScene) return;
            OnStage<Grid>("Cards").Visibility=OnStage<Grid>("Classic").Visibility=Visibility.Collapsed;
            Label("PocketSong").Text=Label("Song").Text;
            Label("PocketArtist").Text=Label("Performer").Text;
            Control("PocketPlay").Content=Control("Toggle").Content;
            Control("PocketPlay").IsEnabled=Control("PocketBack").IsEnabled=Control("PocketNext").IsEnabled=media.Available;
            Control("Layout").Content="Layout • Compact";
            Control("Style").Visibility=Visibility.Collapsed;
        }
    }

    // Filaments advect up two curved streams. Reuse a small premultiplied surface
    // regardless of the output resolution, with no full-display blur passes.
    internal sealed class Smoke
    {
        const int W=384,H=216;
        internal readonly WriteableBitmap Image=new WriteableBitmap(W,H,96,96,PixelFormats.Pbgra32,null);
        readonly int[] pixels=new int[W*H];
        double focus=.5;
        internal void Draw(double time,Palette palette,double pulse,double target)
        {
            Array.Clear(pixels,0,pixels.Length);
            focus+=(target-focus)*.08;
            for(int strand=0;strand<2;strand++)
            {
                Color tint=Palette.Mix(strand==0 ? palette.A : palette.B,Colors.White,.42);
                double t=time*.56+strand*4.3;
                for(int y=0;y<H;y++)
                {
                    double v=(double)y/H, flow=v*7+t, curl=flow+1.45*Math.Sin(v*4+t*.49);
                    double center=W*((strand==0 ? .235 : .765)+(focus-.5)*.36)
                        +(29+7*pulse)*Math.Sin(curl)+12*Math.Sin(flow*2.3-t*.8);
                    double weave=Math.Sin(curl*2.1+t*.75);
                    double width=2.4+5*(weave+1)+pulse*2;
                    double alpha=(.34+.22*Math.Cos(flow*1.7+t*.4)+.12*pulse)*
                        (.63+.37*Math.Cos(v*3+t*.67));
                    int left=Math.Max(0,(int)(center-width*4)),right=Math.Min(W,(int)(center+width*4));
                    for(int x=left;x<right;x++)
                    {
                        double d=(x-center)/width, thin=(d-weave*.66)*4, edge=(d+weave*.86)*6;
                        double density=.70/(1+thin*thin)+.34/(1+edge*edge)+.49/(1+d*d);
                        int a=Math.Min(220,(int)(255*alpha*density*(1-d*d/16)));
                        if(a<=0) continue;
                        pixels[y*W+x]=(a<<24)|((tint.R*a/255)<<16)|((tint.G*a/255)<<8)|(tint.B*a/255);
                    }
                }
            }
            Image.WritePixels(new Int32Rect(0,0,W,H),pixels,W*4,0);
        }
    }
}
