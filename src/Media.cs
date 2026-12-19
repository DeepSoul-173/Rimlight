using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace Rimlight
{
    internal struct Palette
    {
        internal readonly Color A, B;
        internal Palette(Color a, Color b) { A = a; B = b; }
        internal Palette(string a, string b) : this(Parse(a), Parse(b)) {}
        internal static Color Parse(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        internal static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t + .5),
                (byte)(a.G + (b.G - a.G) * t + .5), (byte)(a.B + (b.B - a.B) * t + .5));
        }

        static Color Illuminate(Color c)
        {
            double scale = 255.0 / Math.Max(1.0, Math.Max(c.R, Math.Max(c.G, c.B)));
            return Color.FromRgb((byte)Math.Round(c.R * scale), (byte)Math.Round(c.G * scale), (byte)Math.Round(c.B * scale));
        }

        internal static Palette FromArt(BitmapSource source)
        {
            int edge=Math.Max(source.PixelWidth,source.PixelHeight);
            if(edge>160) source=new TransformedBitmap(source,new ScaleTransform(160.0/edge,160.0/edge));
            var bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            byte[] pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            int[] count = new int[512], red = new int[512], green = new int[512], blue = new int[512];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                int r = pixels[i+2], g = pixels[i+1], b = pixels[i];
                if (pixels[i+3] < 100 || Math.Max(r, Math.Max(g, b)) < 30) continue;
                int bin = (r >> 5) * 64 + (g >> 5) * 8 + (b >> 5);
                count[bin]++; red[bin] += r; green[bin] += g; blue[bin] += b;
            }
            Color first = Colors.White, best = first;
            for (int pass = 0; pass < 2; pass++)
            {
                double top = 0;
                for (int j = 0; j < count.Length; j++)
                {
                    int n = count[j];
                    if (n == 0) continue;
                    var c = Illuminate(Color.FromRgb((byte)(red[j]/n), (byte)(green[j]/n), (byte)(blue[j]/n)));
                    double vivid = 1 - Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0;
                    double score = Math.Sqrt(n) * (.09 + vivid);
                    if (pass == 1)
                    {
                        double diff = Math.Abs(first.R-c.R) + Math.Abs(first.G-c.G) + Math.Abs(first.B-c.B);
                        if (diff < 88 || n < pixels.Length / 1600) continue;
                        score *= diff * diff;
                    }
                    if (score > top) { top = score; best = c; }
                }
                if (pass == 0) first = best;
            }
            return new Palette(first, best);
        }
    }

    internal sealed class Media
    {
        Manager manager;
        Session session;
        string key;
        bool busy;
        DateTime retry;
        internal bool Ready, Playing;
        internal string Identity { get { return key; } }
        internal double Duration;
        internal bool HasTimeline;
        double speed=1;
        internal string Title, Artist, Error;
        internal BitmapImage Art;
        internal Palette? Extracted;
        internal bool Available { get { return session != null; } }
        internal event Action Changed;

        // Bind directly to the installed WinRT metadata without an SDK reference pack.
        static Task<T> Finish<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            op.Completed = (done, status) =>
            {
                try { result.TrySetResult(done.GetResults()); }
                catch (Exception e) { result.TrySetException(e); }
            };
            return result.Task;
        }

        internal async Task Poll()
        {
            if (busy) return;
            busy = true;
            try
            {
                if (manager == null) manager = await Finish(Manager.RequestAsync());
                Ready = true;
                Error = null;
                session = manager.GetCurrentSession();
                if (session == null) { Clear(); return; }
                var info = session.GetPlaybackInfo();
                bool playing = info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                speed = info==null ? 1 : info.PlaybackRate ?? 1;
                if(playing && speed<=0) speed=1;
                double seconds=0;
                try { seconds=session.GetTimelineProperties().EndTime.TotalSeconds; } catch (Exception) {}
                var meta = await Finish(session.TryGetMediaPropertiesAsync());
                string title = meta == null ? "" : meta.Title;
                string artist = meta == null ? "" : meta.Artist;
                string next = session.SourceAppUserModelId + "\n" + title + "\n" + artist + "\n" + (meta == null ? "" : meta.AlbumTitle);
                if (next == key && Math.Abs(Duration-seconds)<.5 && Playing == playing && (Art != null || DateTime.UtcNow < retry)) return;
                if (key != next) { Art = null; Extracted = null; retry = DateTime.MinValue; }
                Duration=seconds; Playing = playing; key = next; Title = title; Artist = artist;
                if (Art==null && Changed!=null) Changed();
                if (Art == null && DateTime.UtcNow >= retry)
                {
                    retry = DateTime.UtcNow.AddSeconds(5);
                    if (meta != null && meta.Thumbnail != null)
                    {
                        try
                        {
                            using (var stream = await Finish(meta.Thumbnail.OpenReadAsync()))
                            {
                                if (stream.Size > 0 && stream.Size <= 12000000)
                                using (var reader = new DataReader(stream))
                                {
                                    uint size = await Finish(reader.LoadAsync((uint)stream.Size));
                                    var bytes = new byte[size];
                                    reader.ReadBytes(bytes);
                                    Art = await Task.Run(() => Decode(bytes));
                                    Extracted = Palette.FromArt(Art);
                                }
                            }
                        }
                        catch (Exception) { Art = null; }
                    }
                }
                if (Art!=null && Changed != null) Changed();
            }
            catch (Exception e) { Error = e.Message; manager = null; session = null; Clear(); }
            finally { busy = false; }
        }

        internal static BitmapImage Decode(byte[] bytes)
        {
            using (var memory = new MemoryStream(bytes))
            {
                // Read dimensions before decoding. Never discard a good cover just to fit the panel.
                var header=BitmapFrame.Create(memory,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                int w=header.PixelWidth,h=header.PixelHeight;
                if(w<1 || h<1 || (long)w*h>64000000 || w>h*12L || h>w*12L) throw new InvalidDataException("Invalid cover dimensions");
                memory.Position=0;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = memory;
                if(w>=h && w>2048) image.DecodePixelWidth=2048;
                if(h>w && h>2048) image.DecodePixelHeight=2048;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        void Clear()
        {
            if (key == null) return;
            Playing = false; Duration=0; HasTimeline=false;
            key = Title = Artist = null;
            Art = null; Extracted = null;
            if (Changed != null) Changed();
        }

        internal async Task<bool> Control(int command)
        {
            try
            {
                var current = session;
                if (current == null) return false;
                if (command == 0) return await Finish(current.TryTogglePlayPauseAsync());
                if (command == -1) return await Finish(current.TrySkipPreviousAsync());
                if (command == 1) return await Finish(current.TrySkipNextAsync());
                var line = current.GetTimelineProperties();
                long position = (long)((Position(line) + command) * TimeSpan.TicksPerSecond);
                return await Finish(current.TryChangePlaybackPositionAsync(Math.Max(0, Math.Min(position, line.EndTime.Ticks))));
            }
            catch (Exception) { return false; }
        }

        double Position(GlobalSystemMediaTransportControlsSessionTimelineProperties line)
        {
            double age=(DateTimeOffset.UtcNow-line.LastUpdatedTime).TotalSeconds;
            double delta=Playing && age>=0 && age<86400 ? age*speed : 0;
            double pos=Math.Max(0,line.Position.TotalSeconds+delta);
            HasTimeline=line.EndTime.TotalSeconds>0 || line.Position.TotalSeconds>0;
            return line.EndTime.TotalSeconds>0 ? Math.Min(line.EndTime.TotalSeconds,pos) : pos;
        }
        internal double Seconds()
        {
            HasTimeline=false;
            try { return session == null ? 0 : Position(session.GetTimelineProperties()); }
            catch (Exception) { return 0; }
        }
    }
}
