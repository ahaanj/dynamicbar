using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Windows.Threading;
using DynamicBar.Core;

namespace DynamicBar.Views;

public partial class WeatherView : UserControl, IDisposable
{
    private readonly IWeatherService service;
    private readonly WeatherRepository repo;
    private readonly Preferences prefs;
    private CancellationTokenSource? search, forecast;
    private readonly DispatcherTimer refresh = new();
    internal Conditions? Value { get; private set; }
    internal event Action? Changed;
    internal WeatherView(IWeatherService service, Preferences prefs, Conditions? cache)
    {
        InitializeComponent(); this.service = service; this.prefs = prefs; repo = new(service, TimeProvider.System);
        Value = cache?.CityId == prefs.City?.Id ? cache : null;
        Render(Value != null); refresh.Tick += OnTick;
    }
    private async void OnTick(object? sender, EventArgs e) => await Refresh();
    internal async Task Refresh()
    {
        refresh.Stop(); forecast?.Cancel();
        if (prefs.City is not { } city) return;
        using var request = new CancellationTokenSource(); forecast = request;
        try
        {
            var result = await repo.Read(city, Value, request.Token);
            if (request.IsCancellationRequested) return;
            Value = result.Value; Render(result.Cached); ForecastError.Text = result.Error ?? "";
            Changed?.Invoke();
            var delay = result.Error == null && Value != null ? Value.Updated + Conditions.Interval - DateTimeOffset.UtcNow : Conditions.Interval;
            refresh.Interval = delay > TimeSpan.FromSeconds(1) ? delay : TimeSpan.FromSeconds(1);
            refresh.Start();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally { if (forecast == request) forecast = null; }
    }
    private void Render(bool cached)
    {
        var w = Value; Location.Text = prefs.City?.Name ?? "Choose a city";
        Location.ToolTip = prefs.City?.Label;
        Summary.Text = w?.Summary ?? (prefs.City == null ? "Search for your local forecast." : "Waiting for conditions");
        Degrees.Text = w == null ? "" : $"{w.Temperature:0}°C"; Range.Text = w == null ? "" : $"High {w.High:0}°   Low {w.Low:0}°";
        Updated.Text = w == null ? "" : $"{(cached ? "Cached" : "Updated")} · {w.Updated.LocalDateTime:g}";
    }
    private async Task Find()
    {
        search?.Cancel(); Matches.Visibility = Visibility.Collapsed; Matches.ItemsSource = null;
        if (Query.Text.Trim().Length < 2) { SearchStatus.Text = "Enter at least two characters."; return; }
        using var request = new CancellationTokenSource(); search = request;
        SearchStatus.Text = "Searching…";
        try
        {
            var found = await service.Search(Query.Text, request.Token);
            if (request.IsCancellationRequested) return;
            Matches.ItemsSource = found;
            Matches.Visibility = found.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            SearchStatus.Text = found.Length > 0 ? "Choose a matching city." : "No cities found.";
            if (found.Length > 0 && IsVisible && IsKeyboardFocusWithin) Matches.IsDropDownOpen = true;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception) { if (!request.IsCancellationRequested) SearchStatus.Text = "City search unavailable. Try again."; }
        finally { if (search == request) search = null; }
    }
    private async void SelectCity(object sender, SelectionChangedEventArgs e)
    {
        if (Matches.SelectedItem is not City city) return;
        if (city.Id != prefs.City?.Id) Value = null;
        prefs.City = city; Render(Value != null); SearchStatus.Text = city.Label; Matches.Visibility = Visibility.Collapsed;
        ForecastError.Text = ""; Changed?.Invoke(); await Refresh();
    }
    private async void SearchClick(object sender, RoutedEventArgs e) => await Find();
    private async void QueryKey(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await Find(); } }
    private void Attribution(object sender, RequestNavigateEventArgs e) { Process.Start(new ProcessStartInfo("https://open-meteo.com/") { UseShellExecute = true }); e.Handled = true; }
    public void Dispose() { refresh.Stop(); search?.Cancel(); forecast?.Cancel(); }
}
