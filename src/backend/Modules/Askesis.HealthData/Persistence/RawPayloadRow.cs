using System.Text.Json;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Persistence;

/// <summary>
/// The latest answer of the source for an endpoint and a period, exactly as it came (ADR-0020). It can have personal data,
/// so it stays in this module.
/// </summary>
internal sealed class RawPayloadRow
{
    public required Guid Id { get; init; }

    public required string Source { get; init; }

    public required string Endpoint { get; init; }

    public required LocalDay FirstDay { get; init; }

    public required LocalDay LastDay { get; init; }

    public DateTimeOffset FetchedAt { get; set; }

    public JsonDocument? Json { get; set; }

    public byte[]? File { get; set; }

    public static RawPayloadRow Create(Payload payload, string source, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Source = source,
        Endpoint = payload.Endpoint,
        FirstDay = payload.FirstDay,
        LastDay = payload.LastDay,
    };

    public void Replace(Payload payload, DateTimeOffset now) =>
        (Json, File, FetchedAt) = (payload.Json, payload.File, now);
}
