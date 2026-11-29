using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicBar.Core;

namespace DynamicBar.Views;

public partial class PrompterView : UserControl
{
    private readonly Preferences prefs;
    internal event Action? Changed;
    private bool ready, running;
    private TimeSpan? lastFrame;
    private double offset;
    internal string Text => Editor.Text;
    internal PrompterView(Preferences prefs, string script)
    {
        InitializeComponent();
        this.prefs = prefs;
        Speed.Value = Math.Clamp(prefs.Speed, 10, 150); TypeSize.Value = Math.Clamp(prefs.FontSize, 16, 52);
        Editor.Text = script; ready = true; Tune(); UpdateButtons();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Pause(); };
        Reader.ScrollChanged += (_, _) => offset = Reader.VerticalOffset;
    }
    private void Edited(object sender, TextChangedEventArgs e)
    {
        if (!ready) return;
        Script.Text = Text; UpdateButtons(); Changed?.Invoke();
    }
    private void Tuning(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        Tune(); Changed?.Invoke();
    }
    private void Tune()
    {
        prefs.Speed = (int)Speed.Value; prefs.FontSize = (int)TypeSize.Value;
        SpeedLabel.Text = $"{prefs.Speed} DIP/s"; SizeLabel.Text = $"{prefs.FontSize} DIP";
        Script.FontSize = prefs.FontSize;
    }
    private void UpdateButtons()
    {
        var editing = Editor.Visibility == Visibility.Visible;
        Placeholder.Visibility = editing && string.IsNullOrEmpty(Text) ? Visibility.Visible : Visibility.Collapsed;
        Edit.IsEnabled = !editing; Run.IsEnabled = !string.IsNullOrWhiteSpace(Text);
        Run.Content = running ? "Pause" : editing ? "Start scrolling" : "Resume";
    }
    private void Toggle(object sender, RoutedEventArgs e)
    {
        if (running) { Pause(); return; }
        Script.Text = Text; Editor.Visibility = Visibility.Collapsed; Reader.Visibility = Visibility.Visible;
        Reader.UpdateLayout();
        if (Reader.VerticalOffset >= Reader.ScrollableHeight) Reader.ScrollToTop();
        Reader.UpdateLayout();
        Reader.Focus(); offset = Reader.VerticalOffset; lastFrame = null; running = true;
        CompositionTarget.Rendering += Frame; UpdateButtons();
    }
    private void Frame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (lastFrame is { } last)
        {
            offset += Math.Clamp((now - last).TotalSeconds, 0, .1) * Speed.Value;
            Reader.ScrollToVerticalOffset(offset);
            if (offset >= Reader.ScrollableHeight) Pause();
        }
        lastFrame = now;
    }
    internal void Pause()
    {
        if (!running) return;
        running = false; CompositionTarget.Rendering -= Frame; lastFrame = null; UpdateButtons();
    }
    private void Restart(object sender, RoutedEventArgs e)
    {
        offset = 0; Reader.ScrollToTop(); Editor.CaretIndex = 0; Editor.ScrollToHome();
    }
    private void EditScript(object sender, RoutedEventArgs e)
    {
        Pause(); Reader.Visibility = Visibility.Collapsed; Editor.Visibility = Visibility.Visible; UpdateButtons(); Editor.Focus();
    }
}
