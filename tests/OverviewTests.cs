using CodeVisual.Connector.Code;
using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Tests;

public sealed class OverviewTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("code-visual-overview").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private const string Code = """
        namespace Shop;
        public class OrdersController
        {
            /// <summary>Edit was clicked: a <see cref="Paid"/> order becomes Draft.</summary>
            public Task<IActionResult> Edit(int id) => Respond(await _orders.EditAsync(id));
        }
        public interface IOrders { /// <summary>Cancels it.</summary>
            Task<Result> CancelAsync(int id); }
        public class Orders(Db _db, IAudit _audit) : IOrders
        {
            public async Task<Result<Order>> EditAsync(int id)
            {
                var row = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id);
                if (row is null) return Error.NotFound("Order", id);
                if (row.Status == Done) return Error.Conflict("done", "A finished order cannot be edited.");
                if (Tokens.ToToken(row.Status) is "Paid" or "Sent")
                {
                    row.Status = "Draft";
                    row.UpdatedAt = DateTime.UtcNow;
                    var entry = new Entry($"Order {id} was opened for editing");
                    await _audit.RecordAsync(entry);
                    await _db.SaveChangesAsync();
                }
                return Result.Success(row);
            }
            public Task<Result> CancelAsync(int id) => CancelCoreAsync(id);
            private Task<Result> CancelCoreAsync(int id) => _strategy.ExecuteAsync(async () =>
            {
                await using var all = await _db.Database.BeginTransactionAsync();
                foreach (var line in lines) { _db.Lines.Remove(line); }
                await _db.SaveChangesAsync();
                return Result.Success();
            });
        }
        """;

    private static RawStep Step(string id, string? parent, string kind, string? name = null, string? output = null, bool failed = false) => new()
    {
        Id = id, ParentId = parent, Kind = kind, Title = id, Start = DateTime.UnixEpoch.AddMilliseconds(int.Parse(id)), DurationMs = 1, Method = "POST", Status = failed ? 409 : 200, Failed = failed,
        Class = name is null ? null : "Shop." + name.Split('.')[0], Function = name?.Split('.')[1], ParameterCount = 1, Output = output
    };

    private Overview Build(params RawStep[] steps)
    {
        File.WriteAllText(Path.Combine(_folder, "Shop.cs"), Code);
        var project = new ProjectFolder();
        Assert.Null(project.Choose(_folder));
        return new OverviewBuilder(project, new Tools(project)).Build(RequestBuilder.Build("t", steps.ToDictionary(s => s.Id), [])!);
    }

    private static IEnumerable<string> Lines(IReadOnlyList<Rule> rules, string pad = "") =>
        rules.SelectMany(r => new[] { $"{pad}{r.Text}{(r.ThisTime is null ? "" : $" [{r.ThisTime}]")}" }.Concat(Lines(r.Inside, pad + "  ")));

    [Fact]
    public void Tells_the_rules_and_why_nothing_changed_this_time()
    {
        var view = Build(Step("1", null, StepKind.Api), Step("2", "1", StepKind.Controller, "OrdersController.Edit"),
            Step("3", "2", StepKind.Service, "Orders.EditAsync", """{"IsSuccess":true,"Value":{"Status":"New"}}"""), Step("4", "3", StepKind.Database, output: "SELECT * FROM orders"));

        Assert.Equal("Edit was clicked: a paid order becomes Draft.", view.Purpose);
        Assert.Equal(
        [
            "Finds one of the orders in the database.",
            "Checks if what was asked for exists. If not, it stops: not found. [Fine this time.]",
            "Checks if it can go on. If not, it stops and says: \"A finished order cannot be edited.\" [Fine this time.]",
            "Only if the status is \"Paid\" or \"Sent\": [Not this time. The status is \"New\".]",
            "  Changes the status to \"Draft\".",
            "  Asks \"audit\" to write down: \"Order ... was opened for editing\".",
            "  Saves this in the database."
        ], Lines(view.Rules));
        Assert.Equal(["It read from the database once.", "Nothing was saved or changed.", "It worked."], view.ThisTime);
    }

    [Fact]
    public void Does_not_call_a_check_fine_when_the_action_failed()
    {
        var view = Build(Step("1", null, StepKind.Api, failed: true), Step("2", "1", StepKind.Controller, "OrdersController.Edit", failed: true) with { Reason = "The controller returned 409 itself" },
            Step("3", "2", StepKind.Service, "Orders.EditAsync", """{"IsSuccess":false}"""));
        Assert.DoesNotContain(Lines(view.Rules), l => l.Contains("this time"));
        Assert.Contains("went wrong", view.ThisTime[^1]);
    }

    [Fact]
    public void Follows_the_function_that_does_the_real_work()
    {
        var view = Build(Step("1", null, StepKind.Api), Step("2", "1", StepKind.Controller, "Orders.CancelAsync"), Step("3", "2", StepKind.Database, output: "DELETE FROM order_lines WHERE id = @p"));
        Assert.Equal("Cancels it.", view.Purpose);
        Assert.Equal(["Starts a group of changes. Either all of them are saved, or none.", "For every one of lines:", "  Removes something from lines.", "Saves this in the database."], Lines(view.Rules));
        Assert.Equal(["It removed something from \"order lines\".", "It worked."], view.ThisTime);
    }
}
