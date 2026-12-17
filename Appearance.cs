using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Appearance
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int key,ref int value,int size);
    static bool Set(Form f,int key,int v)=>DwmSetWindowAttribute(f.Handle,key,ref v,4)==0;
    public static bool Apply(Form form,bool dark,bool compact=false)
    {
        if(SystemInformation.HighContrast) return false;
        Set(form,20,dark?1:0);
        if(!Set(form,33,compact?3:2)) return false;
        if(form.FormBorderStyle!=FormBorderStyle.None) Set(form,38,2); // DWMSBT_MAINWINDOW on Windows 11 22H2+
        Set(form,34,ColorTranslator.ToWin32(dark?Color.FromArgb(72,72,74):Color.FromArgb(212,212,215)));
        return true;
    }
    public static bool Logo(Graphics g,string code,Rectangle rect)
    {
        var image=Catalog.Picture(code);
        if(image==null) return false;
        var state=g.Save();
        using(var circle=new System.Drawing.Drawing2D.GraphicsPath()) {
            circle.AddEllipse(rect);
            g.SetClip(circle);
            g.FillEllipse(Brushes.White,rect);
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,rect);
        }
        g.Restore(state);
        return true;
    }
}
