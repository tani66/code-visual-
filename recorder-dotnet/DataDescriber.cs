using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CodeVisual.Recorder;

/// <summary>
/// Writes a function's input and output as short JSON, with secrets masked.
/// Only looks inside the user's own classes. Never touches files, streams or database queries.
/// </summary>
internal static class DataDescriber
{
    private const int MaxDepth = 4;
    private const int MaxItems = 5;
    private const int MaxText = 200;

    internal static readonly JsonSerializerOptions Readable = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string? Arguments(ParameterInfo[] parameters, object?[]? values)
    {
        var data = new JsonObject();
        for (var i = 0; i < parameters.Length; i++)
        {
            var parameter = parameters[i];
            if (parameter.ParameterType == typeof(CancellationToken))
                continue;
            data[parameter.Name ?? $"arg{i}"] = Named(parameter.Name, values?[i], 0);
        }
        return data.Count == 0 ? null : data.ToJsonString(Readable);
    }

    public static string Value(object? value) => Describe(value, 0)?.ToJsonString(Readable) ?? "null";

    private static JsonNode? Named(string? name, object? value, int depth) =>
        value is not null && SecretMask.IsSecretName(name) ? SecretMask.Hidden : Describe(value, depth);

    private static JsonNode? Describe(object? value, int depth)
    {
        switch (value)
        {
            case null: return null;
            case string text: return Shorten(SecretMask.Text(text));
            case bool yesNo: return yesNo;
            case int or long or short or byte or uint or ulong or ushort or sbyte or decimal:
                return JsonValue.Create(Convert.ToDecimal(value));
            case double number: return double.IsFinite(number) ? number : number.ToString();
            case float number: return float.IsFinite(number) ? number : number.ToString();
            case Enum or Guid or char or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan or Uri:
                return Shorten(SecretMask.Text(value.ToString()!));
        }

        var type = value.GetType();
        if (depth >= MaxDepth)
            return $"({type.Name})";

        if (value is byte[] bytes)
            return $"({bytes.Length} bytes)";

        if (value is IDictionary dictionary)
        {
            var data = new JsonObject();
            foreach (DictionaryEntry entry in dictionary)
            {
                if (data.Count == MaxItems)
                {
                    data["..."] = $"{dictionary.Count} in total";
                    break;
                }
                var key = entry.Key.ToString() ?? "";
                data[key] = Named(key, entry.Value, depth + 1);
            }
            return data;
        }

        // Only lists already in memory. Running a query would call the database again.
        if (value is ICollection list)
        {
            var data = new JsonArray();
            foreach (var item in list)
            {
                if (data.Count == MaxItems)
                {
                    data.Add((JsonNode)$"... {list.Count} in total");
                    break;
                }
                data.Add(Describe(item, depth + 1));
            }
            return data;
        }

        if (!UserCode.Contains(type.Assembly) && !IsAnonymous(type))
            return $"({type.Name})";

        var fields = new JsonObject();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0)
                continue;
            try
            {
                fields[property.Name] = SecretMask.IsSecretName(property.Name)
                    ? SecretMask.Hidden
                    : Describe(property.GetValue(value), depth + 1);
            }
            catch (TargetInvocationException)
            {
                fields[property.Name] = "(could not read)";
            }
        }
        return fields;
    }

    private static string Shorten(string text) => text.Length <= MaxText ? text : text[..MaxText] + "...";

    private static bool IsAnonymous(Type type) =>
        type.Name.Contains("AnonymousType") && type.IsDefined(typeof(CompilerGeneratedAttribute));
}
