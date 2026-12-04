using Griffy.Application.Common;
using Griffy.Application.Publishing;
using Griffy.Domain.Competition;
using Griffy.Domain.Inbox;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Privacy;

public sealed record ExportIdentity(string Kind, string Value, bool PublicConsent);

public sealed record ExportRegistration(Guid SeasonId, string Season, string Division);

public sealed record ExportMatch(Guid MatchId, Guid SeasonId, Guid HomeId, Guid AwayId, int? HomeGoals, int? AwayGoals, string State);

public sealed record ExportTitle(string Season, string Division, int Position, bool Revoked);

public sealed record ExportEvidence(Guid MatchId, string Kind, DateTimeOffset CreatedAt);

public sealed record ExportSubmission(string Kind, DateTimeOffset SubmittedAt, string Status);

/// <summary>E8 (LGPD): everything the league keeps about one participant, in one file (on request).</summary>
public sealed record ParticipantExport(
    DateTimeOffset GeneratedAt,
    Guid Id,
    string DisplayName,
    string? FullName,
    string? AdminNotes,
    string Status,
    DateOnly RegisteredAt,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset? AnonymizedAt,
    bool HasPhoto,
    IReadOnlyList<string> Platforms,
    IReadOnlyList<ExportIdentity> Identities,
    IReadOnlyList<string> UltimateTeams,
    IReadOnlyList<string> ProClubsTeams,
    IReadOnlyList<ExportRegistration> Registrations,
    IReadOnlyList<ExportMatch> Matches,
    IReadOnlyList<ExportTitle> Titles,
    IReadOnlyList<ExportEvidence> Evidence,
    IReadOnlyList<ExportSubmission> Submissions);

public sealed record AnonymizeResult(Guid Id, string DisplayName, int RemovedEvidence, int RemovedSubmissions, int RevokedInvites, int RemovedImages);

/// <summary>
/// E8 (LGPD, decided on 03/12/2026): export of a participant's data and removal on request. Removal anonymizes: personal
/// data, photo, identities, Ultimate Team names and crests, squad prints and submissions go away; official results and
/// titles stay, so tables and statistics do not change. Every change is in the audit log (fields, never values).
/// </summary>
public sealed class PrivacyService(IAppDbContext db, IObjectStorage storage, TimeProvider clock)
{
    public async Task<ParticipantExport> ExportAsync(Guid id, CancellationToken ct)
    {
        var p = await db.Participants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Participante não encontrado.");
        var platforms = await db.Platforms.AsNoTracking().Where(x => p.PlatformIds.Contains(x.Id)).Select(x => x.Name).ToListAsync(ct);
        var ultimate = await db.UltimateTeams.AsNoTracking().Where(t => t.ParticipantId == id).Select(t => t.Name).ToListAsync(ct);
        var teamIds = await db.TeamMembers.AsNoTracking().Where(m => m.ParticipantId == id).Select(m => m.TeamId).ToListAsync(ct);
        var teams = await db.Teams.AsNoTracking().Where(t => teamIds.Contains(t.Id)).Select(t => t.Name).ToListAsync(ct);
        var seasons = await db.Seasons.AsNoTracking().ToListAsync(ct);
        var registrations = seasons
            .SelectMany(s => s.Divisions.Where(d => d.Registrations.Any(r => r.ParticipantId == id))
                .Select(d => new ExportRegistration(s.Id, $"{s.Name} · {s.Edition}", d.Name)))
            .ToList();
        var matches = await db.Matches.AsNoTracking().Where(m => m.HomeId == id || m.AwayId == id).ToListAsync(ct);
        var titles = await db.TitleRecords.AsNoTracking().Where(t => t.ParticipantId == id)
            .Select(t => new ExportTitle(t.SeasonLabel, t.DivisionName, t.Position, t.RevokedAt != null)).ToListAsync(ct);
        var evidence = await db.MatchEvidence.AsNoTracking().Where(e => e.ParticipantId == id)
            .Select(e => new ExportEvidence(e.MatchId, e.Kind.ToString(), e.CreatedAt)).ToListAsync(ct);
        var key = id.ToString();
        // Payload is jsonb: filtered here (the queue is small and pruned).
        var submissions = (await db.InboxItems.AsNoTracking().Select(i => new { i.Kind, i.SubmittedAt, i.Status, i.Payload }).ToListAsync(ct))
            .Where(i => i.Payload.Contains(key, StringComparison.OrdinalIgnoreCase))
            .Select(i => new ExportSubmission(i.Kind.ToString(), i.SubmittedAt, i.Status.ToString())).ToList();

        return new ParticipantExport(
            clock.GetUtcNow(), p.Id, p.DisplayName, p.FullName, p.AdminNotes, p.Status.ToString(), p.RegisteredAt, p.ArchivedAt, p.AnonymizedAt,
            p.PhotoAssetId is not null, platforms,
            p.Identities.Select(i => new ExportIdentity(i.Kind.ToString(), i.Value, i.PublicConsent)).ToList(),
            ultimate, teams, registrations,
            matches.OrderBy(m => m.FirstRecordedAt ?? DateTimeOffset.MaxValue).Select(m => new ExportMatch(
                m.Id, m.SeasonId, m.HomeId, m.AwayId, m.OfficialResult?.HomeGoals, m.OfficialResult?.AwayGoals, m.State.ToString())).ToList(),
            titles, evidence, submissions);
    }

