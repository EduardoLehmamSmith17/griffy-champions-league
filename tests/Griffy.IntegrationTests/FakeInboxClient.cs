using Griffy.Application.Inbox;

namespace Griffy.IntegrationTests;

/// <summary>In-memory inbox Worker: what the local API registers, the queue it pulls and what it acknowledges.</summary>
public sealed class FakeInboxClient : IInboxClient
{
    private readonly Lock _gate = new();

    public List<RemoteInvite> Registered { get; } = [];

    public List<RemoteSubmission> Queue { get; } = [];

    public Dictionary<Guid, byte[]> Images { get; } = [];

    public List<Guid> Acked { get; } = [];

    public List<RemoteReceipt> Reported { get; } = [];

    public bool IsConfigured => true;

    public Task RegisterInvitesAsync(IReadOnlyList<RemoteInvite> invites, CancellationToken ct)
    {
        lock (_gate)
        {
            Registered.AddRange(invites);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RemoteSubmission>> QueueAsync(CancellationToken ct)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<RemoteSubmission>>([.. Queue]);
        }
    }

    public Task<byte[]> ImageAsync(Guid submissionId, CancellationToken ct)
    {
        lock (_gate)
        {
            return Task.FromResult(Images[submissionId]);
        }
    }

    public Task ReportAsync(IReadOnlyList<RemoteReceipt> receipts, CancellationToken ct)
    {
        lock (_gate)
        {
            Reported.AddRange(receipts);
        }

        return Task.CompletedTask;
    }

    public Task AckAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        lock (_gate)
        {
            Acked.AddRange(ids);
            Queue.RemoveAll(q => ids.Contains(q.Id));
        }

        return Task.CompletedTask;
    }
}
