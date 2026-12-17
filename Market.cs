using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

sealed class Quote
{
    public double Price, Change;
    public DateTime Utc;
    public string Session;
    public bool Delayed;
    public bool Old => DateTime.UtcNow - Utc > TimeSpan.FromMinutes(5);
    public string PriceText => Price.ToString(Price < 1 ? "0.00######" : "N2", CultureInfo.InvariantCulture);
    public string Percent => Change.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "%";
}

sealed partial class Market
{
    static readonly HttpClient Web = new HttpClient { Timeout = TimeSpan.FromSeconds(9) };
    static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
    const string Binance = "https://data-api.binance.vision/api/v3/";
    const string Tencent = "https://web.ifzq.gtimg.cn/appstock/app/fqkline/get?param=us";
    public readonly string Code;
    public readonly bool Crypto;
    public string Label => Crypto ? Code.Substring(0, Code.Length - 4) : Code;
    public Quote Last;
    public string Source => Crypto ? (Streaming?"Binance WS":"Binance REST") : (Last==tv?"TradingView":"腾讯证券");
    Quote tv, tencent;
    public Listing Info;
    public Priority PrioritySource;
    internal static Quote Preferred(Quote tvPrice, Quote txPrice, Priority first)
    {
        var preferred=first==Priority.TradingView?tvPrice:txPrice;
        var backup=first==Priority.TradingView?txPrice:tvPrice;
        if(preferred==null) return backup;
        if(backup==null) return preferred;
        var gap=backup.Utc-preferred.Utc;
        if(gap.TotalSeconds>30 || (gap.TotalSeconds>0 && preferred.Session!=backup.Session)) return backup;
        return preferred;
    }
    void Choose()
    {
        Last=Preferred(tv,tencent,PrioritySource);
    }
    public bool Failed, Streaming;
    public List<KeyValuePair<string,double>> Days = new List<KeyValuePair<string,double>>();
    string qualified;
    bool busy;
    DateTime candlesAt;
    public string Error;

    public Market(string symbol)
    {
        Code = symbol;
        Info=Catalog.Find(Code);
        Crypto = Code.EndsWith("USDT", StringComparison.Ordinal);
    }

    static double Num(object x) => double.Parse(x.ToString(), CultureInfo.InvariantCulture);
    static Map Json(string s) => (Map)new JavaScriptSerializer().DeserializeObject(s);
    static DateTime LocalTime(string s) => DateTime.ParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static Quote Stock(double price, double pct, string regular, Map pan, bool delay)
    {
        DateTime t = LocalTime(regular);
        string session = t.TimeOfDay >= TimeSpan.FromHours(16) ? "收盘" : "盘中";
        if (pan != null && pan.ContainsKey("last") && pan.ContainsKey("time") && pan.ContainsKey("pct")
            && DateTime.TryParseExact(pan["time"] as string, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var stamp) && stamp > t
            && double.TryParse(Convert.ToString(pan["last"]), NumberStyles.Float, CultureInfo.InvariantCulture, out var last)
            && double.TryParse(Convert.ToString(pan["pct"]), NumberStyles.Float, CultureInfo.InvariantCulture, out var change)
            && last > 0)
        {
            int hm = stamp.Hour * 100 + stamp.Minute;
            if (hm < 930 || hm >= 1600)
            {
                session = hm < 400 || hm >= 2000 ? "夜盘" : hm < 930 ? "盘前" : "盘后";
                price = last;
                pct = change;
                t = stamp;
            }
        }
        if (!(price > 0)) throw new FormatException();
        return new Quote { Price = price, Change = pct, Session = session, Delayed = delay,
            Utc = TimeZoneInfo.ConvertTimeToUtc(t, Eastern) };
    }

