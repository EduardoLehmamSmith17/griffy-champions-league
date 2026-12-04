using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Participants;

public sealed record PlatformIdentityDto(PlatformIdentityKind Kind, string Value, bool PublicConsent);

public sealed record ParticipantDto(
    Guid Id,
    string DisplayName,
    string? FullName,
    string? PhotoUrl,
    ParticipantStatus Status,
    string? AdminNotes,
    DateOnly RegisteredAt,
    bool IsDemo,
    IReadOnlyList<Guid> PlatformIds,
    IReadOnlyList<PlatformIdentityDto> Identities,
    bool IsArchived);

public sealed record ParticipantInput(
    string DisplayName,
    string? FullName,
    ParticipantStatus Status,
    string? AdminNotes,
    bool IsDemo,
    IReadOnlyList<Guid>? PlatformIds,
    IReadOnlyList<PlatformIdentityDto>? Identities)
{
    public ParticipantData ToData() => new(
        DisplayName, FullName, Status, AdminNotes, IsDemo,
        PlatformIds ?? [],
        (Identities ?? []).Select(i => new PlatformIdentityData(i.Kind, i.Value, i.PublicConsent)).ToList());
}

public sealed class ParticipantService(IAppDbContext db, AssetService assets, TimeProvider clock)
{
    public async Task<IReadOnlyList<ParticipantDto>> ListAsync(CancellationToken ct)
    {
        var participants = await db.Participants.AsNoTracking().OrderBy(p => p.DisplayName).ToListAsync(ct);
        return await ToDtosAsync(participants, ct);
    }

    public async Task<ParticipantDto> GetAsync(Guid id, CancellationToken ct)
    {
        var participant = await db.Participants.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Participante não encontrado.");
        return (await ToDtosAsync([participant], ct))[0];
    }

    public async Task<ParticipantDto> CreateAsync(ParticipantInput input, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), SaoPaulo).DateTime);
        var participant = Participant.Create(input.ToData(), today);
        await ValidateReferencesAsync(participant, ct);
        db.Participants.Add(participant);
        await db.SaveChangesAsync(ct);
        return await GetAsync(participant.Id, ct);
    }

    public async Task<ParticipantDto> UpdateAsync(Guid id, ParticipantInput input, CancellationToken ct)
    {
        var participant = await db.Participants.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Participante não encontrado.");
        participant.Update(input.ToData());
        await ValidateReferencesAsync(participant, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ParticipantDto> UploadPhotoAsync(Guid id, Stream content, CancellationToken ct)
    {
        var participant = await db.Participants.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Participante não encontrado.");
        var asset = await assets.UploadAsync(content, AssetKind.ParticipantPhoto, ct);
        participant.SetPhoto(asset.Id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Soft delete: hidden from every list and registration, kept in history and statistics.</summary>
    public async Task<ParticipantDto> ArchiveAsync(Guid id, bool archive, CancellationToken ct)
    {
        var participant = await db.Participants.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Participante não encontrado.");
        if (archive)
        {
            participant.Archive(clock.GetUtcNow());
        }
        else
        {
            participant.Restore();
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ParticipantDto> RemovePhotoAsync(Guid id, CancellationToken ct)
    {
        var participant = await db.Participants.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Participante não encontrado.");
        participant.SetPhoto(null);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task ValidateReferencesAsync(Participant participant, CancellationToken ct)
    {
        var known = await db.Platforms.Where(p => participant.PlatformIds.Contains(p.Id)).CountAsync(ct);
        if (known != participant.PlatformIds.Count)
        {
            throw new DomainValidationException("platformIds", "Há plataformas inexistentes.");
        }

        var name = participant.DisplayName;
        if (await db.Participants.AnyAsync(p => p.Id != participant.Id && p.DisplayName == name, ct))
        {
            throw new DomainValidationException("displayName", "Já existe um participante com este nome de exibição.");
        }

        await IdentityRules.EnsureUniqueAsync(db, participant, ct);
    }

    private async Task<IReadOnlyList<ParticipantDto>> ToDtosAsync(IReadOnlyList<Participant> participants, CancellationToken ct)
    {
        var photoIds = participants.Where(p => p.PhotoAssetId != null).Select(p => p.PhotoAssetId!.Value).ToList();
        var photos = await db.Assets.AsNoTracking().Where(a => photoIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);
        return participants.Select(p => new ParticipantDto(
            p.Id, p.DisplayName, p.FullName,
            p.PhotoAssetId is { } photoId && photos.TryGetValue(photoId, out var key) ? key : null,
            p.Status, p.AdminNotes, p.RegisteredAt, p.IsDemo, p.PlatformIds,
            p.Identities.Select(i => new PlatformIdentityDto(i.Kind, i.Value, i.PublicConsent)).ToList(),
            p.ArchivedAt is not null)).ToList();
    }

    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
}
