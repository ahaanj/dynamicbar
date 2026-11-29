using System.Globalization;

namespace DynamicBar.Core;

internal static class Duration
{
    public static bool TrySeconds(string text, out int seconds)
    {
        seconds = 0;
        var parts = text.Trim().Split(':');
        if (parts.Length is < 1 or > 3) return false;
        long total = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var part) || i > 0 && part > 59) return false;
            total = total * 60 + part;
            if (total > 359999) return false;
        }
        seconds = (int)total; return seconds > 0;
    }
}
