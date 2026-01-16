using System.Text.Json;
using OpenFeature.Model;

namespace OpenFeature.Providers.Ofrep.Extensions;

/// <summary>
/// Extension methods for converting JsonElement to OpenFeature Value.
/// </summary>
internal static class JsonElementExtensions
{
    /// <summary>
    /// Converts a JsonElement to an OpenFeature Value.
    /// </summary>
    /// <param name="element">The JSON element to convert.</param>
    /// <returns>An OpenFeature Value representing the JSON element.</returns>
    internal static Value ToValue(this JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => new Value(element.GetString() ?? string.Empty),
            JsonValueKind.Number => element.TryGetInt64(out var longValue)
                ? new Value(longValue)
                : new Value(element.GetDouble()),
            JsonValueKind.True => new Value(true),
            JsonValueKind.False => new Value(false),
            JsonValueKind.Null => new Value(),
            JsonValueKind.Undefined => new Value(),
            JsonValueKind.Object => new Value(ConvertToStructure(element)),
            JsonValueKind.Array => new Value(ConvertToList(element)),
            _ => new Value()
        };
    }

    /// <summary>
    /// Converts an object (which may be a JsonElement) to an OpenFeature Value.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>An OpenFeature Value.</returns>
    internal static Value ToValue(object? value)
    {
        return value switch
        {
            null => new Value(),
            JsonElement jsonElement => jsonElement.ToValue(),
            string s => new Value(s),
            bool b => new Value(b),
            int i => new Value(i),
            long l => new Value(l),
            double d => new Value(d),
            float f => new Value(f),
            _ => new Value(value.ToString() ?? string.Empty)
        };
    }

    /// <summary>
    /// Converts a JsonElement object to an OpenFeature Structure.
    /// </summary>
    private static Structure ConvertToStructure(JsonElement element)
    {
        var dictionary = new Dictionary<string, Value>();
        foreach (var property in element.EnumerateObject())
        {
            dictionary[property.Name] = property.Value.ToValue();
        }
        return new Structure(dictionary);
    }

    /// <summary>
    /// Converts a JsonElement array to an OpenFeature Value list.
    /// </summary>
    private static IList<Value> ConvertToList(JsonElement element)
    {
        var list = new List<Value>();
        foreach (var item in element.EnumerateArray())
        {
            list.Add(item.ToValue());
        }
        return list;
    }
}
