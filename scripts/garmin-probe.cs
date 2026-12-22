// Asks the Garmin Personal API what it returns for this account, to design the Garmin adapter (ADR-0008).
//
//   GARMIN_API_KEY=$(security find-generic-password -s askesis-garmin-api-key -w) dotnet run scripts/garmin-probe.cs
//
// Add "-- activities" at the end to check only the activity details, or "-- workout" to compare the plan and the sets of
// the latest strength training. Both send fewer requests.
//
// The command reads the key from the macOS Keychain, so it never shows up in the shell history. The report has field
// names, types and counts. It never prints a value, because the values are health data.

#:property PublishAot=false

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// Garmin accepts only TLS 1.3, which .NET does not use on macOS without this switch. Other systems ignore it.
AppContext.SetSwitch("System.Net.Security.UseNetworkFramework", true);

var apiKey = Environment.GetEnvironmentVariable("GARMIN_API_KEY")?.Trim();
if (string.IsNullOrEmpty(apiKey))
{
    Console.Error.WriteLine("Set GARMIN_API_KEY.");
    return 2;
}

// Another address is only for testing the probe, so the key never leaves this machine for anywhere but Garmin.
var baseAddress = new Uri(Environment.GetEnvironmentVariable("GARMIN_BASE_URL") ?? "https://personal.connectapi.garmin.com");
if (baseAddress.Host != "personal.connectapi.garmin.com" && !baseAddress.IsLoopback)
{
    Console.Error.WriteLine("GARMIN_BASE_URL can only be a local address.");
    return 2;
}

using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
{
    BaseAddress = baseAddress,
    Timeout = TimeSpan.FromSeconds(30),
};
var limitHeaders = new SortedSet<string>();
var requests = 0;

try
{
    Console.WriteLine("# Garmin Personal API probe\n\nField names, types and counts only. No values.");
    await AuthenticateAsync();
    switch (args)
    {
        case ["workout"]:
            await ProbeWorkoutAsync();
            break;
        case ["activities"]:
            await ProbeActivityDetailsAsync();
            break;
        default:
            await ProbeAsync();
            await ProbeActivityDetailsAsync();
            break;
    }

    return 0;
}
catch (ProbeStoppedException stopped)
{
    Console.WriteLine($"\n**Stopped:** {stopped.Message}");
    return 1;
}
finally
{
    Console.WriteLine($"\n## Limits\n\nRequests sent: {requests}");
    Console.WriteLine(limitHeaders.Count == 0
        ? "No rate limit headers."
        : string.Join("\n", limitHeaders.Select(header => $"- {header}")));
}

