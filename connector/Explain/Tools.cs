using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Traces;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeVisual.Connector.Explain;

/// <summary>A ready-made library or an outside service. For is null if we do not know what it does. Steps are the ids of the steps it belongs to.</summary>
public record Tool(string Name, string? For, IReadOnlyList<string> Steps);

/// <summary>
/// Finds what an action uses besides the app's own code. Outside services and databases come from the recorded run.
/// Libraries come from the "using" lines of the class that ran and of its helpers in the same folder.
/// </summary>
internal class Tools(ProjectFolder project)
{
    private const int MaxHelperDepth = 3;

    private record Known(string Name, string For);

    /// <summary>The first part of the namespace, and what the library is for. Longer names come first.</summary>
    private static readonly (string Namespace, Known Tool)[] Libraries =
    [
        ("Azure.Storage", new("Azure file storage", "keeps files on Microsoft's servers")),
        ("Azure.Messaging", new("Azure messages", "passes messages between programs")),
        ("Amazon.S3", new("Amazon S3", "keeps files on Amazon's servers")),
        ("Google.Cloud.Storage", new("Google file storage", "keeps files on Google's servers")),
        ("OpenCvSharp", new("OpenCV", "looks at a picture and finds lines, boxes and shapes in it")),
        ("Emgu.CV", new("OpenCV", "looks at a picture and finds lines, boxes and shapes in it")),
        ("PDFtoImage", new("PDFtoImage", "turns the pages of a PDF into pictures")),
        ("UglyToad.PdfPig", new("PdfPig", "reads the text of a PDF")),
        ("iText", new("iText", "reads and makes PDF files")),
        ("QuestPDF", new("QuestPDF", "makes PDF files")),
        ("PdfSharp", new("PdfSharp", "reads and makes PDF files")),
        ("Tesseract", new("Tesseract", "reads the text in a picture")),
        ("SkiaSharp", new("SkiaSharp", "draws, resizes and saves pictures")),
        ("SixLabors.ImageSharp", new("ImageSharp", "draws, resizes and saves pictures")),
        ("ImageMagick", new("ImageMagick", "changes pictures from one kind to another")),
        ("ACadSharp", new("ACadSharp", "reads CAD drawings (DWG and DXF files)")),
        ("netDxf", new("netDxf", "reads CAD drawings (DXF files)")),
        ("Anthropic", new("Claude AI", "an AI that reads text and pictures and answers questions about them")),
        ("OpenAI", new("OpenAI", "an AI that reads text and pictures and answers questions about them")),
        ("Microsoft.ML", new("ML.NET", "runs trained AI models")),
        ("ClosedXML", new("ClosedXML", "reads and makes Excel files")),
        ("OfficeOpenXml", new("EPPlus", "reads and makes Excel files")),
        ("NPOI", new("NPOI", "reads and makes Excel and Word files")),
        ("CsvHelper", new("CsvHelper", "reads and makes CSV files")),
        ("DocumentFormat.OpenXml", new("Open XML", "reads and makes Word and Excel files")),
        ("MailKit", new("MailKit", "sends and reads email")),
        ("SendGrid", new("SendGrid", "sends email")),
        ("System.Net.Mail", new("SMTP", "sends email")),
        ("Twilio", new("Twilio", "sends text messages")),
        ("Stripe", new("Stripe", "takes payments")),
        ("Razorpay", new("Razorpay", "takes payments")),
        ("StackExchange.Redis", new("Redis", "remembers data for a short time, so it is found faster")),
        ("RabbitMQ", new("RabbitMQ", "passes messages between programs")),
        ("Confluent.Kafka", new("Kafka", "passes messages between programs")),
        ("Hangfire", new("Hangfire", "runs work later, in the background")),
        ("Quartz", new("Quartz", "runs work at set times")),
        ("BCrypt", new("BCrypt", "stores passwords in a safe way")),
        ("System.IdentityModel.Tokens.Jwt", new("JWT", "makes and checks the pass you get after you log in"))
    ];

