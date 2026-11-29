using System.Net;
using System.Text;
using DynamicBar.Core;

var checks = new List<(string Name, Func<Task> Run)>();
void Check(string name, Action act) => checks.Add((name, () => { act(); return Task.CompletedTask; }));
void Async(string name, Func<Task> act) => checks.Add((name, act));
static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}.");
}
static void Assert(bool value) { if (!value) throw new Exception("Assertion failed."); }

foreach (var (expr, result) in new[]{("2+3*4","14"),("(2+3)*4","20"),("8/4/2","1"),("6−2−1","3"),
    ("-(-2+.5)×4","6"),("0.1 + 0.2","0.3"),("7÷2","3.5"),("1--2","3"),(" -2 * -(3+1) ","8")})
    Check($"arithmetic {expr}", () => Equal(result, Calculator.Evaluate(expr)));
foreach (var input in new[] { "", "1/0", "(", "3+)", "1.2.3", "4/", "2(3)", "2 3", "bad", "1e2", "9999999999999999999999999999999", "5\0", new string('-', 100) + "2" })
    Check($"invalid expression {input.Replace("\0", "(NUL)")}", () =>
    {
        try { Calculator.Evaluate(input); } catch (FormatException e) { Assert(e.Message.Length > 5); return; }
        throw new Exception("Invalid expression accepted.");
    });