async Task ProbeAsync()
{
    var today = DateOnly.FromDateTime(DateTime.Now);
    var twoWeeksAgo = today.AddDays(-14);
    var yesterday = today.AddDays(-1);

    Console.WriteLine("\n## Fields in the last 14 days");
    foreach (var (name, path) in new[]
    {
        ("Sleep, one day", $"/sleep-service/sleep/dailySleep?date={Iso(yesterday)}"),
        ("Sleep summaries", SleepSummaries(twoWeeksAgo, yesterday)),
        ("HRV", Hrv(twoWeeksAgo, yesterday)),
        ("Stress", Stress(twoWeeksAgo, yesterday)),
        ("Daily summaries", DailySummaries(twoWeeksAgo, yesterday)),
        ("Body Battery", $"/wellness-service/wellness/bodyBattery/reports/daily?startDate={Iso(twoWeeksAgo)}&endDate={Iso(yesterday)}"),
        ("Activities", $"/activitylist-service/activities/search/activities?start=0&limit=20&startDate={Iso(today.AddDays(-90))}&endDate={Iso(today)}"),
    })
    {
        using var answer = await GetAsync(path);
        Console.WriteLine($"\n### {name}\n\n{answer.Summary}");
        PrintFields(answer.Json);
    }

    Console.WriteLine("\n## Is last night already available?\n");
    Console.WriteLine($"Checked at {DateTime.Now:HH:mm}.\n");
    await PrintDaysAsync("Sleep", SleepSummaries(today, today));
    await PrintDaysAsync("HRV", Hrv(today, today));

    Console.WriteLine("\n## History, in weeks of 7 days\n");
    foreach (var daysAgo in new[] { 30, 90, 180, 365, 730 })
    {
        var end = today.AddDays(-daysAgo);
        var start = end.AddDays(-6);
        await PrintDaysAsync($"Sleep, {daysAgo} days ago", SleepSummaries(start, end));
        await PrintDaysAsync($"HRV, {daysAgo} days ago", Hrv(start, end));
        await PrintDaysAsync($"Daily summaries, {daysAgo} days ago", DailySummaries(start, end));
    }

    Console.WriteLine("\n## Longest range in one request\n");
    foreach (var days in new[] { 31, 90, 365 })
    {
        await PrintDaysAsync($"HRV, {days} days", Hrv(yesterday.AddDays(1 - days), yesterday));
    }

    Console.WriteLine("\n## Activity types Garmin supports (a public list, not this account's)\n");
    using var types = await GetAsync("/activity-service/activity/activityTypes/simple");
    Console.WriteLine(types.Json?.RootElement is { ValueKind: JsonValueKind.Array } list
        ? string.Join(", ", list.EnumerateArray().Select(type => $"{Text(type, "key")} ({Text(type, "parent")})"))
        : types.Summary);
}

// The feel and the effort the user reports after a workout exist only in the details of each activity.
async Task ProbeActivityDetailsAsync()
{
    var today = DateOnly.FromDateTime(DateTime.Now);
    using var answer = await GetAsync(
        $"/activitylist-service/activities/search/activities?start=0&limit=50&startDate={Iso(today.AddDays(-90))}&endDate={Iso(today)}");
    var activities = answer.Json?.RootElement is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray().ToList() : [];

    foreach (var (name, isStrength) in new[] { ("strength training", true), ("other activities", false) })
    {
        Console.WriteLine($"\n## Activity details: {name}\n");
        var ids = activities
            .Where(activity => TypeKey(activity).Contains("strength", StringComparison.Ordinal) == isStrength)
            .Select(activity => activity.GetProperty("activityId").GetInt64())
            .Take(5)
            .ToList();
        var fields = new SortedDictionary<string, Field>(StringComparer.Ordinal);
        var feel = new List<double>();
        var effort = new List<double>();
        foreach (var id in ids)
        {
            using var details = await GetAsync($"/activity-service/activity/{id}");
            Console.WriteLine($"- {details.Summary}");
            if (details.Json?.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("summaryDTO", out var summary) && summary.ValueKind == JsonValueKind.Object)
            {
                Collect(summary, "summaryDTO", fields);
                AddNumber(summary, "directWorkoutFeel", feel);
                AddNumber(summary, "directWorkoutRpe", effort);
            }
        }

        Console.WriteLine($"\nFeel: in {feel.Count} of {ids.Count}, {Scale(feel, step: 25)}.");
        Console.WriteLine($"Effort: in {effort.Count} of {ids.Count}, {Scale(effort, step: 10)}.");
        PrintTable(fields);
    }
}

