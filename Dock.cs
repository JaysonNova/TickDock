using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

sealed partial class Dock : Form
{
    static readonly Color Ink = Color.FromArgb(16,23,34), Fade = Color.FromArgb(151,170,194),
        Green = Color.FromArgb(83,227,183), Red = Color.FromArgb(255,122,137),
        Gold = Color.FromArgb(255,198,103), Line = Color.FromArgb(45,59,78);
    static readonly string Config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TickDock","watch.txt");
    const string Defaults = "BTCUSDT IBIT NVDA";
    Market[] items;
    readonly Timer tick = new Timer { Interval = 1000 };
    readonly NotifyIcon tray;
    readonly Icon cat=Cat.Make(48);
    readonly Icon trayCat=Cat.Make(SystemInformation.SmallIconSize.Width);
    readonly float scale;
    CancellationTokenSource stop;
    int seconds;
    Board board;
    Point start, original;
    bool dragging, moved;
    readonly bool demo;
    int U(int n) => (int)Math.Round(n * scale);
    int H => U(prefs.Layout==Strip.Stack?49:38);
    int W => U((prefs.Layout==Strip.Stack?134:232)+(prefs.Logos?25:0));

    int Columns => Math.Max(1, Math.Min(VisibleCount, (Screen.FromControl(this).WorkingArea.Width - U(12)) / W));
    int rows, cols;

