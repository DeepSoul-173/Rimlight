using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Rimlight
{
    internal sealed partial class Lyrics
    {
        internal sealed class Cue
        {
            internal double Start;
            internal string Text;
        }
        readonly Dictionary<double,List<Cue>> wordMap=new Dictionary<double,List<Cue>>();
        internal bool HasWords { get { return wordMap.Count>0; } }

        // Read only the timing and text fields of block-style Lyricsfile lines and words.
        // Unexpected YAML stays on the normal synchronized-LRC path.
        internal void AddWordTimings(string yaml)
        {
            if(String.IsNullOrEmpty(yaml) || yaml.Length>1000000) return;
            var rows=new Dictionary<int,List<Cue>>();
            var pattern=new Regex(@"^( *)(- +)?(text|start_ms|words): *(.*)$");
            bool inside=false;
            int level=-1;
            Cue word=null;
            int start=-1;
            var items=new List<Cue>();
            foreach(string raw in yaml.Split('\n'))
            {
                string row=raw.TrimEnd();
                if(row=="lines:") { inside=true; continue; }
                if(!inside || row.Length==0) continue;
                if(!row.StartsWith(" ") && !row.StartsWith("-")) break;
                Match m=pattern.Match(row);
                if(!m.Success) continue;
                int indent=m.Groups[1].Length;
                if(m.Groups[2].Success)
                {
                    if(level<0) level=indent;
                    if(level==indent)
                    {
                        if(start>=0 && items.Count>0) rows[start]=items;
                        items=new List<Cue>(); word=null; start=-1;
                    }
                    else
                    {
                        word=new Cue {Start=-1}; items.Add(word);
                    }
                }
                string field=m.Groups[3].Value, value=m.Groups[4].Value;
                int ms;
                if(field=="start_ms" && Int32.TryParse(value,out ms))
                {
                    if(word==null) start=ms;
                    else word.Start=ms/1000.0;
                }
                if(field=="text" && word!=null)
                {
                    if(value.StartsWith("'") && value.EndsWith("'") && value.Length>=2)
                        value=value.Substring(1,value.Length-2).Replace("''","'");
                    else if(value.StartsWith("\""))
                    {
                        try { value=new JavaScriptSerializer().Deserialize<string>(value); }
                        catch(Exception) { value=""; }
                    }
                    word.Text=value;
                }
            }
            if(start>=0 && items.Count>0) rows[start]=items;
            foreach(var line in Lines)
            {
                int key=(int)Math.Round(line.Key*1000);
                List<Cue> list;
                if(!rows.TryGetValue(key,out list))
                {
                    int found=-1;
                    for(int j=1;j<=10 && found<0;j++)
                        if(rows.ContainsKey(key+j)) found=key+j;
                        else if(rows.ContainsKey(key-j)) found=key-j;
                    if(found<0) continue;
                    list=rows[found];
                }
                if(list.Count>300 || list.Any(c=>c.Start<0 || String.IsNullOrEmpty(c.Text))) continue;
                string joined=String.Concat(list.Select(c=>c.Text));
                if(joined.Trim()!=line.Value.Trim()) continue;
                wordMap[line.Key]=list;
            }
        }

        internal List<Cue> WordsAt(int index,out bool exact)
        {
            exact=false;
            var list=new List<Cue>();
            if(index<0 || index>=Lines.Count) return list;
            double begin=Lines[index].Key;
            List<Cue> timed;
            if(wordMap.TryGetValue(begin,out timed)) { exact=true; return timed; }
            double length=index+1<Lines.Count ? Math.Min(9,Lines[index+1].Key-begin) : 4;
            var parts=Regex.Matches(At(index),@"\S+\s*");
            double weights=0;
            foreach(Match part in parts) weights+=Math.Sqrt(part.Length);
            double clock=begin;
            foreach(Match part in parts)
            {
                list.Add(new Cue { Text=part.Value,Start=clock });
                clock+=length*Math.Sqrt(part.Length)/weights;
            }
            return list;
        }
    }
}