    private static readonly (string Module, Known Tool)[] PythonLibraries =
    [
        ("azure.storage", new("Azure file storage", "keeps files on Microsoft's servers")),
        ("google.cloud.storage", new("Google file storage", "keeps files on Google's servers")),
        ("boto3", new("Amazon (boto3)", "talks to Amazon's servers")),
        ("cv2", new("OpenCV", "looks at a picture and finds lines, boxes and shapes in it")),
        ("PIL", new("Pillow", "draws, resizes and saves pictures")),
        ("pytesseract", new("Tesseract", "reads the text in a picture")),
        ("easyocr", new("EasyOCR", "reads the text in a picture")),
        ("fitz", new("PyMuPDF", "reads and makes PDF files")),
        ("pymupdf", new("PyMuPDF", "reads and makes PDF files")),
        ("pypdf", new("pypdf", "reads and makes PDF files")),
        ("PyPDF2", new("pypdf", "reads and makes PDF files")),
        ("pdfplumber", new("pdfplumber", "reads the text of a PDF")),
        ("pdf2image", new("pdf2image", "turns the pages of a PDF into pictures")),
        ("reportlab", new("ReportLab", "makes PDF files")),
        ("weasyprint", new("WeasyPrint", "makes PDF files")),
        ("openpyxl", new("openpyxl", "reads and makes Excel files")),
        ("xlsxwriter", new("XlsxWriter", "reads and makes Excel files")),
        ("docx", new("python-docx", "reads and makes Word files")),
        ("csv", new("csv", "reads and makes CSV files")),
        ("ezdxf", new("ezdxf", "reads CAD drawings (DXF files)")),
        ("pandas", new("pandas", "works with tables of data: sorts, filters and adds up")),
        ("polars", new("polars", "works with tables of data: sorts, filters and adds up")),
        ("numpy", new("NumPy", "does fast calculations with many numbers")),
        ("matplotlib", new("Matplotlib", "draws charts")),
        ("plotly", new("Plotly", "draws charts")),
        ("anthropic", new("Claude AI", "an AI that reads text and pictures and answers questions about them")),
        ("openai", new("OpenAI", "an AI that reads text and pictures and answers questions about them")),
        ("google.generativeai", new("Gemini AI", "an AI that reads text and pictures and answers questions about them")),
        ("google.genai", new("Gemini AI", "an AI that reads text and pictures and answers questions about them")),
        ("langchain", new("LangChain", "connects the app with AI models")),
        ("transformers", new("Transformers", "runs trained AI models")),
        ("torch", new("PyTorch", "runs trained AI models")),
        ("tensorflow", new("TensorFlow", "runs trained AI models")),
        ("sklearn", new("scikit-learn", "runs trained AI models")),
        ("ultralytics", new("YOLO", "looks at a picture and finds things in it")),
        ("smtplib", new("SMTP", "sends email")),
        ("sendgrid", new("SendGrid", "sends email")),
        ("twilio", new("Twilio", "sends text messages")),
        ("stripe", new("Stripe", "takes payments")),
        ("razorpay", new("Razorpay", "takes payments")),
        ("redis", new("Redis", "remembers data for a short time, so it is found faster")),
        ("celery", new("Celery", "runs work later, in the background")),
        ("apscheduler", new("APScheduler", "runs work at set times")),
        ("pika", new("RabbitMQ", "passes messages between programs")),
        ("confluent_kafka", new("Kafka", "passes messages between programs")),
        ("kafka", new("Kafka", "passes messages between programs")),
        ("pymongo", new("MongoDB", "the database, where the data stays saved")),
        ("motor", new("MongoDB", "the database, where the data stays saved")),
        ("bcrypt", new("bcrypt", "stores passwords in a safe way")),
        ("passlib", new("passlib", "stores passwords in a safe way")),
        ("jwt", new("JWT", "makes and checks the pass you get after you log in")),
        ("jose", new("JWT", "makes and checks the pass you get after you log in"))
    ];

    private static readonly (Regex Host, Known Tool)[] Services =
    [
        (Ends(@"blob\.core\.windows\.net"), Libraries[0].Tool),
        (Ends(@"(queue|servicebus)\.(core\.)?windows\.net"), new("Azure messages", "passes messages between programs")),
        (Ends(@"openai\.azure\.com|api\.openai\.com"), new("OpenAI", "an AI that reads text and pictures and answers questions about them")),
        (Ends(@"api\.anthropic\.com"), new("Claude AI", "an AI that reads text and pictures and answers questions about them")),
        (Ends(@"generativelanguage\.googleapis\.com"), new("Gemini AI", "an AI that reads text and pictures and answers questions about them")),
        (Ends(@"login\.microsoftonline\.com"), new("Microsoft login", "checks who you are")),
        (Ends(@"vault\.azure\.net"), new("Azure Key Vault", "keeps secrets safe")),
        (Ends(@"s3[\w.-]*\.amazonaws\.com"), new("Amazon S3", "keeps files on Amazon's servers")),
        (Ends(@"storage\.googleapis\.com"), new("Google file storage", "keeps files on Google's servers")),
        (Ends(@"api\.stripe\.com"), new("Stripe", "takes payments")),
        (Ends(@"api\.razorpay\.com"), new("Razorpay", "takes payments")),
        (Ends(@"api\.sendgrid\.com"), new("SendGrid", "sends email")),
        (Ends(@"api\.twilio\.com"), new("Twilio", "sends text messages"))
    ];

    private static readonly Dictionary<string, string> Databases = new()
    {
        ["postgresql"] = "PostgreSQL", ["mssql"] = "SQL Server", ["microsoft.sql_server"] = "SQL Server", ["mysql"] = "MySQL", ["mariadb"] = "MariaDB", ["sqlite"] = "SQLite", ["oracle"] = "Oracle", ["oracle.db"] = "Oracle", ["mongodb"] = "MongoDB"
    };

