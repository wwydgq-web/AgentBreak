using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.Runtime.InteropServices;

namespace AgentBreak {
 internal static class Tests {
    static int count;
    public static Dictionary<IntPtr,Agent> FakeWindows;
    static void Check(bool ok,string name) {
        if(!ok)throw new Exception("FAILED "+name);
        Console.WriteLine("PASS "+name);count++;
    }
    static readonly DateTime Now=DateTime.UtcNow;
    static Signal Open(Agent a,string id){return new Signal(a,id,Change.Start);}
    static Signal End(Agent a,string id){return new Signal(a,id,Change.End);}
    static void Rules(){
        foreach(bool all in new[]{true,false}){
            var tasks=new Tasks();
            tasks.Start(Open(Agent.Codex,"1"),new IntPtr(10),Now,5);
            tasks.Start(Open(Agent.DSH,"1"),new IntPtr(20),Now.AddSeconds(1),5);
            tasks.Start(Open(Agent.WorkBuddy,"2"),new IntPtr(30),Now.AddSeconds(2),5);
            tasks.Start(Open(Agent.Codex,"1"),IntPtr.Zero,Now,1);
            Check(tasks.Jobs.Count==3&&!tasks.TryOpen(Now.AddSeconds(4),true),"dedup & delay");
            Check(tasks.TryOpen(Now.AddSeconds(5),true)&&!tasks.TryOpen(Now.AddSeconds(7),true),"one window");
            Check(tasks.Finish(End(Agent.Codex,"unknown"),all)==null&&tasks.Opened,"unpaired stop");
            var first=tasks.Finish(End(Agent.WorkBuddy,"2"),all);
            Check(all?first==null&&tasks.Opened:first!=null&&first.Window.ToInt32()==30&&!tasks.Opened,"first completion all="+all);
            Check(tasks.Finish(End(Agent.DSH,"1"),all)==null,"middle completion");
            var last=tasks.Finish(End(Agent.Codex,"1"),all);
            Check(all?last!=null&&last.Window.ToInt32()==10:last==null,"last completion all="+all);
        }
        var t=new Tasks();
        t.Start(Open(Agent.Codex,"a"),IntPtr.Zero,Now,5);
        t.Finish(End(Agent.Codex,"a"),true);
        Check(!t.TryOpen(Now.AddSeconds(10),true),"short job");
        t.Start(Open(Agent.Codex,"a"),IntPtr.Zero,Now,0);
        Check(!t.TryOpen(Now,false)&&!t.TryOpen(Now.AddMinutes(1),true),"other foreground app");
        t.Clear();
        t.Start(Open(Agent.Codex,"a"),IntPtr.Zero,Now,0);
        t.TryOpen(Now,true);t.Dismiss();
        t.Start(Open(Agent.Codex,"b"),IntPtr.Zero,Now,0);
        Check(!t.TryOpen(Now,true),"manual close");
        t.Clear();t.Start(Open(Agent.DSH,"a"),IntPtr.Zero,Now,0);t.TryOpen(Now,true);
        Check(t.Finish(new Signal(Agent.DSH,"a",Change.Attention),true)!=null&&!t.Opened&&t.Jobs.Count==1,"DSH approval");
    }
    static readonly Encoding Utf8=new UTF8Encoding(false);
    static string Line(string kind){return "{\"timestamp\":\"2026-12-14\",\"ordinal\":1,\"type\":\"event_msg\",\"payload\":{\"type\":\""+kind+"\"}}\n";}
    [DllImport("libzstd.dll")] static extern ulong ZSTD_compress(byte[] dst,ulong dstSize,byte[] src,ulong srcSize,int level);
    static byte[] Pack(string s) {
        var bytes=Utf8.GetBytes(s);var result=new byte[bytes.Length+2048];
        var size=ZSTD_compress(result,(ulong)result.Length,bytes,(ulong)bytes.Length,2);
        return result.Take(checked((int)size)).ToArray();
    }
    static void Write(string path,byte[] data){
        using(var file=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite))file.Write(data,0,data.Length);
    }
    static void Watch(string temp){
        var dirs=MonitorSet.Locations(temp);foreach(var d in dirs)Directory.CreateDirectory(d);
        string codex=Path.Combine(dirs[0],"rollout-test.jsonl");
        string dsh=Path.Combine(dirs[1],"session.v4.jsonl.zstd");
        string wb=Path.Combine(dirs[2],"trace_demo.jsonl");
        string child=Path.Combine(dirs[0],"rollout-child.jsonl");
        File.WriteAllText(codex,Line("task_started")+Line("task_complete"),Utf8);
        File.WriteAllText(child,"{\"type\":\"session_meta\",\"payload\":{\"source\":{\"subagent\":{}}}}\n",Utf8);
        Write(dsh,Pack("{\"type\":\"session\",\"delegationDepth\":0}\n"));
        var signals=new List<Signal>();
        var errors=new List<string>();
        using(var mon=new MonitorSet(temp,new []{true,true,true},l=>{lock(signals)signals.AddRange(l);},errors.Add)){
            Check(mon.Watching.All(x=>x),"all directories monitored");
            File.AppendAllText(child,Line("task_started"),Utf8);
            var first=Line("task_started");
            File.AppendAllText(codex,first.Substring(0,27),Utf8);
            var frame=Pack("{\"type\":\"turn/start\",\"seq\":1}\n");
            Write(dsh,frame.Take(7).ToArray());
            File.WriteAllText(wb,"{\"type\":\"span_start\",\"span\":{\"traceId\":\"x\",\"spanId\":\"s\",\"parentId\":null,\"name\":\"terminalTitleGenerator\",\"type\":\"agent\"}}\n",Utf8);
            Thread.Sleep(550);
            lock(signals)Check(signals.Count==0,"skip historical, partial, child and title events");
            File.AppendAllText(codex,first.Substring(27),Utf8);
            Write(dsh,frame.Skip(7).ToArray());
            File.AppendAllText(wb,"{\"type\":\"span_start\",\"span\":{\"traceId\":\"x\",\"spanId\":\"s\",\"parentId\":null,\"name\":\"cli\",\"type\":\"agent\"}}\n",Utf8);
            Check(SpinWait.SpinUntil(delegate{lock(signals)return signals.Count>=3;},3000),"three concurrent starts");
            lock(signals)Check(signals.All(e=>e.What==Change.Start)&&signals.Select(e=>e.Source).Distinct().Count()==3,"three matching sources");
            File.AppendAllText(codex,"{\"type\":\"response_item\",\"payload\":\""+new string('x',170000)+"\"}\n"+Line("turn_aborted"),Utf8);
            Write(dsh,Pack("{\"type\":\"user/message\",\"data\":\""+new string('a',300000)+"\"}\n{\"type\":\"turn/end\"}\n"));
            File.AppendAllText(wb,"{\"type\":\"trace_end\",\"trace\":{}}\n",Utf8);
            Check(SpinWait.SpinUntil(delegate{lock(signals)return signals.Count>=6;},3000),"three concurrent finishes");
            Thread.Sleep(200);
            lock(signals)Check(signals.Count==6&&signals.Skip(3).All(e=>e.What==Change.End)&&errors.Count==0,"abort, large record, compressed end");
        }
    }
    const string WbStart="{\"id\":\"a\",\"timestamp\":1797239653797,\"type\":\"message\",\"role\":\"user\",\"content\":\"hi\"}\n";
    const string WbNext="{\"id\":\"b\",\"parentId\":\"a\",\"timestamp\":1797239727068,\"type\":\"message\",\"role\":\"user\",\"content\":[]}\n";
    const string WbEnd="{\"id\":\"c\",\"parentId\":\"b\",\"timestamp\":1797239742178,\"type\":\"acp-terminal-state\",\"stopReason\":\"end_turn\"}\n";
    static string ProjectPath(string home){
        var dir=Directory.CreateDirectory(Path.Combine(MonitorSet.WorkBuddyProjects(home),"demo"));
        return Path.Combine(dir.FullName,Guid.NewGuid().ToString("D")+".jsonl");
    }
    static void WatchProjects(string temp){
        string home=Path.Combine(temp,"projects-only");
        string session=ProjectPath(home);
        string child=Path.Combine(Path.GetDirectoryName(session),"subagents",Path.GetFileName(session));
        Directory.CreateDirectory(Path.GetDirectoryName(child));
        File.WriteAllText(session,WbStart+WbEnd,Utf8);
        var seen=new List<Signal>();
        var errors=new List<string>();
        Func<int> total=delegate{lock(seen)return seen.Count;};
        using(var mon=new MonitorSet(home,new[]{false,false,true},batch=>{lock(seen)seen.AddRange(batch);},errors.Add)){
            Check(mon.Watching.SequenceEqual(new[]{false,false,true}),"WorkBuddy projects without traces");
            File.WriteAllText(child,WbStart,Utf8);
            File.AppendAllText(session,WbEnd+"{\"type\":\"ai-title\"}\n"+WbStart.Substring(0,12),Utf8);
            Thread.Sleep(420);
            Check(total()==0,"WorkBuddy skip old turns, orphan ends, titles, nested agents and partial lines");
            File.AppendAllText(session,WbStart.Substring(12).Replace("hi",new string('x',50000)),Utf8);
            Check(SpinWait.SpinUntil(()=>total()==1,3000),"WorkBuddy long input starts before completion");
            File.AppendAllText(session,WbStart+"{\"type\":\"message\",\"role\":\"assistant\",\"status\":\"completed\"}\n"+
                "{\"type\":\"function_call_result\",\"output\":{\"type\":\"acp-terminal-state\"}}\n",Utf8);
            Thread.Sleep(400);
            Check(total()==1,"WorkBuddy intermediate results do not close or duplicate the task");
            File.AppendAllText(session,WbEnd+WbNext+WbEnd.Replace("end_turn","cancelled"),Utf8);
            Check(SpinWait.SpinUntil(()=>total()>=4,3000),"WorkBuddy continuation and cancellation");
            lock(seen)Check(seen.Select(s=>s.What).SequenceEqual(new[]{Change.Start,Change.End,Change.Start,Change.End})&&
                seen.All(s=>s.Source==Agent.WorkBuddy&&s.Id==seen[0].Id)&&errors.Count==0,"WorkBuddy paired main turns");
        }
        using(var mon=new MonitorSet(home,new[]{true,true,false},batch=>{lock(seen)seen.AddRange(batch);},errors.Add)){
            File.AppendAllText(session,WbNext+WbEnd,Utf8);
            Thread.Sleep(350);
            Check(!mon.Watching[2]&&total()==4,"WorkBuddy switch disables projects");
        }
    }
    static void WorkBuddySample(){
        var root=MonitorSet.WorkBuddyProjects(Program.Home);
        var path=Directory.EnumerateFiles(root,"*.jsonl",SearchOption.AllDirectories)
            .Where(f=>Reader.Matches(Agent.WorkBuddy,f)).OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).First();
        var sample=new List<Signal>();
        new Reader(Agent.WorkBuddy,path,0).Poll(sample.Add);
        int opens=sample.Count(s=>s.What==Change.Start),ends=sample.Count(s=>s.What==Change.End);
        Check(opens>0&&opens==ends,"WorkBuddy latest local project starts="+opens+" ends="+ends);
        IntPtr win=Windows.Find(Agent.WorkBuddy,IntPtr.Zero);
        Check(win!=IntPtr.Zero&&Windows.Identify(win)==Agent.WorkBuddy,"WorkBuddy running window pid="+Windows.Pid(win));
        var tasks=new Tasks();
        foreach(var item in sample){
            if(item.What==Change.Start){
                tasks.Start(item,win,Now,1);
                Check(tasks.TryOpen(Now.AddSeconds(1),Windows.Identify(win)==item.Source),"WorkBuddy eligible after 1 second in foreground");
            }else{
                var target=tasks.Finish(item,false);
                Check(target!=null&&target.Window==win&&!tasks.Opened,"WorkBuddy correct return target");
            }
        }
    }
    static void Samples(){
        var roots=MonitorSet.Locations(Program.Home);
        for(int i=0;i<3;i++){
            var src=(Agent)i;
            int opens=0,ends=0,files=0;
            var paths=Directory.EnumerateFiles(roots[i],"*.jsonl*",SearchOption.AllDirectories)
                .Where(f=>Reader.Matches(src,f)).OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).Take(i==0?2:8);
            foreach(string name in paths){
                var reader=new Reader(src,name,0);
                reader.Poll(delegate(Signal e){ if(e.What==Change.Start)opens++;if(e.What==Change.End)ends++; });
                files++;
            }
            Check(opens>0&&ends>0,src+" read-only sample files="+files+" starts="+opens+" ends="+ends);
        }
    }
    static bool Wait(Func<bool> predicate,int limit){
        var start=Stopwatch.StartNew();
        do{
            Application.DoEvents();
            if(predicate())return true;
            Thread.Sleep(15);
        }while(start.ElapsedMilliseconds<limit);
        return false;
    }
    static void Desktop(string temp){
        IntPtr previous=Windows.GetForegroundWindow();
        IntPtr actual=Windows.Find(Agent.Codex,IntPtr.Zero);
        Console.WriteLine("Existing Codex window detected: "+(actual!=IntPtr.Zero));
        var dirs=MonitorSet.Locations(temp);
        var forms=new List<Form>();
        FakeWindows=new Dictionary<IntPtr,Agent>();
        try{
            for(int n=0;n<3;n++){
                var f=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-2800,-2000),Text="Window "+n};
                forms.Add(f);f.Show();FakeWindows[f.Handle]=(Agent)n;
            }
            string session=ProjectPath(temp);
            new Options{Delay=1,Bili=true}.Save();
            using(var desk=new Desk()){
                desk.TestStart(temp);
                forms[2].Activate();Windows.Focus(forms[2].Handle);
                Check(Wait(()=>Windows.GetForegroundWindow()==forms[2].Handle,1000),"WorkBuddy fixture foreground");
                File.WriteAllText(session,WbStart,Utf8);
                Check(Wait(()=>desk.Pending==1,3000)&&desk.Current==null,"WorkBuddy delay starts");
                Check(Wait(()=>desk.Current!=null&&desk.Current.Ready,10000),"WorkBuddy auto-open viewer");
                File.AppendAllText(session,WbEnd,Utf8);
                Check(Wait(()=>desk.Pending==0&&desk.Current==null&&Windows.GetForegroundWindow()==forms[2].Handle,3000),"WorkBuddy close and return");
            }
            foreach(bool all in new[]{false,true}){
                new Options{All=all,Delay=1}.Save();
                using(var desk=new Desk()){
                    desk.TestStart(temp);
                    var codex=Path.Combine(dirs[0],"rollout-ui-"+all+".jsonl");
                    var dsh=Path.Combine(dirs[1],"session.ui-"+all+".jsonl.zstd");
                    var wb=Path.Combine(dirs[2],"trace_ui-"+all+".jsonl");
                    forms[0].Activate();Windows.Focus(forms[0].Handle);
                    Check(Wait(()=>Windows.GetForegroundWindow()==forms[0].Handle,1000),"Codex fixture foreground before task start");
                    Check(Windows.Find(Agent.DSH,IntPtr.Zero)==forms[1].Handle&&Windows.Find(Agent.WorkBuddy,IntPtr.Zero)==forms[2].Handle,"discover background windows");
                    File.WriteAllText(codex,Line("task_started"),Utf8);
                    Write(dsh,Pack("{\"type\":\"session\",\"delegationDepth\":0}\n{\"type\":\"turn/start\"}\n"));
                    File.WriteAllText(wb,"{\"type\":\"span_start\",\"span\":{\"traceId\":\"x\",\"spanId\":\"s\",\"parentId\":null,\"name\":\"cli\",\"type\":\"agent\"}}\n",Utf8);
                    Check(Wait(()=>desk.Pending==3,3500),"UI event delivery");
                    Check(Wait(()=>desk.Current!=null&&desk.Current.Ready,10000),"viewer opened");
                    Check(Windows.GetForegroundWindow()==desk.Current.Handle,"viewer foreground");
                    Write(dsh,Pack("{\"type\":\"turn/end\"}\n"));
                    Check(Wait(()=>desk.Pending==2,3000),"DSH completion delivered");
                    if(!all)Check(Wait(()=>desk.Current==null&&Windows.GetForegroundWindow()==forms[1].Handle,750),"foreground switched to DSH fixture");
                    else Check(desk.Current!=null,"wait for all");
                    File.AppendAllText(codex,Line("task_complete"),Utf8);
                    Check(Wait(()=>desk.Pending==1,3000),"Codex completion delivered");
                    File.AppendAllText(wb,"{\"type\":\"trace_end\"}\n",Utf8);
                    Check(Wait(()=>desk.Pending==0&&desk.Current==null,3000),"task group drained");
                    Check(Windows.GetForegroundWindow()==forms[all?2:1].Handle,"correct final window all="+all);
                }
            }
        } finally{
            FakeWindows=null;foreach(var f in forms)f.Dispose();Windows.Focus(previous);
        }
    }
    static void Sites(){
        foreach(bool bili in new[]{false,true}){
            using(var v=new Viewer(bili,null)){
                v.ShowInTaskbar=false;v.Location=new Point(-5000,-5000);v.Quiet=true;
                v.Show();
                var watch=Stopwatch.StartNew();
                while(!v.Ready&&v.Problem==null&&watch.ElapsedMilliseconds<24000){
                    Application.DoEvents();Thread.Sleep(30);
                }
                for(int i=0;i<90;i++){Application.DoEvents();Thread.Sleep(30);}
                Console.WriteLine("Site {0} loaded={1} HTTP={2} title={3} error={4}",bili?"Bili":"Douyin",v.Ready,v.HttpStatus,v.Title,v.Problem);
                v.Close();Application.DoEvents();
            }
        }
    }
    static void Browser(){
        Console.WriteLine("WebView2 "+Viewer.Version());
        using(var form=new Viewer(false,"<!doctype html><title>AgentBreak offline check</title><h1>OK</h1>")){
            form.ShowInTaskbar=false;form.Location=new Point(-5000,-5000);
            form.Show();
            var watch=Stopwatch.StartNew();
            while(!form.Ready&&form.Problem==null&&watch.ElapsedMilliseconds<12000){
                Application.DoEvents();Thread.Sleep(20);
            }
            Check(form.Ready,"WebView2 offline navigation "+form.Problem);
            form.Close();Application.DoEvents();Check(form.IsDisposed,"dispose player");
        }
    }
    static void Snapshot(PanelForm panel,string path){
        Application.DoEvents();
        using(var bm=new Bitmap(panel.Width,panel.Height)){
            panel.DrawToBitmap(bm,new Rectangle(0,0,bm.Width,bm.Height));bm.Save(path);
        }
    }
    [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr hwnd,IntPtr region);
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr hwnd,uint flag);
    [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32.dll")]static extern int GetRgnBox(IntPtr region,out RectangleEdges bounds);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [StructLayout(LayoutKind.Sequential)]
    struct RectangleEdges{public int Left,Top,Right,Bottom;}
    static bool FullRegion(PanelForm panel){
        var rgn=CreateRectRgn(0,0,0,0);
        try{
            RectangleEdges box;
            if(GetWindowRgn(panel.Handle,rgn)==0||GetRgnBox(rgn,out box)==0)return false;
            if(box.Left==0&&box.Top==0&&box.Right==panel.ClientSize.Width&&box.Bottom==panel.ClientSize.Height)return true;
            Console.WriteLine("Actual region "+box.Right+"x"+box.Bottom+" vs "+panel.ClientSize);
            return false;
        }finally{DeleteObject(rgn);}
    }
    // Exercise the native WM_PAINT path with the real WinForms double buffers.
    // DrawToBitmap alone sends WM_PRINT and can hide stale pixels and window clipping.
    static void ScreenCheck(PanelForm panel,string name){
        Wait(()=>false,250);
        var rect=panel.RectangleToScreen(panel.ClientRectangle);
        if(!Screen.FromControl(panel).Bounds.Contains(rect))
            throw new Exception("Settings outside screen on "+name+" "+rect);
        // A topmost test window can be visible even when Windows keeps input
        // focus in another app. Check the actual area rather than stealing focus.
        for(int y=16;y<rect.Height;y+=30)
            for(int x=16;x<rect.Width;x+=30)
                if(GetAncestor(WindowFromPoint(new Point(rect.X+x,rect.Y+y)),2)!=panel.Handle)
                    throw new Exception("Settings covered on "+name+" at "+x+","+y);
        using(var actual=new Bitmap(rect.Width,rect.Height))
        using(var expected=new Bitmap(rect.Width,rect.Height)){
            using(var g=Graphics.FromImage(actual)){
                g.CopyFromScreen(rect.Location,Point.Empty,rect.Size);
                using(var corners=new Region(panel.ClientRectangle)){
                    corners.Exclude(panel.Region);
                    g.FillRegion(Brushes.White,corners);
                }
            }
            actual.Save(@"build\screen-"+name+".png");
            panel.DrawToBitmap(expected,panel.ClientRectangle);
            var stale=new List<string>();
            foreach(Choice button in panel.Controls.OfType<Choice>()){
                var rc=button.Bounds;
                int bad=0;
                for(int y=rc.Top;y<rc.Bottom;y++)
                    for(int x=rc.Left;x<rc.Right;x++){
                        Color a=actual.GetPixel(x,y),b=expected.GetPixel(x,y);
                        if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>32)bad++;
                    }
                if(bad>rc.Width*rc.Height/200)stale.Add(button.Name+" ("+bad+" px)");
            }
            Check(stale.Count==0,"visible buttons "+name+" "+String.Join(", ",stale));
            Check(FullRegion(panel),"full visible area "+name);
        }
    }
    static void VisibleSettings(){
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var panel=new PanelForm(new Options())){
            panel.State("正在监听 3 个应用",true);
            panel.StartPosition=FormStartPosition.Manual;
            panel.Location=new Point(Cursor.Position.X<area.Left+area.Width/2?area.Right-panel.Width-10:area.Left+10,
                area.Top+(area.Height-panel.Height)/2);
            panel.TopMost=true;
            panel.Show();panel.Activate();
            ScreenCheck(panel,"initial");
            foreach(string id in new[]{"bili","stack","agent1","plus"})((Choice)panel.Controls[id]).PerformClick();
            panel.State("2 个任务运行中",true);
            ScreenCheck(panel,"changed");
            for(int n=0;n<4;n++)foreach(Choice b in panel.Controls.OfType<Choice>())b.Refresh();
            ScreenCheck(panel,"repaint");
            panel.WindowState=FormWindowState.Minimized;
            Wait(()=>false,140);
            panel.WindowState=FormWindowState.Normal;panel.Activate();
            ScreenCheck(panel,"restored");
            panel.Close();
        }
    }
    static void Settings(){
        int clicked=0;
        using(var tray=new TrayMenu(()=>clicked+=1,()=>clicked+=2,()=>clicked+=4,()=>clicked+=8)){
            tray.PerformLayout();
            Check(tray.Width>=220,"tray shortcut width");
            using(var bitmap=new Bitmap(tray.Width,tray.Height)){
                tray.DrawToBitmap(bitmap,new Rectangle(0,0,tray.Width,tray.Height));
                bitmap.Save(@"build\tray.png");
            }
            foreach(var command in tray.Items.OfType<ToolStripMenuItem>())command.PerformClick();
            Check(clicked==15,"tray menu actions");
        }
        foreach(float scale in new float[]{1,1.25f,1.5f,2}){
            var original=new Options();
            using(var panel=new PanelForm(original,scale)){
                panel.State("正在监听 3 个应用",true);
                panel.ShowInTaskbar=false;panel.StartPosition=FormStartPosition.Manual;panel.Location=new Point(-4000,-4000);panel.Show();
                var controls=panel.Controls.Cast<Control>().ToArray();
                Check(FullRegion(panel),"native clipping "+scale);
                Check(controls.All(c=>panel.ClientRectangle.Contains(c.Bounds))&&!controls.Any(c=>controls.Any(d=>c!=d&&c.Bounds.IntersectsWith(d.Bounds))),"control geometry "+scale);
                if(scale==1||scale==2)Snapshot(panel,scale==1?@"build\panel.png":@"build\panel-large.png");
                Func<string,Choice> button=id=>(Choice)panel.Controls[id];
                Options result=null;bool bili=false;
                panel.Commit=o=>result=o;
                panel.TrySite=b=>bili=b;
                button("bili").PerformClick();button("preview").PerformClick();button("stack").PerformClick();
                button("agent1").PerformClick();button("plus").PerformClick();
                Check(bili&&button("bili").Chosen&&!button("douyin").Chosen&&button("stack").Chosen&&!button("flash").Chosen&&!button("agent1").Chosen,"select, preview, toggle "+scale);
                button("save").PerformClick();
                Check(result!=null&&result.Enabled&&result.Bili&&result.All&&!result.Sources[1]&&result.Delay==6&&original.Sources[1]&&!original.Bili,"apply draft "+scale);
                var delay=(TextBox)panel.Controls["delay"];
                delay.Text="99";button("save").PerformClick();
                Check(result.Delay==60&&!button("plus").Enabled,"delay ceiling "+scale);
                panel.State("2 个任务运行中",true);
                if(scale==1.25f){
                    Wait(()=>false,180);
                    Snapshot(panel,@"build\panel-alternate.png");
                }
                delay.Text="0";button("agent0").PerformClick();button("agent2").PerformClick();
                button("save").PerformClick();
                Check(result.Delay==0&&!result.Enabled&&!button("minus").Enabled&&button("save").Text=="暂停并收起","pause all "+scale);
                panel.Close();
            }
        }
    }
    [STAThread]
    static int Main(string[] args){
        string temp=Path.Combine(Path.GetTempPath(),"AgentBreakTest-"+Guid.NewGuid().ToString("N"));
        Program.Data=Path.Combine(temp,"state");
        try {
            Program.Init();
            if(args.Contains("--screen"))VisibleSettings();
            Rules();Watch(temp);WatchProjects(temp);
            var cfg=new Options{All=true,Delay=15,Bili=true};
            cfg.Sources[1]=false;cfg.Save();var second=Options.Load();
            Check(second.All&&second.Delay==15&&second.Bili&&!second.Sources[1],"preferences roundtrip");
            if(args.Contains("--samples"))Samples();
            if(args.Contains("--workbuddy"))WorkBuddySample();
            Settings();
            Browser();
            if(args.Contains("--desktop"))Desktop(temp);
            if(args.Contains("--online"))Sites();
            Console.WriteLine(count+" checks passed");return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{
            if(Directory.Exists(temp)&&Path.GetDirectoryName(temp).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')&&Path.GetFileName(temp).StartsWith("AgentBreakTest-")){
                for(int i=0;i<12;i++)try{Directory.Delete(temp,true);break;}catch(IOException){Thread.Sleep(150);}catch(UnauthorizedAccessException){Thread.Sleep(150);}
            }
        }
    }
 }
}
