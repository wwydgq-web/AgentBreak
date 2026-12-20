using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Text;

[assembly: AssemblyTitle("AgentBreak")]
[assembly: AssemblyProduct("AgentBreak")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace AgentBreak {
 internal static class Program {
    internal static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    internal static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AgentBreak");
    internal static string Library;
    internal static Icon Icon;
    const string Single=@"Local\AgentBreak.46C14C6F";
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string name,IntPtr file,uint flags);
    static string Unpack(string name) {
        byte[] bytes;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".gz"))
        using(var zip=new GZipStream(stream,CompressionMode.Decompress))
        using(var mem=new MemoryStream()){
            zip.CopyTo(mem); bytes=mem.ToArray();
        }
        string path=Path.Combine(Library,name);
        if(File.Exists(path)){
            using(var sha=SHA256.Create())
            using(var f=File.OpenRead(path)){
                if(Convert.ToBase64String(sha.ComputeHash(bytes))==Convert.ToBase64String(sha.ComputeHash(f)))return path;
            }
        }
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllBytes(tmp,bytes);
        if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
        return path;
    }
    internal static void Init() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Directory.CreateDirectory(Data);
#if TEST
        Library=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-lib");
#else
        Library=Path.Combine(Data,"lib","v1");
#endif
        Directory.CreateDirectory(Library);
        if(LoadLibraryEx(Unpack("libzstd.dll"),IntPtr.Zero,0x900)==IntPtr.Zero)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"无法加载 DSH 解压组件");
        Unpack("WebView2Loader.dll");
        Unpack("Microsoft.Web.WebView2.Core.dll");
        Unpack("Microsoft.Web.WebView2.WinForms.dll");
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object o,ResolveEventArgs e){
            string name=new AssemblyName(e.Name).Name;
            if(name=="Microsoft.Web.WebView2.Core"||name=="Microsoft.Web.WebView2.WinForms")
                return Assembly.LoadFrom(Path.Combine(Library,name+".dll"));
            return null;
        };
        string licenses=Path.Combine(Data,"ThirdPartyNotices.txt");
        if(!File.Exists(licenses))using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Licenses"))
            using(var file=File.Create(licenses))input.CopyTo(file);
    }
    [STAThread]
    static void Main(string[] args) {
        try {
            bool created;
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Single,out created)) {
                if(!created){ signal.Set();return; }
                Init();
                if(args.Length==1&&args[0]=="--check"){
                    File.WriteAllText(Path.Combine(Data,"check.txt"),Viewer.Version());
                    return;
                }
                using(var desk=new Desk()){
                    var wait=ThreadPool.RegisterWaitForSingleObject(signal,delegate{desk.Post(desk.Settings);},null,-1,false);
                    try { desk.Start(args.Length==1&&args[0]=="--tray");Application.Run(desk); } finally { wait.Unregister(null); }
                }
            }
        } catch(Exception e) {
            MessageBox.Show("启动失败，请检查本机运行环境。\n"+e.Message,"AgentBreak",MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
 }
 internal sealed class Options {
    public bool All, Bili;
    public bool Enabled=true;
    public bool[] Sources={true,true,true};
    public int Delay=5;
    static string Location { get {return Path.Combine(Program.Data,"preferences.ini");} }
    public Options Copy(){
        var copy=(Options)MemberwiseClone();
        copy.Sources=(bool[])Sources.Clone();return copy;
    }
    public static Options Load(){
        var cfg=new Options();
        if(!File.Exists(Location))return cfg;
        foreach(string line in File.ReadAllLines(Location)){
            var p=line.Split('=');
            if(p.Length!=2)continue;
            switch(p[0]){
                case "all":cfg.All=p[1]=="1";break;
                case "bili":cfg.Bili=p[1]=="1";break;
                case "enabled":cfg.Enabled=p[1]!="0";break;
                case "sources":if(p[1].Length==3)for(int i=0;i<3;i++)cfg.Sources[i]=p[1][i]!='0';break;
                case "delay":int d;if(int.TryParse(p[1],out d)&&d>=0&&d<=60)cfg.Delay=d;break;
            }
        }
        return cfg;
    }
    public void Save(){
        var flags=new StringBuilder();
        foreach(bool item in Sources)flags.Append(item?"1":"0");
        File.WriteAllLines(Location+".tmp",new string[]{"all="+(All?1:0),"bili="+(Bili?1:0),"enabled="+(Enabled?1:0),"delay="+Delay,"sources="+flags});
        if(File.Exists(Location))File.Replace(Location+".tmp",Location,null);else File.Move(Location+".tmp",Location);
    }
 }
}
