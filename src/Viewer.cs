using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AgentBreak {
 // Keep the browser in a window that belongs exclusively to this process.
 internal sealed class Viewer : Form {
    WebView2 browser;
    static bool prepared;
    readonly bool bili;
    readonly Label hint;
    readonly string localPage;
    internal bool Ready;
    internal string Problem;
    internal bool Quiet { get; set; }
    internal int HttpStatus;
    internal string Title {get{return browser.CoreWebView2.DocumentTitle;}}
    internal static string Version(){
        if(!prepared){CoreWebView2Environment.SetLoaderDllFolderPath(Program.Library);prepared=true;}
        return CoreWebView2Environment.GetAvailableBrowserVersionString();
    }
    public Viewer(bool useBili,string testPage){
        bili=useBili;localPage=testPage;
        Text=(bili?"哔哩哔哩":"抖音")+"   ·   AgentBreak";
        StartPosition=FormStartPosition.Manual;
        var screen=Screen.FromPoint(Cursor.Position).WorkingArea;
        int w=Math.Min((int)(screen.Width*0.80),bili?1320:1080);
        int h=(int)(screen.Height*0.83);
        Bounds=new Rectangle(screen.X+(screen.Width-w)/2,screen.Y+(screen.Height-h)/2,w,h);
        MinimumSize=new Size(440,360); Icon=Program.Icon;
        BackColor=Color.FromArgb(23,29,33);
        hint=new Label { Dock=DockStyle.Fill,Text="正在打开视频…",ForeColor=Color.White,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Microsoft YaHei UI",11)};
        Controls.Add(hint);
        Shown+=LoadSite;
    }
    async void LoadSite(object sender,EventArgs args){
        try{
            Version();
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Program.Data,"VideoProfile"),null);
            if(IsDisposed || Disposing)return;
            browser=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=BackColor};
            Controls.Add(browser);browser.BringToFront();
            await browser.EnsureCoreWebView2Async(env);
            if(IsDisposed || Disposing)return;
            var core=browser.CoreWebView2;
            if(Quiet)core.IsMuted=true;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.IsWebMessageEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=true;
            core.NewWindowRequested+=delegate(object o,CoreWebView2NewWindowRequestedEventArgs e){
                e.Handled=true;
                Uri target;
                if(Uri.TryCreate(e.Uri,UriKind.Absolute,out target)&&target.Scheme=="https")
                    core.Navigate(target.AbsoluteUri);
            };
            core.WindowCloseRequested+=delegate{if(!IsDisposed)BeginInvoke((Action)Close);};
            core.NavigationCompleted+=delegate(object o,CoreWebView2NavigationCompletedEventArgs e){
                HttpStatus=e.HttpStatusCode;
                if(e.IsSuccess)Ready=true;
                else if(e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)
                    Problem=e.WebErrorStatus.ToString();
            };
            if(localPage!=null)core.NavigateToString(localPage);
            else core.Navigate(bili?"https://www.bilibili.com/":"https://www.douyin.com/recommend");
            if(ContainsFocus || Form.ActiveForm==this)browser.Focus();
        }catch(Exception ex) {
            if(IsDisposed||Disposing)return;
            Problem=ex.Message;
            hint.Text="视频页无法打开，请检查 Microsoft Edge WebView2 运行时。\n\n"+Problem;
            hint.BringToFront();
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        base.OnFormClosing(e);
        if(!e.Cancel&&browser!=null){browser.Dispose();browser=null;}
    }
 }
}