    public Dock(bool testing)
    {
        demo = testing;
        Text = "TickDock";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.None;
        scale = DeviceDpi / 96f;
        BackColor = Ink;
        DoubleBuffered = TopMost = true;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        var menu = new ContextMenuStrip();
        var onlyCat=(ToolStripMenuItem)menu.Items.Add("仅显示托盘小猫", null, (s,e) => SetTrayOnly(!prefs.TrayOnly));
        menu.Items.Add("搜索与编辑自选…", null, (s,e) => Edit());
        menu.Items.Add("立即刷新", null, (s,e) => UpdateAll());
        menu.Items.Add("回到任务栏上方", null, (s,e) => { SetTrayOnly(false); Arrange(true); });
        menu.Items.Add("始终置顶", null, (s,e) => TopMost = !TopMost);
        menu.Opening += (s,e) => {
            onlyCat.Checked=prefs.TrayOnly;
            ((ToolStripMenuItem)menu.Items[4]).Checked=TopMost;
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("行情条与数据源…", null, (s,e)=>Edit(1));
        menu.Items.Add("退出 TickDock", null, (s,e) => Close());
        ContextMenuStrip = menu;
        tray = new NotifyIcon { Icon = trayCat, Text = "TickDock · 单击看自选，右键设置", ContextMenuStrip = menu, Visible = !demo };
        tray.MouseClick += (s,e) => {
            if(e.Button==MouseButtons.Left && Enabled) ToggleBoard(Cursor.Position);
        };
        string initial = Defaults;
        try { if (!demo && File.Exists(Config)) initial = File.ReadAllText(Config); } catch (IOException) {}
        items = Parse(initial) ?? Parse(Defaults);
        prefs=demo?new Options():Options.Read(OptionsPath);
        Configure();
        Arrange(true);
        tick.Tick += (s,e) => { Rotate(Bounds.Contains(Cursor.Position)); if (++seconds % 15 == 0) UpdateAll(); if (Visible) Invalidate(); board?.Invalidate(); };

        FormClosed += (s,e) => { tick.Stop(); stop?.Cancel(); tray.Dispose(); board?.Dispose(); trayCat.Dispose(); cat.Dispose(); };
    }

    internal static Market[] Parse(string input)
    {
        var symbols = Regex.Split(input.Trim().ToUpperInvariant(), @"[\s,，]+")
            .Select(x => x == "BTC" || x == "ETH" ? x+"USDT" : x).Distinct().ToArray();
        if (symbols.Length > 8 || symbols.Any(x => !Regex.IsMatch(x, @"^[A-Z0-9][A-Z0-9.]{0,11}$") || x == "USDT")) return null;
        return symbols.Select(x => new Market(x)).ToArray();
    }

    void Begin()
    {
        stop?.Cancel();
        stop?.Dispose();
        if(prefs.Logos) foreach(var m in items) _=Catalog.Load(m.Info,prefs.Mirror);
        stop = new CancellationTokenSource();
        _ = Market.Stocks(items,stop.Token);
        foreach (var item in items) if (item.Crypto) _ = item.Stream(stop.Token);
        UpdateAll();
    }

    async void UpdateAll()
    {
        if(board?.Visible==true) board.RefreshBars();
        foreach(var asset in items) if(board?.Visible==true || demo) _=asset.Intraday();
        await System.Threading.Tasks.Task.WhenAll(items.Select(x => x.Refresh()));
        if (!IsDisposed) Invalidate();
    }

    void SetTrayOnly(bool value)
    {
        board?.Hide();
        prefs.TrayOnly=value;
        Visible=!value;
        try { Save(); } catch(Exception) { MessageBox.Show("无法保存显示设置。"); }
    }

    void ToggleBoard(Point? anchor)
    {
        if(board==null || board.IsDisposed) board=new Board(this);
        if(board.Visible) board.Hide();
        else if(!board.JustDismissed(Cursor.Position)) board.Open(anchor);
    }

    void RunDesktop(Action ready=null)
    {
        // The notification icon and the quote timer live independently of the strip.
        using(var context=new ApplicationContext()){
            FormClosed+=(s,e)=>context.ExitThread();
            var window=Handle;
            BeginInvoke((Action)(()=>{
                if(!prefs.TrayOnly) Show();
                Begin();
                tick.Start();
                ready?.Invoke();
            }));
            Application.Run(context);
        }
    }

    void Arrange(bool reset)
    {
        int bottom = Bottom;
        var area = reset ? Screen.PrimaryScreen.WorkingArea : Screen.FromControl(this).WorkingArea;
        cols = reset ? Math.Max(1,Math.Min(VisibleCount,(area.Width-U(12))/W)) : Columns;
        rows = (VisibleCount+cols-1)/cols;
        ClientSize = new Size(cols * W, H*rows);
        Location = reset ? new Point(area.Right-Width-U(10),area.Bottom-Height-U(6)) :
            new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(bottom,area.Bottom)-Height));
        using (var shape = new GraphicsPath())
        {
            int d = U(18);
            shape.AddArc(0,0,d,d,180,90); shape.AddArc(Width-d,0,d,d,270,90);
            shape.AddArc(Width-d,Height-d,d,d,0,90); shape.AddArc(0,Height-d,d,d,90,90);
            shape.CloseFigure();
            Region = Appearance.Apply(this,true,true) ? null : new Region(shape);
        }

        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        start = Cursor.Position;
        original = Location;
        dragging = Capture = true;
        moved = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging && Capture)
        {
            var delta = Cursor.Position - new Size(start);
            if (Math.Abs(delta.X)+Math.Abs(delta.Y)>U(4)) moved = true;
            if (moved) Location = original + new Size(delta);
        }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || !dragging) return;
        dragging = Capture = false;
        if (moved) { Arrange(false); return; }
        ToggleBoard(null);
    }

    void LabelAt(Graphics g,string text,int x,int y,int width,int size,Color color,bool bold=false,bool right=false)
    {
        using (var font = new Font("Segoe UI",U(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,text,font,new Rectangle(x,y,width,U(size+10)),color,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | (right?TextFormatFlags.Right:TextFormatFlags.Left));
    }

    public void Render(Graphics g)
    {
        g.Clear(Ink);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var line = new Pen(Line))
        {
            for (int i=0; i<VisibleCount; i++)
            {
                var m = items[prefs.Layout==Strip.Cycle?current:i]; var q = m.Last;
                int x = i%cols*W, y = i/cols*H;
                if (i%cols!=0) g.DrawLine(line,x,y+U(9),x,y+H-U(9));
                var color = q==null || m.Failed || q.Old ? Fade : q.Change>=0 ? Green : Red;
                if(prefs.Logos){
                    var rect=new Rectangle(x+U(9),y+(H-U(21))/2,U(21),U(21));
                    if(!Appearance.Logo(g,m.Code,rect)){
                        g.FillEllipse(Brushes.SlateGray,rect);
                        LabelAt(g,m.Label.Substring(0,1),rect.X+U(6),rect.Y,U(14),11,Color.White,true);
                    }
                    x+=U(25);
                }
                if(prefs.Layout==Strip.Stack) {
                    LabelAt(g,q?.PriceText??(m.Failed?"无报价":"…"),x+U(10),y+U(1),U(84),14,Color.White,true);
                    string status=m.Failed?"断线":q==null?"":q.Old?"旧价":q.Session;
                    LabelAt(g,status,x+U(92),y+U(3),U(32),11,q?.Delayed==true||m.Failed||q?.Old==true?Gold:Fade,false,true);
                    LabelAt(g,m.Label,x+U(10),y+U(23),U(55),12,Fade);
                    LabelAt(g,q?.Percent??"",x+U(65),y+U(23),U(59),12,color,true,true);
                    continue;
                }
                LabelAt(g,m.Label,x+U(11),y+U(7),U(47),13,m.Crypto?Gold:Color.White,true);
                if (q == null)
                {
                    LabelAt(g,m.Failed?"无报价 · 请检查网络或代码":"正在获取…",x+U(62),y+U(8),U(164),12,Fade);
                    continue;
                }
                LabelAt(g,q.PriceText,x+U(56),y+U(6),U(76),15,Color.White,true,true);
                LabelAt(g,q.Percent,x+U(134),y+U(7),U(55),12,color,true,true);
                string tag = m.Failed?"断线":q.Old?"旧价":q.Session;
                LabelAt(g,tag,x+U(193),y+U(8),U(30),11,q.Old || m.Failed ? Gold : Fade,false,true);
                if (q.Delayed) using (var b = new SolidBrush(Gold)) g.FillEllipse(b,x+U(222),y+U(6),U(4),U(4));
            }
        }
    }
    protected override void OnPaint(PaintEventArgs e) => Render(e.Graphics);
}
