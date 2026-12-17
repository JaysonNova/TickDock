using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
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

sealed partial class Dock
{
    static readonly string OptionsPath=Path.Combine(Path.GetDirectoryName(Config),"preferences.json");
    Options prefs;
    int current, elapsed;
    int VisibleCount=>prefs.Layout==Strip.Cycle?1:items.Length;
    void Configure()
    {
        foreach(var m in items){
            m.Info=prefs.Assets.FirstOrDefault(x=>x.Code==m.Code)??Catalog.Find(m.Code);
            m.PrioritySource=prefs.First;
        }
        current=elapsed=0;
    }

    void Save()
    {
        if(demo)return;
        Directory.CreateDirectory(Path.GetDirectoryName(Config));
        File.WriteAllText(OptionsPath,new JavaScriptSerializer().Serialize(prefs));
        File.WriteAllText(Config,string.Join(" ",items.Select(x=>x.Code)));
    }
    void Rotate(bool over)
    {
        if(prefs.Layout!=Strip.Cycle || (over&&prefs.Pause))return;
        if(++elapsed>=prefs.Interval) {current=(current+1)%items.Length; elapsed=0;}
    }
    void Edit(int tab=0)
    {
        board?.Hide();
        using(var form=new Preferences(this,tab)){
            if(form.ShowDialog()!=DialogResult.OK) return;
            prefs=form.Result;
            items=prefs.Assets.Select(x=>new Market(x.Code)).ToArray();
            Configure();
            try { Save(); } catch(Exception){MessageBox.Show("无法写入设置，本次修改仅在当前运行期间有效。");}
            Arrange(true); Visible=!prefs.TrayOnly; Begin();
        }
    }

    sealed class Preferences : Form
    {
        readonly TextBox query=new TextBox {MaxLength=60};
        readonly ListBox results=new ListBox(), watch=new ListBox();
        readonly Label hint=new Label();
        readonly ComboBox style=new ComboBox(), first=new ComboBox();
        readonly NumericUpDown interval=new NumericUpDown { Minimum=2,Maximum=60 };
        readonly CheckBox trayOnly=new CheckBox(),converter=new CheckBox();
        readonly CheckBox mirror=new CheckBox(),logos=new CheckBox(),pause=new CheckBox();
        readonly Dock dock;
        CancellationTokenSource search;
        public Options Result;
        int U(int x)=>dock.U(x);
        T Place<T>(Control root,T c,int x,int y,int w,int h,string text=null) where T:Control
        {
            if(text!=null)c.Text=text;
            c.Bounds=new Rectangle(U(x),U(y),U(w),U(h));
            root.Controls.Add(c);
            return c;
        }

        public Preferences(Dock d,int page)
        {
            dock=d;
            Text="TickDock  ·  设置";
            Icon=d.Icon;
            AutoScaleMode=AutoScaleMode.None;
            Font=new Font("Microsoft YaHei UI",9);
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=MinimizeBox=false;
            ClientSize=new Size(U(534),U(494));
            TopMost=true;
            var tabs=Place(this,new TabControl(),14,14,506,418);
            var find=new TabPage(" 自选与搜索 "){BackColor=SystemColors.Window};
            var display=new TabPage(" 行情条与数据源 "){BackColor=SystemColors.Window};
            tabs.TabPages.AddRange(new[]{find,display});
            Place(find,query,16,16,375,30);
            Place(find,new Button(),399,13,82,30,"添加").Click+=(s,e)=>Add();
            Place(find,hint,16,49,460,22);
            results.IntegralHeight=watch.IntegralHeight=false;
            results.HorizontalScrollbar=watch.HorizontalScrollbar=true;
            Place(find,results,16,74,465,115);
            Place(find,new Label(),16,203,460,23,"我的自选  ·  最多 8 个，按下方顺序显示");
            Place(find,watch,16,231,371,139);
            foreach(var m in d.items)watch.Items.Add(m.Info);
            watch.SelectedIndex=0;
            Place(find,new Button(),396,231,85,32,"上移").Click+=(s,e)=>MoveBy(-1);
            Place(find,new Button(),396,271,85,32,"下移").Click+=(s,e)=>MoveBy(1);
            Place(find,new Button(),396,338,85,32,"移除").Click+=(s,e)=>{
                int i=watch.SelectedIndex;
                if(i>=0){watch.Items.RemoveAt(i);watch.SelectedIndex=Math.Min(i,watch.Items.Count-1);}
            };
            query.TextChanged+=(s,e)=>SearchNow();
            query.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){Add();e.SuppressKeyPress=true;}};
            results.DoubleClick+=(s,e)=>Add();
            FormClosed+=(s,e)=>search?.Cancel();

