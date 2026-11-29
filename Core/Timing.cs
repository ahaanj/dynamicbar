namespace DynamicBar.Core;

internal enum TimerMode { Ready, Running, Paused, Alert }

internal sealed record CountdownState(int Seconds = 300, TimerMode Mode = TimerMode.Ready,
    DateTimeOffset? Due = null, TimeSpan Left = default);

internal sealed class Countdown(TimeProvider clock, CountdownState? saved = null)
{
    public CountdownState State { get; private set; } = Restore(saved);
    private static CountdownState Restore(CountdownState? s)
    {
        if (s == null || s.Seconds is < 1 or > 359999 || !Enum.IsDefined(s.Mode)) return new();
        if (s.Mode == TimerMode.Running && s.Due == null || s.Mode == TimerMode.Paused &&
            (s.Left <= TimeSpan.Zero || s.Left > TimeSpan.FromSeconds(s.Seconds))) return new(s.Seconds);
        return s;
    }
    public TimeSpan Remaining => State.Mode switch
    {
        TimerMode.Running => TimeSpan.FromTicks(Math.Max(0, (State.Due!.Value - clock.GetUtcNow()).Ticks)),
        TimerMode.Paused => State.Left,
        TimerMode.Alert => TimeSpan.Zero,
        _ => TimeSpan.FromSeconds(State.Seconds)
    };
    public void Start(int seconds)
    {
        if (seconds is < 1 or > 359999) throw new ArgumentOutOfRangeException(nameof(seconds));
        State = new(seconds, TimerMode.Running, clock.GetUtcNow().AddSeconds(seconds));
    }
    public bool Check()
    {
        if (State.Mode != TimerMode.Running || Remaining > TimeSpan.Zero) return false;
        State = new(State.Seconds, TimerMode.Alert);
        return true;
    }
    public void Pause()
    {
        var left = Remaining;
        if (State.Mode == TimerMode.Running) State = left > TimeSpan.Zero
            ? new(State.Seconds, TimerMode.Paused, null, left) : new(State.Seconds, TimerMode.Alert);
    }
    public void Resume()
    {
        if (State.Mode == TimerMode.Paused) State = new(State.Seconds, TimerMode.Running, clock.GetUtcNow() + State.Left);
    }
    public void Reset() => State = new(State.Seconds);
}

internal sealed class Watch(TimeProvider clock)
{
    private TimeSpan held;
    private long start;
    public bool Running { get; private set; }
    public TimeSpan Elapsed => held + (Running ? clock.GetElapsedTime(start) : TimeSpan.Zero);
    public void Start() { if (!Running) { start = clock.GetTimestamp(); Running = true; } }
    public void Pause() { held = Elapsed; Running = false; }
    public void Reset() { held = TimeSpan.Zero; Running = false; }
}

internal static class ClockText
{
    public static string Show(TimeSpan time, bool roundUp = false)
    {
        long s = (long)(roundUp ? Math.Ceiling(time.TotalSeconds) : Math.Floor(time.TotalSeconds));
        return s >= 3600 ? $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";
    }
}
