using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;

namespace AgentBreak {
 internal static class Windows {
    public delegate bool Callback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int how);
    [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr w,bool invert);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr w);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w,int key);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w,int code);
    public static int Pid(IntPtr w) { int pid;GetWindowThreadProcessId(w,out pid);return pid; }
    public static Agent? Identify(IntPtr w) {
        if(w==IntPtr.Zero || !IsWindowVisible(w))return null;
#if TEST
        if(Tests.FakeWindows!=null){
            Agent agent;
            if(Tests.FakeWindows.TryGetValue(w,out agent))return agent;
            return null;
        }
#endif
        try {
            using(var p=Process.GetProcessById(Pid(w))){
                switch(p.ProcessName.ToLowerInvariant()){
                    case "chatgpt":case "codex":return Agent.Codex;
                    case "deepseek harness": case "dsh-desktop": case "deepseek harness desktop":return Agent.DSH;
                    case "workbuddy": case "workbuddy-desktop": case "workbuddy-app": return Agent.WorkBuddy;
                }
            }
        }catch(Exception){}
        return null;
    }
    public static IntPtr Find(Agent src,IntPtr prior) {
        if(Identify(prior)==src)return prior;
        var fg=GetForegroundWindow();if(Identify(fg)==src)return fg;
        var found=IntPtr.Zero;
        EnumWindows(delegate(IntPtr w,IntPtr unused){
            if(IsWindowVisible(w)&&(GetWindowLong(w,-20)&128)==0&&GetWindowTextLength(w)>0&&Identify(w)==src){
                var owner=GetWindow(w,4);
                if(owner==IntPtr.Zero){found=w;return false;}
                if(found==IntPtr.Zero&&!IsWindowVisible(owner))found=w;
            }
            return true;
        },IntPtr.Zero);
        return found;
    }
    public static bool Focus(IntPtr w){
        if(w==IntPtr.Zero||!IsWindowVisible(w))return false;
        if(IsIconic(w))ShowWindowAsync(w,9);
        if(GetForegroundWindow()==w||SetForegroundWindow(w))return true;
        FlashWindow(w,true);return false;
    }
 }
 internal sealed class Job {
    public string Id;
    public Agent Source;
    public IntPtr Window;
    public DateTime Since;
    public int Misses;
 }
 internal sealed class Tasks {
    internal readonly Dictionary<string,Job> Jobs = new Dictionary<string,Job>(StringComparer.OrdinalIgnoreCase);
    public bool Suppressed;
    public bool Opened;
    public DateTime? Due;
    public void Start(Signal e,IntPtr w,DateTime now,int delay){
        if(Jobs.ContainsKey(e.Id))return;
        if(Jobs.Count==0)Suppressed=false;
        Jobs.Add(e.Id,new Job{Id=e.Id,Source=e.Source,Window=w,Since=now});
        if(!Opened&&!Suppressed&&!Due.HasValue)Due=now.AddSeconds(delay);
    }
    public Job Finish(Signal e,bool all){
        Job j;
        if(!Jobs.TryGetValue(e.Id,out j))return null;
        if(e.What!=Change.Attention)Jobs.Remove(e.Id);
        if(e.What!=Change.Attention&&all && Jobs.Count>0)return null;
        bool returnTo=Opened;
        Dismiss();
        return returnTo?j:null;
    }
    public void Dismiss(){ Suppressed=true;Due=null;Opened=false; }
    public void Clear(){Jobs.Clear();Dismiss();}
    public bool TryOpen(DateTime now,bool safe){
        if(Opened||Suppressed||!Due.HasValue||now<Due.Value||Jobs.Count==0)return false;
        Due=null;
        if(!safe){ Suppressed=true;return false; }
        Opened=true;return true;
    }
 }
}
