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
    readonly float scale;
    CancellationTokenSource stop;
    int seconds;
    Board board;
    Point start, original;
    bool dragging, moved;
    readonly bool demo;
    int U(int n) => (int)Math.Round(n * scale);
    int H => U(38);
    int W => U(232);

    int Columns => Math.Max(1, Math.Min(items.Length, (Screen.FromControl(this).WorkingArea.Width - U(12)) / W));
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
        menu.Items.Add("显示 / 隐藏", null, (s,e) => Toggle());
        menu.Items.Add("编辑自选…", null, (s,e) => Edit());
        menu.Items.Add("立即刷新", null, (s,e) => UpdateAll());
        menu.Items.Add("回到任务栏上方", null, (s,e) => { Show(); Arrange(true); });
        menu.Items.Add("始终置顶", null, (s,e) => TopMost = !TopMost);
        menu.Opening += (s,e) => ((ToolStripMenuItem)menu.Items[4]).Checked = TopMost;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出 TickDock", null, (s,e) => Close());
        ContextMenuStrip = menu;
        tray = new NotifyIcon { Icon = Icon, Text = "TickDock · 双击显示或隐藏", ContextMenuStrip = menu, Visible = !demo };
        tray.DoubleClick += (s,e) => Toggle();
        string initial = Defaults;
        try { if (!demo && File.Exists(Config)) initial = File.ReadAllText(Config); } catch (IOException) {}
        items = Parse(initial) ?? Parse(Defaults);
        Arrange(true);
        tick.Tick += (s,e) => { if (++seconds % 15 == 0) UpdateAll(); if (Visible) Invalidate(); board?.Invalidate(); };
        Shown += (s,e) => { if (!demo) { Begin(); tick.Start(); } };
        FormClosed += (s,e) => { tick.Stop(); stop?.Cancel(); tray.Dispose(); };
    }

    internal static Market[] Parse(string input)
    {
        var symbols = Regex.Split(input.Trim().ToUpperInvariant(), @"[\s,，]+")
            .Select(x => x == "BTC" || x == "ETH" ? x+"USDT" : x).Distinct().ToArray();
        if (symbols.Length > 6 || symbols.Any(x => !Regex.IsMatch(x, @"^[A-Z0-9][A-Z0-9.]{0,11}$") || x == "USDT")) return null;
        return symbols.Select(x => new Market(x)).ToArray();
    }

    void Begin()
    {
        stop?.Cancel();
        stop = new CancellationTokenSource();
        _ = Market.Stocks(items,stop.Token);
        foreach (var item in items) if (item.Crypto) _ = item.Stream(stop.Token);
        UpdateAll();
    }

    async void UpdateAll()
    {
        foreach(var asset in items) if(board?.Visible==true || demo) _=asset.Intraday();
        await System.Threading.Tasks.Task.WhenAll(items.Select(x => x.Refresh()));
        if (!IsDisposed) Invalidate();
    }

    void Toggle() { if (Visible) { board?.Hide(); Hide(); } else { Show(); Activate(); } }

    void Edit()
    {
        using (var f = new Form { Text="TickDock  ·  自选行情", FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false, MinimizeBox=false, StartPosition=FormStartPosition.CenterScreen, TopMost=true,
            ClientSize=new Size(U(420),U(164)), Font=new Font("Microsoft YaHei UI",9) })
        {
            var box = new TextBox { Text=string.Join(" ",items.Select(x=>x.Code)), Bounds=new Rectangle(U(18),U(68),U(384),U(26)) };
            var ok = new Button { Text="保存", Bounds=new Rectangle(U(312),U(112),U(90),U(32)), DialogResult=DialogResult.OK };
            var reset = new Button { Text="恢复默认", Bounds=new Rectangle(U(18),U(112),U(102),U(32)) };
            reset.Click += (s,e) => box.Text = Defaults;
            f.Controls.AddRange(new Control[] { new Label { Text="输入 1–6 个代码，用空格分隔。\n美股或 ETF 用 NVDA、IBIT，币种用 BTCUSDT。",
                Bounds=new Rectangle(U(18),U(14),U(384),U(52)) }, box, ok, reset });
            f.AcceptButton = ok;
            while (f.ShowDialog() == DialogResult.OK)
            {
                var next = Parse(box.Text);
                if (next == null) { MessageBox.Show("请检查代码格式和数量。"); continue; }
                try { Directory.CreateDirectory(Path.GetDirectoryName(Config)); File.WriteAllText(Config,box.Text); }
                catch (Exception) { MessageBox.Show("无法写入配置，这次修改只在当前运行期间生效。"); }
                items = next;
                board?.Hide();
                Arrange(true);
                Show();
                Begin();
                break;
            }
        }
    }

    void Arrange(bool reset)
    {
        int bottom = Bottom;
        var area = reset ? Screen.PrimaryScreen.WorkingArea : Screen.FromControl(this).WorkingArea;
        cols = reset ? Math.Max(1,Math.Min(items.Length,(area.Width-U(12))/W)) : Columns;
        rows = (items.Length+cols-1)/cols;
        ClientSize = new Size(cols * W, H*rows);
        Location = reset ? new Point(area.Right-Width-U(10),area.Bottom-Height-U(6)) :
            new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(bottom,area.Bottom)-Height));
        using (var shape = new GraphicsPath())
        {
            int d = U(18);
            shape.AddArc(0,0,d,d,180,90); shape.AddArc(Width-d,0,d,d,270,90);
            shape.AddArc(Width-d,Height-d,d,d,0,90); shape.AddArc(0,Height-d,d,d,90,90);
            shape.CloseFigure();
            Region = new Region(shape);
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
        if (board == null) board = new Board(this);
        if (board.Visible) board.Hide(); else board.Open();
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
            for (int i=0; i<items.Length; i++)
            {
                var m = items[i]; var q = m.Last;
                int x = i%cols*W, y = i/cols*H;
                if (i%cols!=0) g.DrawLine(line,x,y+U(9),x,y+H-U(9));
                var color = q==null || m.Failed || q.Old ? Fade : q.Change>=0 ? Green : Red;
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
