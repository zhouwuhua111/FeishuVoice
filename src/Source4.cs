using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Automation;

sealed class View {
    public string Title;
    public bool Main,Mini;
    public IntPtr Handle;
    public int Pid;
    public string Doc {get{return Main?"messenger-chat":"app-chat-window-v2";}}
}
static class Source {
    delegate bool EnumProc(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    // This is available for an active independent chat only, with background mode enabled.
    public static bool ToBack(View v){
        if(v.Main || !v.Mini || !IsIconic(v.Handle) || !Matches(v))return false;
        if(!ShowWindowAsync(v.Handle,4))return false;
        return SetWindowPos(v.Handle,new IntPtr(1),0,0,0,0,0x4213);
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder title,int len);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    static string Caption(IntPtr h){var b=new StringBuilder(512);GetWindowText(h,b,512);return b.ToString();}
    public static bool Installed(string p){return Client.Installed(p);}
    public static bool Matches(View v) {
        int pid;GetWindowThreadProcessId(v.Handle,out pid);
        return pid==v.Pid && IsWindowVisible(v.Handle) && Caption(v.Handle)==(v.Main?"飞书":v.Title);
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint cb, stamp;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    public static uint Activity() {
        LastInput li=new LastInput{cb=8};
        return GetLastInputInfo(ref li)?li.stamp:0;
    }
    public static int FocusPid(){int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);return pid;}
    public static List<View> Windows(HashSet<int> pids){
        List<View> result=new List<View>();
        EnumWindows(delegate(IntPtr h,IntPtr _){
            if(!IsWindowVisible(h))return true;
            int pid;GetWindowThreadProcessId(h,out pid);
            if(!pids.Contains(pid))return true;
            string s=Caption(h);
            if(!string.IsNullOrWhiteSpace(s))result.Add(new View{Title=s,Pid=pid,Handle=h,Main=s=="飞书",Mini=IsIconic(h)});
            return true;
        },IntPtr.Zero);
        return result;
    }
    static AutomationElement Doc(View v) {
        var root=AutomationElement.FromHandle(v.Handle);
        using(Cache().Activate())return root.FindFirst(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new PropertyCondition(AutomationElement.NameProperty,v.Doc)));
    }
    static CacheRequest Cache(){
        var q=new CacheRequest{TreeScope=TreeScope.Subtree,TreeFilter=Automation.RawViewCondition,AutomationElementMode=AutomationElementMode.None};
        q.Add(AutomationElement.NameProperty);q.Add(AutomationElement.AutomationIdProperty);
        q.Add(AutomationElement.ClassNameProperty);q.Add(AutomationElement.ControlTypeProperty);
        return q;
    }
    static Node Convert(AutomationElement e,int depth=0){
        var a=e.Cached;
        var n=new Node{Css=a.ClassName??"",Id=a.AutomationId??"",Text=a.ControlType==ControlType.Text?a.Name??"":""};
        if(depth>=80)return n;
        var kids=e.CachedChildren;
        if(kids!=null)foreach(AutomationElement k in kids)n.Kids.Add(Convert(k,depth+1));
        return n;
    }
    static string Title(Node head){
        return head.All().Select(x=>x.Text).FirstOrDefault(s=>!string.IsNullOrWhiteSpace(s));
    }
    static AutomationElement Head(AutomationElement el){
        if((" "+el.Cached.ClassName+" ").Contains(" chatNewWindow_headerMain "))return el;
        var kids=el.CachedChildren;
        if(kids!=null)foreach(AutomationElement k in kids){var h=Head(k);if(h!=null)return h;}
        return null;
    }
    public static List<Line> Read(View v) {
        if(v.Main||!Matches(v))return null;
        var doc=Doc(v);
        if(doc==null)return null;
        var head=Head(doc);
        if(head==null||Title(Convert(head))!=v.Title||!Matches(v))return null;
        var chat=Convert(doc).All().FirstOrDefault(n=>n.Is("chatContainer"));
        if(chat==null)return null;
        var rows=chat.All().Where(n=>n.Is("js-message-item")).Select(Rules.Extract).Where(x=>x!=null).ToList();
        return Matches(v)?rows:null;
    }
    public static bool ReadyMain(View v) {
        try{
            if(!v.Main||!Matches(v))return false;
            var root=AutomationElement.FromHandle(v.Handle);
            return root.FindFirst(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
                new PropertyCondition(AutomationElement.NameProperty,"messenger")))!=null;
        }catch{return false;}
    }
}