    public void ReadStock(string body, string key)
    {
        var item = (Map)((Map)Json(body)["data"])[key];
        var q = (object[])((Map)item["qt"])[key];
        item.TryGetValue("pandata", out object pan);
        var next = Stock(Num(q[3]), Num(q[32]), (string)q[30], pan as Map, (string)q[0] == "delay");
        if(tencent==null || next.Utc>=tencent.Utc) tencent=next;
        Choose();
        string full = (string)q[2];
        if (full.StartsWith(Code + ".", StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(full, "^[A-Z0-9.]+$"))
            qualified = full;
        if (item.TryGetValue("qfqday", out object bars) || item.TryGetValue("day", out bars))
            History((object[])bars);
    }

    public void History(object[] bars)
    {
        var list = new List<KeyValuePair<string,double>>();
        var full=new List<Candle>();
        foreach (object[] row in bars)
        {
            var candle=ParseBar(row,!Crypto);
            if(candle!=null)full.Add(candle);
            string day = Crypto ? DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(row[0])).ToString("MM/dd", CultureInfo.InvariantCulture)
                : ((string)row[0]).Substring(5).Replace('-', '/');
            list.Add(new KeyValuePair<string,double>(day, Num(row[Crypto ? 4 : 2])));
        }
        if(list.Count>2 || Days.Count==0){Days=list;DailyBars=full.ToArray();}
    }

    public void Coin(string body, bool stream)
    {
        Map m = Json(body);
        if ((string)m[stream ? "s" : "symbol"] != Code) throw new FormatException();
        var q = new Quote { Price = Num(m[stream ? "c" : "lastPrice"]), Change = Num(m[stream ? "P" : "priceChangePercent"]),
            Utc = DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(m[stream ? "E" : "closeTime"])).UtcDateTime, Session = "24H" };
        if (q.Price <= 0 || (Last != null && Last.Utc > q.Utc)) return;
        Last = q;
        Failed = false;
        Streaming = stream;
    }

    public async Task Refresh()
    {
        if (busy) return;
        busy = true;
        try
        {
            if (Crypto)
            {
                if (Last == null || DateTime.UtcNow - Last.Utc > TimeSpan.FromSeconds(12))
                    Coin(await Web.GetStringAsync(Binance + "ticker/24hr?symbol=" + Code), false);
                if (DateTime.UtcNow - candlesAt > TimeSpan.FromMinutes(5))
                {
                    try { History((object[])new JavaScriptSerializer().DeserializeObject(await Web.GetStringAsync(
                        Binance + "klines?symbol=" + Code + "&interval=1d&limit=365"))); candlesAt = DateTime.UtcNow; }
                    catch (Exception) { /* History is optional. */ }
                }
            }
            else
            {
                string key = qualified ?? Code;
                bool history = DateTime.UtcNow - candlesAt > TimeSpan.FromMinutes(5);
                ReadStock(await Web.GetStringAsync(Tencent + key + (history ? ",day,,,260,qfq" : ",day,,,2,qfq")), "us" + key);
                if (history && Days.Count > 2) candlesAt = DateTime.UtcNow;
                Failed = false;
                if (key == Code && qualified != null && Days.Count == 0)
                    ReadStock(await Web.GetStringAsync(Tencent + qualified + ",day,,,260,qfq"), "us" + qualified);
            }
        }
        catch (Exception e) { Failed = Last == null || Last != tv || Last.Old; Error = e.GetBaseException().Message; }
        finally { busy = false; }
    }

    public async Task Stream(CancellationToken token)
    {
        var buf = new byte[8192];
        while (!token.IsCancellationRequested)
        {
            try
            {
                using (var ws = new ClientWebSocket())
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(12000);
                    await ws.ConnectAsync(new Uri("wss://data-stream.binance.vision/ws/" + Code.ToLowerInvariant() + "@ticker"), timeout.Token);
                    while (ws.State == WebSocketState.Open)
                    {
                        int n = 0;
                        WebSocketReceiveResult res;
                        do
                        {
                            timeout.CancelAfter(15000);
                            res = await ws.ReceiveAsync(new ArraySegment<byte>(buf,n,buf.Length-n), timeout.Token);
                            n += res.Count;
                            if (res.MessageType != WebSocketMessageType.Text || n >= buf.Length) throw new FormatException();
                        } while (!res.EndOfMessage);
                        Coin(Encoding.UTF8.GetString(buf,0,n), true);
                    }
                }
            }
            catch (Exception) { /* Polling continues while the stream reconnects. */ }
            Streaming = false;
            if (!token.IsCancellationRequested) await Task.Delay(30000);
        }
    }
}
