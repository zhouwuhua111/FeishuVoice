using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;

enum Kind { Incoming, Forward, SystemNote, Mine, Other }
sealed class Line {
    public decimal Key;
    public Kind Kind;
    public string Text;
    public bool Speak {get{return (Kind==Kind.Incoming||Kind==Kind.Forward)&&!string.IsNullOrWhiteSpace(Text);}}
}
sealed class Node {
    public string Css="",Text="",Id="";
    public List<Node> Kids=new List<Node>();
    public bool Is(string word) {return (" "+Css+" ").Contains(" "+word+" ");}
    public IEnumerable<Node> All() {
        yield return this;
        foreach(var c in Kids)foreach(var e in c.All())yield return e;
    }
}
static class Rules {
    static void Body(Node n,bool card,bool inside,bool left,StringBuilder text) {
        if(n.Is("message-info")||n.Is("message-left")||n.Is("message-section-right")||n.Is("quote_reply_title")||
            n.Is("referencePreviewTitle__wrapper")||n.Is("universal-card-header__text-title")||
            n.Is("js-message-item")||n.Is("message-reaction")||n.Is("system-text-background"))return;
        left=left||n.Is("message-section-left");
        bool start=left && !inside && (card ? n.Is("universal-card-markdown__children_wrapper")||n.Is("universal-card-plain-text") : n.Is("richTextContainer"));
        if(start && text.Length>0)text.Append('\n');
        inside=inside||start;
        if(inside && n.Text.Length!=0)text.Append(n.Text);
        foreach(var c in n.Kids)Body(c,card,inside,left,text);
    }
    public static Line Extract(Node n){
        decimal id;
        if(!n.Is("js-message-item") || !Regex.IsMatch(n.Id,@"^[0-9]{16,22}$") || !decimal.TryParse(n.Id,NumberStyles.None,CultureInfo.InvariantCulture,out id))return null;
        var r=new Line{Key=id,Kind=Kind.Other,Text=""};
        if(n.Is("system-text-background")||n.Is("system-message")||!n.Is("message-item")){r.Kind=Kind.SystemNote;return r;}
        if(n.Is("message-self")){r.Kind=Kind.Mine;return r;}
        if(!n.Is("message-not-self"))return r;
        bool card=n.Is("text-card-message") && n.Is("card-message");
        if(!card&&!n.Is("text-message")&&!n.Is("post-message")&&!n.Is("rich-text-message"))return r;
        var b=new StringBuilder();
        foreach(var k in n.Kids) Body(k,card,false,false,b);
        r.Text=Regex.Replace(b.ToString(),@"[\u200b\ufeff]","").Trim();
        if(r.Text.Length>0) r.Kind=card?Kind.Forward:Kind.Incoming;
        return r;
    }
}
sealed class Flow {
    decimal baseline;
    HashSet<decimal> seen=new HashSet<decimal>();
    public readonly Queue<Line> Pending=new Queue<Line>();
    readonly HashSet<decimal> skipped=new HashSet<decimal>();
    readonly HashSet<decimal> tails=new HashSet<decimal>();
    public int Ignored{get{return skipped.Count;}}
    public int New,Spoken;
    public bool Ready;
    public void Reset(){baseline=0;Ready=false;New=Spoken=0;Pending.Clear();seen.Clear();skipped.Clear();tails.Clear();}
    public void Seed(IEnumerable<Line> all) {
        foreach(var e in all)seen.Add(e.Key);
        baseline=all.Select(x=>x.Key).DefaultIfEmpty(0).Max();Ready=true;
        if(all.Any())tails.Add(all.Last().Key);
    }
    public void TakeBatch(List<Line>[] views, List<Line> lines){
        var appended=new HashSet<decimal>();
        foreach(var v in views){
            int i=v.FindLastIndex(e=>tails.Contains(e.Key));
            if(i>=0)foreach(var e in v.Skip(i+1))appended.Add(e.Key);
        }
        foreach(var e in lines){
            if(!Ready||seen.Contains(e.Key)||(e.Key<=baseline&&!appended.Contains(e.Key)))continue;
            if(!e.Speak){skipped.Add(e.Key);continue;}
            skipped.Remove(e.Key);seen.Add(e.Key);
            Pending.Enqueue(e);New++;
        }
        foreach(var v in views)if(v.Count>0)tails.Add(v.Last().Key);
    }
    public void Take(IEnumerable<Line> lines) {
        // Never compare message text or embedded timestamps. Two windows can expose the same event.
        foreach(var e in lines.OrderBy(x=>x.Key)){
            if(!Ready||e.Key<=baseline||!e.Speak||!seen.Add(e.Key))continue;
            Pending.Enqueue(e);New++;
        }
    }
    public static Flow Next(IEnumerable<Flow> priority){return priority.FirstOrDefault(q=>q.Pending.Count!=0);}
}
