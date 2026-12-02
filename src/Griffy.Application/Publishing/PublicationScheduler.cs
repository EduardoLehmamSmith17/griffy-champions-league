using System.Threading.Channels;

namespace Griffy.Application.Publishing;

/// <summary>State of the automatic publication, shown by the admin.</summary>
public sealed record PublicationStatus(string State, DateTimeOffset? LastPublishedAt, DateTimeOffset? LastFailedAt);

/// <summary>
/// Automatic publication after a change (D2) without making the organizer wait: the save answers at once and a
/// background worker publishes. Requests made while a publication is pending are merged into one.
/// </summary>
public sealed class PublicationScheduler
{
    private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = true,
    });

    private int _pending;

    public DateTimeOffset? LastPublishedAt { get; private set; }

    public DateTimeOffset? LastFailedAt { get; private set; }

    public ChannelReader<bool> Requests => _requests.Reader;

    public void Request()
    {
        Interlocked.Exchange(ref _pending, 1);
        _requests.Writer.TryWrite(true);
    }

    /// <summary>Called by the worker right before it reads the database, so later changes trigger a new run.</summary>
    public void Started() => Interlocked.Exchange(ref _pending, 0);

    public void Succeeded(DateTimeOffset at)
    {
        LastPublishedAt = at;
        LastFailedAt = null;
    }

    public void Failed(DateTimeOffset at) => LastFailedAt = at;

    public PublicationStatus Status() => new(
        Volatile.Read(ref _pending) == 1 ? "pending" : LastFailedAt is not null ? "failed" : "ok",
        LastPublishedAt,
        LastFailedAt);
}
