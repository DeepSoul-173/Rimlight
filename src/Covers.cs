using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace Rimlight
{
    internal static class Covers
    {
        static readonly Endpoint music=new Endpoint("https://musicbrainz.org/",1100);
        static readonly HttpClient images=new HttpClient(new HttpClientHandler { UseCookies=false,AllowAutoRedirect=false })
            { Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=2000000 };

        // The recording search returns nested artist credits and release groups.
        static IEnumerable<Dictionary<string,object>> Rows(Dictionary<string,object> row,string key)
        {
            object value;
            if(!row.TryGetValue(key,out value) || !(value is System.Collections.IList)) yield break;
            foreach(var item in ((System.Collections.IList)value).OfType<Dictionary<string,object>>()) yield return item;
        }
        static string Field(Dictionary<string,object> row,string key)
        {
            object value;
            return row.TryGetValue(key,out value) ? Convert.ToString(value) : "";
        }
        internal static IEnumerable<Guid> Candidates(Song song,string json)
        {
            var root=new JavaScriptSerializer { MaxJsonLength=3000000 }.Deserialize<Dictionary<string,object>>(json);
            var matches=new Dictionary<Guid,double>();
            var lead=Song.Normalize(Song.Lead(song.Artist));
            var title=Song.Normalize(song.Title);
            foreach(var track in Rows(root,"recordings"))
            {
                if(title.Length==0 || lead.Length==0 || Song.Normalize(Field(track,"title"))!=title ||
                    !Rows(track,"artist-credit").Any(c=>Song.Normalize(Field(c,"name"))==lead)) continue;
                int ms;
                double delta=Int32.TryParse(Field(track,"length"),out ms) && song.Seconds>0 ?
                    Math.Abs(song.Seconds-ms*.001) : 5;
                if(delta>12) continue;
                foreach(var release in Rows(track,"releases"))
                {
                    object value;
                    if(Field(release,"status")!="Official" || !release.TryGetValue("release-group",out value)) continue;
                    var group=value as Dictionary<string,object>;
                    Guid id;
                    if(group==null || !Guid.TryParseExact(Field(group,"id"),"D",out id)) continue;
                    string type=Field(group,"primary-type");
                    if(type!="Album" && type!="Single" && type!="EP") continue;
                    object secondary;
                    if(group.TryGetValue("secondary-types",out secondary) && secondary is System.Collections.IList && ((System.Collections.IList)secondary).Count>0) continue;
                    double score=delta-(type=="Single" && Song.Normalize(Field(group,"title"))==title ? 6 : 0);
                    if(!matches.ContainsKey(id) || score<matches[id]) matches[id]=score;
                }
            }
            return matches.OrderBy(m=>m.Value).Select(m=>m.Key).Take(2);
        }

        internal static bool Archive(Uri uri)
        {
            return uri.Scheme=="https" && uri.IsDefaultPort && uri.UserInfo=="" &&
                (uri.Host=="coverartarchive.org" || uri.Host=="archive.org" || uri.Host.EndsWith(".archive.org",StringComparison.OrdinalIgnoreCase));
        }

        internal static async Task<BitmapImage> Front(Guid id,CancellationToken token)
        {
            try
            {
                var large=await RequestFront(id,1200,token).ConfigureAwait(false);
                if(large!=null) return large;
            }
            catch(Exception) { token.ThrowIfCancellationRequested(); }
            return await RequestFront(id,500,token).ConfigureAwait(false);
        }

        static async Task<BitmapImage> RequestFront(Guid id,int size,CancellationToken token)
        {
            var url=new Uri("https://coverartarchive.org/release-group/"+id+"/front-"+size);
            for(int hop=0;hop<5 && Archive(url);hop++)
            {
                using(var request=new HttpRequestMessage(HttpMethod.Get,url))
                {
                    request.Headers.UserAgent.ParseAdd(Endpoint.Agent);
                    using(var response=await images.SendAsync(request,token).ConfigureAwait(false))
                    {
                        if((int)response.StatusCode>=300 && (int)response.StatusCode<400 && response.Headers.Location!=null)
                        {
                            url=new Uri(url,response.Headers.Location);
                            continue;
                        }
                        if(!response.IsSuccessStatusCode) return null;
                        var type=response.Content.Headers.ContentType;
                        if(type==null || !type.MediaType.StartsWith("image/",StringComparison.OrdinalIgnoreCase)) return null;
                        var bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        return Media.Decode(bytes);
                    }
                }
            }
            return null;
        }

        static string Quote(string value) { return "\""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\""; }
        internal static async Task<BitmapImage> Find(Song track,CancellationToken token)
        {
            var tried=new HashSet<Guid>();
            try
            {
                foreach(var row in await Online.CoverIds(track,token).ConfigureAwait(false))
                {
                    Guid group;
                    if(row.cover==null || !Guid.TryParseExact(row.cover.value,"D",out group) || !tried.Add(group)) continue;
                    var image=await Front(group,token).ConfigureAwait(false);
                    if(image!=null) return image;
                }
            }
            catch(Exception) { token.ThrowIfCancellationRequested(); }
            string query="recording:"+Quote(track.Title)+" AND artist:"+Quote(Song.Lead(track.Artist));
            string json=await music.Get("ws/2/recording?query="+Uri.EscapeDataString(query)+"&limit=10&fmt=json",token).ConfigureAwait(false);
            foreach(var id in Candidates(track,json))
            {
                if(!tried.Add(id)) continue;
                var cover=await Front(id,token).ConfigureAwait(false);
                if(cover!=null) return cover;
            }
            return null;
        }
    }
}
