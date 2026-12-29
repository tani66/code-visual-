using CodeVisual.Connector.Explain;

namespace CodeVisual.Tests;

public class ExplainTests
{
    [Theory]
    [InlineData("UpdateLineAsync", "change the line")]
    [InlineData("GetPDFPagesAsync", "get the PDF pages")]
    [InlineData("AuthorizeWriteAsync", "check if you are allowed to write")]
    [InlineData("Save", "save")]
    [InlineData("Landmarks", "work with landmarks")]
    public void Says_the_job_from_the_name(string function, string job) => Assert.Equal(job, NameText.Job(function));

    [Theory]
    [InlineData("Save", "Shop.OrdersController", "save the orders")]
    [InlineData("SaveOrder", "Shop.OrdersController", "save the order")]
    [InlineData("Release", "Shop.EditLocksController", "free the edit locks")]
    [InlineData("RecordAsync", "Shop.AuditRecorder", "write down the audit")]
    [InlineData("LoginAsync", "Shop.AuthService", "log in")]
    [InlineData("Landmarks", "Shop.LookupsController", "work with landmarks")]
    [InlineData("Save", "Shop.Repository", "save")]
    public void A_name_of_one_word_also_says_what_it_is_about(string function, string name, string job) => Assert.Equal(job, NameText.Job(function, name));

    [Theory]
    [InlineData("Shop.Api.EditLockService", "edit lock")]
    [InlineData("Shop.OrdersController", "orders")]
    [InlineData("Shop.Outer+Repository`1", null)]
    public void Says_the_area_from_the_class(string name, string? area) => Assert.Equal(area, NameText.Area(name));

    [Theory]
    [InlineData("SELECT o.\"Id\" FROM \"Orders\" AS o LEFT JOIN shop.\"Items\" AS i ON i.id = o.id WHERE o.id = @p", "read data from the tables Orders and Items")]
    [InlineData("SELECT count(*) FROM orders", "counted rows in the orders table")]
    [InlineData("SELECT EXISTS (SELECT 1 FROM orders)", "checked if something exists in the orders table")]
    [InlineData("UPDATE \"Stock\" SET n = 1; INSERT INTO \"Log\" (a) VALUES (1); INSERT INTO \"Orders\" (a) VALUES (1);", "changed data in the Stock table and added new data to the tables Log and Orders")]
    [InlineData("DELETE FROM orders WHERE name = 'x; UPDATE other SET a = 1'", "removed data from the orders table")]
    [InlineData("SELECT a FROM t1 JOIN t2 ON 1=1 JOIN t3 ON 1=1 JOIN t4 ON 1=1 JOIN t5 ON 1=1", "read data from the tables t1, t2, t3 and 2 more")]
    [InlineData("PRAGMA journal_mode = 'wal'", null)]
    [InlineData(null, null)]
    public void Says_what_a_database_command_does(string? sql, string? text) => Assert.Equal(text, SqlText.Explain(sql));

    [Fact]
    public void Explains_every_part_of_a_function_in_order()
    {
        var parts = Explain("""
            public async Task<IActionResult> Save(Order order)
            {
                ArgumentNullException.ThrowIfNull(order);
                // An order needs a name.
                if (string.IsNullOrWhiteSpace(order.Name)) return BadRequest();
                var stock = await _db.Stock.Where(s => s.Id == order.Id).FirstOrDefaultAsync().ConfigureAwait(false);
                if (stock is null || !IsFree(stock))
                {
                    _logger.LogWarning("none");
                    throw new OutOfStockException();
                }
                else
                {
                    stock.Count = order.Count;
                }
                foreach (var item in order.Items) await _mails.SendMailAsync(item);
                await _db.SaveChangesAsync();
                return Ok(order);
            }
            """);

        Assert.Equal(
        [
            "0 Makes sure order is there. If it is empty, it stops with an error.",
            "0 If name of order is empty, it stops here and says: 400, the data sent was not valid.",
            "0 Finds the first one in stock in the database, only the ones that match. Keeps the answer as \"stock\".",
            "0 If stock is empty or the check \"is free\" says no, do this:",
            "1 Writes a line in the log.",
            "1 Stops with an error: out of stock.",
            "0 Otherwise, do this:",
            "1 Sets the number of stock to the number of order.",
            "0 For every item in items of order, do this:",
            "1 Asks mails to send the mail.",
            "0 Saves all the changes in the database.",
            "0 Stops here and says: 200, it worked."
        ], parts.Select(p => $"{p.Depth} {p.Text}"));
        Assert.Equal("An order needs a name.", parts[1].Note);
        Assert.Contains("SendMailAsync", parts[9].Calls);
        Assert.DoesNotContain("SendMailAsync", parts[8].Calls);
    }

    [Theory]
    [InlineData("if (!order.IsPaid) return NotFound();", "If is paid of order is no, it stops here and says: 404, not found.")]
    [InlineData("if (!items.Any()) return;", "If there is nothing in items, it stops here, because the job is done.")]
    [InlineData("if (!id.HasValue) return;", "If id is empty, it stops here, because the job is done.")]
    [InlineData("if (order is not { Id: 3 }) return;", "If order is not the right kind, it stops here, because the job is done.")]
    [InlineData("if (sent.Name is not null) order.Name = sent.Name;", "If name of sent is not empty, copies it to name of order.")]
    [InlineData("if (sent.Count.HasValue) { order.Count = sent.Count.Value; }", "If the number of sent is not empty, copies it to the number of order.")]
    [InlineData("var end = DateTime.UtcNow.AddMinutes(limit);", "Adds limit minutes to the time now. Keeps the answer as \"end\".")]
    [InlineData("var (_, first) = pair;", "Takes the parts out of pair.")]
    [InlineData("_orders.Save();", "Asks orders to do the job \"save\".")]
    [InlineData("var total = price * amount;", "Keeps price times amount as \"total\".")]
    [InlineData("var user = Find(id) ?? throw new NoUserException();", "Uses its helper Find. Keeps the answer as \"user\". If there is nothing, it stops with an error: no user.")]
    [InlineData("return Respond(await _orders.GetOrderAsync(id));", "Asks orders to get the order, then gives the answer to Respond. Sends the answer back.")]
    [InlineData("unsafe { }", "Does one more small thing. You can see it in the code.")]
    public void Explains_one_line(string code, string text) =>
        Assert.Equal(text, Explain($"object Run()\n{{\n{code}\n}}")[0].Text);

    [Fact]
    public void Adds_the_helpers_of_the_same_class_and_the_real_worker_first()
    {
        var code = "class A\n{\n  int Save() => Wrap(() => SaveCore());\n  int Wrap(Func<int> f) { return f(); }\n  int SaveCore() { return 1; }\n  int Other() { return 2; }\n}";

        var functions = CodeExplainer.Explain(code.Split('\n'), line: 3);

        Assert.Equal(["Save", "SaveCore", "Wrap"], functions.Select(f => f.Name));
        Assert.Equal(5, functions[1].Lines[0].Number);
    }

    private static IReadOnlyList<ExplainedLine> Explain(string method) =>
        CodeExplainer.Explain($"class A {{\n{method}\n}}".Split('\n'), line: 2)[0].Explained;
}
