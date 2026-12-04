using System.Text.Json;
using Griffy.Domain.Common;

namespace Griffy.Domain.Draw;

/// <summary>
/// E3 (D20): verifiable distribution of players between the parallel competitions of an event. Same life cycle as
/// <see cref="SeasonDraw"/>: inputs and commitment published on preparation, seed and result published and applied on
/// confirmation (the registrations of each competition), cancellation with a public reason.
/// </summary>
public sealed class EventDistribution
{
    private static readonly JsonSerializerOptions ResultJson = new(JsonSerializerDefaults.Web);

    private EventDistribution()
    {
    }

    public Guid Id { get; private set; }

    public Guid EventId { get; private set; }

    public DrawStatus Status { get; private set; }

    public string Algorithm { get; private set; } = GriffyDistribution.Algorithm;

    public string InputsCanonical { get; private set; } = string.Empty;

    public string InputsHash { get; private set; } = string.Empty;

    public string Commitment { get; private set; } = string.Empty;

    /// <summary>Secret until confirmation.</summary>
    public string Seed { get; private set; } = string.Empty;

    public string ResultJsonText { get; private set; } = string.Empty;

    /// <summary>Platform chosen for each player (registrations need it); never published (the inputs carry the code).</summary>
    public string PlatformsJson { get; private set; } = "{}";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancelReason { get; private set; }

    public DrawResult Result => JsonSerializer.Deserialize<DrawResult>(ResultJsonText, ResultJson)!;

    public DistributionInputs Inputs => GriffyDistribution.ParseInputs(InputsCanonical);

    public IReadOnlyDictionary<Guid, Guid> Platforms => JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(PlatformsJson, ResultJson)!;

    public static EventDistribution Prepare(Guid eventId, DistributionInputs inputs, IReadOnlyDictionary<Guid, Guid> platforms, string seedHex, DateTimeOffset now)
    {
        var canonical = GriffyDistribution.Canonicalize(inputs);
        var result = GriffyDistribution.Run(canonical, seedHex);
        return new EventDistribution
        {
            Id = Guid.CreateVersion7(),
            EventId = eventId,
            Status = DrawStatus.Committed,
            Algorithm = GriffyDistribution.Algorithm,
            InputsCanonical = canonical,
            InputsHash = GriffyDraw.InputsHash(canonical),
            Commitment = GriffyDraw.Commitment(seedHex),
            Seed = seedHex,
            ResultJsonText = JsonSerializer.Serialize(result, ResultJson),
            PlatformsJson = JsonSerializer.Serialize(platforms, ResultJson),
            CreatedAt = now,
        };
    }

    /// <summary>E4: verifiable draw of new clubs for the finalists in a club conflict (same life cycle, published alike).</summary>
    public static EventDistribution PrepareClubDraw(Guid eventId, ClubDrawInputs inputs, string seedHex, DateTimeOffset now)
    {
        var canonical = GriffyClubDraw.Canonicalize(inputs);
        var result = GriffyClubDraw.Run(canonical, seedHex);
        return new EventDistribution
        {
            Id = Guid.CreateVersion7(),
            EventId = eventId,
            Status = DrawStatus.Committed,
            Algorithm = GriffyClubDraw.Algorithm,
            InputsCanonical = canonical,
            InputsHash = GriffyDraw.InputsHash(canonical),
            Commitment = GriffyDraw.Commitment(seedHex),
            Seed = seedHex,
            ResultJsonText = JsonSerializer.Serialize(result, ResultJson),
            CreatedAt = now,
        };
    }

    public bool IsClubDraw => Algorithm == GriffyClubDraw.Algorithm;

    public void Confirm(DateTimeOffset now)
    {
        EnsureCommitted();
        Status = DrawStatus.Confirmed;
        ConfirmedAt = now;
    }

    public void Cancel(string reason, DateTimeOffset now)
    {
        EnsureCommitted();
        var v = new Validator();
        var text = v.Text(reason, "reason", "Motivo público", 10, 500);
        v.ThrowIfInvalid();
        Status = DrawStatus.Cancelled;
        CancelledAt = now;
        CancelReason = text;
    }

    private void EnsureCommitted()
    {
        if (Status != DrawStatus.Committed)
        {
            throw new DomainValidationException("status", "Esta distribuição já foi confirmada ou cancelada e não pode mais mudar.");
        }
    }
}
