using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Web;

namespace Askesis.HealthData.Tests.Garmin;

/// <summary>Answers like the Garmin Personal API, with the field names a real key showed.</summary>
internal sealed class FakeGarmin : HttpMessageHandler
{
    public const string OwnerName = "Jane Doe";

    private int _tokens;

    public SortedDictionary<DateOnly, JsonObject> Sleep { get; } = [];

    public SortedDictionary<DateOnly, JsonObject> Hrv { get; } = [];

    public SortedDictionary<DateOnly, JsonObject> DailySummaries { get; } = [];

    public List<GarminActivity> Activities { get; } = [];

    /// <summary>The path and query of every request, without the ones for a token.</summary>
    public List<string> Requests { get; } = [];

    /// <summary>The credentials of every request, by path.</summary>
    public List<(string Path, string Authorization)> Credentials { get; } = [];

    /// <summary>Answers in place of Garmin when it does not return null.</summary>
    public Func<string, HttpResponseMessage?> Interrupt { get; set; } = _ => null;

    public void AddDay(DateOnly day)
    {
        Sleep[day] = new() { ["sleepTimeSeconds"] = 27000, ["sleepScores"] = new JsonObject { ["overall"] = Value(81) } };
        Hrv[day] = new() { ["lastNightAvg"] = 58, ["baseline"] = null };
        DailySummaries[day] = new()
        {
            ["heartRate"] = new JsonObject { ["minValue"] = 46, ["maxValue"] = 160, ["restingValue"] = 51 },
            ["stress"] = new JsonObject { ["avgLevel"] = 27 },
            ["bodyBattery"] = new JsonObject { ["minValue"] = 20, ["maxValue"] = 88 },
        };
    }

    public static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!;
        Assert.Equal("personal.connectapi.garmin.com", address.Host);
        Credentials.Add((address.AbsolutePath, request.Headers.Authorization!.ToString()));
        if (request.Method != HttpMethod.Post)
        {
            Requests.Add(address.PathAndQuery);
        }

        return Task.FromResult(Interrupt(address.PathAndQuery) ?? Answer(address));
    }

    private HttpResponseMessage Answer(Uri address)
    {
        var query = HttpUtility.ParseQueryString(address.Query);
        DateOnly Parameter(string name) => DateOnly.ParseExact(query[name]!, "O", CultureInfo.InvariantCulture);
        var path = address.AbsolutePath.Trim('/').Split('/');

        switch (path)
        {
            case ["personalapitoken-service", "personal-api", "personal-api-key", "token"]:
                return new(HttpStatusCode.OK) { Content = new StringContent($"token-{++_tokens}") };
            case ["sleep-service", "sleep", "dailySleepSummariesByDate"]:
                return Json(Days(Sleep, Parameter("startDate"), Parameter("endDate")));
            case ["hrv-service", "hrv", "daily", var first, var last]:
                var nights = Days(
                    Hrv,
                    DateOnly.ParseExact(first, "O", CultureInfo.InvariantCulture),
                    DateOnly.ParseExact(last, "O", CultureInfo.InvariantCulture));
                return nights.Count == 0
                    ? Status(HttpStatusCode.NoContent)
                    : Json(new JsonObject { ["userProfilePk"] = 1, ["hrvSummaries"] = nights });
            case ["usersummary-service", "v2", "dailysummaries"]:
                return Json(new JsonObject
                {
                    ["data"] = Days(DailySummaries, Parameter("startDate"), Parameter("endDate")),
                });
            case ["activitylist-service", "activities", "search", "activities"]:
                return Json(new JsonArray([.. Activities
                    .Where(activity => activity.Day >= Parameter("startDate") && activity.Day <= Parameter("endDate"))
                    .OrderByDescending(activity => activity.StartUtc)
                    .Skip(int.Parse(query["start"]!, CultureInfo.InvariantCulture))
                    .Take(int.Parse(query["limit"]!, CultureInfo.InvariantCulture))
                    .Select(activity => activity.Summary)]));
            case ["activity-service", "activity", var id]:
                return Json(Find(id)?.Details);
            case ["activity-service", "activity", var id, "workouts"]:
                return Json(Find(id)?.Plan is { } plan ? new JsonArray(plan.DeepClone()) : null);
            case ["download-service", "files", "activity", var id]:
                return Find(id)?.File is { } file
                    ? new(HttpStatusCode.OK) { Content = new ByteArrayContent(file) }
                    : Status(HttpStatusCode.NotFound);
            default:
                throw new InvalidOperationException($"Unexpected request: {address}");
        }
    }

    private GarminActivity? Find(string id) =>
        Activities.SingleOrDefault(activity => activity.Id.ToString(CultureInfo.InvariantCulture) == id);

    private static JsonArray Days(SortedDictionary<DateOnly, JsonObject> days, DateOnly first, DateOnly last) =>
        new([.. days.Where(day => day.Key >= first && day.Key <= last).Select(day =>
        {
            var copy = day.Value.DeepClone().AsObject();
            copy.TryAdd("calendarDate", day.Key.ToString("O", CultureInfo.InvariantCulture));
            return copy;
        })]);

    private static JsonObject Value(int value) => new() { ["value"] = value };

    private static HttpResponseMessage Json(JsonNode? body) => body is null
        ? Status(HttpStatusCode.NotFound)
        : new(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
}

/// <param name="Id">Garmin's own ID.</param>
/// <param name="StartUtc">When it started, in UTC.</param>
/// <param name="Type">Garmin's type.</param>
internal sealed record GarminActivity(long Id, DateTime StartUtc, string Type = "running")
{
    public int? Effort { get; init; }

    public int? Feel { get; init; }

    public JsonObject? Plan { get; init; }

    public byte[]? File { get; init; }

    public DateOnly Day => DateOnly.FromDateTime(StartUtc.AddHours(-3));

    public JsonObject Summary => new()
    {
        ["activityId"] = Id,
        ["activityName"] = "Morning in the park",
        ["ownerFullName"] = FakeGarmin.OwnerName,
        ["activityType"] = new JsonObject { ["typeKey"] = Type },
        ["startTimeGMT"] = StartUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        ["duration"] = 2700.5,
        ["averageHR"] = 141.0,
        ["maxHR"] = 172.0,
        ["hrTimeInZone_1"] = 100.0,
        ["hrTimeInZone_2"] = 200.0,
        ["hrTimeInZone_3"] = 300.0,
        ["hrTimeInZone_4"] = 400.0,
        ["hrTimeInZone_5"] = 500.25,
    };

    public JsonObject Details
    {
        get
        {
            var summary = new JsonObject { ["averageHR"] = 141.0 };
            if (Effort is { } effort)
            {
                summary["directWorkoutRpe"] = effort;
            }

            if (Feel is { } feel)
            {
                summary["directWorkoutFeel"] = feel;
            }

            return new() { ["activityId"] = Id, ["summaryDTO"] = summary };
        }
    }
}
