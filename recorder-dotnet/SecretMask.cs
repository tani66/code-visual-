using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CodeVisual.Recorder;

/// <summary>Replaces passwords, tokens and similar values with **** before they leave the app.</summary>
internal static partial class SecretMask
{
    public const string Hidden = "****";

    // When in doubt, mask: hiding "footprint" by mistake is fine, showing a password is not.
    private static readonly string[] SecretWords =
    [
        "password", "passwd", "pwd", "token", "secret", "otp", "apikey", "authorization", "cookie",
        "credential", "connectionstring", "cvv", "plaintext", "ciphertext", "passphrase", "privatekey"
    ];

    // A function or class with one of these words, or a word from above, works with secrets.
    private static readonly string[] SecretWork = ["encrypt", "decrypt", "crypto", "cipher", "hash"];

    public static bool IsSecretName(string? name)
    {
        if (name is null)
            return false;

        var plain = name.Replace("_", "").Replace("-", "").Replace(" ", "");
        return SecretWords.Any(word => plain.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Checks recorded data (JSON) once more. A function such as PasswordService.Verify can get a password under any name,
    /// so for functions that work with secrets every text and number is hidden. Yes and no stay readable.
    /// </summary>
    public static string Data(string json, string? className, string? function)
    {
        var owner = $"{className?.Split('.', '+')[^1]}.{function}";
        var hideAll = IsSecretName(owner) || SecretWork.Any(word => owner.Contains(word, StringComparison.OrdinalIgnoreCase));
        try
        {
            return Check(JsonNode.Parse(json), hideAll)?.ToJsonString(DataDescriber.Readable) ?? "null";
        }
        catch (JsonException)
        {
            return hideAll ? $"\"{Hidden}\"" : Text(json);
        }
    }

    private static JsonNode? Check(JsonNode? node, bool hideAll)
    {
        switch (node)
        {
            case JsonObject fields:
                foreach (var (name, value) in fields.ToList())
                    fields[name] = value is not null && IsSecretName(name) ? Hidden : Check(value?.DeepClone(), hideAll);
                return fields;
            case JsonArray list:
                for (var i = 0; i < list.Count; i++)
                    list[i] = Check(list[i]?.DeepClone(), hideAll);
                return list;
            case JsonValue value when hideAll && value.GetValueKind() is JsonValueKind.String or JsonValueKind.Number:
                return Hidden;
            default:
                return node;
        }
    }

    /// <summary>Finds secrets inside longer text, for example "password=abc".</summary>
    public static string Text(string text)
    {
        text = BearerToken().Replace(text, $"$1 {Hidden}");
        text = JsonWebToken().Replace(text, Hidden);
        return NameAndValue().Replace(text, match =>
        {
            // Keep the quotes, so JSON and code stay well formed.
            var value = match.Groups[2].Value;
            var quote = value.TrimStart('\\')[0] is '"' or '\'' ? value[..(value.StartsWith('\\') ? 2 : 1)] : "";
            return match.Groups[1].Value + quote + Hidden + quote;
        });
    }

    /// <summary>Masks a real password written in a line of code, but keeps the rest of the code as it is.</summary>
    public static string Code(string line) => SecretInCode().Replace(line, $"$1\"{Hidden}\"");

    [GeneratedRegex(
        """([\w-]*(?:password|passwd|pwd|token|secret|otp|api[_-]?key|authorization|cookie|credential|connection[_-]?string|cvv|plain[_-]?text|cipher[_-]?text|passphrase|private[_-]?key)[\w-]*["']?\]?\s*[:=]\s*)[@$]*("(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*'|`[^`]*`)""",
        RegexOptions.IgnoreCase)]
    private static partial Regex SecretInCode();

    [GeneratedRegex(@"\b(Bearer|Basic)\s+[A-Za-z0-9\-._~+/]{6,}=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerToken();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]*)?")]
    private static partial Regex JsonWebToken();

    [GeneratedRegex(
        """([\w-]*(?:password|passwd|pwd|token|secret|otp|api[_-]?key|authorization|cookie|credential|connection[_-]?string|cvv|plain[_-]?text|cipher[_-]?text|passphrase|private[_-]?key)[\w-]*\\?["']?\s*[:=]\s*)(\\?"[^"]*"|'[^']*'|[^\s,;&}"']+)""",
        RegexOptions.IgnoreCase)]
    private static partial Regex NameAndValue();
}
