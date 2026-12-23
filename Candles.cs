using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Globalization;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class Candle
{
    public readonly DateTime Time;
    public readonly double Open,High,Low,Close;
    Candle(DateTime time,double o,double h,double l,double c)
    {
        Time=time; Open=o; High=h; Low=l; Close=c;
    }

    public static Candle From(DateTime time,double o,double h,double l,double c)
    {
        if(!(l>0 && l<=Math.Min(o,c) && h>=Math.Max(o,c) && h<double.PositiveInfinity))return null;
        return new Candle(time,o,h,l,c);
    }

    // Only aggregate real OHLC bars, never samples from the line series.
    public static Candle[] Combine(IEnumerable<Candle> source,Func<DateTime,DateTime> bucket)
    {
        return source.OrderBy(b=>b.Time).GroupBy(b=>bucket(b.Time))
            .Select(g=>new Candle(g.Key,g.First().Open,g.Max(b=>b.High),g.Min(b=>b.Low),g.Last().Close)).ToArray();
    }
}

sealed partial class Market
{
    internal Candle[] DailyBars=Array.Empty<Candle>(), SessionBars=Array.Empty<Candle>();
    internal string BarSource="";
    internal bool LoadingBars, BarFailure;
    readonly Dictionary<ChartRange, Candle[]> rangeBars = new();
    readonly Dictionary<ChartRange, DateTime> rangeFetched = new();
    readonly SemaphoreSlim chartGate = new(1, 1);

