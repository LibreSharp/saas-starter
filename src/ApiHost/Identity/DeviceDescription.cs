using System.Text.RegularExpressions;

namespace ApiHost.Identity;

// A browser's User-Agent as people would describe the device: "Chrome on Windows", for emails.
// The same rules as the client's lib/userAgent.ts, which Settings → Sessions uses.
public static partial class DeviceDescription
{
    public static string Describe(string? userAgent)
        => string.IsNullOrWhiteSpace(userAgent) ? "an unknown device" : $"{BrowserOf(userAgent)} on {SystemOf(userAgent)}";

    private static string BrowserOf(string ua)
    {
        if (Edge().IsMatch(ua))
        {
            return "Edge";
        }

        if (ua.Contains("OPR/", StringComparison.Ordinal) || ua.Contains("Opera", StringComparison.Ordinal))
        {
            return "Opera";
        }

        if (ua.Contains("SamsungBrowser/", StringComparison.Ordinal))
        {
            return "Samsung Internet";
        }

        if (ua.Contains("Firefox/", StringComparison.Ordinal) || ua.Contains("FxiOS/", StringComparison.Ordinal))
        {
            return "Firefox";
        }

        if (ua.Contains("Chrome/", StringComparison.Ordinal) || ua.Contains("CriOS/", StringComparison.Ordinal))
        {
            return "Chrome";
        }

        return ua.Contains("Safari/", StringComparison.Ordinal) && ua.Contains("Version/", StringComparison.Ordinal)
            ? "Safari"
            : "an unknown browser";
    }

    private static string SystemOf(string ua)
    {
        (string Marker, string Name)[] systems =
        [
            ("iPad", "iPad"), ("iPhone", "iPhone"), ("iPod", "iPhone"), ("Android", "Android"), ("Windows", "Windows"),
            ("CrOS", "ChromeOS"), ("Mac OS X", "macOS"), ("Macintosh", "macOS"), ("Linux", "Linux"),
        ];
        foreach (var (marker, name) in systems)
        {
            if (ua.Contains(marker, StringComparison.Ordinal))
            {
                return name;
            }
        }

        return "an unknown system";
    }

    [GeneratedRegex(@"Edg(?:e|A|iOS)?/", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Edge();
}
