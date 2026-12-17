using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

sealed partial class Dock
{
    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Contains("--check"))
        {
            using (var app = new Dock(true))
            {
                int result=0;
                app.RunDesktop(async () =>
                {
                    try {
                        Check(!app.Visible && app.tick.Enabled,"tray startup");
                        var bars=System.Threading.Tasks.Task.WhenAll(app.items.Select(x=>x.GetBars()));
                        var lookup=Catalog.Search("NVDA",System.Threading.CancellationToken.None);
                        app.ToggleBoard(Cursor.Position);
                        Check(!app.Visible && app.board.Visible,"tray panel");
                        await System.Threading.Tasks.Task.Delay(22000);
                        try { Console.WriteLine("results="+(await lookup).Length); } catch(Exception) {}
                        File.WriteAllText("lookup.txt",lookup.Status==System.Threading.Tasks.TaskStatus.RanToCompletion ?
                            "NVDA search: "+lookup.Result.Length : "search unavailable");

                        await bars;
                        app.board.Sample(true,-1,"cat-panel.png");
                        app.prefs.Candles=true;
                        app.board.Sample(true,1,"candles.png",0);
                        app.board.Sample(true,1,"hover.png",0,true);
                        app.board.Sample(false,0,"crypto.png",0);
                        app.board.Sample(true,2,"year.png",4);
                        app.board.Sample(false,1,"daily.png",2);
                        app.prefs.Candles=false;
                        app.board.SelectRow(1);
                        Check(app.board.Height==app.U(477),"compact details");
                        app.board.Hide();
                        app.SetTrayOnly(false);
                        Check(app.Visible,"restore strip");
                        app.SetTrayOnly(true);
                        Check(!app.Visible,"hide strip");
                        app.prefs.Converter=true;
                        app.board.Sample(false,-1,"brands.png");
                        app.board.Sample(true,1,"stock.png");
                        foreach(var mode in new[]{Strip.Side,Strip.Stack,Strip.Cycle}){
                            app.prefs.Layout=mode;
                            app.Arrange(true);
                            using(var im=new Bitmap(app.Width,app.Height)){
                                using(var gfx=Graphics.FromImage(im))app.Render(gfx);
                                im.Save(mode.ToString()+".png",System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                        app.prefs.Converter=false;
                        using(var preferences=new Preferences(app,1)){
                            preferences.Show();
                            using(var im=new Bitmap(preferences.Width,preferences.Height)){
                                preferences.DrawToBitmap(im,new Rectangle(Point.Empty,im.Size));
                                im.Save("settings.png",System.Drawing.Imaging.ImageFormat.Png);
                            }
                            preferences.Close();
                        }
                        app.board.SelectRow(1);
                        app.board.Hide();
                        File.WriteAllLines("check.txt", app.items.Select(m => m.Code + " " +
                            (m.Last == null ? "unavailable" : m.Last.Session + " " + m.Last.PriceText) +
                            " candles="+m.SessionBars.Length+" provider="+m.BarSource+" daily="+m.DailyBars.Length+" logo=" + (Catalog.Picture(m.Code)!=null) + " source=" + m.Source + " stream=" + m.Streaming + " feed=" + m.FeedState + " events=" + m.Received + " minutes=" + m.Minutes.Count + " bars=" + m.Days.Count + " " + m.Error));
                    } catch(Exception ex) {
                        result=1;
                        File.WriteAllText("error.txt",ex.ToString());
                    } finally { app.Close(); }
                });
                return result;
            }
        }
        if (args.Contains("--test"))
        {
            try { Test(); return 0; }
            catch(Exception e) { File.WriteAllText("error.txt",e.ToString()); return 1; }
        }
        using (var single = new System.Threading.Mutex(true, @"Local\TickDock.UI", out var first))
        {
            if (first) {using(var dock=new Dock(false)) dock.RunDesktop();}
            else MessageBox.Show("TickDock 已在运行。单击系统托盘小猫即可打开自选。");
        }
        return 0;
    }

    static void Check(bool value,string name)
    {
        if (!value) throw new Exception(name);
    }

    static void Test()
    {
        var us=Market.ParseBar(new object[]{"2026-12-15","23","24","26","22"},true);
        Check(us.Open==23 && us.Close==24 && us.High==26 && us.Low==22,"Tencent mapping");
        var coin=Market.ParseBar(new object[]{1000L,"23","26","22","24"},false);
        Check(coin.Close==24 && coin.Low==22 && coin.High==26,"Binance mapping");
        Check(Candle.From(DateTime.Today,10,9,7,8)==null,"invalid high");
        var monday=new DateTime(2026,12,14,9,30,0);
        foreach(int shift in new[]{0,5,10}){
            var fiveMinute=Enumerable.Range(0,288).Select(i=>Candle.From(monday.AddMinutes(shift+5*i),1,3,1,2)).ToList();
            var chart=Market.QuarterHours(fiveMinute);
            Check(chart.Length==96 && chart.First().Time>=fiveMinute.First().Time,"rolling 15m");
        }
        var merged=Candle.Combine(new[]{Candle.From(monday,10,14,7,13),Candle.From(monday.AddMinutes(5),13,15,11,12)},t=>t.Date);
        Check(merged.Length==1 && merged[0].Open==10 && merged[0].High==15 && merged[0].Low==7 && merged[0].Close==12,"OHLC aggregate");
        Check(Market.RegularSession(new[]{Candle.From(monday,1,1,1,1),Candle.From(monday.AddDays(1),2,2,2,2),
            Candle.From(monday.AddDays(1).AddHours(7),3,3,3,3)}).Single().Close==2,"latest session");
        Check(Parse("btc,IBIT nvda BTCUSDT").Length==3 && Parse("x/?")==null,"symbols");
        Check(Catalog.Match("英伟达").Single().Code=="NVDA","Chinese search");
        Check(Catalog.ParseResults(@"{""symbols"":[{""symbol"":""IBM"",""prefix"":""NYSE"",""logoid"":""ibm""}]}").Single().Logo=="ibm","symbol lookup");
        var testPath=Path.GetTempFileName();
        try {
            File.WriteAllText(testPath,"{\"Layout\":2,\"Interval\":4}");
            var migrated=Options.Read(testPath);
            Check(migrated.TrayOnly && !migrated.Converter && migrated.Layout==Strip.Stack,"upgrade defaults");
            var opt=new Options {TrayOnly=false, Converter=true, Layout=Strip.Stack, Interval=12, Candles=true, Mirror=false, First=Priority.Tencent,
                Assets=new[]{Catalog.Find("IBIT")}};
            File.WriteAllText(testPath,new JavaScriptSerializer().Serialize(opt));
            var saved=Options.Read(testPath);
            Check(saved.Candles && !saved.TrayOnly && saved.Converter && saved.Layout==Strip.Stack && !saved.Mirror && saved.Interval==12 && saved.First==Priority.Tencent &&
                saved.Assets.Single().Code=="IBIT","settings persistence");
        } finally {File.Delete(testPath);}
        var a=new Quote{Utc=DateTime.UtcNow,Session="盘中"};
        var b=new Quote{Utc=a.Utc.AddSeconds(5),Session="盘中"};
        Check(Market.Preferred(a,b,Priority.TradingView)==a && Market.Preferred(a,b,Priority.Tencent)==b,"preferred source");
        b.Utc=a.Utc.AddSeconds(31);
        Check(Market.Preferred(a,b,Priority.TradingView)==b && Market.Preferred(a,null,Priority.Tencent)==a,"fallback");
        var q = new string[33];
        q[0]="delay"; q[2]="IBIT.OQ"; q[3]="43"; q[30]="2026-07-14 16:00:00"; q[32]="-1";
        var pan = new Dictionary<string,object> {{"last","44.75"},{"pct","4.07"},{"time","2026-07-15 08:55:00"}};
        string body = new JavaScriptSerializer().Serialize(new { data=new { usIBIT=new { qt=new { usIBIT=q }, pandata=pan,
            day=new[]{new[]{"2026-07-13","0","42"},new[]{"2026-07-14","0","43"},new[]{"2026-07-15","0","44"}} } } });
        var m = new Market("IBIT");
        m.ReadStock(body,"usIBIT");
        Check(m.Last.Session=="盘前" && m.Last.Utc.Hour==12 && m.Last.Price==44.75 && m.Days.Count==3,"pre-market and DST");
        pan["time"]="2026-07-14 18:55:00";
        Check(Market.Stock(43,-1,q[30],pan,false).Session=="盘后","post");
        pan["time"]="2026-07-14 21:55:00";
        Check(Market.Stock(43,-1,q[30],pan,false).Session=="夜盘","overnight");
        Check(Market.Stock(43,-1,"2026-12-16 10:01:30",pan,false).Utc.Hour==15,"winter and stale extended price");
        var btc = new Market("BTCUSDT");
        btc.Coin(@"{""symbol"":""BTCUSDT"",""lastPrice"":""65201.01"",""priceChangePercent"":""2.3"",""closeTime"":1000}",false);
        btc.Coin(@"{""s"":""BTCUSDT"",""c"":""65210"",""P"":""2.35"",""E"":2000}",true);
        Check(btc.Last.Price==65210 && btc.Last.Old && btc.Streaming,"stream");
        var feed = new Market("NVDA");
        var fields = new Dictionary<string,object>{{"lp",132.5},{"lp_time",1721151660L},{"chp",1.75},{"update_mode","streaming"}};
        feed.Accept(fields);
        Check(feed.Source=="TradingView" && !feed.Last.Delayed && feed.Last.Price==132.5,"TV quote");
        fields["lp_time"]=1721151600L;
        fields["lp"]=131;
        feed.Accept(fields);
        Check(feed.Last.Price==132.5 && feed.Source=="TradingView","out of order quote");
        using (var f=new Dock(true))
        {
            Check(Parse("BTC ETH NVDA IBIT MU AMD SNDK MSTR").Length==8,"eight symbols");
            using(var form=new Preferences(f,0)){Check(form.Controls.Count>=3,"settings");}
            f.prefs.Layout=Strip.Cycle;
            f.prefs.Interval=2;
            f.Rotate(true); f.Rotate(true);
            Check(f.current==0,"pause");
            f.Rotate(false);f.Rotate(false);
            Check(f.current==1 && f.VisibleCount==1,"rotation");
            f.prefs.Layout=Strip.Side;
            f.items[0]=btc;
            f.items[1]=m;
            f.items[2].Last=new Quote { Price=136.52,Change=-0.83,Session="盘前",Delayed=true };
            foreach(var asset in f.items) asset.Last.Utc=DateTime.UtcNow;
            m.Days.Clear();
            double[] demoPrices={40,41,40.4,41.5,42,41.2,40,38.8,39.1,40.8,41,40.3,41.2,41.1,42.8,42.3,43.8,45,44.1,44.5,43,42.6,43.1,42,42.4,43.3,44.4,43.6,44,44.75};
            for(int j=0;j<demoPrices.Length;j++) m.Days.Add(new KeyValuePair<string,double>("06/"+(j+1).ToString("00"),demoPrices[j]));
            btc.Days=m.Days.Select(x=>new KeyValuePair<string,double>(x.Key,x.Value*1450)).ToList();
            f.items[2].Days=m.Days.Select(x=>new KeyValuePair<string,double>(x.Key,180-x.Value)).ToList();
            using(var panel=new Board(f)){
                panel.Sample(false,-1,"list.png");
                panel.Sample(true,1,"detail.png");
            }
            using(var bitmap = new Bitmap(f.Width,f.Height))
            {
                using(var g = Graphics.FromImage(bitmap)) f.Render(g);
                bitmap.Save("preview.png",System.Drawing.Imaging.ImageFormat.Png);
            }
            f.prefs.Layout=Strip.Stack;
            f.Arrange(true);
            using(var bitmap=new Bitmap(f.Width,f.Height)){
                using(var g=Graphics.FromImage(bitmap)) f.Render(g);
                bitmap.Save("stack.png",System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
