using Griffy.Domain.Common;

namespace Griffy.Domain.Competition;

public enum FinalDecisionKind
{
    /// <summary>A qualified player declined (or could not take) the slot; it passes to the next (DP-38).</summary>
    Decline = 0,

    /// <summary>Winner of the qualifier match between players nothing else separated.</summary>
    PlayoffWinner = 1,
}

/// <summary>E4: an organizer decision about the slots of a final, always with a public note. Revoked, never deleted.</summary>
public sealed class FinalDecision
{
    private FinalDecision()
    {
    }

    public Guid Id { get; private set; }

    public Guid FinalSeasonId { get; private set; }

    public FinalDecisionKind Kind { get; private set; }

    /// <summary>The player who declined, or the winner of the qualifier match.</summary>
    public Guid ParticipantId { get; private set; }

    /// <summary>Qualifier match: everyone who was tied (the winner included).</summary>
    public IReadOnlyList<Guid> Tied { get; private set; } = [];

    public string PublicNote { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive => RevokedAt is null;

    public static FinalDecision Decline(Guid finalId, Guid participantId, string note, DateTimeOffset now) =>
        Create(finalId, FinalDecisionKind.Decline, participantId, [], note, now);

    public static FinalDecision Playoff(Guid finalId, IReadOnlyList<Guid> tied, Guid winner, string note, DateTimeOffset now)
    {
        var v = new Validator();
        v.Require(tied.Count >= 2 && tied.Distinct().Count() == tied.Count && tied.Contains(winner), "winner", "O vencedor precisa ser um dos empatados.");
        v.ThrowIfInvalid();
        return Create(finalId, FinalDecisionKind.PlayoffWinner, winner, tied, note, now);
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;

    private static FinalDecision Create(Guid finalId, FinalDecisionKind kind, Guid participantId, IReadOnlyList<Guid> tied, string note, DateTimeOffset now)
    {
        var v = new Validator();
        var text = v.Text(note, "publicNote", "Registro público", 5, 300);
        v.ThrowIfInvalid();
        return new FinalDecision
        {
            Id = Guid.CreateVersion7(),
            FinalSeasonId = finalId,
            Kind = kind,
            ParticipantId = participantId,
            Tied = [.. tied],
            PublicNote = text,
            CreatedAt = now,
        };
    }
}
