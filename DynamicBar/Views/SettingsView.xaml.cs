using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using DynamicBar.Core;
using DynamicBar.Platform;

namespace DynamicBar.Views;

public partial class SettingsView : UserControl
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly Preferences prefs;
    private readonly Func<string, string> apply;
    private readonly Action reposition;
    private bool loading;
    internal SettingsView(Preferences prefs, Func<string, string> apply, Action reposition)
    {
        InitializeComponent(); this.prefs = prefs; this.apply = apply; this.reposition = reposition;
        Gesture.Text = prefs.Shortcut;
        try { using var key = Registry.CurrentUser.OpenSubKey(RunKey); AutoStart.IsChecked = key?.GetValue("DynamicBar") is string; }
        catch (UnauthorizedAccessException) { AutoStart.IsEnabled = false; }
    }
    internal void UpdateScreens()
    {
        loading = true; var list = Desktop.Displays(); Screens.ItemsSource = list;
        Screens.SelectedItem = list.FirstOrDefault(d => d.Device == prefs.Monitor) ?? list.FirstOrDefault(d => d.Primary);
        loading = false;
    }
    private void MonitorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading || Screens.SelectedItem is not Display display) return;
        prefs.Monitor = display.Device; reposition();
    }
    internal void Message(string text) => ShortcutStatus.Text = text;
    internal void StorageError() => SaveStatus.Text = "Could not save local settings. Check access to the DynamicBar folder.";
    private void Apply(object sender, RoutedEventArgs e) { Message(apply(Gesture.Text.Trim())); }
    private void ShortcutKey(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Apply(sender, e); } }
    private void ToggleLogin(object sender, RoutedEventArgs e)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (AutoStart.IsChecked == true) key.SetValue("DynamicBar", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("DynamicBar", false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        { AutoStart.IsChecked = AutoStart.IsChecked != true; SaveStatus.Text = "Windows could not change the sign-in setting."; }
    }
}
