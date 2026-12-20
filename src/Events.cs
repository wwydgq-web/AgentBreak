using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;

namespace AgentBreak {
 internal enum Agent { Codex, DSH, WorkBuddy }
 internal enum Change { Start, End, Attention }
 internal sealed class Signal {
    public readonly Agent Source;
    public readonly string Id;
    public readonly Change What;
    public Signal(Agent src,string path,Change what) {
        Source=src; Id=src+":"+path; What=what;
    }
 }

 // Only inspect record prefixes. Skip long message bodies instead of deserializing them.
 internal sealed class Prefix {
    readonly byte[] bytes = new byte[2048];
    int used;
    public bool Complete {get{return used==0;}}
    public void Push(byte[] data,int count,Action<string> line) {
        int i=0;
        while (i<count) {
            int end=Array.IndexOf(data,(byte)10,i,count-i);
            int n=Math.Min(bytes.Length-used,(end<0?count:end)-i);
            if(n>0){ Buffer.BlockCopy(data,i,bytes,used,n); used+=n; }
            if(end<0) break;
            if(used>0) line(Encoding.UTF8.GetString(bytes,0,used));
            used=0; i=end+1;
        }
    }
 }

 internal static class Zstd {
    [StructLayout(LayoutKind.Sequential)]
    struct Block { public IntPtr Ptr; public ulong Size; public ulong Pos; }
    const string Lib="libzstd.dll";
    [DllImport(Lib)] static extern IntPtr ZSTD_createDStream();
    [DllImport(Lib)] static extern ulong ZSTD_freeDStream(IntPtr stream);
    [DllImport(Lib)] static extern ulong ZSTD_initDStream(IntPtr stream);
    [DllImport(Lib)] static extern ulong ZSTD_decompressStream(IntPtr stream,ref Block output,ref Block input);
    [DllImport(Lib)] static extern uint ZSTD_isError(ulong n);
    // DSH appends independent frames. Re-read only the unfinished frame on the next write.
    public static long Read(Stream file, Action<string> emit,bool header) {
        long commit=file.Position;
        var ptr=ZSTD_createDStream();
        if(ptr==IntPtr.Zero) throw new IOException("Zstd");
        var input=new byte[32768]; var output=new byte[65536];
        var pinIn=GCHandle.Alloc(input,GCHandleType.Pinned);
        var pinOut=GCHandle.Alloc(output,GCHandleType.Pinned);
        try {
            if(ZSTD_isError(ZSTD_initDStream(ptr))!=0) throw new InvalidDataException();
            var buf=new Prefix();
            var pending=new List<string>();
            int count;
            while((count=file.Read(input,0,input.Length))>0) {
                var src=new Block {Ptr=pinIn.AddrOfPinnedObject(),Size=(ulong)count};
                bool full=false;
                while(src.Pos<src.Size || full) {
                    var dst=new Block {Ptr=pinOut.AddrOfPinnedObject(),Size=(ulong)output.Length};
                    ulong before=src.Pos, remain=ZSTD_decompressStream(ptr,ref dst,ref src);
                    if(ZSTD_isError(remain)!=0) throw new InvalidDataException("DSH 数据帧无法解析");
                    if(before==src.Pos && dst.Pos==0)break;
                    buf.Push(output,(int)dst.Pos,delegate(string s) {
                        if(s.StartsWith("{\"type\":\"turn/")||s.StartsWith("{\"type\":\"session\"")||s.StartsWith("{\"type\":\"approval/"))pending.Add(s);
                    });
                    full=dst.Pos==dst.Size && remain!=0;
                    if(remain==0){
                        commit=file.Position-count+(long)src.Pos;
                        foreach(string line in pending)emit(line);
                        if(header)return commit;
                        pending.Clear();
                    }
                }
            }
            return commit;
        } finally {
            ZSTD_freeDStream(ptr);pinIn.Free();pinOut.Free();
        }
    }
 }

