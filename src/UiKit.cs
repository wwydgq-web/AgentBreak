using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace AgentBreak {
 internal static class Ui {
    public static readonly Color Ink=Art.C(0x132D39), Body=Art.C(0x50626F), Quiet=Art.C(0x627482),
        Accent=Art.C(0x008B79), ActiveText=Art.C(0x00776A), AccentEdge=Art.C(0x04A78E),
        Tint=Art.C(0xEEFBF8), Border=Art.C(0xDFE6EA), Surface=Art.C(0xF1F4F6);
    static readonly string Chinese=Face("Noto Sans SC","Microsoft YaHei UI");
    static readonly string Medium=Face("Noto Sans SC Medium","Microsoft YaHei UI");
    static string Face(string preferred,string fallback){
        using(var font=new Font(preferred,14,FontStyle.Regular,GraphicsUnit.Pixel))
            return font.Name==preferred?preferred:fallback;
    }
    // Chinese glyphs in small Windows sizes benefit from oversampling. Only paint on invalidation.
    public static void Render(Graphics target,int width,int height,float w,float h,Action<Graphics> paint){
        int k=width<w*1.75f?2:1;
        using(var bmp=new Bitmap(width*k,height*k,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(bmp)){
            g.ScaleTransform(width*k/w,height*k/h);
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            paint(g);
            var old=target.Save();
            target.PixelOffsetMode=PixelOffsetMode.Half;
            target.InterpolationMode=InterpolationMode.HighQualityBicubic;
            target.DrawImage(bmp,new Rectangle(0,0,width,height),0,0,width*k,height*k,GraphicsUnit.Pixel);
            target.Restore(old);
        }
    }
    public static void Text(Graphics g,string value,float x,float cy,float w,float px,Color color,
                            bool bold=false,bool center=false,bool latin=false,bool medium=false){
        using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone())
        using(var b=new SolidBrush(color))
        using(var font=new Font(latin?(medium?"Segoe UI Semibold":"Segoe UI"):(medium?Medium:Chinese),
                       px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)){
            fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            fmt.LineAlignment=StringAlignment.Center;
            fmt.FormatFlags|=StringFormatFlags.NoWrap;
            g.DrawString(value,font,b,new RectangleF(x,cy-px,w,px*2),fmt);
        }
    }
    public static void Mark(Graphics g,string name,float x,float y,Color ink){
        var restore=g.Save();
        g.TranslateTransform(x,y);
        using(var p=Art.Stroke(ink,1.65f)){
            switch(name){
                case "min":g.DrawLine(p,4,10,16,10);break;
                case "close":g.DrawLine(p,5,5,15,15);g.DrawLine(p,15,5,5,15);break;
                case "minus":case "plus":
                    g.DrawLine(p,4,10,16,10);
                    if(name=="plus")g.DrawLine(p,10,4,10,16);break;
                case "play":
                    using(var shape=new GraphicsPath()){
                        shape.AddBezier(5,4,5,2,6,2,8,3);
                        shape.AddLine(8,3,17,9);shape.AddBezier(17,9,18,10,18,10,17,11);
                        shape.AddLine(17,11,8,17);shape.AddBezier(8,17,6,18,5,18,5,16);shape.CloseFigure();
                        using(var brush=new SolidBrush(ink))g.FillPath(brush,shape);
                    }
                    break;
                case "flash":
                    g.DrawPolygon(p,new PointF[]{new PointF(11.5f,1),new PointF(3,11.5f),new PointF(9,11.5f),
                        new PointF(8.5f,19),new PointF(17,8.5f),new PointF(11,8.5f)});break;
                case "stack":
                    g.DrawPolygon(p,new PointF[]{new PointF(1.6f,6),new PointF(10,1.5f),new PointF(18.4f,6),new PointF(10,10.5f)});
                    g.DrawLines(p,new PointF[]{new PointF(1.6f,10),new PointF(10,14.5f),new PointF(18.4f,10)});
                    g.DrawLines(p,new PointF[]{new PointF(1.6f,14),new PointF(10,18.5f),new PointF(18.4f,14)});break;
                case "tray":
                    p.Width=1.45f;
                    using(var outline=Art.Rect(2,3,16,11.5f,2.2f))g.DrawPath(p,outline);
                    g.DrawLine(p,6.8f,17.5f,13.2f,17.5f);g.DrawLine(p,10,15,10,17);
                    g.DrawLines(p,new PointF[]{new PointF(7,10),new PointF(10,7),new PointF(13,10)});break;
                case "douyin":
                    Art.Box(g,-2,-2,24,24,6,Art.C(0x14151A),Color.Transparent,0);
                    Note(g,-1,-0.7f,Art.C(0x25F4EE));Note(g,1,0.7f,Art.C(0xFE2C55));Note(g,0,0,Color.White);
                    break;
                case "bili":
                    Color pink=Art.C(0xF66B9A);
                    using(var antenna=Art.Stroke(pink,2.4f)){
                        g.DrawLine(antenna,3.8f,0,7.3f,4);g.DrawLine(antenna,16,0,12.6f,4);
                    }
                    Art.Box(g,-2,3,24,16.8f,4,pink,Color.Transparent,0);
                    Art.Box(g,0.8f,5.6f,18.4f,11.6f,2,Color.White,Color.Transparent,0);
                    using(var face=Art.Stroke(pink,2.1f)){
                        g.DrawLine(face,4.1f,10,7.2f,8.7f);g.DrawLine(face,12.8f,8.7f,15.9f,10);
                        face.Width=1.2f;
                        g.DrawBezier(face,6.9f,12.8f,7,14.7f,9.4f,14.8f,10,13.1f);
                        g.DrawBezier(face,10,13.1f,10.6f,14.8f,13,14.7f,13.1f,12.8f);
                    }break;
            }
        }
        g.Restore(restore);
    }
    static void Note(Graphics g,float x,float y,Color color){
        using(var pen=new Pen(color,3.1f)){
            g.DrawLine(pen,x+11.2f,y+1.4f,x+11.2f,y+13.6f);
            g.DrawBezier(pen,x+11.2f,y+2,x+11.2f,y+5,x+14,y+7,x+17,y+7);
            g.DrawArc(pen,x+4,y+10,7.2f,7.2f,0,286);
        }
    }
    internal static void Product(Graphics g,int source,float x,float y){
        var state=g.Save();g.TranslateTransform(x,y);
        if(source==0){
            using(var shape=Art.Rect(0,0,25,25,8))
            using(var brush=new LinearGradientBrush(new Rectangle(0,0,25,25),Art.C(0x81DEFF),Art.C(0x2266EE),67f))g.FillPath(brush,shape);
            using(var p=Art.Stroke(Color.White,2.25f)){
                g.DrawLines(p,new PointF[]{new PointF(6.5f,8),new PointF(11,12.5f),new PointF(6.5f,17)});
                g.DrawLine(p,12,17,18.5f,17);
            }
        }else if(source==1){
            using(var brush=new SolidBrush(Art.C(0x436DFA)))
            using(var whale=new GraphicsPath()){
                whale.AddBezier(0,9,4,2,11,4,16,11);
                whale.AddBezier(16,11,18,13,20,12,20,11);
                whale.AddBezier(20,11,18,10,17,7,17,5);
                whale.AddBezier(17,5,20,5,21,6,22,8);
                whale.AddBezier(22,8,23,6,25,6,26,6);
                whale.AddBezier(26,6,26,10,25,12,23,13);
                whale.AddBezier(23,13,18,25,3,23,0,9);
                g.FillPath(brush,whale);
            }
            using(var p=Art.Stroke(Color.White,1.7f))g.DrawBezier(p,1,8,8,5,10,19,17,18);
            Art.Oval(g,Color.White,5,11,2.4f,2.4f);
        }else {
            using(var p=Art.Stroke(Art.C(0x6849EB),5.3f)){
                g.DrawLines(p,new PointF[]{new PointF(2,7),new PointF(7,19),new PointF(12.5f,7),new PointF(18,19),new PointF(23,7)});
            }
            using(var p=Art.Stroke(Art.C(0x55AEFC),5.3f))g.DrawLine(p,18,19,23,7);
        }
        g.Restore(state);
    }
 }
}
