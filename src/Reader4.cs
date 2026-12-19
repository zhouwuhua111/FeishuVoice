using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using Microsoft.Win32;
using Timer=System.Windows.Forms.Timer;

sealed class Notice:Form {
    readonly Timer life=new Timer{Interval=3400};
    protected override bool ShowWithoutActivation { get{return true;} }
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}}
    public Notice(string message,int d) {
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;TopMost=true;AutoScaleMode=AutoScaleMode.None;
        var area=Screen.PrimaryScreen.WorkingArea;
        ClientSize=new Size(382*d/96,80*d/96);
        Location=new Point(area.Right-Width-18,area.Bottom-Height-18);
        BackColor=Color.FromArgb(14,49,63);
        var title=new Label{Text="飞书正文播报",ForeColor=Color.FromArgb(137,223,204),Font=new Font("Microsoft YaHei UI",9f,FontStyle.Bold)};
        title.SetBounds(17*d/96,10*d/96,340*d/96,22*d/96);Controls.Add(title);
        var text=new Label{Text=message,ForeColor=Color.White,Font=new Font("Microsoft YaHei UI",11f,FontStyle.Bold),AutoEllipsis=true,UseMnemonic=false};
        text.SetBounds(17*d/96,38*d/96,353*d/96,34*d/96);Controls.Add(text);
        life.Tick+=delegate{Close();};FormClosed+=delegate{life.Dispose();};life.Start();
    }
}
sealed class Card {
    public Panel Tile;
    public Label Title,Index,State;
    public Button Up,Down,Toggle;
}
sealed class Reader4:Form {
    readonly Color ink=Color.FromArgb(21,46,64),sub=Color.FromArgb(75,99,117),green=Color.FromArgb(0,112,96),amber=Color.FromArgb(157,75,8),paper=Color.FromArgb(244,248,250);
    readonly WindowGate gate=new WindowGate();
    readonly Dictionary<Entry,Card> cards=new Dictionary<Entry,Card>();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer timer=new Timer{Interval=180};
    readonly EventWaitHandle open=new EventWaitHandle(false,EventResetMode.AutoReset,Client.OpenEvent);
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem toggle=new ToolStripMenuItem("暂停全部"),autostart=new ToolStripMenuItem("随 Windows 登录等待飞书");
    readonly Label status,empty,playing;
    readonly Panel rows;
    readonly NumericUpDown speed;
    readonly Button pause;
    readonly CheckBox back;
    readonly int dpi;
    readonly Icon logo;
    SpeechSynthesizer voice;
    Prompt prompt;
    Entry speaker;
    Notice toast;
    HashSet<int> pids=new HashSet<int>();
    bool quitting,paused,locked,checking,opening,started,autoPanel;
    long checkAt,probeAt,noneAt=-1,delayUntil;
    int generation;
    int D(int x){return (int)Math.Round((double)x*dpi/96);}
    Label L(Control parent,string s,int x,int y,int w,int h,float size,Color color,bool bold=false){
        var l=new Label{Text=s,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,ForeColor=color,Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        l.SetBounds(D(x),D(y),D(w),D(h));parent.Controls.Add(l);return l;
    }
    Button B(Control parent,string s,int x,int y,int w,int h,bool primary=false){
        var b=new Button{Text=s,FlatStyle=FlatStyle.Flat,BackColor=primary?green:Color.White,ForeColor=primary?Color.White:ink,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderColor=primary?green:Color.FromArgb(200,216,224);b.SetBounds(D(x),D(y),D(w),D(h));parent.Controls.Add(b);return b;
    }
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    Icon DrawIcon(){
        using(var bmp=new Bitmap(32,32))using(var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var b=new SolidBrush(green))g.FillEllipse(b,0,0,32,32);
            using(var p=new Pen(Color.White,3.1f)){p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                int[] hh={3,8,5,9,3};for(int i=0;i<5;i++)g.DrawLine(p,6+5*i,16-hh[i],6+5*i,16+hh[i]);
            }
            IntPtr h=bmp.GetHicon();try{using(var ico=Icon.FromHandle(h))return (Icon)ico.Clone();}finally{DestroyIcon(h);}
        }
    }
    public Reader4(){
        using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=(int)g.DpiX;
        Text="飞书正文播报  ·  4.0";StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=paper;
        int ht=Math.Max(402,Math.Min(492,(int)((Screen.PrimaryScreen.WorkingArea.Height-60)*96f/dpi)));
        int foot=ht-138;
        ClientSize=new Size(D(690),D(ht));logo=DrawIcon();Icon=logo;
        L(this,"会话播报顺序",22,14,280,40,17,ink,true);
        pause=B(this,"暂停全部",401,17,120,39);
        var hide=B(this,"收起到托盘",530,17,137,39,true);
        hide.Click+=delegate{HidePanel();};pause.Click+=delegate{PauseAll();};
        status=L(this,"正在连接飞书",24,55,638,28,10,green,true);
        L(this,"点击上移或下移即可改序。读完当前这条，再按新顺序播报。",24,86,644,25,9.5f,sub);
        rows=new Panel{Left=D(22),Top=D(121),Width=D(650),Height=D(foot-124),AutoScroll=true};
        Controls.Add(rows);
        empty=L(rows,"用飞书打开一个新的独立聊天窗口，即可自动开始。",10,9,585,65,11,sub);
        playing=L(this,"只读他人和机器人发来的新文字，跳过系统提示和历史消息。",24,foot+4,640,30,10,ink,true);
        back=new CheckBox{Checked=true,Text="独立窗口最小化时还原并放到其他窗口后面",Left=D(25),Top=D(foot+43),Height=D(28),Width=D(386),ForeColor=ink};
        Controls.Add(back);
        L(this,"语速",444,foot+42,58,30,10,ink);
        speed=new NumericUpDown{Left=D(504),Top=D(44+foot),Width=D(90),Minimum=-3,Maximum=6,Value=1,TextAlign=HorizontalAlignment.Center};
        Controls.Add(speed);
        L(this,"关闭独立聊天就停止该会话。这里的关闭按钮只收起面板。",24,foot+77,646,24,9.5f,sub);
        L(this,"右键托盘图标可暂停、退出或更改自动启动。锁屏时停止朗读。",24,foot+103,646,25,9.5f,sub);
        var show=new ToolStripMenuItem("打开播报面板");show.Click+=delegate{ShowPanel(false);};
        toggle.Click+=delegate{PauseAll();};
        var quit=new ToolStripMenuItem("本次退出播报");quit.Click+=delegate{Quit();};
        var a=File.Exists(Client.LinkFile);
        autostart.Enabled=a;
        autostart.Click+=delegate{ToggleLogin();};
        menu.Items.AddRange(new ToolStripItem[]{show,toggle,new ToolStripSeparator(),autostart,quit});
        menu.Opening+=delegate{autostart.Checked=LoginEnabled();};
        tray.Icon=logo;tray.Text="飞书正文播报";tray.ContextMenuStrip=menu;
        tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ShowPanel(false);};
        Resize+=delegate{if(WindowState==FormWindowState.Minimized)HidePanel();};
        FormClosing+=(s,e)=>{
            if(e.CloseReason==CloseReason.UserClosing&&!quitting){e.Cancel=true;HidePanel();}
            else Cleanup();
        };
        timer.Tick+=delegate{Poll();};
    }
    bool LoginEnabled(){
        try{using(var k=Registry.CurrentUser.OpenSubKey(Client.Auto))return k!=null && string.Equals(k.GetValue(Client.Value) as string,"\""+Client.LinkFile+"\"",StringComparison.OrdinalIgnoreCase);}catch{return false;}
    }
    void ToggleLogin(){
        try{
            bool disable=LoginEnabled();
            using(var k=Registry.CurrentUser.CreateSubKey(Client.Auto)){
                if(disable)k.DeleteValue(Client.Value,false);
                else k.SetValue(Client.Value,"\""+Client.LinkFile+"\"");
            }
            if(disable)Client.Signal(Client.StopEvent);
            else Process.Start(new ProcessStartInfo(Client.LinkFile){UseShellExecute=false,CreateNoWindow=true});
            Toast(disable?"已关闭登录联动，本次播报仍可用":"已启用登录联动");
        }catch{Toast("未能更改登录联动");}
    }
    public void Start(bool show){
        var h=Handle;
        SystemEvents.SessionSwitch+=Session;SystemEvents.PowerModeChanged+=Power;
        tray.Visible=true;
        if(show)ShowPanel(false);
        timer.Start();Poll();
    }
    void ShowPanel(bool auto){
        if(locked||quitting)return;
        autoPanel=auto&&(!Visible||autoPanel);
        if(!Visible){WindowState=FormWindowState.Normal;Show();}
        if(auto) {TopMost=true;TopMost=false;}else Activate();
    }
    void HidePanel(){autoPanel=false;Hide();}
    void Toast(string message){
        if(locked||quitting)return;
        if(toast!=null&&!toast.IsDisposed)toast.Close();
        toast=new Notice(message,dpi);toast.Show();
    }
    void Power(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Suspend)SystemIdle(true);else if(e.Mode==PowerModes.Resume)SystemIdle(false);}
    void Session(object sender,SessionSwitchEventArgs e){
        if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.ConsoleDisconnect||e.Reason==SessionSwitchReason.RemoteDisconnect)SystemIdle(true);
        else if(e.Reason==SessionSwitchReason.SessionUnlock||e.Reason==SessionSwitchReason.ConsoleConnect||e.Reason==SessionSwitchReason.RemoteConnect)SystemIdle(false);
    }
    void SystemIdle(bool wait){
        if(!quitting&&IsHandleCreated)BeginInvoke((Action)delegate{
            if(wait){locked=true;ResetAll();HidePanel();if(toast!=null&&!toast.IsDisposed)toast.Close();}
            else if(locked){locked=false;delayUntil=clock.ElapsedMilliseconds+1300;}
        });
    }
    void Cleanup(){
        if(quitting)return;
        quitting=true;timer.Stop();SystemEvents.SessionSwitch-=Session;SystemEvents.PowerModeChanged-=Power;
        Cancel();if(voice!=null)voice.Dispose();
        if(toast!=null&&!toast.IsDisposed)toast.Close();
        tray.Visible=false;tray.Dispose();menu.Dispose();open.Dispose();timer.Dispose();logo.Dispose();
    }
    void Quit(){Cleanup();Application.ExitThread();}

    void Cancel(){
        prompt=null;speaker=null;
        if(voice!=null)try{voice.SpeakAsyncCancelAll();}catch{}
    }
    void ResetAll(){
        Cancel();foreach(var e in gate.Entries)e.Reset();
        playing.Text="暂停期间的消息不会补读。";Draw();
    }
    void PauseAll(){
        paused=!paused;toggle.Text=pause.Text=paused?"恢复全部":"暂停全部";
        ResetAll();if(!paused){delayUntil=clock.ElapsedMilliseconds+650;playing.Text="恢复后只读新消息。";}
    }
    void Toggle(Entry e){
        if(speaker==e)Cancel();
        e.Muted=!e.Muted;e.Reset();Draw();
    }
    void MoveEntry(Entry e,int direction){
        int i=gate.Priority.IndexOf(e),j=i+direction;
        if(i<0||j<0||j>=gate.Priority.Count)return;
        gate.Priority.RemoveAt(i);gate.Priority.Insert(j,e);Arrange();
        rows.ScrollControlIntoView(cards[e].Tile);
    }
    void AddCard(Entry e){
        var c=cards[e]=new Card();
        var tile=c.Tile=new Panel{Width=D(625),Height=D(86),BackColor=Color.White};
        rows.Controls.Add(tile);
        c.Index=L(tile,"",8,11,41,58,13,green,true);c.Index.TextAlign=ContentAlignment.MiddleCenter;
        c.Title=L(tile,e.Win.Title,56,8,315,35,12,ink,true);
        c.State=L(tile,"",56,44,558,30,9.5f,sub);
        c.Up=B(tile,"上移",380,10,68,32);c.Down=B(tile,"下移",455,10,68,32);c.Toggle=B(tile,"暂停",530,10,82,32);
        c.Up.Click+=delegate{MoveEntry(e,-1);};c.Down.Click+=delegate{MoveEntry(e,1);};c.Toggle.Click+=delegate{Toggle(e);};
        Arrange();
    }
    void Arrange(){
        int scroll=-rows.AutoScrollPosition.Y;rows.SuspendLayout();
        for(int i=0;i<gate.Priority.Count;i++){
            var e=gate.Priority[i];var c=cards[e];
            c.Tile.Left=0;c.Tile.Top=D(94*i)-scroll;
            c.Index.Text=i<10?"一二三四五六七八九十"[i].ToString():(i+1).ToString();
            c.Up.Enabled=i>0;c.Down.Enabled=i+1<gate.Priority.Count;
        }
        rows.ResumeLayout();Draw();
    }
    void Draw(){
        if(quitting)return;
        int total=gate.Priority.Count;
        empty.Visible=total==0;
        string state=locked?"已锁屏":paused?"已暂停":!gate.Ready?"正在等飞书消息页":total==0?"等待新开的独立窗口":"已接入 "+total+" 个独立窗口";
        status.Text=state;
        if(tray.Text!="飞书正文播报 · "+state)tray.Text="飞书正文播报 · "+state;
        foreach(var e in gate.Priority){
            Card c;if(!cards.TryGetValue(e,out c))continue;
            bool muted=e.Muted||paused||locked;
            c.Tile.BackColor=muted?Color.White:Color.FromArgb(227,244,240);
            c.Toggle.Text=e.Muted?"恢复":"暂停";
            c.State.ForeColor=e.Warn&&!muted?amber:muted?sub:green;
            string s=muted?"已暂停":e.Warn?e.Detail:!e.Flow.Ready?"核对最新位置中":e.Win.Mini?"窗口已最小化，可能延迟":"监听中";
            c.State.Text=s+"    新收 "+e.Flow.New+"    已播 "+e.Flow.Spoken+"    待播 "+e.Flow.Pending.Count+"    跳过 "+e.Flow.Ignored;
        }
    }
    void Removed(Entry e){
        if(!e.Confirmed)return;
        if(speaker==e)Cancel();
        if(toast!=null&&!toast.IsDisposed)toast.Close();
        if(cards.ContainsKey(e)){var c=cards[e];rows.Controls.Remove(c.Tile);c.Tile.Dispose();cards.Remove(e);}
        playing.Text="窗口已关闭，已停止该会话。";Arrange();
        if(autoPanel&&gate.Priority.Count<2)HidePanel();
    }
    void StopSession(){
        generation++;probeAt=0;Cancel();
        foreach(var e in gate.Priority.ToList()){gate.Priority.Remove(e);Removed(e);}
        gate.Restart();Draw();
    }
    async void Poll(){
        if(quitting)return;
        long now=clock.ElapsedMilliseconds;
        if(open.WaitOne(0))ShowPanel(false);
        if(now>=checkAt && !checking){
            checking=true;
            try{
                var current=await Task.Run(()=>Client.Find());
                if(quitting)return;
                if(current.Count==0){
                    if(noneAt<0){noneAt=now;StopSession();}
                    if(now-noneAt>1800){Quit();return;}
                }else{
                    noneAt=-1;
                    if(pids.Count>0&&!current.Overlaps(pids))StopSession();
                }
                pids=current;checkAt=clock.ElapsedMilliseconds+(pids.Count>0?1400:400);
            }catch{}finally{checking=false;}
        }
        if(quitting||locked||pids.Count==0)return;
        try{
            var windows=Source.Windows(pids);
            gate.Step(windows,now,Source.Activity(),pids.Contains(Source.FocusPid()),Removed);
            if(!gate.Ready && !opening && now>=probeAt){
                var main=windows.FirstOrDefault(v=>v.Main);
                if(main!=null)Probe(main);
            }
            if(!gate.Ready)return;
            foreach(var e in gate.Entries.ToArray()){
                if(!e.Candidate||e.Win.Main||e.Busy||e.Muted||paused||now<delayUntil)continue;
                if(!e.Confirmed&&now>e.RetryUntil){e.Candidate=false;continue;}
                if(e.Confirmed&&e.Win.Mini&&back.Checked&&now>=e.BackAfter){
                    Source.ToBack(e.Win);e.BackAfter=now+2300;
                }
                if(now>=e.Due)Read(e);
            }
            Next();
        }catch{status.Text="会话暂不可用，正在重试";}
    }
    async void Probe(View main){
        opening=true;int ticket=generation;
        try{
            bool ok=await Task.Run(()=>Source.ReadyMain(main));
            if(!quitting&&ticket==generation&&ok){
                gate.MarkReady(Source.Activity());Draw();
            }
        }catch{}finally{probeAt=clock.ElapsedMilliseconds+800;opening=false;}
    }
    async void Read(Entry e){
        e.Busy=true;int rev=e.Epoch;View v=e.Win;
        try{
            var snapshot=await Task.Run(()=>Source.Read(v));
            if(quitting||paused||locked||rev!=e.Epoch||!gate.Entries.Contains(e)||!Source.Matches(v))return;
            if(snapshot==null){
                if(e.Confirmed){e.Warn=true;e.Detail="未能核对会话，已暂停读取";Draw();}
                return;
            }
            if(!e.Confirmed && snapshot.Count==0 && e.RetryUntil-clock.ElapsedMilliseconds>14400)return;
            bool fresh=!e.Confirmed;
            if(fresh)gate.Accept(e);
            e.Consume(snapshot);
            if(fresh){
                AddCard(e);
                if(gate.Priority.Count==1)Toast("正在播报「"+v.Title+"」");
                else {if(toast!=null&&!toast.IsDisposed)toast.Close();ShowPanel(true);}
            }
            Draw();
        }catch{
            if(!quitting&&e.Confirmed){e.Warn=true;e.Detail="读取暂停，正在重试";Draw();}
        }finally{e.Busy=false;e.Due=clock.ElapsedMilliseconds+(e.Confirmed?420:240);}
    }
    void Next(){
        if(locked||paused||prompt!=null||quitting)return;
        var s=gate.Next();if(s==null||!Source.Matches(s.Win))return;
        try{
            if(voice==null){
                voice=new SpeechSynthesizer();
                voice.SelectVoice("Microsoft Huihui Desktop");voice.SetOutputToDefaultAudioDevice();
                voice.SpeakCompleted+=(a,b)=>{if(!quitting&&IsHandleCreated)BeginInvoke((Action)(()=>Done(b.Prompt,b.Cancelled,b.Error)));};
            }
            string text=s.Flow.Pending.Peek().Text;
            speaker=s;voice.Rate=(int)speed.Value;prompt=voice.SpeakAsync(text);
            playing.Text=DateTime.Now.ToString("HH:mm:ss")+"    正在朗读   ·   "+s.Win.Title+"   ·   "+text.Length+" 字";
        }catch{AudioError();}
    }
    void AudioError(){
        if(!paused)PauseAll();
        if(voice!=null)try{voice.Dispose();}catch{}voice=null;
        playing.Text="音频设备不可用，请检查扬声器后点恢复全部。";ShowPanel(false);
    }
    void Done(Prompt p,bool cancelled,Exception error){
        if(quitting||prompt==null||prompt!=p)return;
        var e=speaker;speaker=null;prompt=null;
        if(cancelled||error!=null){AudioError();return;}
        if(e!=null&&gate.Priority.Contains(e)&&e.Flow.Pending.Count>0){
            var l=e.Flow.Pending.Dequeue();e.Flow.Spoken++;
            playing.Text=DateTime.Now.ToString("HH:mm:ss")+"    已播完   ·   "+e.Win.Title+"   ·   "+l.Text.Length+" 字";
        }
        Draw();Next();
    }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main(string[] args){
        bool auto=args.Contains("--auto");
        using(var mutex=new Mutex(false,@"Local\FeishuVoice_XYGCK_1")){
            if(!Client.Own(mutex)){
                if(!auto&&!Client.Signal(Client.OpenEvent))MessageBox.Show("已有旧版正在运行，请先关闭旧版。","飞书正文播报");return;
            }
            SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(Client.Find().Count==0){
                if(!auto)MessageBox.Show("请先打开飞书，播报程序会随飞书启动。","飞书正文播报");return;
            }
            using(var f=new Reader4()){f.Start(!auto);Application.Run();f.Cleanup();}
            mutex.ReleaseMutex();
        }
    }
}