 internal sealed class Reader {
    static readonly Regex codex = new Regex(@"^\{""timestamp"":""[^""]+"",(?:""ordinal"":\d+,)?""type"":""event_msg"",""payload"":\{""type"":""([^""]+)""");
    static readonly Regex agentSpan = new Regex(@"^\{""type"":""span_start"",""span"":\{""traceId"":""[^""]+"",""spanId"":""[^""]+"",""parentId"":null,""name"":""cli"",""type"":""agent""");
    // WorkBuddy desktop 5.12 writes a session per project. Match the envelope
    // before the content field so embedded messages and tool output cannot trigger us.
    static readonly Regex projectEvent = new Regex(
        @"^\s*\{\s*(?:""(?:id|parentId|timestamp|sessionId)""\s*:\s*(?:""[^""]*""|\d+|null)\s*,\s*)*"+
        @"""type""\s*:\s*(?:(?<end>""acp-terminal-state"")|""message""\s*,\s*""role""\s*:\s*""user"")");
    static readonly Regex depth = new Regex(@"""delegationDepth"":([1-9]\d*)");
    static readonly Regex codexChild = new Regex(@"""source"":\{""subagent"":|""parent_turn_id"":""|""turn_trigger"":""(subagent|automation|scheduled)""");
    public readonly Agent Source;
    public readonly string Path;
    public long Position;
    readonly bool project;
    bool ignored, checkedHeader, workflow;
    Prefix partial;
    public Reader(Agent source,string path,long offset) {
        Source=source;Path=path;Position=offset;
        project=source==Agent.WorkBuddy&&IsProjectSession(path);
    }
    static bool IsProjectSession(string path){
        Guid session;
        if(!Guid.TryParseExact(System.IO.Path.GetFileNameWithoutExtension(path),"D",out session))return false;
        // projects/<project>/<guid>.jsonl only. Nested subagent files are separate.
        string parent=System.IO.Path.GetDirectoryName(path);
        return !String.IsNullOrEmpty(parent)&&String.Equals(
            System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(parent)),"projects",StringComparison.OrdinalIgnoreCase);
    }
    public static bool Matches(Agent src,string path) {
        string name=System.IO.Path.GetFileName(path);
        if(src==Agent.DSH)return name.StartsWith("session.") && (name.EndsWith(".jsonl.zstd")||name.EndsWith(".jsonl"));
        if(!name.EndsWith(".jsonl"))return false;
        return src==Agent.Codex ? name.StartsWith("rollout-") : name.StartsWith("trace_")||IsProjectSession(path);
    }
    void Parse(string s,Action<Signal> send){
        if(ignored)return;
        Change what;
        if(Source==Agent.Codex){
            if(s.IndexOf("\"type\":\"session_meta\"",StringComparison.Ordinal)>=0 && codexChild.IsMatch(s)){ignored=true;return;}
            var found=codex.Match(s);
            if(!found.Success)return;
            switch(found.Groups[1].Value){
                case "task_started":case "turn_started":
                    if(codexChild.IsMatch(s))return;
                    what=Change.Start;break;
                case "task_complete":case "turn_complete":case "turn_aborted": case "task_aborted": what=Change.End;break;
                default:return;
            }
        }else if(Source==Agent.DSH){
            if(s.StartsWith("{\"type\":\"session\"")) {ignored=depth.IsMatch(s);return;}
            if(s.StartsWith("{\"type\":\"turn/start\""))what=Change.Start;
            else if(s.StartsWith("{\"type\":\"turn/end\""))what=Change.End;
            else if(s.StartsWith("{\"type\":\"approval/asked\""))what=Change.Attention;
            else return;
        }else{
            bool start;
            if(project){
                var found=projectEvent.Match(s);
                if(!found.Success)return;
                start=!found.Groups["end"].Success;
            }else if(agentSpan.IsMatch(s))start=true;
            else if(s.StartsWith("{\"type\":\"trace_end\""))start=false;
            else return;
            if(start==workflow)return;
            workflow=start;
            what=start?Change.Start:Change.End;
        }
        send(new Signal(Source,Path,what));
    }
    public void Poll(Action<Signal> send) {
        using(var file=new FileStream(Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
            if(file.Length<Position) {Position=0;ignored=checkedHeader=workflow=false;partial=null;}
            if(file.Length==Position || ignored)return;
            bool compressed=Path.EndsWith(".zstd");
            if(!checkedHeader && Position!=0 && Source!=Agent.WorkBuddy) {
                if(compressed)Zstd.Read(file,s=>{if(s.StartsWith("{\"type\":\"session\""))ignored=depth.IsMatch(s);},true);
                else {
                    byte[] buf=new byte[2048];
                    var head=Encoding.UTF8.GetString(buf,0,file.Read(buf,0,buf.Length)).Split('\n')[0];
                    ignored=Source==Agent.Codex?codexChild.IsMatch(head):depth.IsMatch(head);
                }
                if(ignored)return;
            }
            checkedHeader=true;
            file.Position=Position;
            if(compressed)Position=Zstd.Read(file,s=>Parse(s,send),false);
            else {
                if(partial==null)partial=new Prefix();
                byte[] buf=new byte[32768];
                int n;
                while((n=file.Read(buf,0,buf.Length))>0) {
                    partial.Push(buf,n,s=>Parse(s,send));
                    Position=file.Position;
                }
                if(ignored || partial.Complete)partial=null;
            }
        }
    }
 }

