using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Tests;

public class CaptionTests
{
    private static RawStep Step(string id, string? parent, string kind, string? function = null, string? input = null, string? output = null) => new()
    {
        Id = id, ParentId = parent, Kind = kind, Title = id, Start = DateTime.UnixEpoch.AddMilliseconds(int.Parse(id)), DurationMs = 1, Method = "POST", Status = 200,
        Class = function is null ? null : "Shop." + function.Split('.')[0], Function = function?.Split('.')[1], Input = input, Output = output
    };

    private static RequestView Build(params RawStep[] steps) => RequestBuilder.Build("t", steps.ToDictionary(s => s.Id), [])!;

    [Fact]
    public void A_login_is_told_in_short_exact_sentences()
    {
        var request = Build(
            Step("1", null, StepKind.Api),
            Step("2", "1", StepKind.Controller, "AuthController.Login", """{"request":{"Email":"a","Password":"****","Code":null}}""", """{"accessToken":"****","user":{"Name":"a"}}"""),
            Step("3", "2", StepKind.Service, "AuthService.LoginAsync", output: """{"IsSuccess":true,"Value":{"User":"a"}}"""),
            Step("4", "3", StepKind.Database, output: """SELECT a."Id" FROM "APP_USER_MANAGEMENT" AS a WHERE a."Email" = @email LIMIT ?"""),
            Step("5", "3", StepKind.Service, "PasswordEncryptionService.Verify", output: "true"),
            Step("6", "3", StepKind.Database, output: """UPDATE "APP_USER" SET "A" = @p; INSERT INTO "APP_USER_SESSION" ("Id") VALUES (@p); INSERT INTO "APP_AUDIT_TRAIL" ("Id") VALUES (@p)"""));

        Assert.Equal(
        [
            "The page asks the backend: log in. | It sends: email and password.",
            "AuthController takes the message and gives the job to AuthService. | ",
            "AuthService logs you in. | It gives back: user.",
            "AuthService searches \"user management\" by email. | ",
            "PasswordEncryptionService checks the password. | The result: yes.",
            "AuthService saves a change in \"user\" and adds a new row to \"user session\" and \"audit trail\". | "
        ], request.Steps.Select(s => $"{s.Say} | {s.Fact}"));
        Assert.Equal("The page gets the answer: it worked. It gets back: access token and name.", $"{request.AnswerSay} {request.AnswerFact}");
    }

    [Fact]
    public void Says_where_it_went_wrong_only_once()
    {
        var request = Build(
            Step("1", null, StepKind.Api) with { Failed = true, Status = 500 },
            Step("2", "1", StepKind.Controller, "OrdersController.Save") with { Failed = true },
            Step("3", "2", StepKind.Service, "OrderService.Save") with { Failed = true, Reason = "InvalidOperationException: No money" });
        Assert.Equal([null, null, "It went wrong here: No money"], request.Steps.Select(s => s.Fact));
        Assert.Contains("did not work", request.AnswerSay);
        Assert.StartsWith("500 means", request.AnswerFact);
    }

    [Theory]
    [InlineData("change the line", "changes the line")]
    [InlineData("search for the order", "searches for the order")]
    [InlineData("copy the order", "copies the order")]
    [InlineData("pay", "pays")]
    [InlineData("undo the order", "undoes the order")]
    [InlineData("say \"I am still here\"", "says \"I am still here\"")]
    public void Turns_a_job_into_what_it_does(string job, string does) => Assert.Equal(does, Caption.Does(job));

    [Theory]
    [InlineData("SELECT * FROM orders", "reads \"orders\"")]
    [InlineData("SELECT * FROM a_list JOIN b_list JOIN c_list", "reads \"a list\" and 2 more tables")]
    [InlineData("SELECT * FROM OrderLines WHERE Id = @id", "searches \"order lines\" by its id")]
    [InlineData("SELECT * FROM orders WHERE total > @min", "reads \"orders\"")]
    [InlineData("SELECT count(*) FROM AI_PANEL", "counts what is in \"ai panel\"")]
    [InlineData("VACUUM", null)]
    public void Says_what_the_database_does_in_few_words(string sql, string? text) => Assert.Equal(text, SqlText.Short(sql));

    [Theory]
    [InlineData("Summary", "GET", "get the dashboard summary")]
    [InlineData("GetAll", "GET", "get all")]
    [InlineData("Checkout", "POST", "work with checkout")]
    public void A_message_that_only_reads_gets_something(string function, string method, string job) =>
        Assert.Equal(job, NameText.MessageJob(function, "Shop.DashboardController", method));
}
