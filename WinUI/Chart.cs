using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace TickDockUI;

public partial class App
{
    // Rebuild geometry only when a series changes, not on each quote tick.
    sealed class Chart
    {
        readonly Market market;
        readonly bool mini, light;
        readonly double width, height;
        public readonly Canvas Canvas;
        public readonly TextBlock Caption = Text("",12,true);
        readonly Line cursor;
        string[] labels = [];
        string summary;
        object lastSeries;
        int lastPeriod = -1, count;
        bool wasCandles;
        public Chart(Market m, double w, double h, bool day, bool small)
        {
            market=m; width=w; height=h; light=day; mini=small;
            Canvas=new Canvas { Width=w, Height=h, Background=Brush(0), VerticalAlignment=VerticalAlignment.Center };
            Canvas.Background.Opacity=0;
            if (mini) return;
            cursor=new Line { Y1=0,Y2=h,Stroke=Brush(0x8291a5),StrokeThickness=1,Visibility=Visibility.Collapsed };
            Canvas.PointerMoved += (_,e) => {
                if (labels.Length==0) return;
                var i=Math.Clamp((int)(e.GetCurrentPoint(Canvas).Position.X/w*labels.Length),0,labels.Length-1);
                Caption.Text=labels[i];
                cursor.X1=cursor.X2=X(i);
                cursor.Visibility=Visibility.Visible;
            };
            Canvas.PointerExited += (_,_) => { Caption.Text=summary; cursor.Visibility=Visibility.Collapsed; };
        }
        double X(int i) => width*(i+.5)/labels.Length;
        static string Money(double n) => n.ToString(n<1 ? "0.00######" : "0.00##");
        public void Update(int period,bool candles)
        {
            var m=market;
            var points=(mini ? m.Minutes.Count>=2 : period==0) ? m.Minutes : m.Days;
            object series=candles ? (period==0 ? m.SessionBars : m.DailyBars) : points;
            int size=candles ? ((Candle[])series).Length : points.Count;
            if (series==lastSeries && period==lastPeriod && candles==wasCandles && count==size) return;
            lastSeries=series; lastPeriod=period; wasCandles=candles; count=size;
            Canvas.Children.Clear();
            labels=[];
            double lo,hi;
            double Y(double value) => 3+(height-6)*(hi==lo ? .5 : (hi-value)/(hi-lo));
            if (candles)
            {
                var bars=m.ChartBars(period);
                if (bars.Length==0) { Caption.Text=summary="暂无完整开高低收数据，可切换到折线图"; return; }
                lo=bars.Min(b=>b.Low); hi=bars.Max(b=>b.High);
                string Stamp(Candle b) => b.Time.ToString(period==0 ? "MM/dd HH:mm" : "yyyy/MM/dd");
                labels=bars.Select(b=>$"{Stamp(b)}   开 {Money(b.Open)}  高 {Money(b.High)}  低 {Money(b.Low)}  收 {Money(b.Close)}").ToArray();
                double bw=Math.Clamp(width/bars.Length*.65,1,22);
                for(int i=0;i<bars.Length;i++)
                {
                    var b=bars[i];
                    var color=Trend(b.Close>=b.Open,light);
                    Canvas.Children.Add(new Line { X1=X(i),X2=X(i),Y1=Y(b.High),Y2=Y(b.Low),Stroke=color,StrokeThickness=1 });
                    var body=new Rectangle { Fill=color,Width=bw,Height=Math.Max(1,Math.Abs(Y(b.Open)-Y(b.Close))) };
                    Microsoft.UI.Xaml.Controls.Canvas.SetLeft(body,X(i)-bw/2);
                    Microsoft.UI.Xaml.Controls.Canvas.SetTop(body,Y(Math.Max(b.Open,b.Close)));
                    Canvas.Children.Add(body);
                }
                summary=$"{Stamp(bars[0])} – {Stamp(bars[^1])}   高 {Money(hi)}   低 {Money(lo)}";
            }
            else
            {
                int n=mini ? 30 : (m.Crypto ? new[]{0,7,30,90,365} : new[]{0,5,22,65,252})[period];
                var data=points==m.Minutes ? points.ToArray() : points.TakeLast(n).ToArray();
                if(data.Length<2) { Caption.Text=summary="暂无该时段走势"; return; }
                lo=data.Min(p=>p.Value); hi=data.Max(p=>p.Value);
                labels=data.Select(p=>p.Key+"    "+Money(p.Value)).ToArray();
                var line=new Polyline { Stroke=Trend(data[^1].Value>=data[0].Value,light),StrokeThickness=mini?1.5:2,Points=new PointCollection() };
                for(int i=0;i<data.Length;i++) line.Points.Add(new Point(X(i),Y(data[i].Value)));
                Canvas.Children.Add(line);
                summary=$"{data[0].Key} – {data[^1].Key}    高 {Money(hi)}    低 {Money(lo)}";
            }
            if (!mini) { cursor.Visibility=Visibility.Collapsed; Canvas.Children.Add(cursor); Caption.Text=summary; }
        }
    }
}
