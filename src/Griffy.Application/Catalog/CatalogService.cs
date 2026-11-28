using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Domain.Assets;
using Griffy.Domain.Catalog;
using Griffy.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Catalog;

public sealed class CatalogService(IAppDbContext db, AssetService assets)
{
    // ---------- Platforms ----------

    public async Task<IReadOnlyList<PlatformDto>> ListPlatformsAsync(CancellationToken ct) =>
        await db.Platforms.AsNoTracking().OrderBy(p => p.Name)
            .Select(p => new PlatformDto(p.Id, p.Code, p.Name, p.IsActive)).ToListAsync(ct);

    public async Task<PlatformDto> CreatePlatformAsync(PlatformInput input, CancellationToken ct)
    {
        var platform = Platform.Create(input.Code, input.Name);
        await EnsureUniquePlatformCodeAsync(platform.Code, null, ct);
        db.Platforms.Add(platform);
        await db.SaveChangesAsync(ct);
        return ToDto(platform);
    }

    public async Task<PlatformDto> UpdatePlatformAsync(Guid id, PlatformInput input, CancellationToken ct)
    {
        var platform = await db.Platforms.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Plataforma não encontrada.");
        platform.Update(input.Code, input.Name, input.IsActive);
        await EnsureUniquePlatformCodeAsync(platform.Code, id, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(platform);
    }

    private async Task EnsureUniquePlatformCodeAsync(string code, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Platforms.AnyAsync(p => p.Code == code && p.Id != exceptId, ct))
        {
            throw new DomainValidationException("code", "Já existe uma plataforma com este código.");
        }
    }

    private static PlatformDto ToDto(Platform p) => new(p.Id, p.Code, p.Name, p.IsActive);

    // ---------- Game versions ----------

    public async Task<IReadOnlyList<GameVersionDto>> ListGameVersionsAsync(CancellationToken ct)
    {
        var versions = await db.GameVersions.AsNoTracking().OrderByDescending(v => v.ReleaseYear).ToListAsync(ct);
        return versions.Select(ToDto).ToList();
    }

    public async Task<GameVersionDto> CreateGameVersionAsync(GameVersionInput input, CancellationToken ct)
    {
        var version = GameVersion.Create(input.Name, input.ShortName, input.ReleaseYear, input.Status);
        await ApplyGroupsAsync(version, input.CompatibilityGroups, ct);
        await EnsureUniqueShortNameAsync(version.ShortName, null, ct);
        db.GameVersions.Add(version);
        await db.SaveChangesAsync(ct);
        return ToDto(version);
    }

    public async Task<GameVersionDto> UpdateGameVersionAsync(Guid id, GameVersionInput input, CancellationToken ct)
    {
        var version = await db.GameVersions.FirstOrDefaultAsync(v => v.Id == id, ct) ?? throw new NotFoundException("Versão do jogo não encontrada.");
        version.Update(input.Name, input.ShortName, input.ReleaseYear, input.Status);
        await ApplyGroupsAsync(version, input.CompatibilityGroups, ct);
        await EnsureUniqueShortNameAsync(version.ShortName, id, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(version);
    }

    private async Task ApplyGroupsAsync(GameVersion version, IReadOnlyList<CompatibilityGroupDto>? groups, CancellationToken ct)
    {
        groups ??= [];
        var requested = groups.SelectMany(g => g.PlatformIds).Distinct().ToList();
        var known = await db.Platforms.Where(p => requested.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct);
        if (known.Count != requested.Count)
        {
            throw new DomainValidationException("compatibilityGroups", "Há plataformas inexistentes nos grupos.");
        }

        version.ReplaceCompatibilityGroups(groups.Select(g => (g.Name, (IReadOnlyCollection<Guid>)g.PlatformIds)));
    }

    private async Task EnsureUniqueShortNameAsync(string shortName, Guid? exceptId, CancellationToken ct)
    {
        if (await db.GameVersions.AnyAsync(v => v.ShortName == shortName && v.Id != exceptId, ct))
        {
            throw new DomainValidationException("shortName", "Já existe uma versão com este nome curto.");
        }
    }

    private static GameVersionDto ToDto(GameVersion v) => new(
        v.Id, v.Name, v.ShortName, v.ReleaseYear, v.Status,
        v.CompatibilityGroups.Select(g => new CompatibilityGroupDto(g.Name, g.PlatformIds)).ToList());

    // ---------- Clubs ----------

    public async Task<IReadOnlyList<ClubDto>> ListClubsAsync(string? search, CancellationToken ct)
    {
        var query = db.Clubs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
#pragma warning disable CA1862, CA1304, CA1311 // Translated to SQL lower(); StringComparison overloads are not translatable.
            query = query.Where(c => c.Name.ToLower().Contains(term) || (c.League != null && c.League.ToLower().Contains(term)));
#pragma warning restore CA1862, CA1304, CA1311
        }

        var clubs = await query.OrderBy(c => c.Name).Take(1000).ToListAsync(ct);
        return await ToDtosAsync(clubs, ct);
    }

