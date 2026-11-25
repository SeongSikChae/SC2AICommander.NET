using System.Text;

namespace SC2AICommander.Replay;

/// <summary>A Battle.net cache handle from the replay details.</summary>
public sealed class CacheHandle
{
    private const int Length = 40;

    internal CacheHandle(string extension, string region, string hash)
    {
        Extension = extension;
        Region = region;
        Hash = hash;
    }

    /// <summary>First four bytes, for example <c>s2ma</c>.</summary>
    public string Extension { get; }

    /// <summary>Next four bytes without zero bytes, for example <c>CN</c>.</summary>
    public string Region { get; }

    /// <summary>Last 32 bytes as lower case hexadecimal.</summary>
    public string Hash { get; }

    /// <summary>Splits a 40 byte handle. Returns null for any other length.</summary>
    internal static CacheHandle? TryParse(byte[] bytes)
    {
        if (bytes.Length != Length)
        {
            return null;
        }

        var extension = Encoding.ASCII.GetString(bytes, 0, 4);
        var region = Encoding.ASCII.GetString(bytes.AsSpan(4, 4).ToArray().Where(b => b != 0).ToArray());
        var hash = Convert.ToHexStringLower(bytes.AsSpan(8));
        return new CacheHandle(extension, region, hash);
    }
}
