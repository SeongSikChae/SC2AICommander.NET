using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using SC2AICommander.Core;

namespace SC2AICommander.Observations.Tests.TestData;

/// <summary>Writes every value of a state as text, so that two states can be compared.</summary>
internal static class StateDump
{
    public static string Of(GameState state)
    {
        var text = new StringBuilder();
        Write(text, "state", state);
        return text.ToString();
    }

    private static void Write(StringBuilder text, string path, object? value)
    {
        switch (value)
        {
            case null:
                text.Append(path).AppendLine(" = null");
                return;
            case Enum or string or IConvertible:
                text.Append(path).Append(" = ").AppendLine(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            case IReadOnlySet<int> set:
                text.Append(path).Append(" = ").AppendLine(string.Join(",", set.Order()));
                return;
            case IEnumerable items:
                var count = 0;
                foreach (var item in items)
                {
                    Write(text, $"{path}[{count++}]", item);
                }

                text.Append(path).Append(".Count = ").Append(count).AppendLine();
                return;
        }

        var type = value.GetType();
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Grid<>))
        {
            typeof(StateDump).GetMethod(nameof(WriteGrid), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(type.GetGenericArguments())
                .Invoke(null, [text, path, value]);
            return;
        }

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(property => property.Name, StringComparer.Ordinal))
        {
            Write(text, $"{path}.{property.Name}", property.GetValue(value));
        }
    }

    private static void WriteGrid<T>(StringBuilder text, string path, Grid<T> grid)
    {
        text.Append(path).Append(" = ").Append(grid.Width).Append('x').Append(grid.Height).Append(':');
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                text.Append(Convert.ToString(grid[x, y], CultureInfo.InvariantCulture)).Append(',');
            }
        }

        text.AppendLine();
    }
}
