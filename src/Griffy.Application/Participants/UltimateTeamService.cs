using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Participants;

public sealed record UltimateTeamDto(Guid Id, Guid ParticipantId, Guid GameVersionId, string GameVersion, string Name, string? CrestPath);

public sealed record UltimateTeamInput(string Name);

/// <summary>D13: the optional Ultimate Team of a player per game version (name and crest, crest through the safe upload).</summary>
public sealed class UltimateTeamService(IAppDbContext db, AssetService assets)
{
    public async Task<IReadOnlyList<UltimateTeamDto>> ListAsync(Guid? participantId, CancellationToken ct)
    {
        var query = db.UltimateTeams.AsNoTracking();
        if (participantId is { } id)
        {
            query = query.Where(t => t.ParticipantId == id);
        }

        return await ToDtosAsync(await query.ToListAsync(ct), ct);
    }

    /// <summary>Creates or renames the team of the player in that version (one per version).</summary>
    public async Task<UltimateTeamDto> SaveAsync(Guid participantId, Guid gameVersionId, UltimateTeamInput input, CancellationToken ct)
    {
        if (!await db.Participants.AnyAsync(p => p.Id == participantId, ct))
        {
            throw new NotFoundException("Participante não encontrado.");
        }

        if (!await db.GameVersions.AnyAsync(v => v.Id == gameVersionId, ct))
        {
            throw new DomainValidationException("gameVersionId", "Versão do jogo não encontrada.");
        }

        var team = await db.UltimateTeams.FirstOrDefaultAsync(t => t.ParticipantId == participantId && t.GameVersionId == gameVersionId, ct);
        if (team is null)
        {
            team = UltimateTeam.Create(participantId, gameVersionId, input.Name);
            db.UltimateTeams.Add(team);
        }
        else
        {
            team.Rename(input.Name);
        }

        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task<UltimateTeamDto> UploadCrestAsync(Guid participantId, Guid gameVersionId, Stream content, CancellationToken ct)
    {
        var team = await FindAsync(participantId, gameVersionId, ct);
        var asset = await assets.UploadAsync(content, AssetKind.ClubCrest, ct);
        team.SetCrest(asset.Id);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task<UltimateTeamDto> RemoveCrestAsync(Guid participantId, Guid gameVersionId, CancellationToken ct)
    {
        var team = await FindAsync(participantId, gameVersionId, ct);
        team.SetCrest(null);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([team], ct))[0];
    }

    public async Task DeleteAsync(Guid participantId, Guid gameVersionId, CancellationToken ct)
    {
        var team = await FindAsync(participantId, gameVersionId, ct);
        db.UltimateTeams.Remove(team);
        await db.SaveChangesAsync(ct);
    }

    private async Task<UltimateTeam> FindAsync(Guid participantId, Guid gameVersionId, CancellationToken ct) =>
        await db.UltimateTeams.FirstOrDefaultAsync(t => t.ParticipantId == participantId && t.GameVersionId == gameVersionId, ct)
        ?? throw new NotFoundException("Time Ultimate Team não encontrado.");

    private async Task<IReadOnlyList<UltimateTeamDto>> ToDtosAsync(IReadOnlyList<UltimateTeam> teams, CancellationToken ct)
    {
        var versions = await db.GameVersions.AsNoTracking().ToDictionaryAsync(v => v.Id, v => v.ShortName, ct);
        var crestIds = teams.Where(t => t.CrestAssetId != null).Select(t => t.CrestAssetId!.Value).ToList();
        var crests = await db.Assets.AsNoTracking().Where(a => crestIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.StorageKey, ct);
        return teams
            .Select(t => new UltimateTeamDto(t.Id, t.ParticipantId, t.GameVersionId, versions.GetValueOrDefault(t.GameVersionId, "?"), t.Name,
                t.CrestAssetId is { } crest ? crests.GetValueOrDefault(crest) : null))
            .OrderBy(t => t.GameVersion, StringComparer.Ordinal)
            .ToList();
    }
}
