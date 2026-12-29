using CodeVisual.Connector.Code;
using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Live;
using CodeVisual.Connector.Python;
using CodeVisual.Connector.Run;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Tests;

public sealed class PythonTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("code-visual-python").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private const string Service = """"
        from fastapi import HTTPException
        from .models import Order, Stock


        def create_order(db, item, quantity):
            """Checks the stock and saves a new order."""
            stock = db.query(Stock).filter(Stock.item == item).first()
            if stock is None:
                raise HTTPException(404, "We do not sell this item.")
            if stock.left < quantity:
                raise HTTPException(
                    status_code=409,
                    detail="There are not enough items left.",
                )
            # Both changes are saved together.
            stock.left -= quantity
            order = Order(item=item, quantity=quantity)
            db.add(order)
            db.commit()
            return order
        """";

    private const string Main = """
        from fastapi import FastAPI
        import uvicorn

        app = FastAPI()

        @app.post("/orders")
        def create_order(body: dict):
            return order_service.create_order(body)

        if __name__ == "__main__":
            uvicorn.run(app, port=5999)
        """;

    private const string Views = """
        from rest_framework import viewsets

        class OrderViewSet(viewsets.ModelViewSet):
            queryset = Order.objects.all()
        """;

    private ProjectFolder Open()
    {
        Write("main.py", Main);
        Write("shop/order_service.py", Service);
        Write("shop/views.py", Views);
        var project = new ProjectFolder();
        Assert.Null(project.Choose(_root));
        return project;
    }

    private void Write(string path, string text)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private RawStep Step(string id, string? parent, string kind, string? file = null, string? function = null, int parameters = 0, string? inFile = null) => new()
    {
        Id = id, ParentId = parent, Kind = kind, Title = id, Start = DateTime.UnixEpoch.AddMilliseconds(int.Parse(id)), DurationMs = 1, Method = "POST", Status = 200,
        File = file is null ? null : Path.Combine(_root, file.Replace('/', Path.DirectorySeparatorChar)), Class = file is null ? null : file + (inFile is null ? "" : $":{inFile}"), Function = function, ParameterCount = parameters
    };

    private static RequestView View(params RawStep[] steps) => RequestBuilder.Build("t", steps.ToDictionary(s => s.Id), [])!;

    [Fact]
    public void Explains_the_real_lines_of_a_function()
    {
        var project = Open();
        var file = project.Find("shop/order_service.py")!;
        var function = Assert.Single(file.Code!.Functions);
        Assert.Equal(("create_order", 3, 5, 20), (function.Name, function.ParameterCount, function.Line, function.EndLine));

        var lines = CodeExplainer.Explain(project.ReadTree(file)!, project.ReadLines(file)!, function.Line)[0].Explained;
        Assert.Equal(
        [
            (7, 7, "Finds the first one in stocks in the database, only the ones that match. Keeps the answer as \"stock\"."),
            (8, 9, "If stock is empty, it stops here and says: 404, not found."),
            (10, 14, "If left of stock is less than quantity, it stops here and says: 409, it does not fit with the saved data."),
            (16, 16, "Takes quantity away from left of stock."),
            (17, 17, "Makes a new order and calls it \"order\"."),
            (18, 18, "Adds order to db."),
            (19, 19, "Saves all the changes in the database."),
            (20, 20, "Sends back order.")
        ], lines.Select(l => (l.Line, l.EndLine, l.Text)));
        Assert.Equal("Both changes are saved together.", lines[3].Note);
    }

    [Fact]
    public void Tells_the_rules_of_the_action()
    {
        var project = Open();
        var view = View(Step("1", null, StepKind.Api), Step("2", "1", StepKind.Controller, "main.py", "create_order", 1), Step("3", "2", StepKind.Service, "shop/order_service.py", "create_order", 3));
        Assert.Equal("main.py takes the message and gives the job to order_service.py.", view.Steps[1].Say);

        var overview = new OverviewBuilder(project, new Tools(project)).Build(view);
        Assert.Equal("Checks the stock and saves a new order.", overview.Purpose);
        Assert.Equal(
        [
            "Finds one of the stocks in the database.",
            "Checks if it can go on. If not, it stops and says: \"We do not sell this item.\"",
            "Checks if it can go on. If not, it stops and says: \"There are not enough items left.\"",
            "Takes quantity away from the left.",
            "Adds something new to the database.",
            "Saves this in the database."
        ], overview.Rules.Select(r => r.Text));
    }

    [Fact]
    public void Says_that_a_ready_made_view_is_not_written_here()
    {
        var project = Open();
        var view = new CodeLocator(project).Find(View(Step("1", null, StepKind.Api), Step("2", "1", StepKind.Controller, "shop/views.py", "list", inFile: "OrderViewSet")), "2");
        Assert.True(view.Sure);
        Assert.Equal((3, "list is not written here. It comes ready-made from a library."), (view.Line, view.Note));
    }

    [Theory]
    [InlineData("shop/order_service.py", "order_service.py", "order")]
    [InlineData("services/orders.py", "services/orders.py", "orders")]
    [InlineData("orders/views.py", "orders/views.py", "orders")]
    [InlineData("shop/orders.py:Cart", "Cart", "cart")]
    [InlineData("app/main.py", "app/main.py", null)]
    public void Names_come_from_the_file_or_the_class(string fullName, string shortName, string? area)
    {
        Assert.Equal(shortName, PythonNames.Short(fullName));
        Assert.Equal(area, PythonNames.Area(fullName));
    }

    [Theory]
    [InlineData("get", "shop/views.py:OrderListView", "get the order list")]
    [InlineData("destroy", "shop/views.py:OrderViewSet", "remove the order")]
    [InlineData("post", "shop/views.py:OrderCreateView", "create the order")]
    [InlineData("show_order", "shop/views.py", null)]
    public void The_job_of_a_view_comes_from_its_class(string function, string fullName, string? job) => Assert.Equal(job, PythonNames.ViewJob(function, fullName));

    [Theory]
    [InlineData("history_get", "get the history")]
    [InlineData("history_list", "list the history")]
    [InlineData("order_item_delete", "remove the order item")]
    [InlineData("summary", "get the history summary")]
    public void A_name_can_have_its_verb_at_the_end(string function, string job) => Assert.Equal(job, NameText.MessageJob(function, "history.py", "GET"));

    [Fact]
    public void Lists_the_app_but_not_its_tests()
    {
        Write("tests/app.py", Main);
        Write("requirements.txt", "fastapi");
        var apps = new AppStatus();
        var list = new Backends(Open(), apps, null!).Find();
        var backend = Assert.Single(list.Backends);
        Assert.Equal(("main.py", "http://127.0.0.1:5999", "ready"), (backend.Path, backend.Url, backend.State));
        Assert.Empty(list.OtherLanguages);
    }

    [Fact]
    public void Python_code_with_a_mistake_or_a_virtual_environment_is_left_out()
    {
        Write("broken.py", "def (:");
        Write("myenv/pyvenv.cfg", "");
        Write("myenv/lib.py", "def helper(): return 1");
        var project = Open();
        Assert.Null(project.Find("broken.py")!.Code);
        Assert.Null(project.Find("myenv/lib.py"));
        Assert.NotNull(project.Find("main.py")!.Code);
    }

    [Fact]
    public void A_function_that_ran_often_is_shown_once()
    {
        var view = View(Step("1", null, StepKind.Api), Step("2", "1", StepKind.Controller, "main.py", "create_order", 1),
            Step("3", "2", StepKind.Service, "shop/order_service.py", "create_order", 3), Step("4", "2", StepKind.Service, "shop/order_service.py", "create_order", 3), Step("5", "2", StepKind.Service, "shop/order_service.py", "create_order", 3));
        Assert.Equal(3, view.Steps.Count);
        Assert.Equal("order_service.py", view.Steps[2].Name);
    }
}
