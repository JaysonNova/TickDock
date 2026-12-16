using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed partial class Market
{
    public List<KeyValuePair<string,double>> Minutes = new List<KeyValuePair<string,double>>();
    DateTime minutesAt;
    bool fetching;
    public async Task Intraday()
    {
        if(fetching || DateTime.UtcNow-minutesAt<TimeSpan.FromMinutes(1)) return;
        fetching=true;
        try {
            var list=new List<KeyValuePair<string,double>>();
            if(Crypto){
                var body=await Web.GetStringAsync(Binance+"klines?symbol="+Code+"&interval=5m&limit=288");
                foreach(object[] line in (object[])new JavaScriptSerializer().DeserializeObject(body)){
                    var t=DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(line[0]));
                    list.Add(new KeyValuePair<string,double>(t.UtcDateTime.ToString("HH:mm"),Num(line[4])));
                }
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
        } catch(Exception) { Minutes.Clear(); }
        finally { fetching=false; }
    }
}
