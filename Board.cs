using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Net.Http;
using System.Web.Script.Serialization;
using System.Collections.Generic;

sealed partial class Dock
{
    sealed partial class Board : Form
    {
        readonly Dock dock;
        readonly TextBox input = new TextBox();
        readonly string[] units = {"USD","JPY","CNY"};
        readonly string[] signs = {"$","¥","¥"};
        readonly string[] spans = {"1 日","1 周","1 月","3 月","1 年"};
        readonly Color accent = Color.FromArgb(236,159,45);
        static readonly HttpClient client = new HttpClient {Timeout=TimeSpan.FromSeconds(8)};
        double[] rates = {1,0,0};
        string fxDate = "";
        DateTime fetched;
        bool pending, light;
        int currency, row=-1, period=0, mx=-1, my=-1;
        double dollars=100;
        int U(int x) => dock.U(x);
        Color C(int dark,int pale) => Color.FromArgb(unchecked((int)0xff000000)|(light?pale:dark));
        Color fg => C(0xf6f5ef,0x212122);
        Color subtle => C(0xb0afaa,0x646567);
        Color surface => C(0x353433,0xfaf9f6);
        Color positive => C(0x49dc9f,0x008457);
        Color negative => C(0xff796c,0xd4393b);
        Color tint(double n) => n>=0 ? positive : negative;
        bool Rates=>dock.prefs.Converter;
        int ListY=>Rates?190:62;
        int Offset=>!Rates && row>=0?96:0;
        Point? trayAnchor;
        DateTime dismissed;
        Point lastClick;

        public bool JustDismissed(Point cursor) => (DateTime.UtcNow-dismissed).TotalMilliseconds<400 &&
            Math.Abs(cursor.X-lastClick.X)<6 && Math.Abs(cursor.Y-lastClick.Y)<6;
        int Step=>Rates?57:54;
        int HeightUnits => row<0 ? ListY+Step*dock.items.Length+14 : 573-Offset;
        static readonly Dictionary<string,string> Names = new Dictionary<string,string> {
            {"BTCUSDT","Bitcoin"},{"ETHUSDT","Ethereum"},{"IBIT","iShares Bitcoin Trust"},
            {"NVDA","英伟达"},{"MU","美光科技"},{"SNDK","闪迪"},{"TSLA","Tesla"},{"AAPL","Apple"},{"SPY","S&P 500 ETF"},
            {"MSFT","Microsoft"},{"AMD","AMD"},{"GOOGL","Alphabet"},{"QQQ","Invesco QQQ"} };

