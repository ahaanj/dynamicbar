using System;
using System.Threading;
using System.Windows;

namespace DynamicBar;

public partial class App : Application
{
    private Mutex? instance;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, @"Local\DynamicBar.Overlay.0F6EB8", out var first);
        if (!first) { Shutdown(); return; }
        var overlay = new Overlay();
        MainWindow = overlay;
        overlay.Start();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
