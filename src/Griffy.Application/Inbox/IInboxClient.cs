namespace Griffy.Application.Inbox;

/// <summary>Address and pull token of the inbox Worker (user-secrets only): <c>Inbox:BaseUrl</c>, <c>Inbox:PullToken</c>.</summary>
public sealed class InboxOptions
{
    public const string SectionName = "Inbox";

    public string? BaseUrl { get; init; }

    public string? PullToken { get; init; }
}

/// <summary>An invite as registered in the Worker (times in Unix milliseconds).</summary>
public sealed record RemoteInvite(Guid Id, string Kind, Guid SeasonId, Guid TeamId, long ExpiresAt, int MaxUses, long? RevokedAt, long? RegistrationClosesAt = null);

/// <summary>Decision shown to the sender through its own link (status: pending, approved or rejected).</summary>
public sealed record RemoteReceipt(Guid Id, string Status, string? Reason);

/// <summary>A submission waiting in the Worker queue (already validated once there).</summary>
public sealed record RemoteSubmission(Guid Id, Guid InviteId, string Kind, string Payload, bool HasImage, long CreatedAt);

/// <summary>
/// Pull channel to the inbox Worker (ADR-007). Every call is started by this machine (outgoing HTTPS); the Worker
/// never calls the local API.
/// </summary>
public interface IInboxClient
{
    bool IsConfigured { get; }

    Task RegisterInvitesAsync(IReadOnlyList<RemoteInvite> invites, CancellationToken ct);

    Task<IReadOnlyList<RemoteSubmission>> QueueAsync(CancellationToken ct);

    Task<byte[]> ImageAsync(Guid submissionId, CancellationToken ct);

    /// <summary>Sends decisions back so the sender sees them (captain squad status, D15).</summary>
    Task ReportAsync(IReadOnlyList<RemoteReceipt> receipts, CancellationToken ct);

    /// <summary>Confirms the items are stored here: the Worker deletes them (and their images).</summary>
    Task AckAsync(IReadOnlyList<Guid> ids, CancellationToken ct);
}
