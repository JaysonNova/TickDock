using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed partial class Market
{
    static readonly HashSet<string> Nasdaq=new HashSet<string>{
        "IBIT","NVDA","TSLA","AMD","AAPL","MSFT","AMZN","GOOGL","GOOG","META","QQQ","COIN","MSTR","AVGO","NFLX","INTC","PLTR","MU","SNDK"};
    string Symbol => Nasdaq.Contains(Code) ? "NASDAQ:"+Code :
        Code=="SPY" || Code=="VOO" ? "AMEX:"+Code : null;
    public int Received;
    public string FeedState="waiting";

    internal void Accept(Map values)
    {
        if (!values.ContainsKey("lp_time") || !values.ContainsKey("lp") || !values.ContainsKey("chp")) return;
        bool extra=values.ContainsKey("rtc_time") && values.ContainsKey("rtc") && values.ContainsKey("rchp")
            && Num(values["rtc_time"])>Num(values["lp_time"]) && Num(values["rtc"])>0;
        var utc=DateTimeOffset.FromUnixTimeSeconds(Convert.ToInt64(values[extra?"rtc_time":"lp_time"])).UtcDateTime;
        var t=TimeZoneInfo.ConvertTimeFromUtc(utc,Eastern);
        int hm=t.Hour*100+t.Minute;
        string session=extra?(hm<400||hm>=2000?"夜盘":hm<930?"盘前":"盘后"):(hm>=1600?"收盘":"盘中");
        if(extra && hm>=930 && hm<1600) return;
        var candidate=new Quote { Price=Num(values[extra?"rtc":"lp"]),Change=Num(values[extra?"rchp":"chp"]),
            Utc=utc,Session=session,Delayed=!values.TryGetValue("update_mode",out var mode)||Convert.ToString(mode)!="streaming" };
        if(candidate.Price<=0 || utc>DateTime.UtcNow.AddMinutes(1)) return;
        Received++;

        if(Last==null || utc>=Last.Utc || (Last!=tv && !candidate.Delayed && DateTime.UtcNow-utc<TimeSpan.FromSeconds(10) && Last.Session==session)) {
            tv=candidate;
            Last=tv;
            Failed=false;
        }
    }

    public static async Task Stocks(Market[] items,CancellationToken cancel)
    {
        var watch=items.Where(m=>m.Symbol!=null).ToDictionary(m=>m.Symbol);
        if(watch.Count==0) return;
        while(!cancel.IsCancellationRequested)
        {
            using(var ws=new ClientWebSocket())
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
            try
            {
                var snapshots=watch.Keys.ToDictionary(k=>k,k=>new Map());
                var id="qs_"+Guid.NewGuid().ToString("N").Substring(0,12);
                timeout.CancelAfter(12000);
                ws.Options.SetRequestHeader("Origin","https://www.tradingview.com");
                await ws.ConnectAsync(new Uri("wss://data.tradingview.com/socket.io/websocket?type=chart"),timeout.Token);
                foreach(var m in watch.Values) m.FeedState="connected";
                async Task Send(string s) {
                    var bytes=Encoding.UTF8.GetBytes("~m~"+s.Length+"~m~"+s);
                    await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,timeout.Token);
                }
                Task Call(string method,params string[] args)=>Send(new System.Web.Script.Serialization.JavaScriptSerializer()
                    .Serialize(new {m=method,p=args}));
                await Call("quote_create_session",id);
                await Call("quote_set_fields",id,"lp","lp_time","chp","rtc","rtc_time","rchp","update_mode");
                await Call("quote_add_symbols",new[]{id}.Concat(watch.Keys).ToArray());
                var buf=new byte[131072];
                while(ws.State==WebSocketState.Open) {
                    int n=0;
                    WebSocketReceiveResult part;
                    do {
                        timeout.CancelAfter(45000);
                        part=await ws.ReceiveAsync(new ArraySegment<byte>(buf,n,buf.Length-n),timeout.Token);
                        n+=part.Count;
                        if(part.MessageType!=WebSocketMessageType.Text || n>=buf.Length)throw new FormatException();
                    }while(!part.EndOfMessage);
                    var frames=Encoding.UTF8.GetString(buf,0,n).Split(new[]{"~m~"},StringSplitOptions.None);
                    for(int i=2;i<frames.Length;i+=2) {
                        var payload=frames[i];
                        if(payload.StartsWith("~h~")) {await Send(payload);continue;}
                        if(!payload.StartsWith("{")) continue;
                        var body=Json(payload);
                        if(!body.TryGetValue("m",out object msg)) continue;
                        if((string)msg!="qsd") {
                            if(((string)msg).Contains("error")) foreach(var item in watch.Values) item.FeedState=(string)msg;
                            continue;
                        }
                        var delta=(Map)((object[])body["p"])[1];
                        string name=(string)delta["n"];
                        if(!watch.TryGetValue(name,out Market asset) || !delta.TryGetValue("v",out object changed)) continue;
                        var state=snapshots[name];
                        foreach(var kv in (Map)changed) {
                            if(kv.Value==null) state.Remove(kv.Key); else state[kv.Key]=kv.Value;
                        }
                        try {asset.Accept(state);} catch(FormatException) {}
                    }
                }
            }
            catch(Exception ex){foreach(var m in watch.Values) m.FeedState=ex.GetBaseException().GetType().Name;}
            if(!cancel.IsCancellationRequested)await Task.Delay(60000);
        }
    }
}