Check("duration input and upper limit", () =>
{
    Assert(Duration.TrySeconds("99:59:59", out var max)); Equal(359999, max);
    Assert(Duration.TrySeconds("15:00", out var quarter)); Equal(900, quarter);
    Assert(Duration.TrySeconds("60", out var minute)); Equal(60, minute);
    foreach (var text in new[] { "0", "0:60", "00:01:99", "99:99", "100:00:00", "1::2", "-5", "abc", "1:2:3:4" }) Assert(!Duration.TrySeconds(text, out _));
});
Check("countdown pause, resume, reset and alert", () =>
{
    var clock = new Clock(); var timer = new Countdown(clock); timer.Start(10);
    clock.Advance(3.5); timer.Pause(); clock.Advance(100); Equal(6.5, timer.Remaining.TotalSeconds);
    timer.Resume(); clock.Advance(6); Equal("00:01", ClockText.Show(timer.Remaining, true));
    clock.Advance(.5); Assert(timer.Check()); Assert(!timer.Check()); Equal(TimerMode.Alert, timer.State.Mode);
    timer.Reset(); Equal(10d, timer.Remaining.TotalSeconds);
});
Check("suspend crosses deadline without a tick", () =>
{
    var c = new Clock(); var t = new Countdown(c); t.Start(90); c.Advance(3600);
    Equal(TimeSpan.Zero, t.Remaining); Assert(t.Check()); Equal(TimerMode.Alert, t.State.Mode);
});
Check("pause at elapsed deadline", () => { var c = new Clock(); var t = new Countdown(c); t.Start(2); c.Advance(4); t.Pause(); Equal(TimerMode.Alert, t.State.Mode); });
Check("independent stopwatch includes sleep and paused interval stays fixed", () =>
{
    var c = new Clock(); var w = new Watch(c); var t = new Countdown(c); w.Start(); t.Start(5);
    c.Advance(3); t.Pause(); c.Advance(30); w.Pause(); t.Resume(); c.Advance(20); Assert(t.Check());
    Equal(33d, w.Elapsed.TotalSeconds); w.Start(); c.Advance(.4); Equal(33.4, w.Elapsed.TotalSeconds);
    w.Reset(); Equal(TimeSpan.Zero, w.Elapsed); Assert(!w.Running);
});
Check("atomic countdown save, restart before/after deadline and paused restoration", () =>
{
    var dir = Directory.CreateTempSubdirectory("DynamicBar-check-");
    try
    {
        var store = new LocalStore(dir.FullName); var c = new Clock(); var original = new Countdown(c); original.Start(120);
        store.Write("countdown.json", original.State); c.Advance(10);
        Countdown Restore() => new(c, new LocalStore(dir.FullName).Read<CountdownState>("countdown.json"));
        var running = Restore(); Equal(110d, running.Remaining.TotalSeconds); c.Advance(111); Assert(Restore().Check());
        original.Start(60); c.Advance(2.25); original.Pause(); store.Write("countdown.json", original.State);
        c.Advance(909); var paused = Restore(); Equal(57.75, paused.Remaining.TotalSeconds);
        paused.Resume(); c.Advance(58); Assert(paused.Check()); store.Write("countdown.json", paused.State); Equal(TimerMode.Alert, Restore().State.Mode);
        paused.Reset(); store.Write("countdown.json", paused.State); Equal(TimerMode.Ready, Restore().State.Mode);
        File.WriteAllText(Path.Combine(dir.FullName, "countdown.json"), "{"); Equal(TimerMode.Ready, Restore().State.Mode);
        Assert(!File.Exists(Path.Combine(dir.FullName, "countdown.json.tmp")));
    }
    finally { dir.Delete(true); }
});
var city = new City(1, "Cambridge", "England", "United Kingdom", 52.2, .12);
const string forecast = """{"current":{"temperature_2m":11.5,"weather_code":3},"daily":{"temperature_2m_max":[15.1],"temperature_2m_min":[7.2]}}""";
const string matches = """{"results":[{"id":1,"name":"Cambridge","admin1":"England","country":"United Kingdom","latitude":52.2,"longitude":0.12},{"id":2,"name":"Cambridge","admin1":"Massachusetts","country":"United States","latitude":42.4,"longitude":-71.1}]}""";
Async("geocoding encodes query and distinguishes ambiguous names", async () =>
{
    var wire = new Wire(_ => matches); using var client = new HttpClient(wire);
    var results = await new OpenMeteo(client, new Clock()).Search("A&B / C", default);
    Equal(2, results.Length); Assert(results[0].Label != results[1].Label); Assert(wire.Last!.Query.Contains("A%26B%20%2F%20C"));
});
Async("empty geocoding results", async () =>
{
    using var client = new HttpClient(new Wire(_ => "{}")); Equal(0, (await new OpenMeteo(client, new Clock()).Search("unknown", default)).Length);
});
Async("search connection failure", async () =>
{
    using var client = new HttpClient(new Wire(_ => throw new HttpRequestException()));
    try { await new OpenMeteo(client, new Clock()).Search("Cambridge", default); }
    catch (HttpRequestException) { return; }
    throw new Exception("Expected transport failure.");
});
Async("forecast fields, Celsius, local day and 15-minute cache boundary", async () =>
{
    var c = new Clock(); var wire = new Wire(_ => forecast); using var client = new HttpClient(wire);
    var repo = new WeatherRepository(new OpenMeteo(client, c), c);
    var first = await repo.Read(city, null, default); Assert(!first.Cached && first.Error == null);
    Equal(11.5, first.Value!.Temperature); Equal("Overcast", first.Value.Summary); Equal(15.1, first.Value.High); Equal(7.2, first.Value.Low);
    Assert(wire.Last!.Query.Contains("timezone=auto") && wire.Last.Query.Contains("temperature_unit=celsius"));
    c.Advance(899); Assert((await repo.Read(city, first.Value, default)).Cached); Equal(1, wire.Calls);
    c.Advance(1); var second = await repo.Read(city, first.Value, default); Assert(!second.Cached); Equal(2, wire.Calls); Equal(c.GetUtcNow(), second.Value!.Updated);
});
Async("offline keeps stale matching cache with original timestamp", async () =>
{
    var clock = new Clock(); var past = clock.GetUtcNow().AddHours(-2); var cache = new Conditions(city.Id, 10, 13, 6, 61, past);
    using var client = new HttpClient(new Wire(_ => throw new HttpRequestException("offline")));
    var repo = new WeatherRepository(new OpenMeteo(client, clock), clock); var result = await repo.Read(city, cache, default);
    Assert(result.Cached && result.Error != null); Equal(past, result.Value!.Updated); Equal("Rain", result.Value.Summary);
    var other = await repo.Read(city, cache with { CityId = 4 }, default); Assert(other.Value == null && !other.Cached && other.Error != null);
});
Async("malformed forecast handled and canceled requests propagate", async () =>
{
    var clock = new Clock(); using var client = new HttpClient(new Wire(_ => "{"));
    var repo = new WeatherRepository(new OpenMeteo(client, clock), clock);
    Assert((await repo.Read(city, null, default)).Error != null);
    try { await repo.Read(city, null, new CancellationToken(true)); } catch (OperationCanceledException) { return; }
    throw new Exception("Canceled forecast was accepted.");
});
var a = new Player("a", "First", "Track A", "Artist A", true, false, false, true, true, null);
var b = new Player("b", "Second", "Track B", "Artist B", false, true, true, false, false, null);
Async("media source switching, capabilities, event updates and closure", async () =>
{
    using var source = new FakeMedia(); var selection = new MediaSelection();
    source.Changed += () => selection.Refresh(source.Players); source.Set([a, b]);
    Equal("a", selection.Current!.Id); selection.Select("b"); Equal("b", selection.Current!.Id); Equal("a", selection.Playing!.Id);
    Assert(!await selection.Send(source, Transport.Next)); Equal(0, source.Calls);
    Assert(await selection.Send(source, Transport.Play)); Equal("b", source.Recipient); Equal(1, source.Calls);
    source.Set([a, b with { Playing = true, Pause = true }]); Equal("b", selection.Playing!.Id);
    source.Set([a]); Equal("a", selection.Current!.Id);
    source.CloseWithoutEvent(); Assert(!await selection.Send(source, Transport.Next));
    source.Set([]); Assert(selection.Current == null && selection.Playing == null); Assert(!await selection.Send(source, Transport.Pause));
});
Check("compact status priority including paused countdown", () =>
{
    var clock = new Clock(); var t = new Countdown(clock); var w = new Conditions(1, 10, 12, 8, 2, clock.GetUtcNow());
    string Label(Player? p, Conditions? weather) => CompactStatus.Label(t, p, city, weather);
    Equal("Dynamic Bar", Label(null, null)); Equal("Cambridge  10°C", Label(null, w)); Equal("Track A", Label(a, w));
    t.Start(5); Equal("00:05", Label(a, w)); t.Pause(); Equal("Track A", Label(a, w)); Equal("Paused  00:05", Label(null, null));
    t.Resume(); clock.Advance(6); t.Check(); Equal("Timer finished", Label(a, w));
});

