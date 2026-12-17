using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed partial class Market
{
    public List<KeyValuePair<string,double>> Minutes = new List<KeyValuePair<string,double>>();
    DateTime minutesAt;
    bool fetching;
    internal static Candle[] QuarterHours(List<Candle> bars)
    {
        var grouped=Candle.Combine(bars,t=>t.Date.AddMinutes(15*Math.Floor(t.TimeOfDay.TotalMinutes/15)));
        // A rolling 288-sample window can start partway through the oldest quarter hour.
        int start=grouped.Length>0 && grouped[0].Time<bars[0].Time ? 1 : 0;
        return new ArraySegment<Candle>(grouped,start,grouped.Length-start).ToArray();
    }

    public async Task Intraday()
    {
        if(fetching || DateTime.UtcNow-minutesAt<TimeSpan.FromMinutes(1)) return;
        fetching=true;
        try {
            var list=new List<KeyValuePair<string,double>>();
            if(Crypto){
                var body=await Web.GetStringAsync(Binance+"klines?symbol="+Code+"&interval=5m&limit=288");
                var bars=new List<Candle>();
                foreach(object[] line in (object[])new JavaScriptSerializer().DeserializeObject(body)){
                    var bar=ParseBar(line,false);
                    if(bar!=null)bars.Add(bar);
                    var t=DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(line[0]));
                    list.Add(new KeyValuePair<string,double>(t.UtcDateTime.ToString("HH:mm"),Num(line[4])));
                }
                SessionBars=QuarterHours(bars);
                BarSource="Binance";
                BarFailure=SessionBars.Length==0;
            }else{
                var body=await Web.GetStringAsync("https://web.ifzq.gtimg.cn/appstock/app/UsMinute/query?code=us"+Code);
                var item=(Map)((Map)Json(body)["data"])["us"+Code];
                foreach(string line in (object[])((Map)item["data"])["data"]){
                    var parts=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                    if(parts.Length>=2 && parts[0].Length==4 && Num(parts[1])>0)
                        list.Add(new KeyValuePair<string,double>(parts[0].Insert(2,":"),Num(parts[1])));
                }
            }
            Minutes=list;
            minutesAt=DateTime.UtcNow;
        } catch(Exception) { Minutes.Clear(); if(Crypto)BarFailure=true; }
        finally { fetching=false; }
    }
}
