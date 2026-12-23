using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;
using System.Text.Json;
using Windows.UI;
using Align = Microsoft.UI.Xaml.HorizontalAlignment;
using Image = Microsoft.UI.Xaml.Controls.Image;

namespace TickDockUI;

public partial class App
{
    Action paint;
    Market selected;
    static SolidColorBrush Brush(uint rgb) => new(Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    static SolidColorBrush Trend(bool up, bool light) =>
        Brush(light ? up ? 0x007653u : 0xc33445u : up ? 0x57dfafu : 0xff8795u);
    static TextBlock Text(string value, double size = 14, bool bold = false, double opacity = 1) =>
        new() { Text = value, FontSize = size, FontWeight = bold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
            Opacity = opacity, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    static StackPanel Stack(double spacing, params UIElement[] nodes)
    {
        var s = new StackPanel { Spacing = spacing, VerticalAlignment = VerticalAlignment.Center };
        foreach (var node in nodes) s.Children.Add(node);
        return s;
    }
    static Grid Row(params (double width, FrameworkElement node)[] cells)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        foreach (var (width, node) in cells)
        {
            Grid.SetColumn(node, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width < 0 ? GridLength.Auto :
                width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
            grid.Children.Add(node);
        }
        return grid;
    }
    static Button Btn(object label, Action action, string hint = null)
    {
        var b = new Button { Content = label, CornerRadius = new(8), VerticalAlignment = VerticalAlignment.Center };
        if (hint != null)
        {
            ToolTipService.SetToolTip(b, hint);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, hint);
        }
        b.Click += (_, _) => action();
        return b;
    }
    static Button Icon(string glyph, string hint, Action action) =>
        Btn(new FontIcon { Glyph = glyph, FontSize = 15 }, action, hint);
    static string Status(Market m) => m.Failed ? "断线" : m.Last is not Quote q ? "连接中" :
        (q.Old ? "旧价 · " : "") + q.Session + (q.Delayed ? " · 延迟" : "");

    readonly Dictionary<string, BitmapImage> pictures = new();
    Grid Badge(Market m, int size, ref Action update)
    {
        var grid = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        var letter = Text(m.Label[..1], size * .46, true);
        letter.HorizontalAlignment = Align.Center;
        var image = new Image { Stretch = Stretch.Uniform };
        grid.Children.Add(new Border { CornerRadius = new(size/2d), Background = Brush(0x394961),
            Child = letter });
        letter.Foreground = Brush(0xffffff);
        grid.Children.Add(new Border { Child = image, CornerRadius = new(size/2d) });
        update += () => {
            if (!prefs.Logos || image.Source != null || Catalog.Picture(m.Code) is not { } logo) return;
            if (!pictures.TryGetValue(m.Code, out var source))
            {
                source = ToSource(logo);
                pictures[m.Code] = source;
            }
            grid.Children[0].Visibility = Visibility.Collapsed;
            image.Source = source;
        };
        return grid;
    }

    static Grid Segments(string[] labels, int selectedIndex, Action<int> select)
    {
        var buttons = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton[labels.Length];
        for (int i=0; i<labels.Length; i++)
        {
            int index=i;
            var button = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton {
                Content=labels[i], HorizontalAlignment=Align.Stretch, Padding=new(4,5,4,5),
                CornerRadius=new(8), IsChecked=i==selectedIndex
            };
            buttons[i]=button;
            button.Click += (_,_) => {
                foreach(var other in buttons) other.IsChecked=other==button;
                select(index);
            };
        }
        return Row(buttons.Select(b=>(0d,(FrameworkElement)b)).ToArray());
    }

    static BitmapImage ToSource(System.Drawing.Bitmap bitmap)
    {
        using var buffer = new MemoryStream();
        bitmap.Save(buffer, System.Drawing.Imaging.ImageFormat.Png);
        buffer.Position = 0;
        var source = new BitmapImage();
        using var stream = buffer.AsRandomAccessStream();
        source.SetSource(stream);
        return source;
    }

    void ShowBoard(Market asset)
    {
        paint = null;
        if (selected != asset) range = ChartRange.Day;
        selected = asset;
        using var icon = Cat.Make(48);
        using var bitmap = icon.ToBitmap();
        var summary = Text("",12,false,.72);
        var cat = new Image { Source=ToSource(bitmap), Width=34, Height=34 };
        FrameworkElement header = asset == null
            ? Row((34,cat),(0,Stack(0,Text("TickDock",17,true),summary)))
            : Btn("‹  自选", () => ShowBoard(null));
        var body = Stack(12, Row((0,header),
            (-1, Icon(prefs.Light ? "\uE708" : "\uE706", "切换明暗", () => {
                prefs.Light = !prefs.Light; Save(); ShowBoard(selected);
            })),
            (-1, Icon("\uE710","添加自选",()=>Edit(false))),
            (-1, Icon("\uE713","行情条与数据源",()=>Edit(true)))));
        body.VerticalAlignment = VerticalAlignment.Top;
        body.Margin = new(16);
        if (saveError != null) body.Children.Add(Text(saveError));
        if (asset == null)
        {
            if (prefs.Converter) body.Children.Add(Converter());
            var list = Stack(5);
            foreach (var m in items) list.Children.Add(QuoteRow(m));
            body.Children.Add(list);
            paint += () => summary.Text = $"{items.Length} 个自选    ·    {items.Count(m=>m.Last?.Change>0)} 涨    {items.Count(m=>m.Last?.Change<0)} 跌";

        }
        else Detail(body, asset);
        var root = new ScrollViewer { Content = body, RequestedTheme = prefs.Light ? ElementTheme.Light : ElementTheme.Dark,
            Background = Brush(prefs.Light ? 0xf4f6f9u : 0x1b2029u) };
        root.KeyDown += (_,e) => {
            if (e.Key != VirtualKey.Escape) return;
            if (selected == null) panel.AppWindow.Hide(); else ShowBoard(null);
            e.Handled = true;
        };
        if (panel.Content is not Grid host) panel.Content = host = new Grid();
        host.Children.Clear();
        host.Children.Add(root);
        Position((asset == null ? 97 + 69*items.Length + (prefs.Converter ? 100 : 0) : 512) + (saveError == null ? 0 : 34));
        paint?.Invoke();
    }

    Button QuoteRow(Market m)
    {
        var badge = Badge(m, 34, ref paint);
        var label = Text(m.Label, 16, true);
        var state = Text("", 11, false, .68);
        var price = Text("", 16, true);
        var pct = Text("", 13, true);
        price.HorizontalAlignment = pct.HorizontalAlignment = Align.Right;
        var spark = new Chart(m, 74, 30, prefs.Light, true);
        paint += () => {
            state.Text = Status(m);
            price.Text = m.Last?.PriceText ?? "—";
            pct.Text = m.Last?.Percent ?? "";
            pct.Foreground = Trend(m.Last?.Change >= 0,prefs.Light);
            spark.Update(0, false);
        };
        var button = Btn(Row((34,badge),(0,Stack(1,label,state)),(74,spark.Canvas),(114,Stack(1,price,pct))),
            () => ShowBoard(m), m.Info.Name + "  " + m.Code);
        button.HorizontalAlignment = button.HorizontalContentAlignment = Align.Stretch;
        button.Background = Brush(prefs.Light ? 0xffffffu : 0x262e39u);
        button.BorderThickness = new(0);
        button.Height = 64;
        button.Padding = new(12,4,12,4);
        return button;
    }

    async void RefreshChart()
    {
        if (test || selected == null) return;
        var asset = selected;
        var requested = range;
        await asset.GetBars(requested);
        if (selected == asset && range == requested) paint?.Invoke();
    }

    void Detail(StackPanel body, Market m)
    {
        var price = Text("", 27, true);
        var change = Text("", 18, true);
        var source = Text("",12,false,.72);
        var title = Text(m.Label + "  ·  " + (m.Crypto ? "USDT" : "USD"),16,true);
        var name = Text(m.Info.Name,12,false,.7);
        body.Children.Add(Row((38,Badge(m,38,ref paint)),(0,Stack(1,title,name))));
        body.Children.Add(Row((0,price),(-1,change)));
        var chart = new Chart(m,378,155,prefs.Light,false);
        var note = Text("",12,false,.72);
        var periods = Segments(ChartRanges.All.Select(value => value.Plan().Title).ToArray(),range.Index(),i => {
            range = ChartRanges.All[i];
            RefreshChart();
        });
        var candles = new ToggleSwitch { IsOn = prefs.Candles, OnContent = "蜡烛图", OffContent = "折线图" };
        candles.Toggled += (_,_) => { prefs.Candles = candles.IsOn; Save(); RefreshChart(); paint?.Invoke(); };
        body.Children.Add(periods);
        body.Children.Add(Row((0,note),(-1,candles)));
        body.Children.Add(chart.Caption);
        body.Children.Add(chart.Canvas);
        body.Children.Add(source);
        paint += () => {
            price.Text = m.Last?.PriceText ?? "—";
            change.Text = m.Last?.Percent ?? "";
            change.Foreground = Trend(m.Last?.Change >= 0,prefs.Light);
            source.Text = m.Last is Quote q ? $"{m.Source}  ·  {Status(m)}  ·  {q.Utc.ToLocalTime():MM/dd HH:mm:ss}" : Status(m);
            var feed = m.BarSource.Length == 0 ? (m.Crypto ? "Binance" : "腾讯证券") : m.BarSource;
            var unit = range == ChartRange.Day ? m.Crypto ? "UTC" : "美东常规时段" : range.Plan().Title;
            note.Text = (m.BarFailure && prefs.Candles ? "更新失败 · " : "") + feed + "  " + unit;
            chart.Update(range,prefs.Candles);
        };
        RefreshChart();
    }

    static readonly HttpClient web = new() { Timeout = TimeSpan.FromSeconds(8) };
    double dollars = 100;
    double[] rates = [1,0,0];
    string rateDate;
    DateTime fetched;
    Grid Converter()
    {
        var units = new[]{"USD","JPY","CNY"};
        var boxes = units.Select(u => new TextBox { Header = u, MaxLength = 14 }).ToArray();
        var info = Text("正在读取参考汇率…",12,false,.7);
        void Render()
        {
            for (int i=0;i<3;i++) {
                boxes[i].IsEnabled = rates[i]>0;
                boxes[i].Text = rates[i]>0 ? (dollars*rates[i]).ToString("0.##") : "—";
            }
            if (rateDate != null) info.Text = "Frankfurter  ·  " + rateDate;
        }
        foreach (var box in boxes) {
            void Apply()
            {
                int i = Array.IndexOf(boxes,box);
                if (double.TryParse(box.Text,out var v) && v is >=0 and <=999999999 && rates[i]>0)
                    dollars = v / rates[i];
                Render();
            }
            box.KeyDown += (_,e) => { if(e.Key==VirtualKey.Enter) Apply(); };
            box.LostFocus += (_,_) => Apply();
        }
        async Task Fetch()
        {
            try {
                using var doc = JsonDocument.Parse(await web.GetStringAsync("https://api.frankfurter.dev/v1/latest?base=USD&symbols=CNY,JPY"));
                var fx = doc.RootElement.GetProperty("rates");
                rates = [1,fx.GetProperty("JPY").GetDouble(),fx.GetProperty("CNY").GetDouble()];
                rateDate = doc.RootElement.GetProperty("date").GetString();
                fetched = DateTime.UtcNow;
                Render();
            } catch (Exception) { if (rateDate == null) info.Text = "参考汇率暂不可用"; }
        }
        Render();
        if (!test && DateTime.UtcNow-fetched > TimeSpan.FromHours(1)) _ = Fetch();
        return Row((0,Stack(4,Row((0,boxes[0]),(0,boxes[1]),(0,boxes[2])),info)));
    }
}
