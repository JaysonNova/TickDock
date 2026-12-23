using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using System.Web.Script.Serialization;

namespace TickDockUI;

public partial class App : Application
{
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TickDock");
    static readonly string Config = Path.Combine(Home, "preferences.json"), Watch = Path.Combine(Home, "watch.txt");
    const string Defaults = "BTCUSDT IBIT NVDA";
    readonly bool liveCheck = Environment.GetCommandLineArgs().Contains("--check");
    readonly bool test = Environment.GetCommandLineArgs().Contains("--test");
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    Mutex single;
    Window panel, strip, editor;
    Tray tray;
    Options prefs;
    Market[] items;
    CancellationTokenSource feeds;
    int seconds, rotation, current;
    ChartRange range = ChartRange.Day;
    bool top = true, over, exiting;
    long dismissed;
    PointInt32 anchor, dismissedAt;

    public App()
    {
        InitializeComponent();
        if (test || liveCheck) Directory.CreateDirectory("dist");
        UnhandledException += (_, e) => { if (test || liveCheck) Fail(e.Exception); };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            single = new Mutex(true, test || liveCheck ? null : @"Local\TickDock.UI", out bool first);
            if (!first) { Exit(); return; }
            prefs = test || liveCheck ? new Options() : Options.Read(Config);
            string symbols = Defaults;
            try { if (!test && !liveCheck && File.Exists(Watch)) symbols = File.ReadAllText(Watch); }
            catch (IOException) { }
            items = Symbols.Parse(symbols) ?? Symbols.Parse(Defaults);
            panel = Floating("TickDock · 自选");
            strip = Floating("TickDock · 行情条");
            panel.Activated += (_, e) => {
                if (e.WindowActivationState == WindowActivationState.Deactivated && panel.AppWindow.IsVisible && !test)
                {
                    dismissed = Environment.TickCount64;
                    dismissedAt = Tray.Cursor;
                    panel.AppWindow.Hide();
                }
            };
            tray = new Tray(panel);
            tray.Click += Toggle;
            tray.Context += Menu;
            StartFeeds();
            if (test) { RunTests(); return; }
            timer.Tick += (_, _) => {
                if (++seconds % 15 == 0) { Refresh(); tray.EnsureVisible(); }
                if (!prefs.TrayOnly)
                {
                    if (prefs.Layout == Strip.Cycle && !(over && prefs.Pause) && ++rotation >= prefs.Interval)
                    {
                        current = (current + 1) % items.Length;
                        rotation = 0;
                    }
                    paintStrip?.Invoke();
                }
                if (panel.AppWindow.IsVisible) paint?.Invoke();
            };
            timer.Start();
            if (liveCheck) CheckLive();
        }
        catch (Exception e) when (test || liveCheck) { Fail(e); }
    }

    Window Floating(string title)
    {
        var window = new Window { Title = title };
        var app = window.AppWindow;
        app.IsShownInSwitchers = false;
        var p = (OverlappedPresenter)app.Presenter;
        p.IsAlwaysOnTop = true;
        p.IsResizable = p.IsMaximizable = p.IsMinimizable = false;
        p.SetBorderAndTitleBar(false, false);
        app.Closing += (_, e) => { if (!exiting) { e.Cancel = true; app.Hide(); } };
        return window;
    }

    void StartFeeds()
    {
        feeds?.Cancel();
        feeds?.Dispose();
        feeds = new();
        foreach (var m in items)
        {
            m.Info = prefs.Assets.FirstOrDefault(x => x.Code == m.Code) ?? Catalog.Find(m.Code);
            m.PrioritySource = prefs.First;
            if (test) continue;
            if (prefs.Logos) _ = Catalog.Load(m.Info, prefs.Mirror);
            if (m.Crypto) _ = m.Stream(feeds.Token);
        }
        current = rotation = 0;
        if (!test) { _ = Market.Stocks(items, feeds.Token); Refresh(); }
        LayoutStrip();
    }

    void Refresh()
    {
        if (test) return;
        foreach (var m in items)
        {
            _ = m.Refresh();
            if (panel.AppWindow.IsVisible) _ = m.Intraday();
        }
        if (panel.AppWindow.IsVisible) RefreshChart();
    }

    string saveError;
    void Save()
    {
        if (test || liveCheck) return;
        try
        {
            Directory.CreateDirectory(Home);
            File.WriteAllText(Config, new JavaScriptSerializer().Serialize(prefs));
            File.WriteAllText(Watch, string.Join(" ", items.Select(x => x.Code)));
            saveError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { saveError = "设置无法保存，修改仅本次有效"; }
    }

    void Toggle()
    {
        if (editor != null) { editor.Activate(); return; }
        if (panel.AppWindow.IsVisible) { panel.AppWindow.Hide(); return; }
        anchor = Tray.Cursor;
        if (Environment.TickCount64 - dismissed < 400 && Math.Abs(anchor.X-dismissedAt.X) < 6 &&
            Math.Abs(anchor.Y-dismissedAt.Y) < 6) return;
        ShowBoard(null);
        panel.Activate();
        Tray.SetForegroundWindow(Tray.Handle(panel));
        if (!test) foreach (var m in items) _ = m.Intraday();
    }

    static double Scale(Window w) => Math.Max(1, Tray.GetDpiForWindow(Tray.Handle(w)) / 96d);

    void Position(int height)
    {
        var area = DisplayArea.GetFromPoint(anchor, DisplayAreaFallback.Nearest).WorkArea;
        if (!panel.AppWindow.IsVisible) panel.AppWindow.Move(new(area.X + 8, area.Y + 8));
        var scale = Scale(panel);
        int width = Math.Min((int)(428*scale), area.Width);
        int h = Math.Min((int)(height*scale), area.Height - 12);
        panel.AppWindow.MoveAndResize(new RectInt32(
            Math.Clamp(anchor.X-width/2, area.X, area.X+area.Width-width),
            Math.Clamp(anchor.Y-h-10, area.Y, area.Y+area.Height-h), width, h));
    }

    void Menu()
    {
        panel.AppWindow.Hide();
        switch (tray.Menu(prefs.TrayOnly, top))
        {
            case 1: prefs.TrayOnly = !prefs.TrayOnly; Save(); LayoutStrip(); break;
            case 2: Edit(false); break;
            case 3: Edit(true); break;
            case 4: Refresh(); break;
            case 5: ((OverlappedPresenter)strip.AppWindow.Presenter).IsAlwaysOnTop = top = !top; break;
            case 6: prefs.TrayOnly = false; Save(); LayoutStrip(); break;
            case 7: Quit(); break;
        }
    }

    void Quit()
    {
        exiting = true;
        timer.Stop();
        feeds?.Cancel();
        tray.Dispose();
        single.Dispose();
        Exit();
    }
}
