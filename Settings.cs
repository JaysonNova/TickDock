using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

enum Strip { Side, Cycle, Stack }
enum Priority { TradingView, Tencent }

sealed class Options
{
    public Strip Layout;
    public Priority First;
    public int Interval=5;
    public bool Logos=true, Mirror=true, Pause=true, Light=true;
    public bool TrayOnly=true, Converter, Candles;
    public Listing[] Assets=new Listing[0];
    public static Options Read(string path)
    {
        try {
            var result=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(path));
            if(result!=null && result.Assets!=null && result.Assets.All(a=>a!=null) &&
               Enum.IsDefined(typeof(Strip),result.Layout) && Enum.IsDefined(typeof(Priority),result.First)
               && result.Interval>=2 && result.Interval<=60) return result;
        } catch(Exception) {}
        return new Options();
    }
}

static class Symbols
{
    internal static Market[] Parse(string input)
    {
        var symbols = Regex.Split(input.Trim().ToUpperInvariant(), @"[\s,，]+")
            .Select(x => x == "BTC" || x == "ETH" ? x+"USDT" : x).Distinct().ToArray();
        if (symbols.Length > 8 || symbols.Any(x => !Regex.IsMatch(x, @"^[A-Z0-9][A-Z0-9.]{0,11}$") || x == "USDT")) return null;
        return symbols.Select(x => new Market(x)).ToArray();
    }
}