// Compares the workout planned in Garmin Connect with the sets recorded on the watch, for the latest strength training.
async Task ProbeWorkoutAsync()
{
    var today = DateOnly.FromDateTime(DateTime.Now);
    using var answer = await GetAsync(
        $"/activitylist-service/activities/search/activities?start=0&limit=50&startDate={Iso(today.AddDays(-30))}&endDate={Iso(today)}");
    var activities = answer.Json?.RootElement is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray().ToList() : [];
    var latest = activities
        .Where(activity => TypeKey(activity).Contains("strength", StringComparison.Ordinal))
        .OrderByDescending(activity => Text(activity, "startTimeLocal"), StringComparer.Ordinal)
        .FirstOrDefault();
    if (latest.ValueKind == JsonValueKind.Undefined)
    {
        throw new ProbeStoppedException("no strength training in the last 30 days.");
    }

    // Tells a workout that did not arrive from one whose type was changed in Garmin Connect.
    Console.WriteLine($"\nChecked at {DateTime.Now:HH:mm}. Activities from today, of any type: {activities.Count(IsToday)}.");
    Console.WriteLine($"Latest strength training is from today: {(IsToday(latest) ? "yes" : "no")}.");
    var id = latest.GetProperty("activityId").GetInt64();

    using var plan = await GetAsync($"/activity-service/activity/{id}/workouts");
    Console.WriteLine($"\n## Planned workout\n\n{plan.Summary}");
    PrintFields(plan.Json);
    var steps = plan.Json?.RootElement is { ValueKind: JsonValueKind.Array } workouts
        ? workouts.EnumerateArray()
            .Where(workout => workout.TryGetProperty("steps", out var value) && value.ValueKind == JsonValueKind.Array)
            .SelectMany(workout => workout.GetProperty("steps").EnumerateArray())
            .ToList()
        : [];
    Console.WriteLine();
    foreach (var name in new[] { "intensity", "durationType", "targetType" })
    {
        var kinds = steps.Select(step => Text(step, name)).Where(kind => kind is not null && Regex.IsMatch(kind, "^[A-Z_]+$"));
        Console.WriteLine($"- `{name}`: {string.Join(", ", kinds.GroupBy(kind => kind).Select(kind => $"{kind.Key} ({kind.Count()})"))}");
    }

    using var file = await GetAsync($"/download-service/files/activity/{id}");
    Console.WriteLine($"\n## Activity file\n\n{file.Summary}");
    if (!file.IsSuccess)
    {
        return;
    }

    var messages = FitFile.Read(FitFile.Unzip(file.Body))
        ?? throw new ProbeStoppedException("the activity file is not a FIT file this script can read.");
    foreach (var (name, number) in new[] { ("workout", 26), ("workout step", 27), ("exercise title", 264), ("set", 225) })
    {
        Console.WriteLine($"- {name} messages: {messages.Count(message => message.Number == number)}");
    }

    var sets = messages.Where(message => message.Number == FitFile.Set).ToList();
    var active = sets.Where(set => set.Values.GetValueOrDefault(FitFile.SetType) == 1).ToList();
    Console.WriteLine($"\nSets: {active.Count} active and {sets.Count - active.Count} of rest.\n");
    Console.WriteLine("| Field | Active sets | Rest |\n| --- | --- | --- |");
    foreach (var (name, field) in new[] { ("duration", 0), ("repetitions", 3), ("weight", 4), ("exercise", 7), ("planned step", FitFile.PlannedStep) })
    {
        Console.WriteLine($"| {name} | {Filled(active, field)} | {Filled(sets.Except(active).ToList(), field)} |");
    }

    var planned = steps
        .Where(step => Text(step, "exerciseCategory") is not null && Text(step, "intensity") != "REST")
        .Select(step => step.TryGetProperty("stepIndex", out var index) && index.TryGetInt64(out var value) ? value : -1)
        .ToHashSet();
    var done = active.Where(set => set.Values.ContainsKey(FitFile.PlannedStep)).Select(set => set.Values[FitFile.PlannedStep]).ToHashSet();
    Console.WriteLine($"\nPlanned exercises with at least one set: {planned.Count(done.Contains)} of {planned.Count}.");
    Console.WriteLine($"Steps with a set that are not in the plan: {done.Count(step => !planned.Contains(step))}.");

    bool IsToday(JsonElement activity) =>
        Text(activity, "startTimeLocal")?.StartsWith(Iso(today), StringComparison.Ordinal) == true;

    static string Filled(List<FitMessage> sets, int field) => $"{sets.Count(set => set.Values.ContainsKey(field))} of {sets.Count}";
}