int failed = 0;
foreach (var item in checks)
{
    try { await item.Run(); Console.WriteLine("PASS " + item.Name); }
    catch (Exception ex) { failed++; Console.WriteLine($"FAIL {item.Name}: {ex.Message}"); }
}
Console.WriteLine($"{checks.Count - failed}/{checks.Count} passed"); return failed == 0 ? 0 : 1;

internal sealed class Clock : TimeProvider
{
    private DateTimeOffset now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private long ticks;
    public override DateTimeOffset GetUtcNow() => now;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => ticks;
    public void Advance(double seconds) { var elapsed = TimeSpan.FromSeconds(seconds); now += elapsed; ticks += elapsed.Ticks; }
}
internal sealed class Wire(Func<Uri, string> respond) : HttpMessageHandler
{
    public int Calls;
    public Uri? Last;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); Calls++; Last = request.RequestUri!;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(respond(Last), Encoding.UTF8, "application/json") });
    }
}
internal sealed class FakeMedia : IMediaService
{
    public IReadOnlyList<Player> Players { get; private set; } = [];
    public int Calls;
    public string? Recipient;
    public event Action? Changed;
    public void Set(Player[] players) { Players = players; Changed?.Invoke(); }
    public void CloseWithoutEvent() => Players = [];
    public Task Initialize() => Task.CompletedTask;
    public Task<IReadOnlyList<Player>> Read() => Task.FromResult(Players);
    public Task<bool> Send(string id, Transport command)
    { Calls++; Recipient = id; return Task.FromResult(Players.Any(p => p.Id == id && p.Allows(command))); }
    public void Dispose() { }
}
