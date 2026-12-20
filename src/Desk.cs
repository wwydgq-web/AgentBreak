using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace AgentBreak {
 internal sealed class Shortcuts : NativeWindow,IDisposable {
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,int mods,int key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    readonly Action dismiss;
    bool active;
    public Shortcuts(Action onDismiss) {dismiss=onDismiss; CreateHandle(new CreateParams(){Parent=new IntPtr(-3)});}
    public void Set(bool on){
        if(active==on)return;
        if(on)active=RegisterHotKey(Handle,1,0x4005,(int)Keys.Q);
        else {UnregisterHotKey(Handle,1);active=false;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312){dismiss();return;}
        base.WndProc(ref m);
    }
    public void Dispose(){Set(false);DestroyHandle();}
 }
 internal sealed class Desk : ApplicationContext {
    readonly Control ui=new Control();
    readonly NotifyIcon tray;
    readonly ToolStripMenuItem pause;
    readonly ContextMenuStrip menu;
    readonly Timer timer=new Timer();
    readonly Shortcuts keys;
    readonly Tasks tasks=new Tasks();
    Options cfg;
    MonitorSet monitor;
    PanelForm panel;
    Viewer viewer;
    bool preview,stopped;
    int generation;
    DateTime nextCheck;
    string lastError;
    public Desk(){
        var h=ui.Handle;
        cfg=Options.Load();
        keys=new Shortcuts(delegate{CloseVideo(null);});
        var actions=new TrayMenu(Settings,delegate{
            cfg.Enabled=!cfg.Enabled;
            if(cfg.Enabled&&!cfg.Sources.Any(x=>x))cfg.Sources=new[]{true,true,true};
            cfg.Save();Reset();
            if(panel!=null)panel.Close();
        },delegate{CloseVideo(null);},ExitThread);
        menu=actions;pause=actions.Pause;
        tray=new NotifyIcon{Icon=Program.Icon,Text="AgentBreak",ContextMenuStrip=menu,Visible=true};
        tray.DoubleClick+=delegate{Settings();};
        timer.Interval=220;
        timer.Tick+=delegate{Tick();};
    }
    public void Start(bool quiet){Reset();if(!quiet)Settings();}
#if TEST
    internal void TestStart(string home){
        monitor=new MonitorSet(home,cfg.Sources,batch=>Post(delegate{Accept(batch);}),Console.WriteLine);
    }
    internal Viewer Current { get{return viewer;} }
    internal int Pending { get{return tasks.Jobs.Count;} }
#endif
    public void Post(Action run){
        if(stopped)return;
        try{ui.BeginInvoke((Action)delegate{if(!stopped)run();});}catch(InvalidOperationException){}
    }
    void Reset(){
        ++generation;
        if(monitor!=null){monitor.Dispose();monitor=null;}
        lastError=null;
        CloseVideo(null);tasks.Clear();timer.Stop();
        int current=generation;
        if(cfg.Enabled){
            monitor=new MonitorSet(Program.Home,cfg.Sources,
                list=>Post(delegate{if(current==generation)Accept(list);}),
                err=>Post(delegate{if(current==generation){lastError=err;Status();}}));
        }
        Status();
    }
    public void Settings(){
        if(panel==null || panel.IsDisposed){
            panel=new PanelForm(cfg);
            panel.FormClosed+=delegate{panel=null;};
            panel.TrySite=delegate(bool bili){
                if(viewer!=null){Windows.Focus(viewer.Handle);return;}
                Open(bili,true);
            };
            panel.Commit=delegate(Options next){
                bool changed=cfg.Enabled!=next.Enabled||!cfg.Sources.SequenceEqual(next.Sources)||lastError!=null;
                try{next.Save();}catch(IOException){MessageBox.Show("设置保存失败，请检查本地目录。");return;}
                cfg=next;
                if(changed)Reset();
                else if(!tasks.Opened&&!tasks.Suppressed&&tasks.Jobs.Count!=0)tasks.Due=tasks.Jobs.Values.Min(j=>j.Since).AddSeconds(cfg.Delay);
                panel.Close();
            };
            Status();panel.Show();
        } else {panel.WindowState=FormWindowState.Normal;panel.Activate();}
        Windows.Focus(panel.Handle);
    }
    void Status(){
        int watched=monitor==null?0:monitor.Watching.Count(x=>x);
        int n=tasks.Jobs.Count;
        string msg=!cfg.Enabled?"监听已暂停":lastError!=null?"监听异常":watched==0?"未找到记录":n==0?"正在监听 "+watched+" 个应用":n+" 个任务运行中";
        tray.Text="AgentBreak · "+(lastError??msg);
        pause.Text=cfg.Enabled?"暂停监听":"恢复监听";
        if(panel!=null)panel.State(msg,cfg.Enabled&&watched>0&&lastError==null);
    }
    void Accept(List<Signal> batch){
        foreach(var item in batch){
            if(item.What==Change.Start){
                tasks.Start(item,Windows.Find(item.Source,IntPtr.Zero),DateTime.UtcNow,cfg.Delay);
            }else{
                var target=tasks.Finish(item,cfg.All);
                if(target!=null)CloseVideo(target);
            }
        }
        Status();
        if(tasks.Jobs.Count!=0){timer.Start();Tick();}else timer.Stop();
    }
    void Tick(){
        DateTime now=DateTime.UtcNow;
        if(tasks.Due.HasValue&&now>=tasks.Due.Value){
            var front=Windows.GetForegroundWindow();
            Agent? type=Windows.Identify(front);
            bool safe=type.HasValue&&tasks.Jobs.Values.Any(j=>j.Source==type.Value)&&viewer==null;
            if(tasks.TryOpen(now,safe))Open(cfg.Bili,false);
        }
        if(now>=nextCheck){
            nextCheck=now.AddSeconds(5);
            foreach(var job in tasks.Jobs.Values.ToArray()){
                job.Window=Windows.Find(job.Source,job.Window);
                if(job.Window==IntPtr.Zero)job.Misses++;else job.Misses=0;
                if(job.Misses>=3||now-job.Since>TimeSpan.FromHours(8)){
                    tasks.Jobs.Remove(job.Id);
                    if(tasks.Jobs.Count==0){if(!preview)CloseVideo(null);tasks.Dismiss();timer.Stop();}
                    Status();
                }
            }
        }
    }
    void Open(bool bili,bool isTest){
        preview=isTest;
#if TEST
        var v=new Viewer(bili,"<!doctype html><title>Break</title>Test");
        v.Location=new Point(-4600,-3700);v.ShowInTaskbar=false;
#else
        var v=new Viewer(bili,null);
#endif
        viewer=v;
        v.FormClosed+=delegate{
            keys.Set(false);
            if(!preview)tasks.Dismiss();
            viewer=null;preview=false;
        };
        v.TopMost=true;
        v.Show();
        v.TopMost=false;
        v.Activate();keys.Set(true);
    }
    void CloseVideo(Job job){
        if(viewer==null)return;
        bool foreground=Windows.GetForegroundWindow()==viewer.Handle||viewer.ContainsFocus;
        if(foreground&&job!=null){
            IntPtr target=Windows.Find(job.Source,job.Window);
            if(!Windows.Focus(target)){
                tray.ShowBalloonTip(2500,"AgentBreak",job.Source+" 已结束或需要你的操作",ToolTipIcon.Info);
            }
        }
        if(viewer!=null)viewer.Close();
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!stopped){
            stopped=true;
            if(monitor!=null)monitor.Dispose();
            timer.Dispose();CloseVideo(null);keys.Dispose();
            if(panel!=null)panel.Dispose();
            tray.Visible=false;tray.Dispose();menu.Dispose();ui.Dispose();
        }
        base.Dispose(disposing);
    }
 }
}