async Task AuthenticateAsync()
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "/personalapitoken-service/personal-api/personal-api-key/token");
    request.Headers.TryAddWithoutValidation("Authorization", $"ApiKey {apiKey}");
    using var answer = await SendAsync(request);

    Console.WriteLine($"\n## Token\n\n{answer.Summary}");
    if (!answer.IsSuccess)
    {
        throw new ProbeStoppedException("no access token. Check that the key is complete and has not expired.");
    }

    // The documentation does not say whether the token comes alone, as text, or inside JSON.
    var token = answer.Json?.RootElement switch
    {
        { ValueKind: JsonValueKind.Object } root => Text(root, "access_token") ?? Text(root, "accessToken") ?? Text(root, "token"),
        { ValueKind: JsonValueKind.String } text => text.GetString(),
        null => Encoding.UTF8.GetString(answer.Body).Trim(),
        _ => null,
    };
    if (token is null || !Regex.IsMatch(token, "^[A-Za-z0-9._~+/=-]{20,}$"))
    {
        PrintFields(answer.Json);
        throw new ProbeStoppedException("the key was accepted, but the answer has no token this script recognizes.");
    }

    Console.WriteLine($"\nThe token came as {(answer.Json is null ? "plain text" : $"a JSON {answer.Json.RootElement.ValueKind.ToString().ToLowerInvariant()}")}.");
    if (answer.Json?.RootElement.ValueKind == JsonValueKind.Object)
    {
        PrintFields(answer.Json);
    }

    http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Bearer {token}");
}

async Task<Answer> GetAsync(string path)
{
    await Task.Delay(TimeSpan.FromMilliseconds(baseAddress.IsLoopback ? 0 : 500));
    using var request = new HttpRequestMessage(HttpMethod.Get, path);
    return await SendAsync(request);
}

async Task<Answer> SendAsync(HttpRequestMessage request)
{
    requests++;
    var clock = Stopwatch.StartNew();
    HttpResponseMessage response;
    byte[] body;
    try
    {
        response = await http.SendAsync(request);
        body = await response.Content.ReadAsByteArrayAsync();
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
    {
        throw new ProbeStoppedException($"could not reach {baseAddress.Host}: {exception.GetBaseException().Message}");
    }

    using (response)
    {
        foreach (var header in response.Headers.Where(header =>
            header.Key.Contains("ratelimit", StringComparison.OrdinalIgnoreCase)
            || header.Key.Contains("rate-limit", StringComparison.OrdinalIgnoreCase)
            || header.Key.Equals("Retry-After", StringComparison.OrdinalIgnoreCase)))
        {
            limitHeaders.Add($"{header.Key}: {string.Join(", ", header.Value)}");
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new ProbeStoppedException("Garmin answered with a rate limit (429). Wait before running it again.");
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized && request.Method == HttpMethod.Get)
        {
            throw new ProbeStoppedException("Garmin gave a token but refused it (401) when reading data.");
        }

        return new Answer(
            response.IsSuccessStatusCode,
            $"HTTP {(int)response.StatusCode}, {response.Content.Headers.ContentType?.MediaType ?? "no content type"}, "
                + $"{body.Length / 1024.0:F1} KB, {clock.ElapsedMilliseconds} ms",
            body,
            Parse(body));
    }
}

async Task PrintDaysAsync(string name, string path)
{
    using var answer = await GetAsync(path);
    Console.WriteLine($"- {name}: days with data: {Days(answer.Json)} ({answer.Summary})");
}

// The answers are a list of days, or an object with one list of days in it.
static int Days(JsonDocument? json)
{
    if (json is null)
    {
        return 0;
    }

    var days = json.RootElement.ValueKind == JsonValueKind.Object
        ? json.RootElement.EnumerateObject().Select(field => field.Value)
            .FirstOrDefault(value => value.ValueKind == JsonValueKind.Array)
        : json.RootElement;

    return days.ValueKind == JsonValueKind.Array ? days.GetArrayLength() : 0;
}

static void PrintFields(JsonDocument? json)
{
    if (json is null)
    {
        Console.WriteLine("\nNo JSON body.");
        return;
    }

    var fields = new SortedDictionary<string, Field>(StringComparer.Ordinal);
    Collect(json.RootElement, "", fields);
    PrintTable(fields);
}

static void PrintTable(SortedDictionary<string, Field> fields)
{
    Console.WriteLine("\n| Field | Type | Filled |\n| --- | --- | --- |");
    foreach (var (path, field) in fields)
    {
        Console.WriteLine($"| `{path}` | {string.Join(" or ", field.Types)} | {field.Filled} of {field.Seen} |");
    }
}

static void Collect(JsonElement element, string path, SortedDictionary<string, Field> fields)
{
    if (path.Length > 0)
    {
        if (!fields.TryGetValue(path, out var field))
        {
            fields[path] = field = new Field();
        }

        field.Add(element);
    }

    if (element.ValueKind == JsonValueKind.Object)
    {
        foreach (var property in element.EnumerateObject())
        {
            // A key that is not a plain field name, such as a date, is data.
            var name = Regex.IsMatch(property.Name, "^[A-Za-z_][A-Za-z0-9_]*$") ? property.Name : "{key}";
            Collect(property.Value, path.Length == 0 ? name : $"{path}.{name}", fields);
        }
    }
    else if (element.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in element.EnumerateArray())
        {
            Collect(item, $"{path}[]", fields);
        }
    }
}

