using Griffy.Domain.Common;

namespace Griffy.Domain.Matches;

/// <summary>
/// Points removed from a player's table (decided on 30/11/2026: a fixed result costs 3 points to each player, on top
/// of the double defeat). Always public with the reason; revoked (never deleted) when the punished result changes.
/// </summary>
public sealed class PointPenalty
{
    public const int CollusionPoints = 3;

    private PointPenalty()
    {
    }

    public Guid Id { get; private set; }

    public Guid SeasonId { get; private set; }

    public Guid DivisionId { get; private set; }

    public Guid ParticipantId { get; private set; }

    public Guid? MatchId { get; private set; }

    public int Points { get; private set; }

    public string PublicReason { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive => RevokedAt is null;

    public static PointPenalty Create(Guid seasonId, Guid divisionId, Guid participantId, Guid? matchId, int points, string publicReason, DateTimeOffset now)
    {
        var v = new Validator();
        var reason = v.Text(publicReason, "publicReason", "Motivo público", 5, 500);
        v.Require(points is >= 1 and <= 99, "points", "Informe de 1 a 99 pontos.");
        v.ThrowIfInvalid();
        return new PointPenalty
        {
            Id = Guid.CreateVersion7(),
            SeasonId = seasonId,
            DivisionId = divisionId,
            ParticipantId = participantId,
            MatchId = matchId,
            Points = points,
            PublicReason = reason,
            CreatedAt = now,
        };
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
