using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

sealed class Listing
{
    public string Code, Name, Exchange, Logo;
    public override string ToString() => Code + "    " + Name + "    " + Exchange;
    public Listing() {}
    internal Listing(string code, string name, string exchange, string logo)
    {
        Code=code; Name=name; Exchange=exchange; Logo=logo;
    }
}

static class Catalog
{
    static readonly HttpClient Client = new HttpClient { Timeout=TimeSpan.FromSeconds(6), MaxResponseContentBufferSize=1024*1024 };
    static readonly Listing[] Local = {
        new Listing("BTCUSDT","Bitcoin 比特币","BINANCE","crypto/XTVCBTC"),
        new Listing("IBIT","iShares Bitcoin Trust 比特币 ETF","NASDAQ","ishares"),
        new Listing("NVDA","NVIDIA 英伟达","NASDAQ","nvidia"),
        new Listing("ETHUSDT","Ethereum 以太坊","BINANCE","crypto/XTVCETH"),
        new Listing("AAPL","Apple 苹果","NASDAQ","apple"),
        new Listing("MSFT","Microsoft 微软","NASDAQ","microsoft"),
        new Listing("TSLA","Tesla 特斯拉","NASDAQ","tesla"),
        new Listing("AMD","Advanced Micro Devices 超微","NASDAQ","advanced-micro-devices"),
        new Listing("GOOGL","Alphabet 谷歌","NASDAQ","alphabet"),
        new Listing("META","Meta Platforms","NASDAQ","meta-platforms"),
        new Listing("AMZN","Amazon 亚马逊","NASDAQ","amazon"),
        new Listing("QQQ","Invesco QQQ 纳指 ETF","NASDAQ","invesco"),
        new Listing("SPY","SPDR S&P 500 标普 ETF","AMEX","spdr"),
        new Listing("VOO","Vanguard S&P 500 标普 ETF","AMEX","vanguard"),
        new Listing("SOLUSDT","Solana","BINANCE","crypto/XTVCSOL")
    };
    public static Listing Find(string code) => Local.FirstOrDefault(a=>a.Code==code) ??
        new Listing(code,"",code.EndsWith("USDT")?"BINANCE":"","");
    public static IEnumerable<Listing> Match(string term) => Local.Where(a=>
        a.Code.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0 ||
        a.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);

    static string Field(Map m,string k) => m.TryGetValue(k,out object v) && v is string s ? Regex.Replace(s,"<[^>]*>","") : "";
    public static IEnumerable<Listing> ParseResults(string body)
    {
        var data=(Map)new JavaScriptSerializer().DeserializeObject(body);
        foreach(Map item in (object[])data["symbols"])
        {
            string code=Field(item,"symbol"), ex=Field(item,"prefix");
            if(ex=="") ex=Field(item,"exchange");
            if(!Regex.IsMatch(code,@"^[A-Z0-9][A-Z0-9.]{0,11}$")) continue;
            if(ex=="BINANCE"){
                if(!code.EndsWith("USDT") || code.Contains(".") || code=="USDT") continue;
            } else if(ex!="NASDAQ" && ex!="NYSE" && ex!="AMEX") continue;
            string logo=Field(item,ex=="BINANCE"?"base-currency-logoid":"logoid");
            yield return new Listing(code,Field(item,"description"),ex,logo);
        }
    }

    public static async Task<Listing[]> Search(string term,CancellationToken token)
    {
        var url="https://symbol-search.tradingview.com/symbol_search/v3/?hl=0&lang=zh&domain=production&text="+Uri.EscapeDataString(term);
        using(var request=new HttpRequestMessage(HttpMethod.Get,url)){
            request.Headers.Add("Origin","https://www.tradingview.com");
            request.Headers.Referrer=new Uri("https://www.tradingview.com/");
            using(var res=await Client.SendAsync(request,token)){
                res.EnsureSuccessStatusCode();
                return ParseResults(await res.Content.ReadAsStringAsync()).ToArray();
            }
        }
    }

    static readonly Dictionary<string,Bitmap> Pictures=new Dictionary<string,Bitmap>();
    static readonly HashSet<string> Fetching=new HashSet<string>();
    public static Bitmap Picture(string code) => Pictures.TryGetValue(code,out Bitmap b)?b:null;
    public static async Task Load(Listing item,bool mirror)
    {
        if(Pictures.ContainsKey(item.Code)||!Fetching.Add(item.Code)) return;
        try {
            string id=item.Logo;
            if(string.IsNullOrEmpty(id)) {
                try {
                    var result=(await Search(item.Code,CancellationToken.None)).FirstOrDefault(x=>x.Code==item.Code && x.Logo!="");
                    if(result!=null) id=result.Logo;
                } catch(Exception) { }
            }
            if(!Regex.IsMatch(id??"", @"^[a-zA-Z0-9_-]+(/[a-zA-Z0-9_-]+)?$")) return;
            string url="https://images.weserv.nl/?url=s3-symbol-logo.tradingview.com/"+id+".svg&w=64&output=png";
            if(!mirror){
                try {
                    var png=await Client.GetByteArrayAsync("https://s3-symbol-logo.tradingview.com/"+id+"--big.png");
                    if(Decode(item.Code,png))return;
                }catch(Exception){ /* Fall through to the SVG renderer. */ }
            }
            byte[] bytes;
            try { bytes=await Client.GetByteArrayAsync(url); }
            catch(HttpRequestException) when(!item.Code.EndsWith("USDT") && Regex.IsMatch(item.Code,"^[A-Z0-9.]+$")) {
                bytes=await Client.GetByteArrayAsync("https://financialmodelingprep.com/image-stock/"+item.Code+".png");
            }
            Decode(item.Code,bytes);
        } catch(Exception) { /* The ticker stays usable without a logo. */ }
        finally {Fetching.Remove(item.Code);}
    }

    static bool Decode(string code,byte[] bytes)
    {
        using(var mem=new MemoryStream(bytes))
        using(var image=Image.FromStream(mem,true,true)){
            if(image.Width>512 || image.Height>512)return false;
            Pictures[code]=new Bitmap(image,64,64);
            return true;
        }
    }
}
