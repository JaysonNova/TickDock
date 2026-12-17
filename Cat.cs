using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

static class Cat
{
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    public static Icon Make(int size)
    {
        using(var image=new Bitmap(size,size))
        using(var g=Graphics.FromImage(image))
        using(var face=new GraphicsPath())
        using(var line=new Pen(Color.FromArgb(66,44,46),3.1f){LineJoin=LineJoin.Round})
        using(var eyes=new Pen(Color.FromArgb(56,36,40),4.6f){StartCap=LineCap.Round,EndCap=LineCap.Round})
        using(var blush=new SolidBrush(Color.FromArgb(253,148,135)))
        using(var cream=new LinearGradientBrush(new Point(0,10),new Point(0,60),Color.White,Color.FromArgb(255,234,208))){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size/64f,size/64f);
            face.AddBezier(5,31,4,19,6,5,10,6);
            face.AddLine(10,6,23,15);
            face.AddBezier(23,15,29,13,35,13,41,15);
            face.AddLine(41,15,54,6);
            face.AddBezier(54,6,58,5,60,19,59,31);
            face.AddBezier(59,31,68,57,50,58,32,58);
            face.AddBezier(32,58,14,58,-4,57,5,31);
            g.FillPath(cream,face);
            g.DrawPath(line,face);
            foreach(int side in new[]{-1,1}){
                g.FillPolygon(blush,new[]{new Point(32+side*21,13),new Point(32+side*23,25),new Point(32+side*13,19)});
                g.FillEllipse(blush,28+side*19,42,8,5);
                int x=32+side*11;
                g.DrawBezier(eyes,x-5,39,x-3,32,x+3,32,x+5,39);
            }
            g.FillEllipse(Brushes.Orange,23,8,18,17);
            g.FillEllipse(Brushes.Gold,25,9,14,13);
            g.FillEllipse(Brushes.DarkGoldenrod,27,15,10,3);
            g.FillEllipse(Brushes.SaddleBrown,29,42,6,4);
            var h=image.GetHicon();
            try {using(var icon=Icon.FromHandle(h)) return (Icon)icon.Clone();}
            finally { DestroyIcon(h); }
        }
    }
}