        public Board(Dock owner)
        {
            dock=owner; light=dock.prefs.Light;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            DoubleBuffered=true;
            KeyPreview=true;
            input.Visible=false;
            input.BorderStyle=BorderStyle.None;
            input.Font=new Font("Segoe UI",U(18),GraphicsUnit.Pixel);
            input.TextAlign=HorizontalAlignment.Right;
            input.MaxLength=12;
            Controls.Add(input);
            input.LostFocus+=(s,e)=>CommitValue();
            KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape) {
                    if(input.Visible) input.Hide();
                    else if(row>=0) SelectRow(-1);
                    else Hide();
                    e.SuppressKeyPress=true;
                }
                if(e.KeyCode==Keys.Enter && input.Visible) { CommitValue(); e.SuppressKeyPress=true; }
            };
            Deactivate+=(s,e)=>{
                lastClick=Cursor.Position;
                dismissed=DateTime.UtcNow;
                Hide();
            };
            MouseLeave+=(s,e)=>{mx=my=-1; Invalidate();};
        }

        public void Open(Point? anchor=null)
        {
            trayAnchor=anchor;
            TopMost=anchor.HasValue||dock.TopMost;
            SelectRow(-1);
            if(dock.Visible) Show(dock); else {Owner=null; Show();}
            Activate();
            foreach(var asset in dock.items) _=asset.Intraday();
            if(Rates) FetchRates();
        }

        public void SelectRow(int index)
        {
            row=index;
            RefreshBars();
            mx=my=-1;
            var area=(trayAnchor.HasValue?Screen.FromPoint(trayAnchor.Value):Screen.FromControl(dock)).WorkingArea;
            ClientSize=new Size(U(390), U(HeightUnits));
            var origin=trayAnchor??new Point(dock.Right,dock.Top);
            int y=origin.Y-Height-U(7);
            if(y<area.Top) y=(trayAnchor?.Y??dock.Bottom)+U(7);
            int x=trayAnchor.HasValue?origin.X-Width/2:origin.X-Width;
            Location=new Point(Math.Max(area.Left,Math.Min(x,area.Right-Width)),
                Math.Max(area.Top,Math.Min(y,area.Bottom-Height)));
            using(var path=Round(0,0,390,HeightUnits,22)) Region=Appearance.Apply(this,!light)?null:new Region(path);
            Invalidate();
        }

        async void FetchRates()
        {
            if(pending || (DateTime.UtcNow-fetched).TotalHours<1) return;
            pending=true;
            try
            {
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(
                    await client.GetStringAsync("https://api.frankfurter.dev/v1/latest?base=USD&symbols=CNY,JPY"));
                var fx=(Dictionary<string,object>)data["rates"];
                double jpy=Convert.ToDouble(fx["JPY"]), cny=Convert.ToDouble(fx["CNY"]);
                if(jpy>0 && cny>0) {
                    rates=new[]{1.0,jpy,cny}; fxDate=(string)data["date"]; fetched=DateTime.UtcNow;
                }
            }
            catch(Exception) { /* Keep any previously dated rates. */ }
            finally {pending=false; if(!IsDisposed) Invalidate();}
        }

        void CommitValue()
        {
            if(!input.Visible) return;
            if(double.TryParse(input.Text,NumberStyles.Number,CultureInfo.CurrentCulture,out double v)
                && v>=0 && v<=999999999 && rates[currency]>0) dollars=v/rates[currency];
            input.Hide();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            mx=(int)(e.X/dock.scale); my=(int)(e.Y/dock.scale)+Offset;
            Cursor=row>=0 && my>=354 && my<466 ? Cursors.Cross : Cursors.Hand;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left) return;
            CommitValue();
            int x=(int)(e.X/dock.scale),y=(int)(e.Y/dock.scale);
            if(y<62) {
                if(x>=332) { Hide(); dock.Edit(); }
                else if(x>=286) {
                    light=!light; dock.prefs.Light=light;
                    try {dock.Save();} catch(System.IO.IOException) {}
                    Appearance.Apply(this,!light);
                    Invalidate();
                }
                else if(x>=244) { Hide(); dock.Edit(1); }
                else if(row>=0) SelectRow(-1);
            }
            else if(Rates && y>=68 && y<146 && x>=18 && x<372) {
                currency=(x-18)/118;
                if(rates[currency]<=0) {FetchRates(); return;}
                input.Bounds=new Rectangle(U(28+currency*118),U(105),U(92),U(26));
                input.BackColor=surface; input.ForeColor=fg;
                input.Text=(dollars*rates[currency]).ToString("0.##");
                input.Show(); input.Focus(); input.SelectAll(); Invalidate();
            }
            else if(row<0 && y>=ListY && y<ListY+dock.items.Length*Step) SelectRow((y-ListY)/Step);
            else if(row>=0 && y+Offset>=246 && y+Offset<282 && x>=24 && x<366) {period=(x-24)*5/342; RefreshBars(); Invalidate();}
            else if(row>=0 && y+Offset>=285 && y+Offset<314 && x>=201 && x<366) ChangeStyle(x>=284);
            else if(row>=0 && y+Offset>=150 && y+Offset<244) SelectRow(-1);
        }

        GraphicsPath Round(int x,int y,int w,int h,int r)
        {
            var path=new GraphicsPath();
            int d=U(r*2);
            path.AddArc(U(x),U(y),d,d,180,90);
            path.AddArc(U(x+w)-d,U(y),d,d,270,90);
            path.AddArc(U(x+w)-d,U(y+h)-d,d,d,0,90);
            path.AddArc(U(x),U(y+h)-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        void Box(Graphics g,int x,int y,int w,int h,int r,Color color,bool stroke=false)
        {
            using(var path=Round(x,y,w,h,r))
            using(var b=new SolidBrush(color))
            using(var p=new Pen(accent,Math.Max(1,U(1)))) {
                g.FillPath(b,path); if(stroke) g.DrawPath(p,path);
            }
        }
        void T(Graphics g,string s,int x,int y,int w,int size,Color color,bool bold=false,int align=0)
        {
            using(var f=new Font("Segoe UI",U(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(color))
            using(var format=new StringFormat(StringFormat.GenericTypographic)){
                format.Alignment=align==1?StringAlignment.Far:align==2?StringAlignment.Center:StringAlignment.Near;
                format.LineAlignment=StringAlignment.Center;
                format.FormatFlags=StringFormatFlags.NoWrap;
                format.Trimming=StringTrimming.EllipsisCharacter;
                g.DrawString(s,f,brush,new RectangleF(U(x),U(y),U(w),U(size+9)),format);
            }
        }
        void Badge(Graphics g,Market m,int y)
        {
            if(dock.prefs.Logos && Appearance.Logo(g,m.Code,new Rectangle(U(23),U(y),U(34),U(34)))) return;
            var color=m.Label=="BTC"?Color.FromArgb(250,150,23):m.Code=="NVDA"?Color.FromArgb(95,156,25):
                m.Code=="IBIT"?Color.FromArgb(51,98,191):Color.FromArgb(111,94,196);
            Box(g,23,y,34,34,17,color);
            T(g,m.Label=="BTC"?"B":m.Label.Substring(0,Math.Min(2,m.Label.Length)),23,y+4,34,15,Color.White,true,2);
        }
        public void RenderBoard(Graphics g)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var b=new LinearGradientBrush(ClientRectangle,C(0x3e3931,0xe8e2d6),C(0x19191b,0xf6f5f2),65f))
                g.FillRectangle(b,ClientRectangle);
            g.DrawIcon(dock.cat,new Rectangle(U(19),U(17),U(32),U(32)));
            T(g,"TickDock",62,7,170,16,fg,true);
            var active=dock.items.Where(m=>m.Last!=null && !m.Last.Old && !m.Failed).ToArray();
            T(g,"自选 "+dock.items.Length,62,31,60,12,subtle);
            T(g,active.Count(m=>m.Last.Change>0)+" 涨",112,31,52,12,positive,true);
            T(g,active.Count(m=>m.Last.Change<0)+" 跌",153,31,52,12,negative,true);
            Box(g,248,15,35,35,17,surface);
            using(var pen=new Pen(fg,Math.Max(1.5f,dock.scale))){
                for(int j=0;j<3;j++){
                    int center=j==1?269:262;
                    g.DrawLine(pen,U(257),U(27+5*j),U(274),U(27+5*j));
                    g.DrawEllipse(pen,U(center-2),U(25+5*j),U(4),U(4));
                }
            }
            Box(g,292,15,35,35,17,surface); Box(g,336,15,35,35,17,surface);
            T(g,light?"暗":"亮",292,21,35,13,fg,true,2); T(g,"+",336,15,35,24,fg,false,2);
            if(Rates) {
                Box(g,13,63,364,87,18,C(0x272727,0xdedbd4));
                for(int i=0;i<3;i++) {
                    int x=19+i*118;
                    Box(g,x,69,114,75,14,surface,currency==i);
                    Box(g,x+10,80,18,18,9,new[]{Color.SteelBlue,Color.IndianRed,Color.DarkOrange}[i]);
                    T(g,signs[i],x+10,79,18,11,Color.White,true,2);
                    T(g,units[i],x+34,77,60,12,subtle,true);
                    double value=dollars*rates[i];
                    T(g,rates[i]==0?"—":value.ToString(i==1?"N0":"N2"),x+4,101,100,value>99999?14:19,fg,false,1);
                }
            }
            if(row<0) {
                if(Rates) T(g,rates[1]>0?"1 USD = "+rates[1].ToString("0.00")+" JPY":pending?"正在读取参考汇率":"汇率不可用",23,153,170,12,subtle);
                if(Rates) T(g,fxDate,198,153,166,12,subtle,false,1);
                for(int i=0;i<dock.items.Length;i++) DrawItem(g,i);
            } else {
                var state=g.Save();
                g.TranslateTransform(0,-U(Offset));
                Detail(g,dock.items[row]);
                g.Restore(state);
            }
        }

        void DrawItem(Graphics g,int i)
        {
            var m=dock.items[i]; var q=m.Last;
            int y=ListY+i*Step;
            if(my>=y && my<y+Step) Box(g,12,y,366,Step,14,surface);
            Badge(g,m,y+(Step-34)/2);
            T(g,m.Label,68,y+4,87,15,fg,true);
            string name=Names.TryGetValue(m.Code,out var friendly)?friendly:!string.IsNullOrEmpty(m.Info?.Name)?m.Info.Name:m.Code;
            T(g,name,68,y+28,125,12,subtle);
            if(q==null) { T(g,m.Failed?"暂无报价":"读取中",253,y+15,112,13,subtle,false,1); return; }
            var color=m.Failed||q.Old?subtle:tint(q.Change);
            T(g,m.Failed?"断线":q.Old?"旧价":q.Session,144,y+6,46,11,q.Delayed?accent:subtle);
            Plot(g,m,true,y);
            T(g,q.PriceText,266,y+3,101,15,fg,true,1);
            Box(g,295,y+31,72,21,10,Color.FromArgb(34,color));
            T(g,q.Percent,295,y+30,72,12,color,true,2);
        }
        void Detail(Graphics g, Market m)
        {
            Box(g,12,159,366,402,17,surface,true);
            T(g,"‹  自选",25,167,65,13,subtle,true);
            T(g,m.Code,100,165,190,16,fg,true,2);
            var q=m.Last;
            if(q==null) {T(g,"暂无报价",25,197,182,20,fg);return;}
            T(g,m.Failed?"断线":q.Old?"旧价":q.Session,280,167,81,13,subtle,false,1);
            T(g,q.PriceText,25,192,230,30,fg,true);
            T(g,q.Percent,220,199,141,20,tint(q.Change),true,1);
            Box(g,24,244,342,36,16,C(0x292928,0xecebe9));
            for(int i=0;i<5;i++){
                if(i==period) Box(g,27+i*68,247,64,30,14,C(0x555451,0xffffff));
                T(g,spans[i],27+i*68,250,64,13,period==i?fg:subtle,i==period,2);
            }
            StyleBar(g,m);
            if(Candles) DrawCandles(g,m);
            else Plot(g,m,false,0);
            T(g,m.Source+(q.Delayed?" · 延迟":"")+(m.Crypto?"  USDT":"  USD"),25,503,214,12,subtle);
            T(g,q.Utc.ToLocalTime().ToString("MM-dd HH:mm:ss"),224,503,139,12,subtle,false,1);
            T(g,Candles && period==0 ?
                (m.BarFailure?"更新失败 · ":"")+m.BarSource+(m.Crypto?" · UTC":" · 美东常规时段") :
                m.Crypto?"Binance  ·  UTC":period==0?"腾讯分时  ·  美东时间":"腾讯日线  ·  美东日期",25,527,250,11,subtle);
            T(g,"本地时间",270,527,93,11,subtle,false,1);
        }

        void Plot(Graphics g,Market m,bool mini,int y)
        {
            bool intraday=mini?m.Minutes.Count>=2:period==0;
            int count=mini?30:(m.Crypto?new[]{0,7,30,90,365}:new[]{0,5,22,65,252})[period];
            var a=intraday?m.Minutes.ToArray():m.Days.Skip(Math.Max(0,m.Days.Count-count)).ToArray();
            if(a.Length<2) {
                if(!mini) T(g,"暂无该时段走势",25,350,338,14,subtle,false,2);
                return;
            }
            int x=mini?195:26, w=mini?66:336, top=mini?y+19:358, h=mini?24:103;
            double lo=a.Min(b=>b.Value),hi=a.Max(b=>b.Value);
            var data=Enumerable.Range(0,a.Length).Select(i=>new PointF(
                U(x)+U(w)*(float)i/(a.Length-1),
                U(top)+U(h)*(float)((hi-a[i].Value)/Math.Max(1e-10,hi-lo)))).ToArray();
            var c=tint(a.Last().Value-a[0].Value);
            using(var pen=new Pen(Color.FromArgb(55,subtle),1)) {
                pen.DashStyle=DashStyle.Dot;
                g.DrawLine(pen,U(x),U(top+h/2),U(x+w),U(top+h/2));
            }
            if(!mini) {
                using(var b=new LinearGradientBrush(new Point(0,U(top)-1),new Point(0,U(top+h)+1),Color.FromArgb(80,c),Color.FromArgb(2,c)))
                    g.FillPolygon(b,data.Concat(new[]{new PointF(U(x+w),U(top+h)),new PointF(U(x),U(top+h))}).ToArray());
                T(g,a[0].Key,26,467,120,11,subtle);
                T(g,a.Last().Key,231,467,131,11,subtle,false,1);
            }
            using(var p=new Pen(c,Math.Max(1.5f,dock.scale*(mini?1.5f:2f))) { LineJoin=LineJoin.Round }) g.DrawLines(p,data);
            int hoverIndex=a.Length-1;
            if(!mini){
                if(mx>=x&&mx<=x+w&&my>=top-8&&my<=top+h+8) {
                    hoverIndex=(int)Math.Round((mx-x)*(a.Length-1)/(double)w);
                    using(var p=new Pen(subtle))g.DrawLine(p,data[hoverIndex].X,U(top),data[hoverIndex].X,U(top+h));
                    T(g,a[hoverIndex].Key+"    "+a[hoverIndex].Value.ToString("N2"),26,324,320,14,fg,true);
                } else {
                    T(g,"低  "+lo.ToString("N2"),26,324,160,12,subtle);
                    T(g,"高  "+hi.ToString("N2"),189,324,173,12,subtle,false,1);
                }
            }
            var dot=data[hoverIndex];
            float r=mini?U(2):U(4);
            using(var brush=new SolidBrush(c))g.FillEllipse(brush,dot.X-r,dot.Y-r,2*r,2*r);
        }
        protected override void OnPaint(PaintEventArgs e)=>RenderBoard(e.Graphics);

        public void Sample(bool day,int index,string path,int span=2,bool hover=false)
        {
            period=span; light=day; rates=new[]{1.0,160.82,6.6743}; fxDate="示例汇率";
            SelectRow(index);
            if(hover){mx=192;my=405;}
            using(var image=new Bitmap(Width,Height)){
                using(var g=Graphics.FromImage(image))RenderBoard(g);
                image.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
