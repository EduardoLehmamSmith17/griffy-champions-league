using Griffy.Application.Common;
using Griffy.Application.Competitions;
using Griffy.Domain.Audit;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Participants;

/// <summary>Two records that may be the same person, the reasons, and which one can be absorbed.</summary>
public sealed record DuplicatePairDto(
    Guid KeepId,
    string KeepName,
    Guid DuplicateId,
    string DuplicateName,
    IReadOnlyList<string> Reasons,
    string? Blocker);

public sealed record MergeInput(Guid DuplicateId);

/// <summary>
/// R6 (D21): flags records that look like the same person and unifies them by hand, audited. Only a record without
/// history (no match, title, Pro Clubs squad or frozen championship) can be absorbed: results, draws and the public
/// history stay exactly as published. Identities, platforms, photo, Ultimate Teams, the permanent Pro Clubs team and
/// registrations of championships not frozen yet move to the record that stays; the absorbed one is archived.
/// </summary>
public sealed class DuplicateService(IAppDbContext db, TimeProvider clock, ParticipationGuard guard)
{
    public async Task<IReadOnlyList<DuplicatePairDto>> ListAsync(CancellationToken ct)
    {
        var people = await db.Participants.AsNoTracking().Where(p => p.ArchivedAt == null).OrderBy(p => p.RegisteredAt).ToListAsync(ct);
        var pairs = new Dictionary<(Guid, Guid), List<string>>();
        void Flag(Participant a, Participant b, string reason)
        {
            if (a.Id == b.Id || a.IsDemo != b.IsDemo)
            {
                return;
            }

            var key = a.Id.CompareTo(b.Id) < 0 ? (a.Id, b.Id) : (b.Id, a.Id);
            if (!pairs.TryGetValue(key, out var reasons))
            {
                pairs[key] = reasons = [];
            }

            if (!reasons.Contains(reason))
            {
                reasons.Add(reason);
            }
        }

        foreach (var group in people.SelectMany(p => p.Identities.Where(i => IdentityRules.IsUnique(i.Kind)).Select(i => (p, Key: (i.Kind, i.Value.ToUpperInvariant()))))
                     .GroupBy(x => x.Key).Where(g => g.Count() > 1))
        {
            var list = group.Select(x => x.p).ToList();
            for (var i = 1; i < list.Count; i++)
            {
                Flag(list[0], list[i], "Mesmo identificador de plataforma");
            }
        }

        foreach (var group in people.GroupBy(p => IdentityRules.NameKey(p.DisplayName)).Where(g => g.Key.Length > 0 && g.Count() > 1))
        {
            var list = group.ToList();
            for (var i = 1; i < list.Count; i++)
            {
                Flag(list[0], list[i], "Nome de exibição parecido");
            }
        }

        foreach (var group in people.Where(p => p.FullName != null).GroupBy(p => IdentityRules.NameKey(p.FullName)).Where(g => g.Key.Length > 0 && g.Count() > 1))
        {
            var list = group.ToList();
            for (var i = 1; i < list.Count; i++)
            {
                Flag(list[0], list[i], "Mesmo nome completo");
            }
        }

        var byId = people.ToDictionary(p => p.Id);
        var result = new List<DuplicatePairDto>();
        foreach (var ((a, b), reasons) in pairs)
        {
            // The record with history stays; the other one is absorbed. Both free: the older record stays.
            var (older, newer) = byId[a].RegisteredAt <= byId[b].RegisteredAt ? (a, b) : (b, a);
            var newerBlocker = await BlockerAsync(newer, ct);
            var olderBlocker = newerBlocker is null ? null : await BlockerAsync(older, ct);
            var (keep, duplicate, blocker) = newerBlocker is null ? (older, newer, (string?)null)
                : olderBlocker is null ? (newer, older, (string?)null)
                : (older, newer, newerBlocker);
            result.Add(new DuplicatePairDto(keep, byId[keep].DisplayName, duplicate, byId[duplicate].DisplayName, reasons, blocker));
        }

        return result.OrderBy(r => r.KeepName, StringComparer.CurrentCulture).ToList();
    }

