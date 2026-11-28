using Griffy.Application.Common;
using Griffy.Domain.Announcements;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Announcements;

public sealed record AnnouncementInput(string Title, string Body, DateOnly? ExpiresOn, bool IsDemo);

public sealed record AnnouncementDto(Guid Id, string Title, string Body, DateOnly? ExpiresOn, bool IsDemo, bool IsActive, bool IsArchived, DateTimeOffset CreatedAt);

/// <summary>Organizer notices (PRD §9). Each change is published automatically.</summary>
public sealed class AnnouncementService(IAppDbContext db, TimeProvider clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<IReadOnlyList<AnnouncementDto>> ListAsync(CancellationToken ct) =>
        (await db.Announcements.AsNoTracking().OrderByDescending(a => a.CreatedAt).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<AnnouncementDto> CreateAsync(AnnouncementInput input, CancellationToken ct)
    {
        var a = Announcement.Create(input.Title, input.Body, input.ExpiresOn, input.IsDemo, clock.GetUtcNow());
        db.Announcements.Add(a);
        await db.SaveChangesAsync(ct);
        return ToDto(a);
    }

    public async Task<AnnouncementDto> UpdateAsync(Guid id, AnnouncementInput input, CancellationToken ct)
    {
        var a = await FindAsync(id, ct);
        a.Update(input.Title, input.Body, input.ExpiresOn, input.IsDemo);
        await db.SaveChangesAsync(ct);
        return ToDto(a);
    }

    /// <summary>Soft delete (never erased): leaves the panel and the site.</summary>
    public async Task<AnnouncementDto> ArchiveAsync(Guid id, bool archive, CancellationToken ct)
    {
        var a = await FindAsync(id, ct);
        if (archive)
        {
            a.Archive(clock.GetUtcNow());
        }
        else
        {
            a.Restore();
        }

        await db.SaveChangesAsync(ct);
        return ToDto(a);
    }

    private async Task<Announcement> FindAsync(Guid id, CancellationToken ct) =>
        await db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Aviso não encontrado.");

    private AnnouncementDto ToDto(Announcement a) => new(a.Id, a.Title, a.Body, a.ExpiresOn, a.IsDemo, a.IsActiveOn(Today), a.ArchivedAt is not null, a.CreatedAt);
}
