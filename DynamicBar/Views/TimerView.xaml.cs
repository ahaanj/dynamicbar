using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DynamicBar.Core;

namespace DynamicBar.Views;

public partial class TimerView : UserControl
{
    private readonly Countdown timer;
    internal Watch Watch { get; } = new(TimeProvider.System);
    internal event Action? Changed;
    internal TimerView(Countdown timer)
    {
        InitializeComponent();
        this.timer = timer;
        Duration.Text = ClockText.Show(TimeSpan.FromSeconds(timer.State.Seconds));
        Refresh();
    }
    internal void Refresh()
    {
        var mode = timer.State.Mode;
        bool ready = mode == TimerMode.Ready;
        Duration.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        Digits.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        Presets.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        ResetTimer.IsEnabled = !ready;
        TimerState.Text = mode switch { TimerMode.Ready => "Ready", TimerMode.Paused => "Paused", TimerMode.Alert => "Finished", _ => "Running" };
        RunTimer.Content = mode switch { TimerMode.Ready => "Start", TimerMode.Running => "Pause", TimerMode.Paused => "Resume", _ => "Dismiss" };
        Digits.Text = ClockText.Show(timer.Remaining, true);
        var elapsed = Watch.Elapsed;
        WatchDigits.Text = $"{ClockText.Show(elapsed)}.{elapsed.Milliseconds / 100}";
        RunWatch.Content = Watch.Running ? "Pause" : elapsed == TimeSpan.Zero ? "Start" : "Resume";
        ResetWatch.IsEnabled = Watch.Running || elapsed > TimeSpan.Zero;
    }
    private void ToggleCountdown(object sender, RoutedEventArgs e)
    {
        switch (timer.State.Mode)
        {
            case TimerMode.Ready:
                if (!Core.Duration.TrySeconds(Duration.Text, out var seconds))
                { Error.Text = "Enter 1 second to 99:59:59 (mm:ss or hh:mm:ss)."; return; }
                timer.Start(seconds); break;
            case TimerMode.Running: timer.Pause(); break;
            case TimerMode.Paused: timer.Resume(); break;
            default: timer.Reset(); break;
        }
        Error.Text = ""; Changed?.Invoke();
    }
    private void DurationKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; ToggleCountdown(sender, e); }
    }
    private void Preset(object sender, RoutedEventArgs e) { Duration.Text = (string)((Button)sender).Tag; Error.Text = ""; }
    private void ResetCountdown(object sender, RoutedEventArgs e) { timer.Reset(); Changed?.Invoke(); }
    private void ToggleWatch(object sender, RoutedEventArgs e) { if (Watch.Running) Watch.Pause(); else Watch.Start(); Changed?.Invoke(); }
    private void ClearWatch(object sender, RoutedEventArgs e) { Watch.Reset(); Changed?.Invoke(); }
}
