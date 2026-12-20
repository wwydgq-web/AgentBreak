using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;

namespace AgentBreak {
 internal enum Kind { Window, Platform, Step, Return, App, Preview, Save }

 internal sealed class Choice : Button {
    readonly Kind kind;
    readonly float w,h;
    readonly string glyph;
    readonly int product;
    bool over,down,selected;
    Timer slide;
    float thumb,origin;
    readonly Stopwatch elapsed=new Stopwatch();
    public bool Chosen {
        get{return selected;}
        set{
            if(selected==value)return;
            selected=value;
            if(kind==Kind.App&&IsHandleCreated&&Visible&&SystemInformation.IsMenuAnimationEnabled){
                if(slide==null){slide=new Timer{Interval=15};slide.Tick+=MoveSwitch;}
                origin=thumb;elapsed.Restart();slide.Start();
            }else thumb=value?1:0;
            Invalidate();
            if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.StateChange,-1);
        }
    }
    void MoveSwitch(object sender,EventArgs e){
        float t=Math.Min(1f,elapsed.ElapsedMilliseconds/135f);
        thumb=origin+((selected?1f:0f)-origin)*(1-(1-t)*(1-t)*(1-t));
        if(t>=1){slide.Stop();elapsed.Stop();}
        Invalidate();
    }
    protected override void Dispose(bool disposing){
        if(disposing&&slide!=null)slide.Dispose();
        base.Dispose(disposing);
    }
    public string Detail="";
    public Choice(Kind type,string label,string icon,int width,int height,int index){
        w=width;h=height;kind=type;glyph=icon;product=index;
        Text=label;AccessibleName=label;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw|
                 ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque,true);
        BackColor=Color.White;
        Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        if(type==Kind.App)AccessibleRole=AccessibleRole.CheckButton;
        if(type==Kind.Platform||type==Kind.Return)AccessibleRole=AccessibleRole.RadioButton;
        if(type==Kind.Window)TabStop=false;
    }
    sealed class A11y : Control.ControlAccessibleObject {
        readonly Choice button;
        public A11y(Choice owner):base(owner){button=owner;}
        public override AccessibleStates State{get{return base.State|(button.Chosen?AccessibleStates.Checked:0);}}
        public override string DefaultAction{get{return "选择";}}
        public override void DoDefaultAction(){button.PerformClick();}
    }
    protected override AccessibleObject CreateAccessibilityInstance(){return new A11y(this);}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=down=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        // Flat ButtonBase doesn't clear its reused buffer when the usual button
        // painter is skipped. Restore this control's exact area before compositing.
        var panel=Parent as PanelForm;
        if(panel!=null)panel.DrawBackdrop(e.Graphics,Left,Top);
        else e.Graphics.Clear(BackColor);
        Ui.Render(e.Graphics,Width,Height,w,h,Draw);
    }
    void Draw(Graphics g){
        var none=Color.Transparent;
        float y=h/2;
        switch(kind){
            case Kind.Window:
                var close=glyph=="close";
                if(over)Art.Box(g,1,1,w-2,h-2,8,close?Art.C(0xE74C57):Color.FromArgb(24,4,41,54),none,0);
                Ui.Mark(g,glyph,w/2-10,y-10,over&&close?Color.White:Art.C(0x365E65));break;
            case Kind.Platform:
                if(Chosen){
                    Art.Box(g,0.5f,1,w-1,h-1.1f,9,Color.FromArgb(18,33,51,74),none,0);
                    Art.Box(g,1.2f,0.7f,w-2.4f,h-2.3f,8,Color.White,Color.FromArgb(19,8,37,52),0.8f);
                }else if(over)Art.Box(g,1,1,w-2,h-2,8,Color.FromArgb(144,255,255,255),none,0);
                float left=w/2-(glyph=="douyin"?31:46);
                Ui.Mark(g,glyph,left+2,y-10.5f,Ui.Ink);
                Ui.Text(g,Text,left+32,y-0.5f,w-left-32,14.6f,Chosen||over?Ui.Ink:Ui.Body,Chosen,false,false,!Chosen);
                break;
            case Kind.Step:
                if(over&&Enabled)Art.Box(g,1,1,w-2,h-2,7,Ui.Surface,none,0);
                Ui.Mark(g,glyph,w/2-10,y-10,Enabled?(over?Ui.ActiveText:Ui.Ink):Art.C(0xC1CAD1));break;
            case Kind.Return:
                Art.Box(g,1,1,w-2,h-2,13,Chosen?Ui.Tint:over?Art.C(0xF8FBFB):Color.White,
                        Chosen?Ui.AccentEdge:over?Art.C(0x94B6B7):Ui.Border,Chosen?1.45f:1.05f);
                Ui.Mark(g,glyph,17,17,Chosen?Ui.Accent:Ui.Body);
                Ui.Text(g,Text,46,27,w-87,15,Chosen?Ui.ActiveText:Ui.Ink,true);
                Ui.Text(g,Detail,18,56,w-30,13.2f,Ui.Body);
                if(Chosen){
                    Art.Oval(g,Ui.Accent,w-36,18,18,18);
                    using(var p=Art.Stroke(Color.White,1.9f))
                        g.DrawLines(p,new[]{new PointF(w-31,27),new PointF(w-28,30),new PointF(w-23,24.5f)});
                }else using(var p=Art.Stroke(Art.C(0xBECCD1),1.35f))g.DrawEllipse(p,w-35.4f,18.6f,16.8f,16.8f);
                break;
            case Kind.App:
                if(over)Art.Box(g,0,1,w,h-2,9,Art.C(0xF4F8F9),none,0);
                Ui.Product(g,product,6,y-12.5f);
                Ui.Text(g,Text,40,y-0.5f,w-81,15.5f,Chosen?Ui.Ink:Ui.Quiet,false,false,true,true);
                float x=w-40;
                var track=Color.FromArgb((int)(187*(1-thumb)),(int)(199-60*thumb),(int)(206-85*thumb));
                Art.Box(g,x,y-10,35,20,10,track,none,0);
                Art.Oval(g,Color.FromArgb(32,6,22,40),x+2.5f+15*thumb,y-7,16,16);
                Art.Oval(g,Color.White,x+2.25f+15*thumb,y-7.75f,15.5f,15.5f);
                break;
            case Kind.Preview:
                Art.Box(g,1,1,w-2,h-2,10,over?Ui.Surface:Color.White,Ui.Border,1.1f);
                Ui.Mark(g,"play",w/2-29,y-10,Ui.Ink);
                Ui.Text(g,Text,w/2-2,y,45,14.5f,Ui.Ink,false,false,false,true);break;
            case Kind.Save:
                Art.Box(g,1,1,w-2,h-2,10,over?Art.C(0x006E64):Art.C(0x008776),none,0);
                Ui.Text(g,Text,0,y,w,15,Color.White,true,true);break;
        }
        if(down&&over)Art.Box(g,1,1,w-2,h-2,9,Color.FromArgb(24,0,39,52),none,0);
        if(Focused&&ShowFocusCues)Art.Box(g,3.5f,3.5f,w-7,h-7,7,none,kind==Kind.Save?Color.White:Art.C(0x3289E6),1.4f);
    }
 }

 internal sealed class PanelForm : Form {
    const int W=576,H=590;
    readonly float scale;
    readonly Options data;
    readonly Choice[] platforms=new Choice[2], modes=new Choice[2], sources=new Choice[3];
    readonly Choice minus,plus,save;
    readonly TextBox delay;
    readonly string missing;
    readonly ToolTip tips=new ToolTip{InitialDelay=500,ReshowDelay=100};
    string state="";
    bool running;
    Bitmap background;
    Size shapedSize;
    public Action<Options> Commit;
    public Action<bool> TrySite;
    int S(float value){return (int)Math.Round(value*scale);}
    Rectangle Box(float x,float y,float w,float h){return new Rectangle(S(x),S(y),S(x+w)-S(x),S(y+h)-S(y));}
    Choice ButtonAt(Kind kind,string name,string glyph,int x,int y,int w,int h,Action action,int product=-1){
        var c=new Choice(kind,name,glyph,w,h,product){Bounds=Box(x,y,w,h),Name=glyph};
        c.Click+=delegate{action();if(!IsDisposed)Sync();};
        Controls.Add(c);return c;
    }
    public PanelForm(Options cfg):this(cfg,0){}
    internal PanelForm(Options cfg,float requestedScale){
        data=cfg.Copy();AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))
            scale=Math.Min(requestedScale>0?requestedScale:g.DpiX/96f,Math.Min((area.Height-26f)/H,(area.Width-26f)/W));
        FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;
        ClientSize=new Size(S(W),S(H));StartPosition=FormStartPosition.CenterScreen;
        Text="AgentBreak · 摸鱼搭子"; Icon=Program.Icon;
        BackColor=Color.White;ForeColor=Ui.Ink;
        var roots=MonitorSet.Locations(Program.Home);
        missing="";
        for(int i=0;i<3;i++)if(!Directory.Exists(roots[i]))missing+=(missing.Length==0?"":"、")+(Agent)i;
        var minimize=ButtonAt(Kind.Window,"最小化","min",496,10,32,32,delegate{WindowState=FormWindowState.Minimized;});
        var close=ButtonAt(Kind.Window,"关闭","close",532,10,32,32,Close);
        tips.SetToolTip(minimize,"最小化");tips.SetToolTip(close,"关闭设置，保留托盘运行");
        platforms[0]=ButtonAt(Kind.Platform,"抖音","douyin",35,193,147,44,delegate{data.Bili=false;});
        platforms[1]=ButtonAt(Kind.Platform,"哔哩哔哩","bili",183,193,148,44,delegate{data.Bili=true;});
        minus=ButtonAt(Kind.Step,"减少 1 秒","minus",362,197,36,36,delegate{Step(-1);});
        delay=new TextBox{Name="delay",Text=data.Delay.ToString(),Font=new Font("Segoe UI Semibold",17*scale,FontStyle.Regular,GraphicsUnit.Pixel),
            TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.None,MaxLength=2,BackColor=Color.White,ForeColor=Ui.Ink,
            Width=S(34),AccessibleName="自动打开前的等待秒数，0 到 60"};
        delay.Location=new Point(S(419),S(214.5f)-delay.Height/2);
        delay.KeyPress+=delegate(object o,KeyPressEventArgs e){
            if(!Char.IsControl(e.KeyChar)&&(e.KeyChar<'0'||e.KeyChar>'9'))e.Handled=true;
        };
        delay.KeyDown+=delegate(object o,KeyEventArgs e){
            if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){Step(e.KeyCode==Keys.Up?1:-1);e.SuppressKeyPress=true;}
        };
        delay.Leave+=delegate{Step(0);Invalidate(Box(351,186,197,58));};
        delay.Enter+=delegate{delay.SelectAll();Invalidate(Box(351,186,197,58));};
        delay.TextChanged+=delegate{if(plus!=null)Limits();};
        tips.SetToolTip(delay,"0 到 60 秒，设为 0 可立即打开");
        Controls.Add(delay);
        plus=ButtonAt(Kind.Step,"增加 1 秒","plus",501,197,36,36,delegate{Step(1);});
        modes[0]=ButtonAt(Kind.Return,"任一任务完成","flash",31,294,251,83,delegate{data.All=false;});
        modes[0].Detail="切回最先完成任务的应用";
        modes[1]=ButtonAt(Kind.Return,"全部任务完成","stack",294,294,251,83,delegate{data.All=true;});
        modes[1].Detail="切回最后完成任务的应用";
        foreach(var m in modes)m.AccessibleDescription=m.Detail;
        int[] starts={26,213,375},widths={154,129,175};
        for(int i=0;i<3;i++){
            int index=i;
            string title=((Agent)i).ToString();
            sources[i]=ButtonAt(Kind.App,title,"agent"+i,starts[i],428,widths[i],48,delegate{data.Sources[index]=!data.Sources[index];},i);
            tips.SetToolTip(sources[i],Directory.Exists(roots[i])?"切换 "+title+" 的任务监听":"未找到 "+title+" 的记录目录");
        }
        ButtonAt(Kind.Preview,"试播","preview",286,520,98,46,delegate{if(TrySite!=null)TrySite(data.Bili);});
        save=ButtonAt(Kind.Save,cfg.Enabled?"保存并收起":"启用并收起","save",394,520,151,46,delegate{
            Step(0);data.Enabled=Array.Exists(data.Sources,x=>x);
            if(Commit!=null)Commit(data);
        });
        AcceptButton=save;
        KeyPreview=true;
        KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Escape){e.Handled=true;Close();}
        };
        Sync();
    }
    int ReadDelay(){
        int n;
        return int.TryParse(delay.Text,out n)?Math.Max(0,Math.Min(n,60)):data.Delay;
    }
    void Limits(){
        int seconds=ReadDelay();minus.Enabled=seconds>0;plus.Enabled=seconds<60;
    }
    void Step(int delta){
        data.Delay=Math.Max(0,Math.Min(ReadDelay()+delta,60));
        delay.Text=data.Delay.ToString();Limits();
    }
    public void State(string title,bool active){
        if(title==state&&running==active)return;
        state=title;running=active;
        if(background!=null){background.Dispose();background=null;}
        Invalidate(Box(0,0,W,153));
    }
    void Sync(){
        platforms[0].Chosen=!data.Bili;platforms[1].Chosen=data.Bili;
        modes[0].Chosen=!data.All;modes[1].Chosen=data.All;
        for(int i=0;i<3;i++)sources[i].Chosen=data.Sources[i];
        Limits();
        save.Text=Array.Exists(data.Sources,x=>x)?save.AccessibleName:"暂停并收起";
    }
    void DrawBase(Graphics g){
        g.Clear(Color.White);
        var header=g.Save();
        g.SetClip(new Rectangle(0,0,W,155));
        Art.Sea(g);
        g.Restore(header);
        Ui.Text(g,"AgentBreak",32,55,260,31,Ui.Ink,true,false,true);
        var dot=running?Art.C(0x06AB83):Ui.Quiet;
        Art.Oval(g,Color.FromArgb(34,dot),32,83,15,15);Art.Oval(g,dot,35.5f,86.5f,8,8);
        Ui.Text(g,state,55,90,229,14,Art.C(0x345964),false,false,false,true);
        Ui.Text(g,"视频平台",32,169,180,16,Ui.Ink,true);
        Ui.Text(g,"延迟打开",356,169,180,16,Ui.Ink,true);
        Art.Box(g,32,190,302,50,11,Ui.Surface,Color.Transparent,0);
        Art.Box(g,356.5f,190.5f,187,49,11,Color.White,Ui.Border,1.1f);
        using(var line=new Pen(Ui.Border,1)){
            g.DrawLine(line,403,205,403,225);g.DrawLine(line,496,205,496,225);
            g.DrawLine(line,196,440,196,464);g.DrawLine(line,357,440,357,464);
            g.DrawLine(line,32,498.5f,544,498.5f);
        }
        Ui.Text(g,"秒",454,215,26,14,Ui.Body);
        Ui.Text(g,"多任务返回方式",32,273,310,16,Ui.Ink,true);
        Ui.Text(g,"监听应用",32,411,135,16,Ui.Ink,true);
        if(missing!="")Ui.Text(g,"未检测到 "+missing,159,411,386,12,Art.C(0x996523));
        Ui.Mark(g,"tray",32,533,Ui.Quiet);
        Ui.Text(g,"收起后在系统托盘运行",61,543,218,13,Ui.Quiet);
        Art.Box(g,0.5f,0.5f,W-1,H-1,15,Color.Transparent,Color.FromArgb(46,25,62,78),1);
    }
    internal void DrawBackdrop(Graphics target,int left,int top){
        if(background==null){
            background=new Bitmap(S(W),S(H));
            using(var g=Graphics.FromImage(background)){
                g.Clear(Color.White);
                Ui.Render(g,S(W),S(H),W,H,DrawBase);
            }
        }
        target.DrawImageUnscaled(background,-left,-top);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        DrawBackdrop(e.Graphics,0,0);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(delay!=null&&delay.Focused){
            var saved=e.Graphics.Save();e.Graphics.ScaleTransform(scale,scale);
            Art.Box(e.Graphics,356.5f,190.5f,187,49,11,Color.Transparent,Ui.AccentEdge,1.5f);
            e.Graphics.Restore(saved);
        }
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left&&Box(404,191,91,47).Contains(e.Location)){delay.Focus();delay.SelectAll();}
    }
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ClassStyle|=0x20000;return p;}}
    // OnHandleCreated can still report the temporary framed client size.
    // Fit the region after layout, and track later restores and size changes.
    void FitRegion(){
        var size=ClientSize;
        if(size==shapedSize||WindowState==FormWindowState.Minimized||size.Width<2*S(15)||size.Height<2*S(15))return;
        shapedSize=size;
        using(var shape=Art.Rect(0,0,size.Width,size.Height,S(15)))Region=new Region(shape);
    }
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        FitRegion();
    }
    protected override void OnClientSizeChanged(EventArgs e){
        base.OnClientSizeChanged(e);
        if(IsHandleCreated&&scale>0&&!shapedSize.IsEmpty)FitRegion();
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x84&&m.Result==(IntPtr)1){
            var p=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
            if(p.Y>=0&&p.Y<S(139)&&!(p.X>=S(491)&&p.Y<S(47)))m.Result=(IntPtr)2;
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing){tips.Dispose();if(background!=null)background.Dispose();}
        base.Dispose(disposing);
    }
 }
}