    internal static Candle ParseBar(object[] v,bool tencent)
    {
        if(v.Length<5||v.Take(5).Any(x=>x==null))return null;
        try {
            var time=tencent?DateTime.ParseExact((string)v[0],"yyyy-MM-dd",CultureInfo.InvariantCulture):
                DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(v[0])).UtcDateTime;
            return tencent ? Candle.From(time,Num(v[1]),Num(v[3]),Num(v[4]),Num(v[2])):
                Candle.From(time,Num(v[1]),Num(v[2]),Num(v[3]),Num(v[4]));
        } catch(Exception) {return null;}
    }

    public Candle[] ChartBars(int period)
    {
        if(period==0)return SessionBars;
        int count=Crypto?new[]{0,7,30,90,365}[period]:new[]{0,5,22,65,252}[period];
        var history=DailyBars.Skip(Math.Max(0,DailyBars.Length-count));
        if(period!=4)return history.ToArray();
        return Candle.Combine(history,t=>t.Date.AddDays(-(((int)t.DayOfWeek+6)%7)));
    }

    public Candle[] ChartBars(ChartRange range)
    {
        if (rangeBars.TryGetValue(range, out var bars)) return bars;
        return range == ChartRange.Day ? SessionBars : DailyBars;
    }

    internal static Candle[] RegularHours(IEnumerable<Candle> bars)
    {
        return bars.Where(b => b != null
            && b.Time.TimeOfDay >= TimeSpan.FromMinutes(570)
            && b.Time.TimeOfDay < TimeSpan.FromHours(16))
            .OrderBy(b => b.Time)
            .GroupBy(b => b.Time)
            .Select(g => g.Last())
            .ToArray();
    }

    internal static Candle[] RegularSession(IEnumerable<Candle> bars)
    {
        var valid = RegularHours(bars);
        if (valid.Length == 0) return valid;
        var date = valid[valid.Length - 1].Time.Date;
        return valid.Where(b => b.Time.Date == date).ToArray();
    }

    static Candle StockBar(object stamp,object o,object h,object l,object c)
    {
        if(o==null||h==null||l==null||c==null)return null;
        DateTime utc=DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(stamp)).UtcDateTime;
        return Candle.From(TimeZoneInfo.ConvertTimeFromUtc(utc,Eastern),Num(o),Num(h),Num(l),Num(c));
    }

    async Task<Candle[]> TradingViewBars(string resolution, int count)
    {
        if(Symbol==null)return Array.Empty<Candle>();
        using(var ws=new ClientWebSocket())
        using(var timeout=new CancellationTokenSource(8000)){
            string id="cs_"+Guid.NewGuid().ToString("N").Substring(0,12);
            ws.Options.SetRequestHeader("Origin","https://www.tradingview.com");
            await ws.ConnectAsync(new Uri("wss://data.tradingview.com/socket.io/websocket?type=chart"),timeout.Token);
            async Task Send(string s){
                var bytes=Encoding.UTF8.GetBytes("~m~"+s.Length+"~m~"+s);
                await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,timeout.Token);
            }
            var json=new JavaScriptSerializer();
            Task Call(string m,params object[] p)=>Send(json.Serialize(new{m,p}));
            await Call("chart_create_session",id,"");
            await Call("resolve_symbol",id,"sym","="+json.Serialize(new{symbol=Symbol,session="regular",adjustment="splits"}));
            await Call("create_series",id,"s1","s1","sym",resolution,count,"");
            var buf=new byte[262144];
            while(ws.State==WebSocketState.Open){
                int n=0;
                WebSocketReceiveResult part;
                do {
                    part=await ws.ReceiveAsync(new ArraySegment<byte>(buf,n,buf.Length-n),timeout.Token);
                    if(part.MessageType!=WebSocketMessageType.Text || (n+=part.Count)>=buf.Length)throw new FormatException();
                }while(!part.EndOfMessage);
                var frames=Encoding.UTF8.GetString(buf,0,n).Split(new[]{"~m~"},StringSplitOptions.None);
                for(int i=2;i<frames.Length;i+=2){
                    var data=frames[i];
                    if(data.StartsWith("~h~")){await Send(data);continue;}
                    if(!data.StartsWith("{"))continue;
                    var message=Json(data);
                    if(!message.TryGetValue("m",out var method))continue;
                    if(method.ToString().Contains("error"))return Array.Empty<Candle>();
                    if((string)method!="timescale_update")continue;
                    var series=(Map)((object[])message["p"])[1];
                    if(!series.TryGetValue("s1",out object set) || !((Map)set).TryGetValue("s",out object values))continue;
                    var rows=((object[])values).Cast<Map>().Select(r=>(object[])r["v"]).Where(v=>v.Length>=5);
                    return rows.Select(v => StockBar(v[0],v[1],v[2],v[3],v[4]))
                        .Where(v => v != null)
                        .ToArray();
                }
            }
        }
        return Array.Empty<Candle>();
    }

    async Task<Candle[]> YahooBars()
    {
        string ticker=Uri.EscapeDataString(Code.Replace('.','-'));
        using(var request=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,
            "https://query1.finance.yahoo.com/v8/finance/chart/"+ticker+"?interval=5m&range=5d&includePrePost=false")){
            request.Headers.UserAgent.ParseAdd("Mozilla/5.0");
            using(var response=await Web.SendAsync(request)){
                response.EnsureSuccessStatusCode();
                var root=(Map)Json(await response.Content.ReadAsStringAsync())["chart"];
                var result=(Map)((object[])root["result"])[0];
                var prices=(Map)((object[])((Map)result["indicators"])["quote"])[0];
                object[] Field(string key)=>(object[])prices[key];
                return RegularSession(((object[])result["timestamp"]).Select((t,i)=>
                    StockBar(t,Field("open")[i],Field("high")[i],Field("low")[i],Field("close")[i])));
            }
        }
    }

    public Task GetBars() => GetBars(ChartRange.Day);

    public async Task GetBars(ChartRange range)
    {
        if (Crypto && range == ChartRange.Day && SessionBars.Length > 0
            && IsFresh(range)) return;
        if (!Crypto && rangeBars.ContainsKey(range)
            && IsFresh(range)) return;

        await chartGate.WaitAsync();
        try
        {
            if (!Crypto && rangeBars.ContainsKey(range)
                && IsFresh(range)) return;

            LoadingBars = true;
            var plan = range.Plan();
            Candle[] bars;
            var source = "TradingView";

            try
            {
                bars = Crypto
                    ? await BinanceBars(plan)
                    : await TradingViewBars(plan.Resolution, plan.Count);
            }
            catch (Exception)
            {
                bars = Array.Empty<Candle>();
            }

            if (bars.Length == 0 && !Crypto && range == ChartRange.Day)
            {
                try
                {
                    bars = await YahooBars();
                    source = "Yahoo";
                }
                catch (Exception)
                {
                    bars = Array.Empty<Candle>();
                }
            }

            bars = TrimChartBars(bars, range);
            if (bars.Length < 2) throw new FormatException();

            rangeBars[range] = bars;
            rangeFetched[range] = DateTime.UtcNow;
            if (range == ChartRange.Day) SessionBars = bars;
            BarSource = source;
            BarFailure = false;
        }
        catch (Exception)
        {
            BarFailure = true;
        }
        finally
        {
            LoadingBars = false;
            chartGate.Release();
        }
    }

    bool IsFresh(ChartRange range) => rangeFetched.TryGetValue(range, out var fetched)
        && DateTime.UtcNow - fetched < TimeSpan.FromMinutes(1);

    async Task<Candle[]> BinanceBars(ChartPlan plan)
    {
        var interval = plan.Resolution switch
        {
            "1" => "1m",
            "5" => "5m",
            "30" => "30m",
            "120" => "2h",
            "1D" => "1d",
            _ => throw new ArgumentOutOfRangeException(nameof(plan))
        };
        var response = await Web.GetStringAsync(
            Binance + "klines?symbol=" + Code + "&interval=" + interval + "&limit=" + plan.Count);
        return ((object[])new JavaScriptSerializer().DeserializeObject(response))
            .Cast<object[]>()
            .Select(ParseCryptoBar)
            .Where(v => v != null)
            .ToArray();
    }

    Candle ParseCryptoBar(object[] values)
    {
        if (values.Length < 5) return null;
        return ParseBar(values, false);
    }

    Candle[] TrimChartBars(Candle[] bars, ChartRange range)
    {
        if (bars.Length == 0) return bars;
        var plan = range.Plan();
        var selected = range == ChartRange.Year && !Crypto ? bars : RegularHours(bars);
        if (Crypto || range == ChartRange.Year) selected = bars;
        if (selected.Length == 0) return selected;

        var last = selected[selected.Length - 1].Time;
        if (plan.LatestTradingDay && !Crypto)
        {
            var date = last.Date;
            return selected.Where(v => v.Time.Date == date).ToArray();
        }
        if (Crypto && range == ChartRange.Day)
        {
            var cutoff = last - TimeSpan.FromDays(1);
            return selected.Where(v => v.Time > cutoff).ToArray();
        }
        if (range == ChartRange.Month)
        {
            var cutoff = last.AddMonths(-1);
            return selected.Where(v => v.Time > cutoff).ToArray();
        }
        if (plan.Window is { } window)
        {
            var cutoff = last - window;
            return selected.Where(v => v.Time > cutoff).ToArray();
        }
        return selected;
    }

}
