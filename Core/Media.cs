namespace DynamicBar.Core;

internal enum Transport { Previous, Play, Pause, Next }
internal sealed record Player(string Id, string Source, string Title, string Artist, bool Playing,
    bool Previous, bool Play, bool Pause, bool Next, byte[]? Artwork)
{
    public bool Allows(Transport command) => command switch
    {
        Transport.Previous => Previous,
        Transport.Play => Play,
        Transport.Pause => Pause,
        Transport.Next => Next,
        _ => false
    };
}
internal interface IMediaService : IDisposable
{
    event Action? Changed;
    Task Initialize();
    Task<IReadOnlyList<Player>> Read();
    Task<bool> Send(string id, Transport command);
}
internal sealed class MediaSelection
{
    public IReadOnlyList<Player> Players { get; private set; } = [];
    public Player? Current { get; private set; }
    public Player? Playing => Current?.Playing == true ? Current : Players.FirstOrDefault(p => p.Playing);
    public void Refresh(IReadOnlyList<Player> players)
    {
        Players = players;
        Current = players.FirstOrDefault(p => p.Id == Current?.Id) ?? players.FirstOrDefault(p => p.Playing) ?? players.FirstOrDefault();
    }
    public void Select(string id) { Current = Players.FirstOrDefault(p => p.Id == id) ?? Current; }
    public async Task<bool> Send(IMediaService service, Transport command)
    {
        var player = Current;
        return player != null && player.Allows(command) && await service.Send(player.Id, command);
    }
}