    public async Task<AnonymizeResult> AnonymizeAsync(Guid id, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var participant = await db.Participants.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Participante não encontrado.");
        var images = new List<Guid>();
        if (participant.PhotoAssetId is { } photo)
        {
            images.Add(photo);
        }

        foreach (var team in await db.UltimateTeams.Where(t => t.ParticipantId == id).ToListAsync(ct))
        {
            if (team.CrestAssetId is { } crest)
            {
                images.Add(crest);
            }

            team.SetCrest(null);
            team.Rename("Time removido");
        }

        var evidence = await db.MatchEvidence.Where(e => e.ParticipantId == id).ToListAsync(ct);
        db.MatchEvidence.RemoveRange(evidence);
        var key = id.ToString();
        var submissionIds = (await db.InboxItems.AsNoTracking().Select(i => new { i.Id, i.Payload }).ToListAsync(ct))
            .Where(i => i.Payload.Contains(key, StringComparison.OrdinalIgnoreCase)).Select(i => i.Id).ToList();
        var submissions = await db.InboxItems.Where(i => submissionIds.Contains(i.Id)).ToListAsync(ct);
        db.InboxItems.RemoveRange(submissions);
        var invites = await db.Invites.Where(i => i.TeamId == id && i.Kind == InviteKind.Competitor && i.RevokedAt == null).ToListAsync(ct);
        foreach (var invite in invites)
        {
            invite.Revoke(now);
        }

        participant.Anonymize(now);
        await db.SaveChangesAsync(ct);

        // Images only go away when nothing else uses them (the same picture can be shared by content hash).
        var removed = 0;
        foreach (var assetId in images.Distinct())
        {
            var inUse = await db.Participants.AnyAsync(x => x.PhotoAssetId == assetId, ct)
                || await db.UltimateTeams.AnyAsync(t => t.CrestAssetId == assetId, ct)
                || await db.Teams.AnyAsync(t => t.CrestAssetId == assetId, ct);
            var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct);
            if (inUse || asset is null)
            {
                continue;
            }

            await storage.DeleteAsync(asset.StorageKey, ct);
            db.Assets.Remove(asset);
            removed++;
        }

        await db.SaveChangesAsync(ct);
        return new AnonymizeResult(participant.Id, participant.DisplayName, evidence.Count, submissions.Count, invites.Count, removed);
    }
}

/// <summary>
/// E8 (LGPD retention, decided on 03/12/2026): private prints and links of a championship are kept for 180 days after it
/// ends; then they are deleted (the result and its public history stay). Images of decided submissions follow the same
/// term, counted from the decision.
/// </summary>
public sealed class RetentionService(IAppDbContext db, TimeProvider clock)
{
    public static readonly TimeSpan EvidenceRetention = TimeSpan.FromDays(180);

    public sealed record PurgeResult(int Evidence, int SubmissionImages);

    public async Task<PurgeResult> PurgeAsync(CancellationToken ct)
    {
        var limit = clock.GetUtcNow() - EvidenceRetention;
        var finished = await db.Seasons.AsNoTracking()
            .Where(s => s.Status == SeasonStatus.Finished && s.FinishedAt != null && s.FinishedAt <= limit)
            .Select(s => s.Id).ToListAsync(ct);
        var matchIds = await db.Matches.AsNoTracking().Where(m => finished.Contains(m.SeasonId)).Select(m => m.Id).ToListAsync(ct);
        var evidence = await db.MatchEvidence.Where(e => matchIds.Contains(e.MatchId)).ToListAsync(ct);
        db.MatchEvidence.RemoveRange(evidence);

        var decided = await db.InboxItems.Where(i => i.Image != null && i.DecidedAt != null && i.DecidedAt <= limit).ToListAsync(ct);
        var images = decided.Count(i => i.DropImage());
        await db.SaveChangesAsync(ct);
        return new PurgeResult(evidence.Count, images);
    }
}
