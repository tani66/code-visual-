using System.Xml.Linq;
using CodeVisual.Connector.Python;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CodeVisual.Connector.Code;

internal record FunctionInfo(string Class, string Name, int ParameterCount, int Line, int EndLine, string? Summary);

internal record ClassInfo(string FullName, string ShortName, int Line, string? Summary);

/// <summary>Reads a code file with Roslyn: which class, which function, which line. Never runs the code. A Python file comes here in the form of C#.</summary>
internal record CodeFile(IReadOnlyList<ClassInfo> Classes, IReadOnlyList<FunctionInfo> Functions)
{
    /// <summary>For Python, the path takes the place of the namespace.</summary>
    public static CodeFile Read(string code, string? pythonPath = null)
    {
        string NameOf(TypeDeclarationSyntax type) => pythonPath is null ? FullName(type)
            : type.Identifier.Text == PythonNames.FileClass ? pythonPath : $"{pythonPath}:{type.Identifier.ValueText.Replace("__", ".")}";

        var root = CSharpSyntaxTree.ParseText(code).GetRoot();

        var classes = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Select(type => new ClassInfo(NameOf(type), pythonPath is null ? type.Identifier.Text : PythonNames.Function(NameOf(type), "").TrimEnd('.'), LineOf(type.Identifier), Summary(type)))
            .ToList();

        var functions = root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(method => method.Parent is TypeDeclarationSyntax)
            .Select(method => new FunctionInfo(
                NameOf((TypeDeclarationSyntax)method.Parent!),
                method.Identifier.ValueText,
                method.ParameterList.Parameters.Count,
                LineOf(method.Identifier),
                LastLine(method),
                Summary(method)))
            .ToList();

        return new CodeFile(classes, functions);
    }

    // At run time .NET writes class names like "Namespace.Outer+Inner`1". Build the same form here.
    private static string FullName(TypeDeclarationSyntax type)
    {
        var name = NameWithCount(type);
        for (var parent = type.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is TypeDeclarationSyntax outer)
                name = $"{NameWithCount(outer)}+{name}";
            else if (parent is BaseNamespaceDeclarationSyntax space)
                name = $"{space.Name}.{name}";
        }
        return name;
    }

    private static string NameWithCount(TypeDeclarationSyntax type) =>
        type.TypeParameterList is { Parameters.Count: var count } ? $"{type.Identifier.Text}`{count}" : type.Identifier.Text;

    private static int LineOf(SyntaxToken token) => token.GetLocation().GetMappedLineSpan().StartLinePosition.Line + 1;

    /// <summary>The line of the last letter. In the text made from Python every line says itself which line it stands for.</summary>
    public static int LastLine(SyntaxNode node) =>
        node.SyntaxTree.GetMappedLineSpan(new TextSpan(Math.Max(node.Span.End - 1, node.SpanStart), 1)).StartLinePosition.Line + 1;

    // Names such as <paramref name="orderId"/> have no text of their own, so write them as words.
    private static string Text(XElement element) => string.Concat(element.Nodes().Select(node => node switch
    {
        XText text => text.Value,
        XElement { IsEmpty: true } link when (link.Attribute("name") ?? link.Attribute("cref") ?? link.Attribute("langword"))?.Value is { } name => Explain.NameText.Words(name.Split('(')[0].Split('.', ':')[^1]),
        XElement inner => $"{(inner.Name == "para" || inner.Name == "item" ? " " : "")}{Text(inner)}",
        _ => ""
    }));

    // The /// <summary> comment, if the author wrote one.
    public static string? Summary(SyntaxNode node)
    {
        var comment = string.Join('\n', node.GetLeadingTrivia().ToFullString()
            .Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith("///")).Select(line => line[3..]));
        if (comment == "")
            return null;

        try
        {
            var text = XElement.Parse($"<doc>{comment}</doc>").Element("summary") is { } summary ? Text(summary) : null;
            return string.IsNullOrWhiteSpace(text) ? null : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }
}
