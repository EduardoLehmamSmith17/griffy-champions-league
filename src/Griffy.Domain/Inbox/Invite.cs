using Griffy.Domain.Common;

namespace Griffy.Domain.Inbox;

/// <summary>Who the invite is for (ADR-007): the captain completes the team, a player registers himself.</summary>
public enum InviteKind
{
    Captain = 0,
    Player = 1,
}

/// <summary>What a public submission asks for (mirror of packages/contracts submissions.ts).</summary>
public enum SubmissionKind
{
    PlayerRegistration = 0,
    TeamCrest = 1,
}

/// <summary>
/// ADR-007 signed invite link, scoped to one team of one championship. The signature proves the link was made by the
/// organizer; this record (also registered in the inbox Worker) holds what a signature cannot: revocation and the
/// use limit. The token itself is never stored.
/// </summary>
public sealed class Invite
{
    public const int MaxValidityDays = 30;
    public const int MaxUsesLimit = 100;

    private Invite()
    {
    }

    public Guid Id { get; private set; }

    public InviteKind Kind { get; private set; }

    public Guid SeasonId { get; private set; }

    public Guid TeamId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public int MaxUses { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    /// <summary>Submission kinds this invite may send.</summary>
    public bool Allows(SubmissionKind kind) => Kind == InviteKind.Captain || kind == SubmissionKind.PlayerRegistration;

    public static Invite Create(InviteKind kind, Guid seasonId, Guid teamId, int validityHours, int maxUses, DateTimeOffset now)
    {
        var v = new Validator();
        v.Require(Enum.IsDefined(kind), "kind", "Tipo de convite inválido.");
        v.Require(validityHours is >= 1 and <= MaxValidityDays * 24, "validityHours", $"Validade de 1 hora a {MaxValidityDays} dias.");
        v.Require(maxUses is >= 1 and <= MaxUsesLimit, "maxUses", $"Usos de 1 a {MaxUsesLimit}.");
        v.ThrowIfInvalid();
        return new Invite
        {
            Id = Guid.CreateVersion7(),
            Kind = kind,
            SeasonId = seasonId,
            TeamId = teamId,
            CreatedAt = now,
            ExpiresAt = now.AddHours(validityHours),
            MaxUses = maxUses,
        };
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            throw new DomainValidationException("invite", "O convite já foi revogado.");
        }

        RevokedAt = now;
    }
}

public enum InboxStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

/// <summary>
/// A submission pulled from the inbox Worker, already validated a second time on this machine. Private: never part
/// of any public read model. Nothing in it changes the championship until the organizer approves it.
/// </summary>
public sealed class InboxItem
{
    private InboxItem()
    {
    }

    /// <summary>Same id as in the Worker queue (pulling twice never duplicates).</summary>
    public Guid Id { get; private set; }

    public Guid InviteId { get; private set; }

    public SubmissionKind Kind { get; private set; }

    /// <summary>Re-validated JSON payload (texts kept as text).</summary>
    public string Payload { get; private set; } = string.Empty;

    /// <summary>Image already re-encoded locally (WebP, no metadata), for crest submissions.</summary>
    public byte[]? Image { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public DateTimeOffset PulledAt { get; private set; }

    public InboxStatus Status { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public static InboxItem Received(Guid id, Guid inviteId, SubmissionKind kind, string payload, byte[]? image, DateTimeOffset submittedAt, DateTimeOffset now) =>
        new() { Id = id, InviteId = inviteId, Kind = kind, Payload = payload, Image = image, SubmittedAt = submittedAt, PulledAt = now };

    /// <summary>Failed the second validation: kept only as a refused record (no payload, no image).</summary>
    public static InboxItem Refused(Guid id, Guid inviteId, SubmissionKind kind, string reason, DateTimeOffset submittedAt, DateTimeOffset now) =>
        new()
        {
            Id = id,
            InviteId = inviteId,
            Kind = kind,
            Payload = "{}",
            SubmittedAt = submittedAt,
            PulledAt = now,
            Status = InboxStatus.Rejected,
            Reason = reason,
            DecidedAt = now,
        };

    public void Approve(DateTimeOffset now)
    {
        EnsurePending();
        Status = InboxStatus.Approved;
        DecidedAt = now;
        Image = null; // applied: the image now lives as a regular asset
    }

    public void Reject(string reason, DateTimeOffset now)
    {
        EnsurePending();
        var v = new Validator();
        Reason = v.Text(reason, "reason", "Motivo", 3, 300);
        v.ThrowIfInvalid();
        Status = InboxStatus.Rejected;
        DecidedAt = now;
        Image = null;
    }

    private void EnsurePending()
    {
        if (Status != InboxStatus.Pending)
        {
            throw new DomainValidationException("status", "Este envio já foi decidido.");
        }
    }
}