static JsonDocument? Parse(byte[] body)
{
    try
    {
        return body.Length == 0 ? null : JsonDocument.Parse(body);
    }
    catch (JsonException)
    {
        return null;
    }
}

static string? Text(JsonElement element, string name) =>
    element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

static string TypeKey(JsonElement activity) =>
    activity.TryGetProperty("activityType", out var type) && type.ValueKind == JsonValueKind.Object
        ? Text(type, "typeKey") ?? ""
        : "";

static void AddNumber(JsonElement element, string name, List<double> numbers)
{
    if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number)
    {
        numbers.Add(value.GetDouble());
    }
}

// Other people's files suggest a scale from 0 to 100 in fixed steps. This checks it without showing the answers.
static string Scale(List<double> numbers, int step) => numbers switch
{
    [] => "no scale to check",
    _ when numbers.All(number => number is >= 0 and <= 100 && number % step == 0) => $"all fit 0 to 100 in steps of {step}",
    _ => $"some do not fit 0 to 100 in steps of {step}",
};

static string Iso(DateOnly day) => day.ToString("O", CultureInfo.InvariantCulture);

static string SleepSummaries(DateOnly start, DateOnly end) =>
    $"/sleep-service/sleep/dailySleepSummariesByDate?startDate={Iso(start)}&endDate={Iso(end)}";

static string Hrv(DateOnly start, DateOnly end) => $"/hrv-service/hrv/daily/{Iso(start)}/{Iso(end)}";

static string Stress(DateOnly start, DateOnly end) =>
    $"/usersummary-service/stats/stress/daily/{Iso(start)}/{Iso(end)}";

static string DailySummaries(DateOnly start, DateOnly end) =>
    $"/usersummary-service/v2/dailysummaries?startDate={Iso(start)}&endDate={Iso(end)}";

internal sealed record Answer(bool IsSuccess, string Summary, byte[] Body, JsonDocument? Json) : IDisposable
{
    public void Dispose() => Json?.Dispose();
}

internal sealed class Field
{
    public SortedSet<string> Types { get; } = [];

    public int Seen { get; private set; }

    public int Filled { get; private set; }

    public void Add(JsonElement value)
    {
        Seen++;
        if (value.ValueKind is JsonValueKind.Null)
        {
            Types.Add("null");
            return;
        }

        Filled++;
        Types.Add(value.ValueKind switch
        {
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Number => value.TryGetInt64(out _) ? "integer" : "decimal",
            _ => value.ValueKind.ToString().ToLowerInvariant(),
        });
    }
}

internal sealed class ProbeStoppedException(string message) : Exception(message);

internal sealed record FitMessage(int Number, IReadOnlyDictionary<int, long> Values);