    public async Task<ClubDto> GetClubAsync(Guid id, CancellationToken ct)
    {
        var club = await db.Clubs.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Clube não encontrado.");
        return (await ToDtosAsync([club], ct))[0];
    }

    public async Task<ClubDto> CreateClubAsync(ClubInput input, CancellationToken ct)
    {
        var club = Club.Create(input.ToData());
        await EnsureUniqueClubAsync(club, ct);
        db.Clubs.Add(club);
        await db.SaveChangesAsync(ct);
        return await GetClubAsync(club.Id, ct);
    }

    public async Task<ClubDto> UpdateClubAsync(Guid id, ClubInput input, CancellationToken ct)
    {
        var club = await db.Clubs.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Clube não encontrado.");
        club.Update(input.ToData(), input.IsActive);
        await EnsureUniqueClubAsync(club, ct);
        await db.SaveChangesAsync(ct);
        return await GetClubAsync(id, ct);
    }

    public async Task<ClubDto> UploadCrestAsync(Guid clubId, Stream content, CancellationToken ct)
    {
        var club = await db.Clubs.FirstOrDefaultAsync(c => c.Id == clubId, ct) ?? throw new NotFoundException("Clube não encontrado.");
        var asset = await assets.UploadAsync(content, AssetKind.ClubCrest, ct);
        club.SetCrest(asset.Id);
        await db.SaveChangesAsync(ct);
        return await GetClubAsync(clubId, ct);
    }

    public async Task<ClubDto> RemoveCrestAsync(Guid clubId, CancellationToken ct)
    {
        var club = await db.Clubs.FirstOrDefaultAsync(c => c.Id == clubId, ct) ?? throw new NotFoundException("Clube não encontrado.");
        club.SetCrest(null);
        await db.SaveChangesAsync(ct);
        return await GetClubAsync(clubId, ct);
    }

    public async Task<ClubDto> UpsertEditionAsync(Guid clubId, Guid gameVersionId, ClubEditionInput input, CancellationToken ct)
    {
        if (!await db.Clubs.AnyAsync(c => c.Id == clubId, ct))
        {
            throw new NotFoundException("Clube não encontrado.");
        }

        if (!await db.GameVersions.AnyAsync(v => v.Id == gameVersionId, ct))
        {
            throw new NotFoundException("Versão do jogo não encontrada.");
        }

        var edition = await db.ClubEditions.FirstOrDefaultAsync(e => e.ClubId == clubId && e.GameVersionId == gameVersionId, ct);
        if (edition is null)
        {
            db.ClubEditions.Add(ClubEdition.Create(clubId, gameVersionId, input.ToData()));
        }
        else
        {
            edition.Update(input.ToData());
        }

        await db.SaveChangesAsync(ct);
        return await GetClubAsync(clubId, ct);
    }

    public async Task<ClubDto> DeleteEditionAsync(Guid clubId, Guid gameVersionId, CancellationToken ct)
    {
        var edition = await db.ClubEditions.FirstOrDefaultAsync(e => e.ClubId == clubId && e.GameVersionId == gameVersionId, ct)
            ?? throw new NotFoundException("Este clube não está cadastrado nesta versão.");
        db.ClubEditions.Remove(edition);
        await db.SaveChangesAsync(ct);
        return await GetClubAsync(clubId, ct);
    }

    private async Task EnsureUniqueClubAsync(Club club, CancellationToken ct)
    {
        if (await db.Clubs.AnyAsync(c => c.Id != club.Id && c.Name == club.Name && c.Country == club.Country, ct))
        {
            throw new DomainValidationException("name", "Já existe um clube com este nome neste país.");
        }
    }

    private async Task<IReadOnlyList<ClubDto>> ToDtosAsync(IReadOnlyList<Club> clubs, CancellationToken ct)
    {
        var ids = clubs.Select(c => c.Id).ToList();
        var editions = await db.ClubEditions.AsNoTracking().Where(e => ids.Contains(e.ClubId)).ToListAsync(ct);
        var crestIds = clubs.Where(c => c.CrestAssetId != null).Select(c => c.CrestAssetId!.Value).ToList();
        var crests = await db.Assets.AsNoTracking().Where(a => crestIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);

        return clubs.Select(c => new ClubDto(
            c.Id, c.Name, c.ShortName, c.Country, c.League, c.Type, c.PrimaryColor, c.SecondaryColor,
            c.CrestAssetId is { } crestId && crests.TryGetValue(crestId, out var key) ? key : null,
            c.IsActive,
            editions.Where(e => e.ClubId == c.Id)
                .Select(e => new ClubEditionDto(e.Id, e.GameVersionId, e.StarsTenths, e.Attack, e.Midfield, e.Defence, e.Overall, e.Source, e.CollectedAt, e.IsActive))
                .ToList())).ToList();
    }
}
