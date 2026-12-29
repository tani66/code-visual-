namespace System.Runtime.CompilerServices;

/// <summary>.NET looks for this exact name. It lets a built class use an internal interface of the user's project.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
internal sealed class IgnoresAccessChecksToAttribute(string assemblyName) : Attribute
{
    public string AssemblyName { get; } = assemblyName;
}
