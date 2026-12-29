namespace CodeVisual.Connector.Code;

public record MapItem(string Name, string Path, bool IsFolder, bool Secret, bool Sure, string Meaning, IReadOnlyList<MapItem> Children);

/// <summary>What every folder and file is for, in one line. Built from names and the real code, not AI.</summary>
internal static class FolderMap
{
    private static readonly Dictionary<string, string> Folders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Controllers"] = "Reception: messages from the browser arrive here",
        ["Services"] = "Code that does the real work",
        ["Models"] = "The shape of the data: what each thing contains",
        ["Entities"] = "The main things the app works with",
        ["DTOs"] = "The shape of data sent between the browser and the backend",
        ["Data"] = "Code that talks to the database",
        ["Repositories"] = "Code that loads and saves data in the database",
        ["Migrations"] = "Changes made to the database so far",
        ["Interfaces"] = "Promises: what each service can do",
        ["Middleware"] = "Code that runs before and after every message",
        ["Helpers"] = "Small helper functions",
        ["Utils"] = "Small helper functions",
        ["Properties"] = "Settings for running the app",
        ["wwwroot"] = "Files sent straight to the browser",
        ["src"] = "The actual code is here",
        ["components"] = "Small parts of the screen: buttons, forms, tables",
        ["pages"] = "Whole screens",
        ["screens"] = "Whole screens",
        ["hooks"] = "Reusable pieces of React logic",
        ["api"] = "Code that calls the backend",
        ["assets"] = "Images, icons and fonts",
        ["public"] = "Files sent straight to the browser",
        ["styles"] = "Colors, sizes and styling",
        ["Backend"] = "The part of the app you cannot see: takes messages and does the work",
        ["Frontend"] = "The part of the app you see on the screen",
        ["features"] = "One folder for each thing the app can do",
        ["shared"] = "Code used in many places",
        ["routes"] = "Screens and the addresses they open at",
        ["router"] = "Decides which screen opens for which address",
        ["layouts"] = "The frame around the screens: header, sidebar",
        ["store"] = "Data the screens remember while the app is open",
        ["model"] = "Data and rules behind a screen",
        ["Authorization"] = "Who is allowed to do what",
        ["Authentication"] = "Login: finding out who the user is",
        ["Configuration"] = "Reading the app's settings",
        ["Persistence"] = "Code that talks to the database",
        ["Queries"] = "Code that reads data from the database",
        ["BackgroundServices"] = "Work that runs on its own, without a button",
        ["ExternalServices"] = "Code that calls services outside the app",
        ["logs"] = "The app's diary: what happened and when",
        ["docs"] = "Documents about the project",
        ["k8s"] = "Settings for running the app on servers",
        ["ci"] = "Steps that build and check the code automatically",
        [".github"] = "Steps that build and check the code automatically",
        [".husky"] = "Checks that run before a Git commit",
        [".claude"] = "Settings for Claude Code",
        ["tests"] = "Checks that the code works correctly",
        ["routers"] = "Reception: messages from the browser arrive here",
        ["endpoints"] = "Reception: messages from the browser arrive here",
        ["views"] = "Reception: messages from the browser arrive here",
        ["schemas"] = "The shape of data sent between the browser and the backend",
        ["serializers"] = "The shape of data sent between the browser and the backend",
        ["crud"] = "Code that loads and saves data in the database",
        ["db"] = "Code that talks to the database",
        ["alembic"] = "Changes made to the database so far",
        ["versions"] = "Changes made to the database so far",
        ["core"] = "Code used in many places",
        ["tasks"] = "Work that runs on its own, without a button",
        ["templates"] = "The pages that the backend fills with data",
        ["static"] = "Files sent straight to the browser",
        ["management"] = "Extra commands for the backend"
    };

    private static readonly Dictionary<string, string> KnownFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Program.cs"] = "The backend starts here",
        ["Startup.cs"] = "Startup settings of the backend",
        ["package.json"] = "The frontend's packages and commands",
        ["package-lock.json"] = "Exact package versions. Not edited by hand",
        ["vite.config.ts"] = "Settings for running and building the frontend",
        ["index.html"] = "The page that opens in the browser",
        ["main.tsx"] = "React starts here",
        ["App.tsx"] = "The outermost React screen",
        ["README.md"] = "Notes about the project",
        ["Dockerfile"] = "How to pack the app into a container",
        [".gitignore"] = "Which files Git should ignore",
        ["manage.py"] = "The backend starts here",
        ["asgi.py"] = "The door for the server that runs the app",
        ["wsgi.py"] = "The door for the server that runs the app",
        ["urls.py"] = "Which address belongs to which function",
        ["requirements.txt"] = "The backend's packages",
        ["pyproject.toml"] = "The backend project's details and packages",
        ["Pipfile"] = "The backend's packages",
        ["__init__.py"] = "Tells Python that this folder holds code",
        ["conftest.py"] = "Checks that the code works correctly"
    };

    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".csproj"] = "The backend project's details and packages",
        [".sln"] = "The list of all .NET projects",
        [".slnx"] = "The list of all .NET projects",
        [".css"] = "Colors, sizes and styling",
        [".scss"] = "Colors, sizes and styling",
        [".tsx"] = "A React screen or part of one",
        [".jsx"] = "A React screen or part of one",
        [".ts"] = "Frontend code",
        [".js"] = "Frontend code",
        [".yaml"] = "Settings, often for servers or automatic builds",
        [".yml"] = "Settings, often for servers or automatic builds",
        [".log"] = "The app's diary: what happened and when",
        [".sql"] = "Commands for the database",
        [".md"] = "Text to read",
        [".png"] = "Image", [".jpg"] = "Image", [".svg"] = "Icon or drawing", [".ico"] = "The browser tab icon",
        [".json"] = "Data or settings"
    };

    // These say less than a comment of the author, so they only count if there is none.
    private static readonly Dictionary<string, string> PythonFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["main.py"] = "The backend starts here",
        ["app.py"] = "The backend starts here",
        ["settings.py"] = "The settings of the backend",
        ["config.py"] = "The settings of the backend",
        ["models.py"] = "The shape of the data: what each thing contains",
        ["schemas.py"] = "The shape of data sent between the browser and the backend",
        ["serializers.py"] = "The shape of data sent between the browser and the backend",
        ["admin.py"] = "The admin page of the backend",
        ["apps.py"] = "The settings of this part of the app",
        ["views.py"] = "Takes messages from the browser",
        ["routes.py"] = "Takes messages from the browser",
        ["database.py"] = "The door to the database",
        ["db.py"] = "The door to the database",
        ["tasks.py"] = "Work that runs on its own, without a button",
        ["tests.py"] = "Checks the code"
    };

    // .NET projects are often split like this: Shop.API, Shop.Domain and so on.
    private static readonly (string Ending, string Meaning)[] FolderEndings =
    [
        (".API", "The backend's front door: takes messages from the browser"),
        (".Application", "The steps and rules of the app's work"),
        (".Domain", "The main things the app is about"),
        (".Infrastructure", "Talks to the database and other outside services"),
        ("Tests", "Checks that the code works correctly")
    ];

    private static readonly (string Ending, string Meaning)[] ClassEndings =
    [
        ("Controller", "Takes messages from the browser"),
        ("Service", "Does the real work"),
        ("Repository", "Loads and saves data in the database"),
        ("DbContext", "The door to the database"),
        ("Client", "Calls an external service"),
        ("Middleware", "Runs before and after every message"),
        ("Tests", "Checks the code"),
        ("Dto", "The shape of data going in and out")
    ];

    public static MapItem Build(string root, IEnumerable<ProjectFile> files) =>
        Folder(Path.GetFileName(root), "", files.Select(f => (f, f.Path.Split('/'))).ToList(), 0);

    private static MapItem Folder(string name, string path, List<(ProjectFile File, string[] Parts)> files, int depth)
    {
        var folders = files.Where(f => f.Parts.Length > depth + 1)
            .GroupBy(f => f.Parts[depth], StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => Folder(g.Key, path == "" ? g.Key : $"{path}/{g.Key}", g.ToList(), depth + 1));

        var own = files.Where(f => f.Parts.Length == depth + 1)
            .OrderBy(f => f.Parts[depth], StringComparer.OrdinalIgnoreCase)
            .Select(f => File(f.File, f.Parts[depth]));

        var meaning = Folders.GetValueOrDefault(name)
            ?? FolderEndings.FirstOrDefault(e => name.EndsWith(e.Ending, StringComparison.OrdinalIgnoreCase)).Meaning;
        return new MapItem(name, path, true, false, meaning is not null || depth == 0,
            depth == 0 ? "Your project" : meaning ?? $"{files.Count} file(s), not sure what it is for",
            folders.Concat(own).ToList());
    }

    private static MapItem File(ProjectFile file, string name)
    {
        var meaning = file.Secret ? "Settings or keys. The values inside are not shown here" : Meaning(file, name);
        return new MapItem(name, file.Path, false, file.Secret, meaning is not null, meaning ?? "We are not sure what this is for", []);
    }

    private static string? Meaning(ProjectFile file, string name)
    {
        if (KnownFiles.TryGetValue(name, out var known))
            return known;

        if (file.Code is { Classes: [var main, ..] } code)
        {
            // The author's own comment is the most reliable.
            if (main.Summary is not null)
                return main.Summary;

            if (file.Python is not null)
                return PythonMeaning(code, name);

            var functions = code.Functions.Where(f => f.Class == main.FullName).Select(f => f.Name).Distinct().Take(4).ToList();
            var list = functions.Count > 0 ? $": {string.Join(", ", functions)}" : "";

            if (main.ShortName is ['I', >= 'A' and <= 'Z', ..])
                return "A promise: what this service can do" + list;
            foreach (var (ending, meaning) in ClassEndings)
            {
                if (main.ShortName.EndsWith(ending))
                    return meaning + list;
            }
            return functions.Count > 0 ? "Has these functions" + list : $"The shape of {main.ShortName}: what it contains";
        }

        return Extensions.GetValueOrDefault(Path.GetExtension(name));
    }

    /// <summary>A Python file often holds several classes and loose functions, so all of them count.</summary>
    private static string PythonMeaning(CodeFile code, string name)
    {
        var functions = code.Functions.Select(f => f.Name).Where(f => !f.StartsWith('_')).Distinct().Take(4).ToList();
        var list = functions.Count > 0 ? $": {string.Join(", ", functions)}" : "";
        if (PythonFiles.TryGetValue(name, out var known))
            return known + list;
        if (name.StartsWith("test_", StringComparison.Ordinal))
            return "Checks the code" + list;
        if (functions.Count > 0)
            return "Has these functions" + list;
        var classes = code.Classes.Where(c => !c.FullName.EndsWith(".py", StringComparison.Ordinal)).Select(c => c.ShortName).ToList();
        return classes.Count > 0 ? $"The shape of {classes[0]}: what it contains" : "Fixed values that other files use";
    }
}