/// <summary>Reads the integer fields of a FIT file, which is all the sets of a workout use.</summary>
internal static class FitFile
{
    public const int Set = 225;
    public const int SetType = 5;
    public const int PlannedStep = 11;

    public static byte[] Unzip(byte[] body)
    {
        if (body is not [(byte)'P', (byte)'K', ..])
        {
            return body;
        }

        using var archive = new ZipArchive(new MemoryStream(body));
        var entry = archive.Entries.FirstOrDefault(entry => entry.Name.EndsWith(".fit", StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return [];
        }

        using var content = entry.Open();
        using var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy.ToArray();
    }

    public static List<FitMessage>? Read(byte[] file)
    {
        if (file.Length < 14 || !file.AsSpan(8, 4).SequenceEqual(".FIT"u8))
        {
            return null;
        }

        var messages = new List<FitMessage>();
        var definitions = new Dictionary<int, Definition>();
        var position = (int)file[0];
        var end = Math.Min(file.Length, position + BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4)));
        try
        {
            while (position < end)
            {
                var header = file[position++];
                var hasShortTime = (header & 0x80) != 0;
                if (!hasShortTime && (header & 0x40) != 0)
                {
                    definitions[header & 0x0F] = ReadDefinition(file, ref position, hasDeveloperFields: (header & 0x20) != 0);
                    continue;
                }

                var definition = definitions[hasShortTime ? (header >> 5) & 0x03 : header & 0x0F];
                var values = new Dictionary<int, long>();
                foreach (var (number, size, type) in definition.Fields)
                {
                    if (Value(file.AsSpan(position, size), type, definition.IsBigEndian) is { } value)
                    {
                        values[number] = value;
                    }

                    position += size;
                }

                position += definition.DeveloperBytes;
                messages.Add(new FitMessage(definition.Number, values));
            }
        }
        catch (Exception exception) when (exception is IndexOutOfRangeException or ArgumentOutOfRangeException or KeyNotFoundException)
        {
            return null;
        }

        return messages;
    }

    private static Definition ReadDefinition(byte[] file, ref int position, bool hasDeveloperFields)
    {
        var isBigEndian = file[position + 1] == 1;
        var number = file.AsSpan(position + 2, 2);
        var fields = new (int Number, int Size, int Type)[file[position + 4]];
        position += 5;
        for (var i = 0; i < fields.Length; i++, position += 3)
        {
            fields[i] = (file[position], file[position + 1], file[position + 2] & 0x1F);
        }

        var developerBytes = 0;
        if (hasDeveloperFields)
        {
            var count = file[position++];
            for (var i = 0; i < count; i++, position += 3)
            {
                developerBytes += file[position + 1];
            }
        }

        return new Definition(
            isBigEndian ? BinaryPrimitives.ReadUInt16BigEndian(number) : BinaryPrimitives.ReadUInt16LittleEndian(number),
            isBigEndian,
            fields,
            developerBytes);
    }

    // The first integer of the field, or null when it is empty (the highest value of its type) or not an integer.
    private static long? Value(ReadOnlySpan<byte> bytes, int type, bool isBigEndian)
    {
        var (size, empty) = type switch
        {
            0 or 2 => (1, 0xFFL),
            1 => (1, 0x7FL),
            3 => (2, 0x7FFFL),
            4 => (2, 0xFFFFL),
            5 => (4, 0x7FFFFFFFL),
            6 => (4, 0xFFFFFFFFL),
            10 => (1, 0L),
            11 => (2, 0L),
            12 => (4, 0L),
            _ => (0, 0L),
        };
        if (size == 0 || bytes.Length < size)
        {
            return null;
        }

        long value = 0;
        for (var i = 0; i < size; i++)
        {
            value = (value << 8) | bytes[isBigEndian ? i : size - 1 - i];
        }

        return value == empty ? null : value;
    }

    private sealed record Definition(int Number, bool IsBigEndian, (int Number, int Size, int Type)[] Fields, int DeveloperBytes);
}
