using System;
using System.Linq;
using System.Collections.Generic;

// Native handles are scoped to the Feishu process and re-evaluated after they close.
// Only window birth after messenger readiness and recent foreground interaction can arm a reader.
sealed class Entry {
    public View Win;
    public bool Candidate,Confirmed,Muted,Busy,Warn;
    public long Order,Due,RetryUntil,BackAfter;
    public int Epoch;
    public string Detail="正在读取最新位置";
    public Flow Flow=new Flow();
    public void Reset(){Epoch++;Flow.Reset();}
    public void Consume(List<Line> rows){
        Warn=false;
        if(!Flow.Ready)Flow.Seed(rows);else Flow.TakeBatch(new[]{rows},rows);
        Detail="监听中";
    }
}
sealed class WindowGate {
    public readonly List<Entry> Entries=new List<Entry>();
    public readonly List<Entry> Priority=new List<Entry>();
    long serial;
    uint lastActivity;
    long interaction=-10000;
    public bool Ready;
    bool init;
    public void MarkReady(uint input){Ready=true;lastActivity=input;interaction=-10000;}
    public void Restart(){Ready=false;init=false;interaction=-10000;Entries.Clear();Priority.Clear();}
    public void Step(IList<View> windows,long now,uint stamp,bool foreground,Action<Entry> removed){
        if(Ready && stamp!=lastActivity && stamp!=0 && foreground)interaction=now;
        lastActivity=stamp;
        foreach(var e in Entries.ToArray()){
            var w=windows.FirstOrDefault(x=>x.Handle==e.Win.Handle&&x.Pid==e.Win.Pid);
            if(w==null || (w.Title!=e.Win.Title&&e.Confirmed)){
                Entries.Remove(e);Priority.Remove(e);e.Reset();removed(e);
            }else if(!e.Confirmed||e.Win.Title==w.Title)e.Win=w;
        }
        // EnumWindows delivers front-to-back; reverse when two windows arrive within one tick.
        foreach(var w in windows.Reverse()){
            if(Entries.Any(e=>e.Win.Handle==w.Handle&&e.Win.Pid==w.Pid))continue;
            var active=init && Ready && now-interaction<=2400;
            Entries.Add(new Entry{Win=w,Order=++serial,Candidate=active,RetryUntil=now+16000});
        }
        init=true;
    }
    public void Accept(Entry e){
        if(e.Confirmed||!Entries.Contains(e)||!e.Candidate)return;
        e.Confirmed=true;
        int pos=Priority.FindIndex(s=>s.Order>e.Order);
        if(pos<0)Priority.Add(e);else Priority.Insert(pos,e);
    }
    public Entry Next(){
        return Priority.FirstOrDefault(e=>!e.Muted&&!e.Warn&&e.Flow.Pending.Count!=0);
    }
}