 // Track changes asynchronously and reconcile missed events if the OS buffer overflows.
 internal sealed class MonitorSet : IDisposable {
    public static string[] Locations(string home) {
        string codex=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(String.IsNullOrEmpty(codex)||home!=Program.Home)codex=Path.Combine(home,".codex");
        return new [] { Path.Combine(codex,"sessions"),Path.Combine(home,".dsh","sessions"),Path.Combine(home,".workbuddy","traces") };
    }
    readonly Dictionary<string,Reader> readers=new Dictionary<string,Reader>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Agent> pending=new Dictionary<string,Agent>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,int> retries=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    public static string WorkBuddyProjects(string home){return Path.Combine(home,".workbuddy","projects");}
    readonly Dictionary<FileSystemWatcher,Agent> watchers=new Dictionary<FileSystemWatcher,Agent>();
    readonly Timer timer;
    readonly Action<List<Signal>> dispatch;
    readonly Action<string> warn;
    bool scheduled,busy,disposed,rescan;
    public readonly bool[] Watching=new bool[3];
    public MonitorSet(string home,bool[] enabled,Action<List<Signal>> publish, Action<string> error){
        dispatch=publish;warn=error;
        timer=new Timer(Drain,null,Timeout.Infinite,Timeout.Infinite);
        lock(pending){
            var locations=Locations(home);
            for(int n=0;n<locations.Length;n++)if(enabled[n])Watch((Agent)n,locations[n]);
            if(enabled[(int)Agent.WorkBuddy])Watch(Agent.WorkBuddy,WorkBuddyProjects(home));
        }
    }
    void Watch(Agent source,string root){
        if(!Directory.Exists(root))return;
        try{
            var fs=new FileSystemWatcher(root,"*.jsonl*"){
                IncludeSubdirectories=true,
                NotifyFilter=NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.LastWrite,
                InternalBufferSize=32768
            };
            watchers.Add(fs,source);
            fs.Created+=delegate(object o,FileSystemEventArgs e){Queue(source,e.FullPath);};
            fs.Changed+=delegate(object o,FileSystemEventArgs e){Queue(source,e.FullPath);};
            fs.Renamed+=delegate(object o,RenamedEventArgs e){Queue(source,e.FullPath);};
            fs.Deleted+=delegate(object o,FileSystemEventArgs e){Queue(source,e.FullPath);};
            fs.Error+=delegate{lock(pending){rescan=true;Schedule();}};
            fs.EnableRaisingEvents=true;
            foreach(string path in Directory.EnumerateFiles(root,"*.jsonl*",SearchOption.AllDirectories)){
                if(!Reader.Matches(source,path))continue;
                try { readers[path]=new Reader(source,path,new FileInfo(path).Length); }
                catch(IOException){}
            }
            Watching[(int)source]=true;
        }catch(Exception){ warn(source+" 监听不可用"); }
    }
    void Queue(Agent a,string path) {
        if(!Reader.Matches(a,path))return;
        lock(pending){ if(disposed)return;pending[path]=a;Schedule(); }
    }
    void Schedule(){
        if(disposed||scheduled||busy)return;
        scheduled=true;timer.Change(125,Timeout.Infinite);
    }
    void Drain(object state){
        KeyValuePair<string,Agent>[] batch;
        bool refresh;
        lock(pending){
            if(disposed)return;
            scheduled=false;busy=true;batch=pending.ToArray();pending.Clear();refresh=rescan;rescan=false;
        }
        try{
            if(refresh){
                foreach(var entry in watchers)
                    foreach(string path in Directory.EnumerateFiles(entry.Key.Path,"*.jsonl*",SearchOption.AllDirectories))Queue(entry.Value,path);
            }
            var signals=new List<Signal>();
            foreach(var item in batch){
                if(!File.Exists(item.Key)){readers.Remove(item.Key);retries.Remove(item.Key);continue;}
                Reader r;
                if(!readers.TryGetValue(item.Key,out r))readers[item.Key]=r=new Reader(item.Value,item.Key,0);
                try{ r.Poll(signals.Add);retries.Remove(item.Key); }
                catch(Exception){
                    int count; retries.TryGetValue(item.Key,out count);
                    if(count<4){ retries[item.Key]=count+1; Queue(item.Value,item.Key); }
                    else if(count==4){ retries[item.Key]=5;warn(item.Value+" 事件读取失败"); }
                }
            }
            if(signals.Count!=0)dispatch(signals);
        }catch(Exception){warn("监听异常，请重新启用");}
        finally{lock(pending){busy=false;if(pending.Count!=0||rescan)Schedule();}}
    }
    public void Dispose(){
        lock(pending){disposed=true;timer.Dispose();}
        foreach(var fs in watchers.Keys)fs.Dispose();
    }
 }
}
