using CodeVisual.Connector.Code;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Tests;

public sealed class CodeTests : IDisposable
{
    private readonly string _base = Directory.CreateTempSubdirectory("codevisual").FullName;
    private readonly string _root;

    public CodeTests()
    {
        _root = Path.Combine(_base, "project");
        Write("project/Orders.cs", """
            namespace Shop
            {
                public class Orders
                {
                    /// <summary>Saves an order.</summary>
                    public void Save(int id) { var password = "hunter2"; }
                    public void Save(int id, string name) { }
                    public class Inner<T> { public void Go() { } }
                }
            }
            """);
        Write("project/web/api.ts", "export const one = (id: string) => api.get(`/orders/${id}`)\nexport const save = () => api.post('/orders')\n");
        Write("project/.env", "PASSWORD=hunter2");
        Write("project/appsettings.Development.json", "{}");
        Write("outside.txt", "outside secret");
    }

    public void Dispose() => Directory.Delete(_base, true);

    private void Write(string path, string text)
    {
        var full = Path.Combine(_base, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private ProjectFolder Open()
    {
        var project = new ProjectFolder();
        Assert.Null(project.Choose(_root));
        return project;
    }

    private CodeView Find(RawStep step)
    {
        var steps = new Dictionary<string, RawStep> { [step.Id] = step };
        if (step.Kind != StepKind.Api)
            steps["api"] = new RawStep { Id = "api", Kind = StepKind.Api, Title = "", Start = DateTime.UnixEpoch, DurationMs = 1 };
        return new CodeLocator(Open()).Find(RequestBuilder.Build("t", steps, [])!, step.Id);
    }

    private static RawStep Function(string type, string name, int count) => new()
    {
        Id = "s", ParentId = "api", Kind = StepKind.Service, Title = "", Start = DateTime.UnixEpoch, DurationMs = 1, Class = type, Function = name, ParameterCount = count
    };

    private static RawStep Api(string method, string route) => new()
    {
        Id = "api", Kind = StepKind.Api, Title = "", Start = DateTime.UnixEpoch, DurationMs = 1, Method = method, Path = route, Route = route
    };

    [Fact]
    public void Finds_the_right_function_line_and_masks_the_password()
    {
        var one = Find(Function("Shop.Orders", "Save", 1));
        Assert.True(one.Sure);
        Assert.Equal(6, one.Line);
        Assert.Equal("Saves an order.", one.Summary);
        Assert.DoesNotContain("hunter2", one.Lines[0].Text);
        Assert.Equal(7, Find(Function("Shop.Orders", "Save", 2)).Line);
        Assert.Equal(8, Find(Function("Shop.Orders+Inner`1", "Go", 0)).Line);
    }

    [Fact]
    public void A_missing_function_is_not_sure()
    {
        var missing = Find(Function("Shop.Missing", "Save", 1));
        Assert.False(missing.Sure);
        Assert.Null(missing.File);
    }

    [Fact]
    public void Finds_the_URL_in_the_frontend_but_is_not_sure()
    {
        var save = Find(Api("POST", "api/orders"));
        Assert.Equal(("web/api.ts", 2, false), (save.File, save.Line, save.Sure));
        Assert.Equal(1, Find(Api("GET", "api/orders/{id}")).Line);
    }

    [Fact]
    public void Suggests_the_whole_project_only_when_there_is_a_solution_file()
    {
        var app = Path.Combine(_root, "Backend", "Shop.API");
        Directory.CreateDirectory(app);
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        Assert.Equal(app, ProjectRoot.Find(app));

        Write("project/Backend/Shop.slnx", "");
        Assert.Equal(_root, ProjectRoot.Find(app));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("web/../../outside.txt")]
    [InlineData("..\\outside.txt")]
    public void Files_outside_the_folder_cannot_be_opened(string path)
    {
        var project = Open();
        Assert.Null(project.Find(path));
        Assert.Null(project.Find(Path.Combine(_base, "outside.txt")));
    }

    [Theory]
    [InlineData(".env")]
    [InlineData("appsettings.Development.json")]
    public void Secret_files_show_their_name_but_not_their_content(string name)
    {
        var project = Open();
        var file = project.Find(name)!;
        Assert.True(file.Secret);
        Assert.Null(project.ReadLines(file));
    }

    [Theory]
    [InlineData("C:\\")]
    [InlineData("project")]
    [InlineData("\\\\server\\share")]
    [InlineData("C:\\no-such-folder")]
    public void Rejects_unusable_folders(string path) => Assert.NotNull(new ProjectFolder().Choose(path));

    [Fact]
    public void A_disconnected_folder_can_no_longer_be_read_and_can_be_chosen_again()
    {
        var project = Open();
        Assert.NotNull(project.Find("Orders.cs"));

        project.Disconnect();
        Assert.Null(project.Root);
        Assert.Empty(project.Files());
        Assert.Null(project.Find("Orders.cs"));

        Assert.Null(project.Choose(_root));
        Assert.NotNull(project.Find("Orders.cs"));
    }
}
