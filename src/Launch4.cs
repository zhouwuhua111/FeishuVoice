using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

static class Client {
    public const string OpenEvent=@"Local\FeishuVoicePanel4", StopEvent=@"Local\FeishuVoiceStopLink4";
    public const string Auto=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string Value="FeishuVoiceLink";
    public static readonly string Base=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Install=Path.Combine(Base,"FeishuVoice");
    public static readonly string LinkFile=Path.Combine(Install,"FeishuVoiceLink.exe");
    public static bool Installed(string path) {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))return false;
        var exe=new FileInfo(path);var dir=exe.Directory;
        var home=Path.Combine(Base,"Feishu");
        if(!exe.Name.Equals("Feishu.exe",StringComparison.OrdinalIgnoreCase)||dir==null)return false;
        if(dir.FullName.Equals(home,StringComparison.OrdinalIgnoreCase))return true;
        return dir.Parent!=null && dir.Parent.FullName.Equals(home,StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(dir.Name,@"(?i)^app(?:[.-][0-9][a-zA-Z0-9.-]*)?$");
    }
    static readonly int Session=Process.GetCurrentProcess().SessionId;
    public static HashSet<int> Find(){
        var ids=new HashSet<int>();
        foreach(var p in Process.GetProcessesByName("Feishu")){
            using(p){try{if(p.SessionId==Session&&Installed(p.MainModule.FileName))ids.Add(p.Id);}catch{}}
        }
        return ids;
    }
    public static bool Signal(string key) {
        try{using(var ev=EventWaitHandle.OpenExisting(key))return ev.Set();}catch{return false;}
    }
    public static bool Own(Mutex m){try{return m.WaitOne(0);}catch(AbandonedMutexException){return true;}}
}
#if LINK
// The login helper has no UI, speech, keyboard, window, chat or network APIs.
static class Link {
    static void Main(){
        using(var m=new Mutex(false,@"Local\FeishuVoiceLink4")){
            if(!Client.Own(m))return;
            using(var end=new EventWaitHandle(false,EventResetMode.AutoReset,Client.StopEvent)){
                var last=new HashSet<int>();
                int failures=0;
                Process running=null;
                do{
                    try{
                        var ids=Client.Find();
                        if(ids.Count==0) {last.Clear();failures=0;}
                        else {
                            if(!ids.Overlaps(last))failures=0;
                            else if(running!=null&&running.HasExited&&running.ExitCode!=0&&failures<3){failures++;last.Clear();}
                            if(!ids.Overlaps(last)){
                                if(running!=null)running.Dispose();
                                string reader=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"FeishuVoice.exe");
                                running=Process.Start(new ProcessStartInfo(reader,"--auto"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory});
                            }
                            last=ids;
                        }
                    }catch{}
                }while(!end.WaitOne(last.Count==0?1200:2400));
                if(running!=null)running.Dispose();
            }
            m.ReleaseMutex();
        }
    }
}
#endif