    public async Task MergeAsync(Guid keepId, MergeInput input, CancellationToken ct)
    {
        if (keepId == input.DuplicateId)
        {
            throw new DomainValidationException("duplicateId", "Escolha dois cadastros diferentes.");
        }

        var keep = await db.Participants.FirstOrDefaultAsync(p => p.Id == keepId, ct) ?? throw new NotFoundException("Participante não encontrado.");
        var duplicate = await db.Participants.FirstOrDefaultAsync(p => p.Id == input.DuplicateId, ct) ?? throw new NotFoundException("Participante não encontrado.");
        if (keep.ArchivedAt is not null || duplicate.ArchivedAt is not null)
        {
            throw new DomainValidationException("duplicateId", "Restaure os dois cadastros antes de unificar.");
        }

        if (keep.IsDemo != duplicate.IsDemo)
        {
            throw new DomainValidationException("duplicateId", "Cadastro de demonstração não se unifica com cadastro real.");
        }

        if (await BlockerAsync(duplicate.Id, ct) is { } blocker)
        {
            throw new DomainValidationException("duplicateId", $"{duplicate.DisplayName} não pode ser absorvido: {blocker}");
        }

        var now = clock.GetUtcNow();

        // Ultimate Teams: one per game version.
        var teams = await db.UltimateTeams.Where(t => t.ParticipantId == keep.Id || t.ParticipantId == duplicate.Id).ToListAsync(ct);
        foreach (var team in teams.Where(t => t.ParticipantId == duplicate.Id))
        {
            if (teams.Any(t => t.ParticipantId == keep.Id && t.GameVersionId == team.GameVersionId))
            {
                throw new DomainValidationException("duplicateId", "Os dois cadastros têm time de Ultimate Team na mesma versão. Remova um deles antes de unificar.");
            }

            team.MoveTo(keep.Id);
        }

        // Permanent Pro Clubs team: one at a time.
        var members = await db.TeamMembers.Where(m => (m.ParticipantId == keep.Id || m.ParticipantId == duplicate.Id) && m.LeftAt == null).ToListAsync(ct);
        if (members.FirstOrDefault(m => m.ParticipantId == duplicate.Id) is { } member)
        {
            if (members.Any(m => m.ParticipantId == keep.Id && m.TeamId != member.TeamId))
            {
                throw new DomainValidationException("duplicateId", "Os dois cadastros estão em times diferentes de Pro Clubs. Deixe um só time antes de unificar.");
            }

            Griffy.Domain.Teams.TeamMembership.Assign([member], duplicate.Id, null, member.Position, now); // leaves the team
            if (!members.Any(m => m.ParticipantId == keep.Id))
            {
                db.TeamMembers.Add(Griffy.Domain.Teams.TeamMembership.Assign([], keep.Id, member.TeamId, member.Position, now)!);
            }
        }

        // Registrations of championships not frozen yet.
        var seasons = (await db.Seasons.Where(s => s.Status == SeasonStatus.Draft || s.Status == SeasonStatus.Registration).ToListAsync(ct))
            .Where(s => s.Divisions.Any(d => d.Registrations.Any(r => r.ParticipantId == duplicate.Id))).ToList();
        foreach (var season in seasons)
        {
            foreach (var division in season.Divisions.Where(d => d.Registrations.Any(r => r.ParticipantId == duplicate.Id)))
            {
                var hasKeep = season.Divisions.Any(d => d.Registrations.Any(r => r.ParticipantId == keep.Id));
                var list = division.Registrations
                    .Where(r => !(hasKeep && r.ParticipantId == duplicate.Id))
                    .Select(r => new RegistrationData(r.ParticipantId == duplicate.Id ? keep.Id : r.ParticipantId, r.PlatformId, r.ClubEditionId))
                    .ToList();
                season.SetRegistrations(division.Id, list);
            }

            await guard.EnsureAsync(season, ct);
        }

        // Identities, platforms and photo; then the duplicate is archived without identities (R6 stays unique).
        var identities = keep.Identities.Select(i => new PlatformIdentityData(i.Kind, i.Value, i.PublicConsent)).ToList();
        foreach (var identity in duplicate.Identities)
        {
            if (!identities.Any(i => i.Kind == identity.Kind && string.Equals(i.Value, identity.Value, StringComparison.OrdinalIgnoreCase)))
            {
                identities.Add(new PlatformIdentityData(identity.Kind, identity.Value, identity.PublicConsent));
            }
        }

        duplicate.Update(new ParticipantData(duplicate.DisplayName, duplicate.FullName, duplicate.Status,
            Note(duplicate.AdminNotes, $"Unificado em {keep.DisplayName}."), duplicate.IsDemo, duplicate.PlatformIds, []));
        keep.Update(new ParticipantData(keep.DisplayName, keep.FullName ?? duplicate.FullName, keep.Status, keep.AdminNotes, keep.IsDemo,
            [.. keep.PlatformIds.Union(duplicate.PlatformIds)], identities));
        if (keep.PhotoAssetId is null && duplicate.PhotoAssetId is not null)
        {
            keep.SetPhoto(duplicate.PhotoAssetId);
        }

        duplicate.Archive(now);
        db.AuditEntries.Add(AuditEntry.Create(now, nameof(Participant), duplicate.Id.ToString(), "Merged", ["mergedInto"], null));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Why a record cannot be absorbed (it has public history), or null.</summary>
    private async Task<string?> BlockerAsync(Guid id, CancellationToken ct)
    {
        if (await db.Matches.AnyAsync(m => m.HomeId == id || m.AwayId == id, ct))
        {
            return "tem partidas no histórico.";
        }

        if (await db.TitleRecords.AnyAsync(t => t.ParticipantId == id, ct) || await db.RosterEntries.AnyAsync(e => e.ParticipantId == id, ct))
        {
            return "tem títulos ou elencos de Pro Clubs no histórico.";
        }

        var frozen = await db.Seasons.AsNoTracking().Where(s => s.Status != SeasonStatus.Draft && s.Status != SeasonStatus.Registration).ToListAsync(ct);
        return frozen.Any(s => s.Divisions.Any(d => d.Registrations.Any(r => r.ParticipantId == id)))
            ? "está inscrito em campeonato já congelado."
            : null;
    }

    private static string Note(string? notes, string line) =>
        string.IsNullOrWhiteSpace(notes) ? line : $"{notes}\n{line}"[..Math.Min(2000, notes.Length + line.Length + 1)];
}
