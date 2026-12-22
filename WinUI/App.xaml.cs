using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace TickDockUI;

public partial class App : Application
{
    Window panel;
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        panel = new Window { Title = "TickDock", Content = new TextBlock { Text = "自选行情" } };
        panel.Activate();
        if (Environment.GetCommandLineArgs().Contains("--test"))
            panel.DispatcherQueue.TryEnqueue(() => {
                File.WriteAllText("dist/verified.txt", "WinUI started");
                Exit();
            });
    }
}
