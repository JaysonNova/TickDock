using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace TickDockUI;

public partial class App
{
    Action<int> selectEditorPage;

    void Edit(bool display)
    {
        panel.AppWindow.Hide();
        if (editor != null) { selectEditorPage(display ? 1 : 0); editor.Activate(); return; }
        editor = new Window { Title="TickDock  ·  设置" };
        if (Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())
            editor.SystemBackdrop = new MicaBackdrop();
        var scale = Scale(editor);
        editor.AppWindow.Resize(new((int)(610*scale),(int)(710*scale)));

        var hint = Text("",13,false,.75);
        var query = new TextBox { PlaceholderText="搜索代码、中文名或英文名", MaxLength=60 };
        var results = new ListView { Height=145 };
        var watch = new ListView { Height=192 };
        foreach(var m in items) watch.Items.Add(m.Info);
        watch.SelectedIndex=0;
        void Add()
        {
            if (results.SelectedItem is not Listing item) return;
            if (watch.Items.Cast<Listing>().Any(x=>x.Code==item.Code)) { hint.Text="此标的已在自选中"; return; }
            if (watch.Items.Count>=8) { hint.Text="最多 8 个标的，请先移除一个"; return; }
            watch.Items.Add(item);
            watch.SelectedIndex=watch.Items.Count-1;
            watch.ScrollIntoView(item);
            hint.Text="已添加 "+item.Code;
        }
        CancellationTokenSource lookup=null;
        async void Search()
        {
            lookup?.Cancel(); lookup?.Dispose(); lookup=new();
            var token=lookup.Token;
            var term=query.Text.Trim();
            void Show(IEnumerable<Listing> online)
            {
                string keep=(results.SelectedItem as Listing)?.Code;
                var data=Catalog.Match(term).Concat(online).DistinctBy(x=>x.Code)
                    .OrderByDescending(x=>x.Code.Equals(term,StringComparison.OrdinalIgnoreCase)).ToList();
                if (Symbols.Parse(term) is [var m] && !data.Any(x=>x.Code==m.Code)) data.Add(m.Info);
                results.ItemsSource=data;
                if (data.Count>0) results.SelectedIndex=Math.Max(0,data.FindIndex(a=>a.Code==keep));
            }
            Show([]);
            hint.Text="双击结果或按回车添加，也可直接输入代码";
            if (test || term=="") return;
            try
            {
                await Task.Delay(350,token);
                var more=await Catalog.Search(term,token);
                if (!token.IsCancellationRequested) Show(more);
            }
            catch (Exception) { if (!token.IsCancellationRequested) hint.Text="在线搜索不可用，可从本地添加"; }
        }
        query.TextChanged += (_,_)=>Search();
        query.KeyDown += (_,e)=> { if (e.Key==VirtualKey.Enter) { Add(); e.Handled=true; } };
        results.DoubleTapped += (_,_)=>Add();
        void Move(int step)
        {
            int i=watch.SelectedIndex;
            if (i<0 || i+step<0 || i+step>=watch.Items.Count) return;
            var item=watch.Items[i];
            watch.Items.RemoveAt(i);
            watch.Items.Insert(i+step,item);
            watch.SelectedIndex=i+step;
            watch.ScrollIntoView(item);
        }
        var search=Stack(10,Row((0,query),(-1,Btn("添加",Add))),hint,results,
            Row((0,Text("我的自选  ·  最多 8 个",15,true)),(-1,Btn("上移",()=>Move(-1))),
            (-1,Btn("下移",()=>Move(1))),(-1,Btn("移除",()=> {
                int i=watch.SelectedIndex;
                if (i<0) return;
                watch.Items.RemoveAt(i); watch.SelectedIndex=Math.Min(i,watch.Items.Count-1);
            }))),watch);
        search.VerticalAlignment=VerticalAlignment.Top;
        Search();


        ToggleSwitch Switch(bool on)=>new() { IsOn=on, OnContent="开",OffContent="关" };
        var only=Switch(prefs.TrayOnly);
        var mode=prefs.Layout;
        var priority=prefs.First;
        Grid layout=null;
        var interval=new TextBox { Text=prefs.Interval.ToString(),MaxLength=2,Width=72,TextAlignment=TextAlignment.Center };
        var warning=Text("",12);
        void Adjust(int delta)
        {
            int value=int.TryParse(interval.Text,out int input) ? input : prefs.Interval;
            interval.Text=Math.Clamp(value+delta,2,60).ToString();
            warning.Text="";
        }
        var stepper=Row((-1,Btn("−",()=>Adjust(-1))),(-1,interval),(-1,Btn("+",()=>Adjust(1))));
        var pause=Switch(prefs.Pause);
        var logos=Switch(prefs.Logos);
        var mirror=Switch(prefs.Mirror);
        var converter=Switch(prefs.Converter);
        var first=Segments(["TradingView 优先","腾讯证券优先"],(int)priority,i=>priority=(Priority)i);
        void Enable()
        {
            foreach (Control button in layout.Children) button.IsEnabled=!only.IsOn;
            pause.IsEnabled=!only.IsOn && mode==Strip.Cycle;
            foreach (Control control in stepper.Children) control.IsEnabled=pause.IsEnabled;
            mirror.IsEnabled=logos.IsOn;
        }
        only.Toggled += (_,_)=>Enable();
        layout=Segments(["并排","轮播","双行"],(int)mode,i=> { mode=(Strip)i; Enable(); });
        logos.Toggled += (_,_)=>Enable();
        Enable();
        var settings=Stack(10,Row((0,Text("仅显示托盘小猫")),(-1,only)),
            Row((150,Text("行情条布局")),(0,layout)),Row((0,Text("轮播间隔（2 至 60 秒）")),(-1,stepper)),
            Row((0,Text("悬停时暂停轮播")),(-1,pause)), Row((0,Text("面板显示汇率换算")),(-1,converter)),
            Row((0,Text("显示品牌图标")),(-1,logos)), Row((0,Text("优先使用图标镜像 images.weserv.nl")),(-1,mirror)),
            Row((150,Text("美股和 ETF 报价")),(0,first)),
            Text("首选报价缺失或落后超过 30 秒时使用备用来源。",12,false,.72),warning);
        settings.VerticalAlignment=VerticalAlignment.Top;
        var scroll=new ScrollViewer { VerticalAlignment=VerticalAlignment.Stretch };
        void SelectTab(int index) { scroll.Content=index==1 ? settings : search; }
        var nav=Segments(["自选与搜索","行情条与数据源"],display ? 1 : 0,SelectTab);
        selectEditorPage = index => {
            for (int i=0;i<nav.Children.Count;i++)
                ((Microsoft.UI.Xaml.Controls.Primitives.ToggleButton)nav.Children[i]).IsChecked=i==index;
            SelectTab(index);
        };
        selectEditorPage(display ? 1 : 0);
        void Commit()
        {
            if (watch.Items.Count==0) { selectEditorPage(0); hint.Text="请至少添加一个标的"; return; }
            if (!int.TryParse(interval.Text,out int seconds) || seconds is <2 or >60)
            {
                if (pause.IsEnabled) { selectEditorPage(1); warning.Text="请输入 2 到 60 之间的整数"; return; }
                seconds=prefs.Interval;
            }
            prefs.Assets=watch.Items.Cast<Listing>().ToArray();
            prefs.TrayOnly=only.IsOn; prefs.Layout=mode;
            prefs.Interval=seconds;
            prefs.First=priority; prefs.Logos=logos.IsOn;
            prefs.Mirror=mirror.IsOn; prefs.Pause=pause.IsOn; prefs.Converter=converter.IsOn;
            items=prefs.Assets.Select(a=>new Market(a.Code)).ToArray();
            Save(); StartFeeds(); editor.Close();
        }
        var save=Btn("保存",Commit);
        save.Style=(Style)Resources["AccentButtonStyle"];
        var footer=Row((0,Text("保存后立即生效",12,false,.7)),(-1,Btn("取消",()=>editor.Close())),(-1,save));
        var root=new Grid { Padding=new(24), RowSpacing=16, RequestedTheme=prefs.Light ? ElementTheme.Light : ElementTheme.Dark };
        root.Background=Brush(prefs.Light ? 0xf4f6f9u : 0x1b2029u);
        if (editor.SystemBackdrop!=null && !test) root.Background.Opacity=.83;
        foreach (var child in new FrameworkElement[]{nav,scroll,footer}) {
            Grid.SetRow(child,root.Children.Count);
            root.RowDefinitions.Add(new() { Height=child==scroll ? new GridLength(1,GridUnitType.Star) : GridLength.Auto });
            root.Children.Add(child);
        }
        editor.Content=root;
        editor.Closed += (_,_)=> { lookup?.Cancel(); lookup?.Dispose(); selectEditorPage=null; editor=null; };
        editor.Activate();
    }
}
