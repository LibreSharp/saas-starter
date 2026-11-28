using System.Buffers;

namespace ApiHost.Storage;

// Checks file keys the same way for every provider, so a key that works on local disk works on S3
// and Azure too, and a key can never leave its folder ("..") or name a hidden file.
public static class FileKeys
{
    public const int MaxLength = 512;

    private static readonly SearchValues<char> Allowed =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-");

    public static bool IsValid(string? key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > MaxLength)
        {
            return false;
        }

        foreach (var segment in key.Split('/'))
        {
            if (segment.Length == 0 || segment[0] == '.' || segment.AsSpan().ContainsAnyExcept(Allowed))
            {
                return false;
            }
        }

        return true;
    }

    // A folder of keys: a valid key followed by '/'.
    public static string ValidatePrefix(string prefix)
        => prefix.Length > 1 && prefix[^1] == '/' && IsValid(prefix[..^1])
            ? prefix
            : throw new ArgumentException($"'{prefix}' isn't a valid key prefix: use a valid key followed by '/'.", nameof(prefix));

    public static string Validate(string key)
        => IsValid(key) ? key : throw new ArgumentException($"'{key}' isn't a valid file key: use segments of letters, digits, '.', '_' and '-', separated by '/'.", nameof(key));
}
