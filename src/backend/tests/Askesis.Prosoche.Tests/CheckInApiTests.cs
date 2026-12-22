using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Askesis.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Askesis.Prosoche.Tests;

/// <summary>Each test works on its own day, so the tests share one database without touching each other.</summary>
[Trait("Category", "Integration")]
public sealed class CheckInApiTests(AskesisApi api) : IClassFixture<AskesisApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_check_in_is_created_and_read_back()
    {
        using var client = ClientAt("2026-03-01T10:00:00Z");
        var answers = Answers();
        answers["soreness"] = "moderate";
        answers["sorenessAreas"] = new JsonArray("calves", "thighs", "calves");
        answers["symptoms"] = new JsonArray("shortnessOfBreath");

        using var submitted = await SubmitAsync(client, "2026-03-01", answers);
        var read = await ReadAsync(client, "2026-03-01");

        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
        Assert.Equal("/api/checkins/2026-03-01", submitted.Headers.Location?.ToString());
        answers["sorenessAreas"] = new JsonArray("thighs", "calves");
        Assert.True(JsonNode.DeepEquals(answers, read["answers"]), read.ToJsonString());
        Assert.Equal("2026-03-01", (string?)read["day"]);
        Assert.Equal(DateTimeOffset.Parse("2026-03-01T10:00:00Z", null), (DateTimeOffset?)read["updatedAt"]);
    }

    [Fact]
    public async Task A_second_submission_on_the_same_day_edits_the_check_in()
    {
        using var client = ClientAt("2026-03-02T10:00:00Z");
        using var first = await SubmitAsync(client, "2026-03-02", Answers(energy: 5));

        api.Clock.Now = api.Clock.Now.AddHours(8);
        using var second = await SubmitAsync(client, "2026-03-02", Answers(energy: 2));
        var read = await ReadAsync(client, "2026-03-02");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(2, (int?)read["answers"]?["energy"]);
        Assert.Equal(api.Clock.Now, (DateTimeOffset?)read["updatedAt"]);
    }

    [Fact(Timeout = 30_000)]
    public async Task Simultaneous_submissions_create_one_check_in()
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var client = ClientAt("2026-03-03T10:00:00Z");
        await using var database = NpgsqlDataSource.Create(api.ConnectionString);
        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var transaction = await connection.BeginTransactionAsync(cancellation);

        // The lock lets both requests see an empty day and holds their inserts until both are waiting.
        await using var block = new NpgsqlCommand("LOCK TABLE prosoche.check_ins IN SHARE MODE", connection);
        await block.ExecuteNonQueryAsync(cancellation);
        var submissions = Task.WhenAll(
            SubmitAsync(client, "2026-03-03", Answers()), SubmitAsync(client, "2026-03-03", Answers()));
        await using var waiting = database.CreateCommand(
            "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'prosoche.check_ins'::regclass");
        while ((long?)await waiting.ExecuteScalarAsync(cancellation) < 2)
        {
            Assert.False(submissions.IsCompleted, "The requests finished without waiting for the lock.");
            await Task.Delay(20, cancellation);
        }

        await transaction.CommitAsync(cancellation);
        var responses = await submissions;

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Created],
            responses.Select(response => response.StatusCode).Order());
    }

    [Theory]
    [InlineData("2026-03-04", HttpStatusCode.Created)] // 23:30 in São Paulo, already the 5th in UTC
    [InlineData("2026-03-05", HttpStatusCode.Conflict)]
    [InlineData("2026-02-28", HttpStatusCode.Conflict)]
    public async Task Only_the_current_local_day_is_accepted(string day, HttpStatusCode expected)
    {
        using var client = ClientAt("2026-03-05T02:30:00Z");

        using var response = await SubmitAsync(client, day, Answers());

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ "energy": 9 }""", "energy")]
    [InlineData("""{ "pain": "mild", "painAreas": ["chest"] }""", "painAreas")]
    [InlineData("""{ "soreness": "severe" }""", "sorenessAreas")]
    public async Task Invalid_answers_are_rejected_with_a_message_for_the_field(string change, string field)
    {
        using var client = ClientAt("2026-03-06T10:00:00Z");

        using var response = await SubmitAsync(client, "2026-03-06", Answers(change));
        using var read = await client.GetAsync("/api/checkins/2026-03-06", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], (await JsonAsync(response))["errors"]!.AsObject().Select(error => error.Key));
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
    }

    [Theory]
    [InlineData("""{ "symptoms": ["dizziness"] }""")]
    [InlineData("""{ "symptoms": [8] }""")]
    [InlineData("""{ "symptoms": null }""")]
    [InlineData("""{ "energy": "3" }""")]
    public async Task Answers_outside_the_contract_are_rejected(string change)
    {
        using var client = ClientAt("2026-03-07T10:00:00Z");

        using var response = await SubmitAsync(client, "2026-03-07", Answers(change));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("sleepQuality")]
    [InlineData("soreness")]
    [InlineData("symptoms")]
    public async Task Every_question_must_be_answered(string missing)
    {
        using var client = ClientAt("2026-03-08T10:00:00Z");
        var answers = Answers();
        answers.Remove(missing);

        using var response = await SubmitAsync(client, "2026-03-08", answers);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Other_modules_read_the_check_in_through_the_public_interface()
    {
        using var client = ClientAt("2026-03-09T10:00:00Z");
        using var submitted = await SubmitAsync(client, "2026-03-09", Answers(energy: 1));
        using var scope = api.Services.CreateScope();
        var prosoche = scope.ServiceProvider.GetRequiredService<IProsocheModule>();

        var checkIn = await prosoche.GetCheckInAsync(new LocalDay(new DateOnly(2026, 3, 9)), Cancellation);
        var none = await prosoche.GetCheckInAsync(new LocalDay(new DateOnly(2026, 3, 10)), Cancellation);

        Assert.Equal(1, checkIn?.Answers.Energy);
        Assert.Null(none);
    }

    private HttpClient ClientAt(string now)
    {
        api.Clock.Now = DateTimeOffset.Parse(now, null);
        return api.CreateClient();
    }

    private static JsonObject Answers(int energy = 3) => new()
    {
        ["sleepQuality"] = 4,
        ["energy"] = energy,
        ["mood"] = 5,
        ["soreness"] = "none",
        ["sorenessAreas"] = new JsonArray(),
        ["pain"] = "none",
        ["painAreas"] = new JsonArray(),
        ["symptoms"] = new JsonArray(),
    };

    private static JsonObject Answers(string change)
    {
        var answers = Answers();
        foreach (var (field, value) in JsonNode.Parse(change)!.AsObject())
        {
            answers[field] = value?.DeepClone();
        }

        return answers;
    }

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, string day, JsonObject answers) =>
        client.PutAsJsonAsync($"/api/checkins/{day}", answers, Cancellation);

    private static async Task<JsonNode> ReadAsync(HttpClient client, string day)
    {
        using var response = await client.GetAsync($"/api/checkins/{day}", Cancellation);
        response.EnsureSuccessStatusCode();
        return await JsonAsync(response);
    }

    private static async Task<JsonNode> JsonAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonNode>(Cancellation))!;
}
