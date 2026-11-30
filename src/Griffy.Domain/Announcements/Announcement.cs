using Griffy.Domain.Common;

namespace Griffy.Domain.Announcements;

/// <summary>
/// Organizer notice shown on the dashboard (admin and public site). Plain text only; it stops being shown after
/// <see cref="ExpiresOn"/> (inclusive). Demo notices are never published.
/// </summary>
public sealed class Announcement
{
    private Announcement()
    {
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public DateOnly? ExpiresOn { get; private set; }

    public bool IsDemo { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Soft delete: archived notices leave the panel and the site, never erased.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    public static Announcement Create(string title, string body, DateOnly? expiresOn, bool isDemo, DateTimeOffset now)
    {
        var a = new Announcement { Id = Guid.CreateVersion7(), CreatedAt = now };
        a.Update(title, body, expiresOn, isDemo);
        return a;
    }

    public void Update(string title, string body, DateOnly? expiresOn, bool isDemo)
    {
        var v = new Validator();
        var t = v.Text(title, "title", "Título", 3, 80);
        var b = v.MultilineText(body, "body", "Texto", 1, 500);
        v.ThrowIfInvalid();
        Title = t;
        Body = b;
        ExpiresOn = expiresOn;
        IsDemo = isDemo;
    }

    public bool IsActiveOn(DateOnly today) => ArchivedAt is null && (ExpiresOn is null || ExpiresOn >= today);
}
