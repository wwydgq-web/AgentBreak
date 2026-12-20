using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
class IconTool {
    static void Main(){
        int[] sizes = {16,24,32,48,64,128,256};
        using(var w = new BinaryWriter(File.Create(@"build\AgentBreak.ico"))){
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int pos=6+sizes.Length*16;
            foreach(int n in sizes){
                using(var b = new Bitmap(n,n))
                using(var g = Graphics.FromImage(b))
                using(var s = new MemoryStream()){
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.ScaleTransform(n/64f,n/64f);
                    AgentBreak.Art.Icon(g);
                    b.Save(s,ImageFormat.Png);
                    w.Write((byte)n);w.Write((byte)n);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                    w.Write((int)s.Length);w.Write(pos);
                    long ret=w.BaseStream.Position;w.Seek(pos,SeekOrigin.Begin);w.Write(s.ToArray());pos+=(int)s.Length;w.Seek((int)ret,SeekOrigin.Begin);
                }
            }
        }
    }
}