    /// <summary>What a code file uses: its libraries, the other classes it names, and if it starts a program.</summary>
    private record FileFacts(DateTime Changed, IReadOnlyList<Known> Libraries, IReadOnlySet<string> Names, bool StartsProgram);

    private readonly ConcurrentDictionary<string, FileFacts> _facts = new();

    /// <summary>"files.blob.core.windows.net/pages/1.jpg" becomes "Azure file storage". Null if the service is not known.</summary>
    public static string? ServiceName(string? address) => FindService(address)?.Name;

    public IReadOnlyList<Tool> Find(RequestView request)
    {
        var found = new List<(string Name, string? For, string Step)>();
        foreach (var (step, view) in request.Steps.Select(v => (v.Step, v)))
        {
            switch (step.Kind)
            {
                case StepKind.External:
                    var service = FindService(step.Address);
                    found.Add((service?.Name ?? step.Address?.Split('/')[0] ?? "Another program", service?.For ?? "another program that the app asks for help", step.Id));
                    break;
                case StepKind.Database:
                    found.Add((Databases.GetValueOrDefault(step.Address ?? "", step.Address ?? "Database"), "the database, where the data stays saved", step.Id));
                    break;
                // In Python the function that takes the message often does the work itself.
                case StepKind.Service or StepKind.Controller when step.Class is not null && (step.Kind == StepKind.Service || step.File is not null):
                    found.AddRange(InCode(step).Select(t => (t.Name, (string?)t.For, step.Id)));
                    break;
            }
        }
        return found.GroupBy(t => t.Name).Select(g => new Tool(g.Key, g.First().For, g.Select(t => t.Step).Distinct().ToList())).ToList();
    }

    private IEnumerable<Known> InCode(RawStep step)
    {
        var files = project.Files().Where(f => f is { Code: not null, Secret: false }).ToList();
        var next = step.File is null ? files.Where(f => f.Code!.Classes.Any(c => c.FullName == step.Class)).ToList()
            : files.Where(f => f.FullPath.Equals(step.File, StringComparison.OrdinalIgnoreCase)).ToList();
        if (next.Count == 0)
            return [];

        // Only helpers next to the class belong to its work. Further away the whole app would be found.
        var folder = Path.GetDirectoryName(next[0].Path);
        var near = files.Where(f => Path.GetDirectoryName(f.Path) == folder).ToList();
        var seen = new HashSet<string>();
        var tools = new List<Known>();
        for (var depth = 0; depth <= MaxHelperDepth && next.Count > 0; depth++)
        {
            var names = new HashSet<string>();
            foreach (var file in next.Where(f => seen.Add(f.Path)))
            {
                var facts = Read(file);
                names.UnionWith(facts.Names);
                // The "using" lines are for the whole file. With several classes in it, we cannot tell whose they are.
                if (file.Code!.Functions.Select(f => f.Class).Where(c => !IsInterface(c)).Distinct().Skip(1).Any())
                    continue;
                tools.AddRange(facts.Libraries);
                if (facts.StartsProgram)
                    tools.Add(new($"Another program ({NameText.Words(Path.GetFileNameWithoutExtension(file.Path))})", "a program on this computer that the app starts for this work"));
            }
            next = near.Where(f => !seen.Contains(f.Path) && f.Code!.Classes.Any(c => names.Contains(c.ShortName))).ToList();
        }
        return tools.DistinctBy(t => t.Name);
    }

    private static bool IsInterface(string className) => NameText.ShortName(className) is ['I', >= 'A' and <= 'Z', ..];

    private FileFacts Read(ProjectFile file)
    {
        if (_facts.TryGetValue(file.Path, out var known) && known.Changed == file.Changed)
            return known;

        var root = project.ReadTree(file)!;
        var usings = root.DescendantNodes(n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<UsingDirectiveSyntax>().Select(u => u.Name?.ToString() ?? "").ToList();
        var names = root.DescendantNodes().OfType<IdentifierNameSyntax>().Select(n => n.Identifier.Text).ToHashSet();
        var facts = new FileFacts(file.Changed,
            (file.Python is null ? Libraries : PythonLibraries).Where(l => usings.Any(u => u == l.Item1 || u.StartsWith(l.Item1 + ".", StringComparison.Ordinal))).Select(l => l.Tool).DistinctBy(t => t.Name).ToList(),
            names, names.Contains("ProcessStartInfo") || (file.Python is not null && usings.Contains("subprocess")));
        return _facts[file.Path] = facts;
    }

    private static Known? FindService(string? address) =>
        address?.Split('/')[0].Split(':')[0] is { } host ? Services.FirstOrDefault(s => s.Host.IsMatch(host)).Tool : null;

    private static Regex Ends(string host) => new($@"(^|\.)({host})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
