using System.Text.Json;
using Askesis.HealthData.Sources;
using Askesis.SharedKernel;

namespace Askesis.HealthData.Persistence;

/// <summary>An answer kept exactly as the source gave it. It can have personal data, so it stays in this module.</summary>
internal sealed class RawPayloadRow
{
    public required Guid Id { get; init; }

    public required string Source { get; init; }

    public required string Endpoint { get; init; }

    public required LocalDay FirstDay { get; init; }

    public required LocalDay LastDay { get; init; }

    public required DateTimeOffset FetchedAt { get; init; }

    public JsonDocument? Json { get; init; }

    public byte[]? File { get; init; }

    public static RawPayloadRow Create(Payload payload, string source, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Source = source,
        Endpoint = payload.Endpoint,
        FirstDay = payload.FirstDay,
        LastDay = payload.LastDay,
        FetchedAt = now,
        Json = payload.Json,
        File = payload.File,
    };
}
