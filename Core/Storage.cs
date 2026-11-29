using System.Text.Json;

namespace DynamicBar.Core;

internal sealed class Preferences
{
    public string Monitor { get; set; } = "";
    public string Shortcut { get; set; } = "Ctrl+Alt+Space";
    public int Speed { get; set; } = 42;
    public int FontSize { get; set; } = 26;
    public City? City { get; set; }
}
internal interface IStore
{
    T? Read<T>(string name);
    void Write<T>(string name, T value);
}
internal sealed class LocalStore(string directory) : IStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public T? Read<T>(string name)
    {
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(directory, name)), Options); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return default; }
    }
    public void Write<T>(string name, T value)
    {
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, name);
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, file, true);
    }
}
