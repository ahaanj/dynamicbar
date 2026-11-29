using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using DynamicBar.Core;

namespace DynamicBar.Views;

public partial class MusicView : UserControl
{
    private readonly IMediaService service;
    internal MediaSelection Selection { get; } = new();
    private bool binding, pending;
    internal event Action? Changed;
    internal MusicView(IMediaService service) { InitializeComponent(); this.service = service; Render(); }
    internal void Error(string text) => Status.Text = text;
    internal void Render()
    {
        binding = true;
        Sources.ItemsSource = Selection.Players; Sources.SelectedItem = Selection.Current;
        Sources.Visibility = Selection.Players.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        binding = false; var p = Selection.Current;
        Track.Text = p == null ? "No active player" : string.IsNullOrEmpty(p.Title) ? "Untitled media" : p.Title;
        Track.ToolTip = Track.Text;
        Artist.Text = p?.Artist ?? "Play music in a media app to connect.";
        SourceLabel.Text = p?.Source ?? "Windows media";
        Art.Source = null;
        if (p?.Artwork is { Length: > 0 } bytes)
        {
            try
            {
                using var stream = new MemoryStream(bytes); var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 164; image.StreamSource = stream; image.EndInit(); image.Freeze(); Art.Source = image;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException or FormatException) { }
        }
        Play.Content = p?.Playing == true ? "\uE769" : "\uE768";
        Play.ToolTip = p?.Playing == true ? "Pause" : "Play"; AutomationProperties.SetName(Play, (string)Play.ToolTip);
        Previous.IsEnabled = !pending && p?.Previous == true; Next.IsEnabled = !pending && p?.Next == true;
        Play.IsEnabled = !pending && p?.Allows(p.Playing ? Transport.Pause : Transport.Play) == true;
    }
    private void Selected(object sender, SelectionChangedEventArgs e)
    {
        if (binding || Sources.SelectedItem is not Player p) return;
        Selection.Select(p.Id); Status.Text = ""; Render(); Changed?.Invoke();
    }
    private async Task Command(Transport command)
    {
        if (pending) return;
        pending = true; Render();
        try { Status.Text = await Selection.Send(service, command) ? "" : "The player could not complete that command."; }
        finally { pending = false; Render(); }
    }
    private async void Back(object sender, RoutedEventArgs e) => await Command(Transport.Previous);
    private async void Forward(object sender, RoutedEventArgs e) => await Command(Transport.Next);
    private async void Toggle(object sender, RoutedEventArgs e) => await Command(Selection.Current?.Playing == true ? Transport.Pause : Transport.Play);
}
