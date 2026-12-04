using Griffy.Domain.Common;

namespace Griffy.Domain.Inbox;

/// <summary>
/// Who the invite is for (ADR-007, D15, D18): the captain completes the Clubs team, a player registers himself, a
/// competitor (1x1 or Ultimate Team participant) sends check-in and results.
/// </summary>
public enum InviteKind
{
    Captain = 0,
    Player = 1,
    Competitor = 2,
}

/// <summary>What a public submission asks for (mirror of packages/contracts submissions.ts).</summary>
public enum SubmissionKind
{
    PlayerRegistration = 0,
    TeamCrest = 1,
    TeamProfile = 2,
    CheckIn = 3,
    MatchResult = 4,

    /// <summary>Players link created by a captain in the Worker (imported as a derived invite).</summary>
    PlayerInvite = 5,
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

    /// <summary>Competitor in scope: the team (Clubs) or the participant (1x1 and Ultimate Team).</summary>
    public Guid TeamId { get; private set; }

    /// <summary>Captain invite a players link was created from (valid only while the parent is).</summary>
    public Guid? ParentId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public int MaxUses { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    /// <summary>Submission kinds this invite may send.</summary>
    public bool Allows(SubmissionKind kind) => Kind switch
    {
        InviteKind.Captain => true,
        InviteKind.Player => kind == SubmissionKind.PlayerRegistration,
        InviteKind.Competitor => kind is SubmissionKind.CheckIn or SubmissionKind.MatchResult,
        _ => false,
    };

    /// <summary>Players link a captain created in the Worker: same scope, never longer than the captain invite.</summary>
    public static Invite Derived(Guid id, Invite parent, DateTimeOffset expiresAt, int maxUses, DateTimeOffset now)
    {
        var v = new Validator();
        v.Require(parent.Kind == InviteKind.Captain, "invite", "Só o convite do capitão gera link de jogadores.");
        v.Require(parent.IsActive(now), "invite", "Convite do capitão revogado ou vencido.");
        v.Require(expiresAt <= parent.ExpiresAt, "expiresAt", "O link de jogadores não pode durar mais que o do capitão.");
        v.Require(maxUses is >= 1 and <= MaxUsesLimit, "maxUses", $"Usos de 1 a {MaxUsesLimit}.");
        v.ThrowIfInvalid();
        return new Invite
        {
            Id = id,
            Kind = InviteKind.Player,
            SeasonId = parent.SeasonId,
            TeamId = parent.TeamId,
            ParentId = parent.Id,
            CreatedAt = now,
            ExpiresAt = expiresAt,
            MaxUses = maxUses,
        };
    }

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

    /// <summary>Match of a check-in or result.</summary>
    public Guid? MatchId { get; private set; }

    /// <summary>True when the system applied it without the organizer (check-in, players link, agreeing results).</summary>
    public bool Automatic { get; private set; }

    /// <summary>When the decision was sent back to the Worker (what the sender sees); null while not reported.</summary>
    public DateTimeOffset? ReportedAt { get; private set; }

    public static InboxItem Received(Guid id, Guid inviteId, SubmissionKind kind, string payload, byte[]? image, DateTimeOffset submittedAt, DateTimeOffset now, Guid? matchId = null) =>
        new() { Id = id, InviteId = inviteId, Kind = kind, Payload = payload, Image = image, SubmittedAt = submittedAt, PulledAt = now, MatchId = matchId };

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
        ReportedAt = null;
    }

    /// <summary>Applied by a rule the organizer chose (D18), with the reason shown in the queue.</summary>
    public void ApproveAutomatically(string note, DateTimeOffset now)
    {
        Approve(now);
        Automatic = true;
        Reason = note;
    }

    public void MarkReported(DateTimeOffset now) => ReportedAt = now;

    /// <summary>E8 (LGPD retention): the private image of a decided submission is dropped; the decision stays.</summary>
    public bool DropImage()
    {
        if (Image is null || Status == InboxStatus.Pending)
        {
            return false;
        }

        Image = null;
        return true;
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
        ReportedAt = null;
    }

    private void EnsurePending()
    {
        if (Status != InboxStatus.Pending)
        {
            throw new DomainValidationException("status", "Este envio já foi decidido.");
        }
    }
}

/// <summary>D18: a competitor said "present" for a match inside the check-in window (informs the pending walkover).</summary>
public sealed class MatchCheckIn
{
    private MatchCheckIn()
    {
    }

    public Guid Id { get; private set; }

    public Guid MatchId { get; private set; }

    /// <summary>Team (Clubs) or participant that checked in.</summary>
    public Guid CompetitorId { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static MatchCheckIn Create(Guid matchId, Guid competitorId, DateTimeOffset at) =>
        new() { Id = Guid.CreateVersion7(), MatchId = matchId, CompetitorId = competitorId, At = at };
}
