using System.Text.Json;
using Griffy.Domain.Common;

namespace Griffy.Domain.Draw;

public enum DrawStatus
{
    /// <summary>Seed generated, commitment and inputs published; result computed but secret.</summary>
    Committed = 0,

    /// <summary>Seed revealed, result published and applied (official draws). Immutable.</summary>
    Confirmed = 1,

    /// <summary>Discarded before confirmation, with a public reason (stays visible in the public history).</summary>
    Cancelled = 2,

    /// <summary>
    /// Confirmed, then replaced by the organizer before any result (decided on 30/11/2026). Stays public with the
    /// reason (stored in the cancel fields); a new verifiable draw is prepared.
    /// </summary>
    Superseded = 3,
}

/// <summary>
/// One verifiable draw of a division (PRD §7, D7, ADR-003). The result is computed when the draw is prepared,
/// so the presentation only reveals it. Test draws (<see cref="IsTest"/>) are never published nor applied.
/// </summary>
public sealed class SeasonDraw
{
    private static readonly JsonSerializerOptions ResultJson = new(JsonSerializerDefaults.Web);

    private SeasonDraw()
    {
    }

    public Guid Id { get; private set; }

    public Guid SeasonId { get; private set; }

    public Guid DivisionId { get; private set; }

    public bool IsTest { get; private set; }

    /// <summary>DP-23: knockout stage drawn by this draw (2, 3...); null for the first draw of the division.</summary>
    public int? Stage { get; private set; }

    public DrawStatus Status { get; private set; }

    public string Algorithm { get; private set; } = GriffyDraw.Algorithm;

    /// <summary>Canonical JSON published before the draw (hashed as-is by the public verifier).</summary>
    public string InputsCanonical { get; private set; } = string.Empty;

    public string InputsHash { get; private set; } = string.Empty;

    /// <summary>SHA-256 of the seed, published before the draw.</summary>
    public string Commitment { get; private set; } = string.Empty;

    /// <summary>Secret until confirmation; then published so anyone can reproduce the result.</summary>
    public string Seed { get; private set; } = string.Empty;

    public string ResultJsonText { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancelReason { get; private set; }

    public DrawResult Result => JsonSerializer.Deserialize<DrawResult>(ResultJsonText, ResultJson)!;

    public static SeasonDraw Prepare(Guid seasonId, Guid divisionId, bool isTest, DrawInputs inputs, string seedHex, DateTimeOffset now, int? stage = null)
    {
        var canonical = GriffyDraw.Canonicalize(inputs);
        var result = GriffyDraw.Run(canonical, seedHex);
        return new SeasonDraw
        {
            Id = Guid.CreateVersion7(),
            SeasonId = seasonId,
            DivisionId = divisionId,
            IsTest = isTest,
            Status = DrawStatus.Committed,
            Algorithm = GriffyDraw.Algorithm,
            InputsCanonical = canonical,
            InputsHash = GriffyDraw.InputsHash(canonical),
            Commitment = GriffyDraw.Commitment(seedHex),
            Seed = seedHex,
            ResultJsonText = JsonSerializer.Serialize(result, ResultJson),
            CreatedAt = now,
            Stage = stage,
        };
    }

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
        var text = v.Text(reason, "reason", "Motivo público", IsTest ? 0 : 10, 500);
        v.ThrowIfInvalid();
        Status = DrawStatus.Cancelled;
        CancelledAt = now;
        CancelReason = string.IsNullOrEmpty(text) ? null : text;
    }

    public void Supersede(string reason, DateTimeOffset now)
    {
        if (Status != DrawStatus.Confirmed || IsTest)
        {
            throw new DomainValidationException("status", "Só um sorteio oficial confirmado pode ser refeito.");
        }

        var v = new Validator();
        var text = v.Text(reason, "reason", "Motivo público", 10, 500);
        v.ThrowIfInvalid();
        Status = DrawStatus.Superseded;
        CancelledAt = now;
        CancelReason = text;
    }

    private void EnsureCommitted()
    {
        if (Status != DrawStatus.Committed)
        {
            throw new DomainValidationException("status", "Este sorteio já foi confirmado ou cancelado e não pode mais mudar.");
        }
    }
}
