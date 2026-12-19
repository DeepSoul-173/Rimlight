using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Rimlight
{
    internal sealed class Song
    {
        internal readonly string Title, Artist;
        internal readonly int Seconds;
        internal Song(string title, string artist, double seconds)
        {
            title=(title??"").Trim();
            artist=Regex.Replace((artist??"").Trim(),@"(?i)(\s+-\s+Topic|VEVO)$","").Trim();
            var parts=Regex.Split(title,@"\s+[-–—]\s+");
            if(parts.Length==2 && (artist.Length==0 || Normalize(parts[0])==Normalize(artist) ||
                Regex.IsMatch(title,@"(?i)\bofficial\b")))
            {
                artist=parts[0].Trim();
                title=parts[1].Trim();
            }
            Title=Regex.Replace(title,@"(?i)\s*[\(\[]\s*(?:official\s+)?(?:music video|video|audio|lyric video|lyrics|visualizer|hd|4k)\s*[\)\]]\s*$","").Trim();
            Artist=artist;
            Seconds=seconds>0 && seconds<=3600 ? (int)Math.Round(seconds) : 0;
        }

        internal bool Valid { get { return Title.Length>0 && Artist.Length>0 && Title.Length<=200 && Artist.Length<=200; } }
        internal string Key { get { return Artist+"\n"+Title+"\n"+Seconds; } }
        internal static string Normalize(string input)
        {
            return Regex.Replace((input??"").Normalize(NormalizationForm.FormD).ToLowerInvariant(),@"[^\p{L}\p{Nd}]","");
        }
        internal static string Lead(string artist)
        {
            return Regex.Split(artist??"", @"(?i)\s+(?:feat\.?|ft\.?|featuring|with)\s+|[,;]\s+")[0].Trim();
        }
    }

    internal sealed class LyricResult
    {
        internal Lyrics Timed;
        internal string Plain;
        internal bool Instrumental;
    }

    // One queue per service. No listening history, lyrics or audio are written to disk.
    internal sealed class Endpoint
    {
        readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        readonly HttpClient client;
        internal const string Agent="Rimlight/1.7 (https://github.com/DeepSoul-173/Rimlight)";
        readonly int gap;
        DateTime allowed;
        internal Endpoint(string root,int milliseconds)
        {
            gap=milliseconds;
            client=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false,
                AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate })
            {
                BaseAddress=new Uri(root),Timeout=TimeSpan.FromSeconds(14),MaxResponseContentBufferSize=3000000
            };
            // Identify the client using the public project page.
            client.DefaultRequestHeaders.UserAgent.ParseAdd(Agent);
        }
        internal async Task<string> Get(string path,CancellationToken token)
        {
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                for(int attempt=0;;attempt++)
                {
                    TimeSpan wait=allowed-DateTime.UtcNow;
                    if(wait.TotalSeconds>20) throw new HttpRequestException("Service rate limited");
                    if(wait>TimeSpan.Zero) await Task.Delay(wait,token).ConfigureAwait(false);
                    allowed=DateTime.UtcNow.AddMilliseconds(gap);
                    HttpResponseMessage response;
                    try { response=await client.GetAsync(path,token).ConfigureAwait(false); }
                    catch(TaskCanceledException)
                    {
                        // Retry a transient timeout once, but never revive a skipped song.
                        token.ThrowIfCancellationRequested();
                        if(attempt!=0) throw new HttpRequestException("Lookup timed out");
                        allowed=DateTime.UtcNow.AddMilliseconds(gap);
                        continue;
                    }
                    using(response)
                    {
                        allowed=DateTime.UtcNow.AddMilliseconds(gap);
                        if((int)response.StatusCode==429 || (int)response.StatusCode==503)
                        {
                            var retry=response.Headers.RetryAfter;
                            double seconds=retry==null ? ((int)response.StatusCode==429 ? 60 : 3) :
                                retry.Delta.HasValue ? retry.Delta.Value.TotalSeconds :
                                (retry.Date.Value-DateTimeOffset.UtcNow).TotalSeconds;
                            allowed=DateTime.UtcNow.AddSeconds(Math.Max(1,seconds)*(1.01+new Random().NextDouble()*.2));
                            if(attempt==0) continue;
                        }
                        response.EnsureSuccessStatusCode();
                        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                }
            }
            finally { gate.Release(); }
        }
    }

    internal static class Online
    {
        static readonly Endpoint lrc=new Endpoint("https://lrclib.net/",400);
        static readonly Endpoint wiki=new Endpoint("https://query.wikidata.org/",1200);
        internal sealed class Record
        {
            public string trackName {get;set;}
            public string artistName {get;set;}
            public double duration {get;set;}
            public string lyricsfile {get;set;}
            public string syncedLyrics {get;set;}
            public string plainLyrics {get;set;}
            public bool instrumental {get;set;}
        }

        internal static LyricResult Match(Song song,string json)
        {
            var rows=new JavaScriptSerializer { MaxJsonLength=3000000 }.Deserialize<Record[]>(json);
            string title=Song.Normalize(song.Title), artist=Song.Normalize(song.Artist);
            double top=double.MinValue;
            var result=new LyricResult();
            foreach(var row in rows??new Record[0])
            {
                if(row==null || Song.Normalize(row.trackName)!=title || title.Length==0) continue;
                bool exact=Song.Normalize(row.artistName)==artist;
                if(!exact && Song.Normalize(Song.Lead(row.artistName))!=Song.Normalize(Song.Lead(song.Artist))) continue;
                double diff=song.Seconds>0 && row.duration>0 ? Math.Abs(song.Seconds-row.duration) : 0;
                if(diff>12) continue;
                Lyrics timed=null;
                if(diff<=4 && !String.IsNullOrWhiteSpace(row.syncedLyrics))
                {
                    var parsed=new Lyrics(row.syncedLyrics.Split('\n'));
                    if(parsed.Lines.Count>0) { parsed.AddWordTimings(row.lyricsfile); timed=parsed; }
                }
                if(timed==null && !row.instrumental && String.IsNullOrWhiteSpace(row.plainLyrics)) continue;
                double score=(timed!=null ? (timed.HasWords ? 33 : 30) : 0)+(exact ? 10 : 0)-diff;
                if(score<=top) continue;
                top=score;
                result=new LyricResult { Timed=timed,Plain=row.plainLyrics,Instrumental=row.instrumental };
            }
            return result;
        }

        internal static async Task<LyricResult> LyricsFor(Song song,CancellationToken token)
        {
            string path="api/search?track_name="+Uri.EscapeDataString(song.Title)+"&artist_name="+Uri.EscapeDataString(Song.Lead(song.Artist));
            string json=await lrc.Get(path,token).ConfigureAwait(false);
            return Match(song,json);
        }

        static string Literal(string text)
        {
            return "\""+Regex.Replace(text,@"[\x00-\x1f]"," ").Replace("\\","\\\\").Replace("\"","\\\"")+"\"@en";
        }
        static string SongFilter(Song song)
        {
            var labels=new []{song.Title,CultureInfo.InvariantCulture.TextInfo.ToTitleCase(song.Title.ToLowerInvariant())};
            string values=String.Join(" ",labels.Distinct().SelectMany(t=>new[]{Literal(t),Literal(t).Replace("\"@en","\"@mul")}));
            return "VALUES ?label { "+values+" } "+
                "?song rdfs:label ?label ; wdt:P175 ?performer . ?performer (rdfs:label|skos:altLabel|wdt:P742) ?artist . "+
                "FILTER(LCASE(STR(?artist))=LCASE(STR("+Literal(Song.Lead(song.Artist))+"))) ";
        }

        internal static async Task<Hit[]> CoverIds(Song song,CancellationToken token)
        {
            string query="SELECT DISTINCT ?cover ?rank WHERE { "+SongFilter(song)+
                "{ ?song wdt:P436 ?cover . BIND(1 AS ?rank) } UNION "+
                "{ ?song wdt:P361 ?album . ?album wdt:P436 ?cover ; wdt:P175 ?performer . BIND(2 AS ?rank) } } ORDER BY ?rank LIMIT 2";
            var json=await wiki.Get("sparql?format=json&query="+Uri.EscapeDataString(query),token).ConfigureAwait(false);
            return new JavaScriptSerializer().Deserialize<Response>(json).results.bindings;
        }

        internal static string VideoQuery(Song song)
        {
            // Prefer an explicit music video relationship. The song's own ID may be an audio upload.
            return "SELECT DISTINCT ?video ?rank WHERE { "+SongFilter(song)+
                "{ ?song wdt:P6718 ?clip . ?clip wdt:P1651 ?video . BIND(1 AS ?rank) } UNION "+
                "{ ?song wdt:P31 wd:Q193977 ; wdt:P1651 ?video . BIND(2 AS ?rank) } "+
                "} ORDER BY ?rank LIMIT 5";
        }

        internal sealed class Field { public string value {get;set;} }
        internal sealed class Hit { public Field cover {get;set;} public Field video {get;set;} public Field rank {get;set;} }
        internal sealed class Results { public Hit[] bindings {get;set;} }
        internal sealed class Response { public Results results {get;set;} }

        internal static string VideoId(string json)
        {
            var rows=new JavaScriptSerializer().Deserialize<Response>(json);
            foreach(var hit in rows.results.bindings)
            {
                if(hit.video==null || !Regex.IsMatch(hit.video.value??"",@"\A[A-Za-z0-9_-]{11}\z")) continue;
                if(hit.rank!=null && (hit.rank.value=="1" || hit.rank.value=="2")) return hit.video.value;
            }
            return null;
        }

        internal static async Task<string> VideoFor(Song song,CancellationToken token)
        {
            string json=await wiki.Get("sparql?format=json&query="+Uri.EscapeDataString(VideoQuery(song)),token).ConfigureAwait(false);
            return VideoId(json);
        }

        internal static string WatchUrl(Song song,string id)
        {
            if(!String.IsNullOrEmpty(id) && Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z"))
                return "https://www.youtube.com/watch?v="+id;
            return "https://www.youtube.com/results?search_query="+Uri.EscapeDataString(song.Artist+" "+song.Title+" official music video");
        }
    }
}
