using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using System.Web.Script.Serialization;

namespace TickDockUI;

public partial class App
{
    static void Fail(Exception e)
    {
        File.WriteAllText("dist/error.txt",e.ToString());
        Environment.Exit(1);
    }
    static void Require(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    async Task Capture(Window window,string name)
    {
        File.AppendAllText("dist/steps.txt",name+"\n");
        await Task.Delay(500);
        var bmp=new RenderTargetBitmap();
        await bmp.RenderAsync(window.Content);
        Require(bmp.PixelWidth>0 && bmp.PixelHeight>0,name);
        var pixels=(await bmp.GetPixelsAsync()).ToArray();
        using var file=File.Create("dist/"+name+".png");
        using var stream=file.AsRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,
            (uint)bmp.PixelWidth,(uint)bmp.PixelHeight,96,96,pixels);
        await encoder.FlushAsync();
    }

    async void CheckLive()
    {
        try
        {
            Require(!strip.AppWindow.IsVisible && !panel.AppWindow.IsVisible, "start hidden");
            await Task.Delay(1200);
            Toggle();
            await Task.Delay(19000);
            await Task.WhenAll(items.Select(item => item.GetBars(ChartRange.Week)));
            Require(items.Any(item => item.ChartBars(ChartRange.Week).Length > 5), "week has intraday bars");
            File.WriteAllLines("dist/quotes.txt", items.Select(m => m.Last is Quote q
                ? $"{m.Code}: {q.PriceText} {q.Percent} {m.Source} {Status(m)} {q.Utc:O}"
                : $"{m.Code}: no data ({m.FeedState})"));
            ShowBoard(null);
            panel.Activate();
            await Capture(panel,"live");
            Quit();
        }
        catch (Exception e) { Fail(e); }
    }

    async void RunTests()
    {
        try
        {
            var serializer=new JavaScriptSerializer();
            var path="dist/options.json";
            File.WriteAllText(path,"{\"Layout\":2,\"Interval\":4}");
            Require(Options.Read(path) is { TrayOnly:true, Layout:Strip.Stack, Interval:4 },"legacy defaults");
            var opt=new Options { First=Priority.Tencent, Assets=[Catalog.Find("NVDA")], Candles=true };
            File.WriteAllText(path,serializer.Serialize(opt));
            Require(Options.Read(path) is { First:Priority.Tencent, Candles:true, Assets:[{Code:"NVDA"}] },"settings roundtrip");
            Require(Catalog.ParseResults("""{"symbols":[{"symbol":"IBM","prefix":"NYSE"}]}""").Single().Code=="IBM","search");
            Require(Symbols.Parse("btc IBIT NVDA BTCUSDT").Length==3,"symbols");
            Require(ChartRange.Week.Plan().Resolution == "30" && ChartRange.Week.Plan().Count == 400,
                "week uses 30 minute history");
            var now=DateTimeOffset.UtcNow;
            items[0].Coin(serializer.Serialize(new { s="BTCUSDT", c="93216.77", P="1.42", E=now.ToUnixTimeMilliseconds() }),true);
            Require(items[0].Last.Price==93216.77,"Binance");
            items[1].Accept(new() { ["lp"]=55.13,["lp_time"]=now.ToUnixTimeSeconds(),["chp"]=1.45,["update_mode"]="streaming" });
            items[2].Last=new Quote { Price=163.84,Change=-.64,Session="盘后",Utc=now.UtcDateTime };
            foreach(var m in items)
            {
                var random=new Random(m.Label.Length);
                var stamp=DateTime.Today.AddHours(9.5);
                double close=m.Last.Price;
                m.SessionBars=Enumerable.Range(0,64).Select(i=>{
                    double open=close;
                    close*=1+(random.NextDouble()-.48)*.009;
                    return Candle.From(stamp.AddMinutes(i*5),open,Math.Max(open,close)*1.002,Math.Min(open,close)*.998,close);
                }).ToArray();
                m.BarSource="TradingView";
                m.Minutes=m.SessionBars.Select(b=>new KeyValuePair<string,double>(b.Time.ToString("HH:mm"),b.Close)).ToList();
                m.DailyBars=m.SessionBars;
            }
            Require(!strip.AppWindow.IsVisible,"tray only");
            Toggle();
            await Capture(panel,"list");
            Require(panel.AppWindow.IsVisible,"open");
            prefs.Light=false; prefs.Candles=true;
            ShowBoard(items[1]);
            await Capture(panel,"candles");
            prefs.Candles=false; ShowBoard(items[0]);
            await Capture(panel,"line");
            Toggle();
            Require(!panel.AppWindow.IsVisible,"close");
            prefs.Converter=true;
            rateDate="示例汇率";
            rates=[1,155,7.1];
            Toggle();
            Require(panel.AppWindow.IsVisible,"reopen from tray");
            await Capture(panel,"converter");
            Toggle();
            prefs.Converter=false;
            prefs.TrayOnly=false;
            foreach(var type in Enum.GetValues<Strip>())
            {
                prefs.Layout=type;
                LayoutStrip();
                await Capture(strip,type.ToString());
            }
            prefs.Light=true; Edit(false);
            await Capture(editor,"search");
            selectEditorPage(1);
            await Capture(editor,"settings");
            editor.Close();
            await Task.Delay(450);
            Edit(true);
            await Capture(editor,"reopened");
            editor.Close();
            await Task.Delay(450);
            File.WriteAllText("dist/verified.txt","WinUI windows, charts, preferences and feeds OK");
            Quit();
        }
        catch(Exception ex) { Fail(ex); }
    }
}
