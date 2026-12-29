namespace CodeVisual.Connector.Code;

/// <summary>These files may hold passwords. We show their names, never what is inside.</summary>
internal static class SecretFiles
{
    private static readonly string[] Extensions = [".pem", ".key", ".pfx", ".p12", ".snk", ".jks", ".config", ".env"];

    public static bool IsSecret(string fileName)
    {
        var name = Path.GetFileName(fileName).ToLowerInvariant();
        return name.StartsWith(".env")
            || (name.StartsWith("appsettings") && name.EndsWith(".json"))
            || name is "launchsettings.json" or ".npmrc" or ".netrc" or "id_rsa" or "id_ed25519"
            || ((name.Contains("secret") || name.Contains("credential")) && !name.EndsWith(".cs"))
            || Extensions.Contains(Path.GetExtension(name));
    }
}
