using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace AgentBreak {
 // Shared between the window and the icon compiler. All geometry is in logical pixels.
 internal static class Art {
    internal static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    internal static GraphicsPath Rect(float x,float y,float w,float h,float r){
        GraphicsPath p=new GraphicsPath();
        float d=r*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    internal static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,Color edge,float width){
        using(var path=Rect(x,y,w,h,r)){
            if(fill.A>0)using(var b=new SolidBrush(fill))g.FillPath(b,path);
            if(edge.A>0)using(var pen=new Pen(edge,width))g.DrawPath(pen,path);
        }
    }
    internal static void Oval(Graphics g,Color c,float x,float y,float w,float h){
        using(var b=new SolidBrush(c))g.FillEllipse(b,x,y,w,h);
    }
    internal static Pen Stroke(Color c,float w){
        return new Pen(c,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
    }
    // One start point, followed by cubic Bezier segments.
    static GraphicsPath Curve(float[] a){
        var path=new GraphicsPath();
        for(int i=2;i<a.Length;i+=6)
            path.AddBezier(a[i-2],a[i-1],a[i],a[i+1],a[i+2],a[i+3],a[i+4],a[i+5]);
        return path;
    }
    static void Shape(Graphics g,Color fill,params float[] a){
        using(var path=Curve(a))using(var b=new SolidBrush(fill))g.FillPath(b,path);
    }
    static void Gradient(Graphics g,int top,int bottom,float angle,params float[] a){
        using(var path=Curve(a))using(var b=new LinearGradientBrush(path.GetBounds(),C(top),C(bottom),angle))
            g.FillPath(b,path);
    }
    static void Line(Graphics g,Color color,float width,params float[] a){
        using(var path=Curve(a))using(var pen=Stroke(color,width))g.DrawPath(pen,path);
    }
    static void Spark(Graphics g,float x,float y,float r,Color c){
        Shape(g,c,x-r,y, x-0.2f*r,y-0.15f*r,x-0.2f*r,y-0.15f*r,x,y-r,
            x+0.2f*r,y-0.15f*r,x+0.2f*r,y-0.15f*r,x+r,y,
            x+0.2f*r,y+0.15f*r,x+0.2f*r,y+0.15f*r,x,y+r,
            x-0.2f*r,y+0.15f*r,x-0.2f*r,y+0.15f*r,x-r,y);
    }
    static void Cloud(Graphics g,float x,float y,float scale,int opacity){
        var save=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        Shape(g,Color.FromArgb(opacity,255,255,255),0,0,1,-6,6,-9,12,-8,14,-22,36,-24,39,-10,48,-14,56,-9,56,-4,61,-5,66,-3,67,0);
        g.Restore(save);
    }
    static void Lens(Graphics g,float x,float y,float w){
        var save=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(w/35f,1);
        Gradient(g,0x132940,0x091627,78, 0,5, -1,-2,34,-2,35,3, 36,16,29,24,17,24, 7,24,1,18,0,5);
        Shape(g,Color.FromArgb(95,191,236,249), 4,6, 7,4,14,4,17,4, 15,7,10,13,7,16, 5,14,4,9,4,6);
        Line(g,Color.FromArgb(78,213,241,249),1.6f, 12,16,14,13,19,7,21,5);
        g.Restore(save);
    }
    static void Fish(Graphics g){
        // A tilted body, a second contour for the belly and translucent highlights.
        var state=g.Save();g.TranslateTransform(382,89);g.RotateTransform(8);g.TranslateTransform(-382,-89);
        Gradient(g,0x34D7CA,0x087C9B,76, 307,89,
            308,59,335,42,369,43, 411,43,426,81,453,81,
            449,68,447,56,458,45, 469,50,475,59,475,68,
            482,58,494,55,505,57, 504,72,491,86,474,87,
            466,110,429,134,380,135, 338,137,304,121,307,89);
        Shape(g,Color.FromArgb(79,1,105,137), 373,125, 420,108,440,95,459,85,
            455,73,454,59,458,45, 451,53,448,65,453,81,
            421,78,406,51,388,49, 405,80,402,100,373,125);
        Shape(g,Color.FromArgb(82,239,255,255), 463,50,468,53,472,59,472,64,470,60,466,55,463,50);
        Line(g,Color.FromArgb(155,209,255,245),2,482,67,486,63,493,61,499,61);
        Gradient(g,0xFFFFFF,0xBDF2E8,95, 308,101, 317,101,325,105,350,102,
            392,97,428,121,463,98, 442,126,391,142,348,132, 325,127,312,116,308,101);
        Shape(g,Color.FromArgb(65,255,255,255), 319,70,329,50,361,43,380,50,360,49,338,56,319,70);
        Line(g,Color.FromArgb(149,224,255,248),3.5f,336,56,341,53,348,51,355,50);
        Oval(g,Color.FromArgb(178,244,255,252),328,58,4,3);
        var glasses=g.Save();g.TranslateTransform(337,80);g.RotateTransform(-11);g.TranslateTransform(-337,-80);
        using(var rim=Stroke(C(0x102236),4.4f)){
            g.DrawLine(rim,303,71,375,71);g.DrawLine(rim,374,72,399,76);
            g.DrawBezier(rim,324,80,330,75,335,75,340,81);
        }
        Lens(g,304,70,25);Lens(g,337,70,36);
        g.Restore(glasses);
        Line(g,C(0x123749),2.5f,328,98,331,103,339,104,343,97);
        Oval(g,C(0xFFAE89),353,95,11,5);
        Gradient(g,0x18C6C3,0x006D8D,47, 391,92,405,94,416,106,415,122,401,123,385,113,384,102,384,95,386,92,391,92);
        Line(g,Color.FromArgb(125,183,255,244),1.7f,394,94,402,96,409,106,410,111);
        g.Restore(state);
    }
    internal static void Sea(Graphics g){
        using(var grad=new LinearGradientBrush(new RectangleF(-1,-1,578,158),C(0xF0FCFA),C(0xB6EFEC),7))
            g.FillRectangle(grad,-1,-1,578,158);
        using(var path=new GraphicsPath()){
            path.AddEllipse(371,-29,228,228);
            using(var halo=new PathGradientBrush(path){CenterColor=C(0xFFF7CE),SurroundColors=new[]{Color.Transparent}})
                g.FillPath(halo,path);
        }
        using(var sun=new LinearGradientBrush(new Rectangle(420,32,80,82),C(0xFFDA80),C(0xFFF2C1),90f))
            g.FillEllipse(sun,420,34,80,80);
        Cloud(g,258,62,0.74f,205);Cloud(g,479,76,0.76f,195);Cloud(g,389,31,0.36f,185);
        Cloud(g,193,98,0.55f,147);
        Shape(g,C(0xA3E9E4), 191,139,259,121,292,90,345,94, 392,98,420,121,476,106,516,96,547,78,579,84,579,111,579,134,579,153,415,152,285,152,191,139);
        Gradient(g,0xDDF8F4,0x57CBCA,4, 29,147,130,145,213,106,271,112,
            319,115,339,137,428,104, 485,83,520,120,580,87,
            580,103,580,128,580,149,381,157,181,154,29,147);
        Spark(g,266,87,6,Color.White);Spark(g,501,42,4.3f,Color.White);Spark(g,322,27,5,C(0x38C7BB));
        Spark(g,526,85,6,Color.White);Spark(g,236,116,3,Color.White);
        Fish(g);
        // Droplets and overlapping foam at the waterline.
        Shape(g,Color.White, 311,117,299,102,285,101,283,94,282,86,300,92,311,117);
        Oval(g,Color.White,292,78,7,7);Oval(g,Color.White,273,101,4,4);
        Shape(g,Color.White, 454,123,467,110,473,94,482,99,490,104,472,110,454,123);
        Oval(g,Color.White,491,93,5,5);
        Shape(g,Color.FromArgb(226,255,255,255), 195,148,244,143,272,107,307,110,
            355,111,376,146,449,117, 503,95,552,136,579,114,579,130,579,139,579,152);
        Gradient(g,0x95E7DB,0x24B6BE,10, 174,153,246,146,264,102,322,115,
            366,124,386,145,449,121, 517,95,537,137,579,106,579,123,579,144,579,154);
        Line(g,Color.FromArgb(187,255,255,255),1.8f,451,127,465,122,485,118,498,120);
        Line(g,Color.FromArgb(145,255,255,255),1.6f,283,123,298,117,314,118,329,124);
        Shape(g,Color.White, -2,132,112,163,199,116,276,131, 359,149,389,155,466,136,
            510,126,541,127,578,135,578,140,578,151,578,157,-2,157,-2,157,-2,157);
    }
    internal static void Icon(Graphics g){
        using(var bg=Rect(1,1,62,62,16))
        using(var grad=new LinearGradientBrush(new Rectangle(0,0,64,64),C(0x1BCDB5),C(0x007B83),62))g.FillPath(grad,bg);
        Shape(g,Color.White,9,33,10,20,25,17,34,25,40,31,41,32,45,32,43,27,44,22,47,19,51,21,52,26,52,28,55,26,58,26,60,26,60,32,56,36,51,37,39,56,6,51,9,33);
        Oval(g,C(0x084456),16,29,6,6);
        Line(g,C(0x0D8F8C),2.3f,21,39,23,41,26,41,28,38);
        Spark(g,34,14,6,Color.White);
    }
 }
}
