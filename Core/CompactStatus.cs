namespace DynamicBar.Core;

internal static class CompactStatus
{
    public static string Label(Countdown timer, Player? playing, City? city, Conditions? weather) =>
        timer.State.Mode switch
        {
            TimerMode.Alert => "Timer finished",
            TimerMode.Running => ClockText.Show(timer.Remaining, true),
            _ when playing != null => string.IsNullOrWhiteSpace(playing.Title) ? playing.Source : playing.Title,
            _ when city != null && weather?.CityId == city.Id => $"{city.Name}  {weather.Temperature:0}°C",
            TimerMode.Paused => "Paused  " + ClockText.Show(timer.Remaining, true),
            _ => "Dynamic Bar"
        };
}