            Place(display,new Label(),22,25,150,24,"行情条布局");
            style.DropDownStyle=first.DropDownStyle=ComboBoxStyle.DropDownList;
            style.Items.AddRange(new[]{"并排显示","轮播显示","双行显示"});
            Place(display,style,184,20,281,28);
            Place(display,new Label(),22,73,160,25,"轮播间隔（秒）");
            Place(display,interval,184,68,78,26);
            Place(display,pause,277,67,200,28,"鼠标悬停时暂停");
            Place(display,logos,22,104,156,28,"显示品牌图标");
            Place(display,mirror,184,104,291,28,"图标总是走备用源");
            Place(display,new Label(),22,138,450,40,"开启后直接通过 images.weserv.nl 获取图标，跳过原站等待。");
            logos.CheckedChanged+=(s,e)=>mirror.Enabled=logos.Checked;
            Place(display,new Label(),22,177,154,24,"美股报价优先级");
            first.Items.AddRange(new[]{"TradingView  →  腾讯证券","腾讯证券  →  TradingView"});
            Place(display,first,184,172,281,30);
            Place(display,new Label(),22,212,445,100,
                "首选来源缺少报价或落后超过 30 秒时，自动使用更新的报价。若仅有一个来源可用，则使用该来源。\n\n美股图表使用腾讯证券，加密货币使用 Binance。\n优先级只影响美股和 ETF 的当前报价。");
            Place(display,trayOnly,22,311,455,29,"仅显示托盘小猫，单击打开自选（隐藏行情条）");
            Place(display,converter,22,346,455,29,"在自选面板显示汇率换算");
            var opt=d.prefs;
            void UpdateLayout(){
                style.Enabled=!trayOnly.Checked;
                interval.Enabled=pause.Enabled=style.Enabled && style.SelectedIndex==1;
            }
            style.SelectedIndexChanged+=(s,e)=>UpdateLayout();
            trayOnly.CheckedChanged+=(s,e)=>UpdateLayout();
            trayOnly.Checked=opt.TrayOnly;
            converter.Checked=opt.Converter;
            style.SelectedIndex=(int)opt.Layout;first.SelectedIndex=(int)opt.First;
            logos.Checked=opt.Logos;mirror.Checked=opt.Mirror;mirror.Enabled=logos.Checked;pause.Checked=opt.Pause;interval.Value=opt.Interval;
            var cancel=Place(this,new Button(),316,444,94,34,"取消");
            cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            var save=Place(this,new Button(),420,444,98,34,"保存");
            save.Click+=(s,e)=>{
                if(watch.Items.Count==0){tabs.SelectedIndex=0;hint.Text="请至少添加一个标的。";return;}
                Result=new Options{Layout=(Strip)style.SelectedIndex,Interval=(int)interval.Value,
                    First=(Priority)first.SelectedIndex,Logos=logos.Checked,Mirror=mirror.Checked,Pause=pause.Checked,
                    Light=opt.Light,Candles=opt.Candles,TrayOnly=trayOnly.Checked,Converter=converter.Checked,Assets=watch.Items.Cast<Listing>().ToArray()};
                DialogResult=DialogResult.OK;
            };
            tabs.SelectedIndex=page;
            Shown+=(s,e)=>{Appearance.Apply(this,false); if(page==0)query.Focus();};
            SearchNow();
        }

        void MoveBy(int n)
        {
            var i=watch.SelectedIndex;
            if(i<0||i+n<0||i+n>=watch.Items.Count)return;
            var entry=watch.Items[i];
            watch.Items.RemoveAt(i);
            watch.Items.Insert(i+n,entry);
            watch.SelectedIndex=i+n;
        }

        void Add()
        {
            var a=results.SelectedItem as Listing;
            if(a==null)return;
            if(watch.Items.Cast<Listing>().Any(x=>x.Code==a.Code)){hint.Text="此标的已在自选中。";return;}
            if(watch.Items.Count>=8){hint.Text="已选满 8 个，请先移除一个。";return;}
            watch.SelectedIndex=watch.Items.Add(a);
        }

        async void SearchNow()
        {
            search?.Cancel();search?.Dispose();
            search=new CancellationTokenSource();
            var token=search.Token;
            string term=query.Text.Trim();
            var local=Catalog.Match(term).ToList();
            void ShowResults(Listing[] online)
            {
                var keep=(results.SelectedItem as Listing)?.Code;
                var all=local.Concat(online).GroupBy(a=>a.Code).Select(g=>g.First())
                    .OrderByDescending(a=>a.Code.Equals(term,StringComparison.OrdinalIgnoreCase)).ToList();
                var manual=Parse(term);
                if(manual?.Length==1 && !all.Any(a=>a.Code==manual[0].Code))
                    all.Add(new Listing(manual[0].Code,"手动添加","",""));
                results.BeginUpdate();
                results.Items.Clear();
                results.Items.AddRange(all.Cast<object>().ToArray());
                if(all.Count>0)results.SelectedIndex=Math.Max(0,all.FindIndex(x=>x.Code==keep));
                results.EndUpdate();
            }
            results.Items.Clear();
            ShowResults(new Listing[0]);
            hint.Text=term==""?"输入代码、中文名或英文名，双击结果添加":"正在搜索…";
            if(term=="")return;
            try{
                await System.Threading.Tasks.Task.Delay(350,token);
                var more=await Catalog.Search(term,token);
                if(token.IsCancellationRequested)return;
                ShowResults(more);
                hint.Text="美股、ETF 与 USDT 现货  ·  双击添加";
            }catch(Exception){if(!token.IsCancellationRequested)hint.Text="在线搜索不可用，可选本地结果或手动添加代码。";}
        }
    }
}
