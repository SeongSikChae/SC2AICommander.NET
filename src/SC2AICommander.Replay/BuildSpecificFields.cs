using System.Collections.Concurrent;
using System.Reflection;

namespace SC2AICommander.Replay;

/// <summary>Reads fields that exist only in some build specific package types, by property name.</summary>
internal static class BuildSpecificFields
{
    private static readonly ConcurrentDictionary<(Type Type, string Name), PropertyInfo?> Cache = new();

    public static int? ReadInt(object source, string propertyName)
    {
        var property = Cache.GetOrAdd((source.GetType(), propertyName), key => key.Type.GetProperty(key.Name));
        if (property is null)
        {
            return null;
        }

        var value = property.GetValue(source);
        return value is null ? null : Convert.ToInt32(value);
    }
}
