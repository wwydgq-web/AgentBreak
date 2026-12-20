using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AgentBreak {
 internal sealed class TrayMenu : ContextMenuStrip {
    public readonly ToolStripMenuItem Pause;
    readonly float scale;
    int Px(int logical){return (int)Math.Round(logical*scale);}
    public TrayMenu(Action settings,Action toggle,Action dismiss,Action exit){
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
        ShowCheckMargin=false;ShowImageMargin=false;ShowItemToolTips=false;
        BackColor=Color.White;
        Renderer=new TrayRenderer();
        Padding=new Padding(Px(5),Px(5),Px(5),Px(5));
        AddItem("打开设置","settings",settings);
        Pause=AddItem("暂停监听","pause",toggle);
        var hide=AddItem("收起视频","hide",dismiss);
        hide.AccessibleDescription="Alt + Shift + Q";
        Items.Add(new ToolStripSeparator{AutoSize=false,Size=new Size(Px(222),Px(9))});
        AddItem("退出","quit",exit);
        AutoSize=false;
        Size=new Size(Px(232),2*Px(5)+4*Px(37)+Px(9));
    }
    ToolStripMenuItem AddItem(string text,string name,Action action){
        var item=new ToolStripMenuItem(text){Name=name,AutoSize=false,Size=new Size(Px(222),Px(37))};
        item.Click+=delegate{action();};Items.Add(item);return item;
    }
    sealed class TrayRenderer : ToolStripProfessionalRenderer {
        public TrayRenderer(){RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Color.White);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            using(var p=new Pen(Ui.Border))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using(var p=new Pen(Ui.Border))e.Graphics.DrawLine(p,10,e.Item.Height/2,e.Item.Width-10,e.Item.Height/2);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            var item=e.Item;
            Ui.Render(e.Graphics,item.Width,item.Height,222,37,delegate(Graphics g){
                bool hot=item.Selected||item.Pressed;
                bool exit=item.Name=="quit";
                Color color=hot?(exit?Art.C(0xCB3746):Ui.ActiveText):Ui.Ink;
                if(hot)Art.Box(g,0,0,222,37,7,exit?Art.C(0xFFF0F1):Ui.Tint,Color.Transparent,0);
                Ui.Text(g,item.Text,39,18,105,13.5f,color,false,false,false,true);
                if(item.Name=="hide")Ui.Text(g,"Alt + Shift + Q",127,18,92,12.5f,Ui.Quiet,false,false,true);
                g.TranslateTransform(19,18.5f);
                using(var pen=Art.Stroke(hot?color:Ui.Body,1.55f)){
                    switch(item.Name){
                        case "settings":
                            g.DrawLine(pen,-7,-4,7,-4);g.DrawLine(pen,-7,4,7,4);
                            using(var b=new SolidBrush(hot?Ui.Tint:Color.White)){
                                g.FillEllipse(b,-5.5f,-6.5f,5,5);g.FillEllipse(b,0.5f,1.5f,5,5);
                            }
                            g.DrawEllipse(pen,-5.5f,-6.5f,5,5);g.DrawEllipse(pen,0.5f,1.5f,5,5);break;
                        case "pause":
                            g.DrawEllipse(pen,-7.5f,-7.5f,15,15);
                            if(item.Text=="恢复监听"){
                                using(var b=new SolidBrush(pen.Color))g.FillPolygon(b,new[]{new Point(-2,-4),new Point(4,0),new Point(-2,4)});
                            }else{g.DrawLine(pen,-2,-2.5f,-2,2.5f);g.DrawLine(pen,2,-2.5f,2,2.5f);}
                            break;
                        case "hide":
                            using(var box=Art.Rect(-7.5f,-6,15,12,2))g.DrawPath(pen,box);
                            g.DrawLine(pen,-3,2,3,2);break;
                        case "quit":
                            g.DrawArc(pen,-6.8f,-6.5f,13.6f,13.6f,-54,288);g.DrawLine(pen,0,-8,0,-0.8f);break;
                    }
                }
            });
        }
    }
 }
}
