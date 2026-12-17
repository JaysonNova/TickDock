using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Globalization;

sealed partial class Dock
{
    sealed partial class Board
    {
        bool Candles=>dock.prefs.Candles;
        public async void RefreshBars()
        {
            if(!Candles || row<0 || row>=dock.items.Length || period!=0)return;
            await dock.items[row].GetBars();
            if(!IsDisposed)Invalidate();
        }

        void ChangeStyle(bool candles)
        {
            dock.prefs.Candles=candles;
            try{dock.Save();}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
            RefreshBars();
            Invalidate();
        }

        void StyleBar(Graphics g, Market m)
        {
            string interval=period==0?(m.Crypto?"15 分钟":"5 分钟"):period==4?"周线":"日线";
            T(g,Candles?interval:period==0?"分时走势":"价格走势",26,285,144,12,subtle,true);
            Box(g,201,285,165,28,13,C(0x292928,0xecebe9));
            Box(g,Candles?284:203,287,80,24,11,C(0x555451,0xffffff));
            T(g,"折线图",203,288,80,12,Candles?subtle:fg,!Candles,2);
            T(g,"蜡烛图",284,288,80,12,Candles?fg:subtle,Candles,2);
        }

        string Money(double value)=>value.ToString(value<1?"0.00######":"0.00##",CultureInfo.InvariantCulture);
        void DrawCandles(Graphics g,Market m)
        {
            var bars=m.ChartBars(period);
            int n=bars.Length;
            if(n==0){
                bool waiting=period==0 && (m.LoadingBars || (m.Crypto && !m.BarFailure));
                T(g,waiting?"正在获取蜡烛图…":"暂无完整开高低收数据，可切换到折线图",22,399,346,13,subtle,false,2);
                return;
            }
            const int x=26, w=336, top=358, h=103;
            float pitch=(float)U(w)/n;
            double min=bars.Min(v=>v.Low), max=bars.Max(v=>v.High);
            float Y(double price)=>U(top)+U(h)*(float)(max==min ? .5 : (max-price)/(max-min));
            bool over=mx>=x && mx<=x+w && my>=top-4 && my<=top+h+4;
            int selected=over?Math.Min(n-1,(mx-x)*n/w):n-1;
            var bar=bars[selected];
            string stamp=bar.Time.ToString(period==0?"MM/dd HH:mm":"yyyy/MM/dd",CultureInfo.InvariantCulture);
            T(g,stamp,26,315,118,12,subtle,true);
            T(g,"开 "+Money(bar.Open),144,315,103,12,fg);
            T(g,"收 "+Money(bar.Close),245,315,117,12,tint(bar.Close-bar.Open),true,1);
            T(g,period==4?"周起始日":over?"选中时间":"最近一根",26,334,108,11,subtle);
            T(g,"高 "+Money(bar.High),144,334,103,12,fg);
            T(g,"低 "+Money(bar.Low),245,334,117,12,fg,false,1);
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.None;
            using(var grid=new Pen(Color.FromArgb(44,subtle),1){DashStyle=DashStyle.Dot})
                for(int i=0;i<=2;i++)g.DrawLine(grid,U(x),U(top)+i*U(h)/2,U(x+w),U(top)+i*U(h)/2);
            int body=Math.Max(1,Math.Min(U(16),(int)(pitch*.70)));
            using(var up=new SolidBrush(positive))
            using(var down=new SolidBrush(negative))
            using(var flat=new SolidBrush(subtle))
            using(var marker=new SolidBrush(Color.FromArgb(33,subtle))){
                for(int i=0;i<n;i++){
                    var b=bars[i];
                    int center=U(x)+(int)((i+.5f)*pitch);
                    if(over&&i==selected)g.FillRectangle(marker,center-pitch/2,U(top),pitch,U(h));
                    var brush=b.Open==b.Close?flat:b.Close>b.Open?up:down;
                    var y1=Y(b.Open);var y2=Y(b.Close);
                    int wick=Math.Max(1,U(1));
                    g.FillRectangle(brush,center-wick/2,Y(b.High),wick,Math.Max(1,Y(b.Low)-Y(b.High)));
                    g.FillRectangle(brush,center-body/2,Math.Min(y1,y2),body,Math.Max(1,Math.Abs(y1-y2)));
                }
            }
            g.Restore(state);
            var fmt=period==0?"HH:mm":period==4?"yy/MM/dd":"MM/dd";
            T(g,bars[0].Time.ToString(fmt,CultureInfo.InvariantCulture),26,466,101,11,subtle);
            T(g,n+" 根",129,466,132,11,subtle,false,2);
            T(g,bars.Last().Time.ToString(fmt,CultureInfo.InvariantCulture),261,466,101,11,subtle,false,1);
        }
    }
}
