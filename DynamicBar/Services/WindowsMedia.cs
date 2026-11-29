using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using DynamicBar.Core;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace DynamicBar.Services;

internal sealed class WindowsMedia : IMediaService
{
    private Manager? manager;
    private readonly Dictionary<Session, string> keys = new();
    private long sequence;
    private bool disposed;
    public event Action? Changed;
    public async Task Initialize()
    {
        var result = await Manager.RequestAsync();
        if (disposed) return;
        manager = result;
        manager.SessionsChanged += SessionsChanged;
        manager.CurrentSessionChanged += CurrentChanged;
    }
    private void SessionsChanged(Manager sender, SessionsChangedEventArgs e) => Changed?.Invoke();
    private void CurrentChanged(Manager sender, CurrentSessionChangedEventArgs e) => Changed?.Invoke();
    private void PlaybackChanged(Session sender, PlaybackInfoChangedEventArgs e) => Changed?.Invoke();
    private void PropertiesChanged(Session sender, MediaPropertiesChangedEventArgs e) => Changed?.Invoke();
    private void Remove(Session session)
    {
        session.PlaybackInfoChanged -= PlaybackChanged;
        session.MediaPropertiesChanged -= PropertiesChanged; keys.Remove(session);
    }
    public async Task<IReadOnlyList<Player>> Read()
    {
        if (manager == null || disposed) return [];
        var sessions = manager.GetSessions().ToArray();
        foreach (var closed in keys.Keys.Except(sessions).ToArray()) Remove(closed);
        foreach (var s in sessions.Where(s => !keys.ContainsKey(s)))
        {
            keys[s] = (++sequence).ToString();
            s.MediaPropertiesChanged += PropertiesChanged; s.PlaybackInfoChanged += PlaybackChanged;
        }
        var players = new List<Player>();
        foreach (var s in sessions)
        {
            if (disposed) break;
            try
            {
                var key = keys[s]; var source = s.SourceAppUserModelId;
                var info = s.GetPlaybackInfo(); var controls = info.Controls;
                var media = await s.TryGetMediaPropertiesAsync();
                var art = await Thumbnail(media?.Thumbnail);
                players.Add(new(key, Name(source), media?.Title ?? "", media?.Artist ?? "",
                    info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    controls.IsPreviousEnabled, controls.IsPlayEnabled || controls.IsPlayPauseToggleEnabled,
                    controls.IsPauseEnabled || controls.IsPlayPauseToggleEnabled, controls.IsNextEnabled, art));
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException or IOException or ArgumentException)
            { /* A session can disappear while its media properties are loading. */ }
        }
        return players;
    }
    private static string Name(string source)
    {
        if (source.Contains("Spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        if (source.Contains("AppleMusic", StringComparison.OrdinalIgnoreCase)) return "Apple Music";
        return source.Split('!')[0].Split('_')[0];
    }
    private static async Task<byte[]?> Thumbnail(IRandomAccessStreamReference? reference)
    {
        if (reference == null) return null;
        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size is 0 or > 8388608) return null;
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            var count = await reader.LoadAsync((uint)stream.Size);
            var bytes = new byte[count]; reader.ReadBytes(bytes); return bytes;
        }
        catch (Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
    public async Task<bool> Send(string id, Transport command)
    {
        var s = keys.FirstOrDefault(pair => pair.Value == id).Key;
        if (s == null) return false;
        try
        {
            var info = s.GetPlaybackInfo(); var c = info.Controls;
            var playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            return command switch
            {
                Transport.Previous when c.IsPreviousEnabled => await s.TrySkipPreviousAsync(),
                Transport.Next when c.IsNextEnabled => await s.TrySkipNextAsync(),
                Transport.Play when c.IsPlayEnabled => await s.TryPlayAsync(),
                Transport.Pause when c.IsPauseEnabled => await s.TryPauseAsync(),
                Transport.Play when !playing && c.IsPlayPauseToggleEnabled => await s.TryTogglePlayPauseAsync(),
                Transport.Pause when playing && c.IsPlayPauseToggleEnabled => await s.TryTogglePlayPauseAsync(),
                _ => false
            };
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException or IOException or ArgumentException) { return false; }
    }
    public void Dispose()
    {
        disposed = true;
        if (manager != null) { manager.SessionsChanged -= SessionsChanged; manager.CurrentSessionChanged -= CurrentChanged; }
        foreach (var s in keys.Keys.ToArray()) Remove(s);
    }
}
