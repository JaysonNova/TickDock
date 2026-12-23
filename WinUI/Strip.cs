using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace TickDockUI;

public partial class App
{
    Action paintStrip;
    void LayoutStrip()
    {
        over = false;
        paintStrip = null;
        if (prefs.TrayOnly) { strip.AppWindow.Hide(); return; }
        var area = DisplayArea.Primary.WorkArea;
        strip.AppWindow.Move(new(area.X+10, area.Y+10));
        double scale = Scale(strip);
        bool cycle = prefs.Layout == Strip.Cycle, stack = prefs.Layout == Strip.Stack;
        double w = (stack ? 173 : 278) + (prefs.Logos ? 32 : 0), h = stack ? 60 : 45;
        int n = cycle ? 1 : items.Length;
        int cols = Math.Clamp((int)((area.Width-20)/scale/w),1,n), rows = (n+cols-1)/cols;
        var grid = new Grid { Background = Brush(0x141d2b), RequestedTheme = ElementTheme.Dark };
        for (int i=0;i<cols;i++) grid.ColumnDefinitions.Add(new() { Width = new(w) });
        for (int i=0;i<rows;i++) grid.RowDefinitions.Add(new() { Height = new(h) });
        for (int i=0;i<items.Length;i++)
        {
            var m = items[i];
            int index = i;
            var price = Text("",15,true);
            var label = Text(m.Label,13,true);
            var status = Text("",11,false,.75);
            var pct = Text("",13,true);
            var line = stack ? (FrameworkElement)Stack(1,Row((0,price),(-1,status)),Row((0,label),(-1,pct))) :
                Row((50,label),(0,price),(-1,pct),(-1,status));
            if (prefs.Logos) line = Row((24,Badge(m,24,ref paintStrip)),(0,line));
            line.Margin = new(10,0,10,0);
            line.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(line,cycle ? 0 : i%cols);
            Grid.SetRow(line,cycle ? 0 : i/cols);
            grid.Children.Add(line);
            paintStrip += () => {
                line.Visibility = cycle && current!=index ? Visibility.Collapsed : Visibility.Visible;
                price.Text = m.Last?.PriceText ?? "—";
                pct.Text = m.Last?.Percent ?? "";
                pct.Foreground = Trend(m.Last?.Change>=0,false);
                status.Text = m.Failed ? "断线" : m.Last is Quote q ? q.Old ? "旧价" : q.Session+(q.Delayed?" •":"") : "…";
            };
        }
        paintStrip();
        grid.PointerEntered += (_,_) => over=true;
        grid.PointerExited += (_,_) => over=false;
        grid.RightTapped += (_,_) => Menu();
        PointInt32 start=default, origin=default;
        bool down=false, moved=false;
        grid.PointerPressed += (_,e) => {
            if (!e.GetCurrentPoint(grid).Properties.IsLeftButtonPressed) return;
            start=Tray.Cursor; origin=strip.AppWindow.Position;
            down=grid.CapturePointer(e.Pointer); moved=false;
        };
        grid.PointerMoved += (_,_) => {
            if (!down) return;
            var p=Tray.Cursor;
            moved |= Math.Abs(p.X-start.X)+Math.Abs(p.Y-start.Y)>4*scale;
            if (moved) strip.AppWindow.Move(new(origin.X+p.X-start.X,origin.Y+p.Y-start.Y));
        };
        grid.PointerCaptureLost += (_,_) => down=false;
        grid.PointerReleased += (_,e) => {
            if (!down) return;
            down=false;
            grid.ReleasePointerCapture(e.Pointer);
            if (!moved) Toggle();
        };
        strip.Content=grid;
        int width=(int)Math.Ceiling(w*cols*scale),height=(int)Math.Ceiling(h*rows*scale);
        strip.AppWindow.MoveAndResize(new(area.X+area.Width-width-10,area.Y+area.Height-height-8,width,height));
        strip.AppWindow.Show(false);
    }
}
