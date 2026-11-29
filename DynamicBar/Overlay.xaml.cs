using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicBar.Core;
using DynamicBar.Platform;
using DynamicBar.Services;
using DynamicBar.Views;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DynamicBar;

public partial class Overlay : Window
{
    private readonly IStore store = new LocalStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicBar"));
    private readonly Preferences prefs;
    private readonly Countdown countdown;
    private readonly TimerView timers;
    private readonly CalculatorView calculator = new();
    private readonly PrompterView prompter;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12) };
    private readonly WeatherView weather;
    private readonly IMediaService media = new WindowsMedia();
    private readonly MusicView music;
    private readonly SettingsView settings;
    private readonly Dictionary<string, Button> tabs = new();
    private readonly Desktop desktop = new();
    private readonly DispatcherTimer tick = new(), saveLater = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private readonly Forms.NotifyIcon tray = new();
    private readonly SoundPlayer chime;
    private readonly Stream chimeStream;
    private Display display = null!;
    private nint hwnd;
    private OutsideClick? outside;
    private nint priorWindow;
    private int hotkey;
    private uint hotMods, hotKeyCode;
    private bool expanded, hidden, closing, ringing, queued, readingMedia, mediaDirty;
    private string page = "Timer";
    private const string Settings = "Settings";
    private bool Pinned => expanded && page == "Prompt";

    internal Overlay()
    {
        InitializeComponent();
        prefs = store.Read<Preferences>("preferences.json") ?? new();
        countdown = new(TimeProvider.System, store.Read<CountdownState>("countdown.json"));
        timers = new(countdown); music = new(media);
        prompter = new(prefs, store.Read<string>("script.json") ?? "");
        weather = new(new OpenMeteo(http, TimeProvider.System), prefs, store.Read<Conditions>("weather.json"));
        settings = new(prefs, Register, () => { Save("preferences.json", prefs); ChooseDisplay(); Reconcile(); });
        chimeStream = Application.GetResourceStream(new Uri("Assets/alert.wav", UriKind.Relative)).Stream;
        chime = new SoundPlayer(chimeStream);
        foreach (var (name, glyph, label) in new[]{("Timer","\uE916","Timer and stopwatch"),("Music","\uE8D6","Music"),("Calc","\uE8EF","Calculator"),
            ("Weather","\uE706","Weather"),("Prompt","\uE8A5","Teleprompter")})
        {
            var content = new StackPanel { Orientation = Orientation.Vertical };
            content.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center });
            content.Children.Add(new TextBlock { Text = name, FontSize = 11, Margin = new Thickness(0, 3, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
            var button = new Button { Content = content, Padding = new Thickness(1, 5, 1, 5), ToolTip = label };
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            button.Click += (_, _) => Select(name); Navigation.Children.Add(button); tabs[name] = button;
        }
        tick.Tick += (_, _) => UpdateStatus();
        saveLater.Tick += (_, _) => FlushScript();
        timers.Changed += () => { Save("countdown.json", countdown.State); UpdateStatus(); };
        prompter.Changed += () => { saveLater.Stop(); saveLater.Start(); };
        weather.Changed += () => { Save("preferences.json", prefs); Save("weather.json", weather.Value); UpdateStatus(); };
        music.Changed += UpdateStatus;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && expanded) { ClosePanel(); e.Handled = true; } };
        Deactivated += (_, _) => { if (expanded && !Pinned) Collapse(); };
        desktop.Changed += QueueReconcile;
        SystemEvents.DisplaySettingsChanged += DisplayChanged;
        SystemEvents.PowerModeChanged += PowerChanged;
        SystemEvents.SessionEnding += SessionEnding;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show / hide", null, (_, _) => ToggleVisibility());
        menu.Items.Add("Settings…", null, (_, _) => { hidden = false; Expand(Settings); });
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Application.Current.Shutdown());
        tray.Text = "Dynamic Bar"; tray.ContextMenuStrip = menu;
        tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) ToggleVisibility(); };
    }
    internal void Start()
    {
        hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(hwnd)?.AddHook(Messages);
        outside = new(hwnd, () => Dispatcher.BeginInvoke(() => { if (expanded && !Pinned) Collapse(); }));
        ChooseDisplay(); settings.Message(Register(prefs.Shortcut)); tray.Visible = true;
        UpdateStatus(); Reconcile(); media.Changed += RequestMedia;
        StartMedia(); _ = weather.Refresh();
    }
    private void Save<T>(string file, T value)
    {
        try { store.Write(file, value); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { settings.StorageError(); }
    }
    private void FlushScript()
    {
        saveLater.Stop(); Save("script.json", prompter.Text); Save("preferences.json", prefs);
    }
    private void SessionEnding(object sender, SessionEndingEventArgs e) => Dispatcher.Invoke(FlushScript);
    private void DisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() => { if (closing) return; ChooseDisplay(); Reconcile(); });
    private void PowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(() => { if (closing) return; UpdateStatus(); Reconcile(); _ = weather.Refresh(); });
    }
    private void ChooseDisplay()
    {
        var all = Desktop.Displays();
        display = all.FirstOrDefault(d => d.Device == prefs.Monitor) ?? all.FirstOrDefault(d => d.Primary) ?? all.FirstOrDefault() ?? display;
        settings.UpdateScreens(); Place();
    }
    private void Place()
    {
        if (display == null || hwnd == 0) return;
        Width = Math.Min(display.Width / display.Scale - 8, expanded ? 432 : Math.Clamp(50 + CompactLabel.Text.Length * 7, 138, 260));
        Viewport.MaxHeight = Math.Max(80, display.Height / display.Scale - 185);
        Desktop.Place(hwnd, display, Width);
    }
    private void QueueReconcile()
    {
        if (queued || closing) return;
        queued = true;
        Dispatcher.BeginInvoke(() => { queued = false; if (!closing) Reconcile(); }, DispatcherPriority.Background);
    }
    private void Reconcile()
    {
        bool show = !hidden && display != null && (Pinned || !Desktop.Covered(hwnd, display));
        if (show && !IsVisible) { Place(); Show(); ScheduleTick(); }
        if (!show && IsVisible) { Hide(); ScheduleTick(); }
    }
    private void ToggleVisibility()
    {
        if (IsVisible) { hidden = true; Collapse(); Hide(); ScheduleTick(); }
        else { hidden = false; Reconcile(); }
    }
    private void OpenBar(object sender, RoutedEventArgs e) => Expand(countdown.State.Mode == TimerMode.Alert ? "Timer" : page);
    private void CloseBar(object sender, RoutedEventArgs e) => ClosePanel();
    private void ClosePanel()
    {
        Collapse();
        if (priorWindow != 0 && IsActive) Desktop.SetForegroundWindow(priorWindow);
    }
    private void OpenSettings(object sender, RoutedEventArgs e) => Expand(Settings);
    private void Expand(string next)
    {
        bool opening = !expanded;
        var compactSize = RenderSize;
        expanded = true; Compact.Visibility = Visibility.Collapsed; Expanded.Visibility = Visibility.Visible;
        Shell.Background = (Brush)FindResource("Surface"); Shell.CornerRadius = new CornerRadius(18);
        Select(next); Place(); Reconcile();
        if (IsVisible) { Activate(); if (next == "Calc") calculator.FocusInput(); else (tabs.GetValueOrDefault(next) ?? Gear).Focus(); }
        if (opening && IsVisible && SystemParameters.ClientAreaAnimation)
        {
            Shell.UpdateLayout();
            var width = Shell.ActualWidth;
            var height = Shell.ActualHeight;
            var start = new Rect((width - compactSize.Width) / 2, 0, compactSize.Width, compactSize.Height);
            var end = new Rect(0, 0, width, height);
            var clip = new RectangleGeometry(end, 18, 18);
            Shell.Clip = clip;
            var reveal = new RectAnimation(start, end, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };
            reveal.Completed += (_, _) => { if (ReferenceEquals(clip, Shell.Clip)) Shell.Clip = null; };
            clip.BeginAnimation(RectangleGeometry.RectProperty, reveal);
        }
    }
    private void Select(string next)
    {
        page = next; outside?.Enable(expanded && !Pinned);
        ToolHost.Content = next switch { "Timer" => timers, "Calc" => calculator, "Music" => music, "Weather" => weather, "Prompt" => prompter, _ => settings };
        foreach (var (id, tab) in tabs) tab.Background = id == next ? (Brush)FindResource("Line") : Brushes.Transparent;
        Gear.Foreground = (Brush)FindResource(next == Settings ? "Mint" : "Muted");
        Viewport.ScrollToTop(); UpdateStatus();
        if (next == "Calc" && IsActive) calculator.FocusInput();
    }
    private void Collapse()
    {
        if (!expanded) return;
        expanded = false; Shell.Clip = null; outside?.Enable(false); prompter.Pause();
        Expanded.Visibility = Visibility.Collapsed; Compact.Visibility = Visibility.Visible;
        Shell.Background = Brushes.Black; Shell.CornerRadius = new CornerRadius(20); UpdateStatus(); Place(); QueueReconcile();
    }
    private void Dismiss(object sender, RoutedEventArgs e) { countdown.Reset(); Save("countdown.json", countdown.State); UpdateStatus(); }
    private void UpdateStatus()
    {
        if (closing) return;
        if (countdown.Check()) Save("countdown.json", countdown.State);
        bool alert = countdown.State.Mode == TimerMode.Alert;
        if (alert != ringing)
        {
            ringing = alert;
            try { if (alert) chime.PlayLooping(); else chime.Stop(); }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException) { }
        }
        Alert.Visibility = alert ? Visibility.Visible : Visibility.Collapsed;
        var track = music.Selection.Playing;
        var w = weather.Value;
        string label = CompactStatus.Label(countdown, track, prefs.City, w);
        if (CompactLabel.Text != label) { CompactLabel.Text = label; if (!expanded) Place(); }
        Compact.ToolTip = alert ? "Timer finished · Open to dismiss" : track == null && w != null && countdown.State.Mode is TimerMode.Ready or TimerMode.Paused ?
            $"{w.Summary} · Updated {w.Updated.LocalDateTime:g}" : "Open Dynamic Bar";
        if (expanded && page == "Timer") timers.Refresh();
        ScheduleTick();
    }
    private void ScheduleTick()
    {
        tick.Stop(); if (closing) return;
        bool timerVisible = IsVisible && (!expanded || page == "Timer");
        if (IsVisible && expanded && page == "Timer" && timers.Watch.Running) tick.Interval = TimeSpan.FromMilliseconds(100);
        else if (countdown.State.Mode == TimerMode.Running)
        {
            var ms = countdown.Remaining.TotalMilliseconds;
            var delay = timerVisible ? (ms % 1000 < 1 ? 1000 : ms % 1000) : ms;
            tick.Interval = TimeSpan.FromMilliseconds(Math.Clamp(delay + 1, 10, int.MaxValue));
        }
        else return;
        tick.Start();
    }
    private string Register(string text)
    {
        try
        {
            if (new KeyGestureConverter().ConvertFromInvariantString(text) is not KeyGesture gesture || gesture.Modifiers == ModifierKeys.None)
                return "Include a modifier, for example Ctrl+Alt+Space.";
            var mods = (uint)gesture.Modifiers | 0x4000u; var code = (uint)KeyInterop.VirtualKeyFromKey(gesture.Key);
            if (hotkey != 0 && hotMods == mods && hotKeyCode == code) return "Shortcut active.";
            int id = hotkey == 81 ? 82 : 81;
            if (!Desktop.RegisterHotKey(hwnd, id, mods, code)) return hotkey != 0 ? $"Shortcut unavailable. {prefs.Shortcut} is still active." : "Shortcut unavailable. Choose another combination.";
            if (hotkey != 0) Desktop.UnregisterHotKey(hwnd, hotkey);
            hotkey = id; hotMods = mods; hotKeyCode = code; prefs.Shortcut = text; Save("preferences.json", prefs);
            return "Shortcut active.";
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException or FormatException)
        { return "Use a combination such as Ctrl+Alt+Space."; }
    }
    private nint Messages(nint window, int msg, nint wp, nint lp, ref bool handled)
    {
        if (msg == 0x0006 && ((int)wp & 0xffff) != 0 && lp != 0) priorWindow = lp;
        if (msg == 0x0312 && wp == hotkey) { ToggleVisibility(); handled = true; }
        if (msg == 0x02E0) Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        return 0;
    }
    private async void StartMedia()
    {
        try { await media.Initialize(); if (!closing) RequestMedia(); }
        catch (Exception) { music.Error("Windows media sessions are unavailable."); }
    }
    private void RequestMedia()
    {
        if (!closing) Dispatcher.BeginInvoke(RefreshMedia);
    }
    private async void RefreshMedia()
    {
        if (closing) return;
        mediaDirty = true;
        if (readingMedia) return;
        readingMedia = true;
        try
        {
            while (mediaDirty && !closing)
            {
                mediaDirty = false;
                var players = await media.Read();
                if (closing) return;
                music.Selection.Refresh(players); music.Error(""); music.Render(); UpdateStatus();
            }
        }
        catch (Exception) { music.Error("Could not read Windows media sessions."); }
        finally { readingMedia = false; }
    }
    protected override void OnClosed(EventArgs e)
    {
        closing = true; tick.Stop(); FlushScript(); Save("countdown.json", countdown.State); prompter.Pause();
        SystemEvents.DisplaySettingsChanged -= DisplayChanged; SystemEvents.PowerModeChanged -= PowerChanged; SystemEvents.SessionEnding -= SessionEnding;
        outside?.Dispose(); desktop.Dispose(); media.Changed -= RequestMedia; media.Dispose(); weather.Dispose(); http.Dispose();
        if (hotkey != 0) Desktop.UnregisterHotKey(hwnd, hotkey);
        chime.Stop(); chime.Dispose(); chimeStream.Dispose();
        tray.Visible = false; tray.ContextMenuStrip?.Dispose(); tray.Icon?.Dispose(); tray.Dispose();
        base.OnClosed(e);
    }
}
