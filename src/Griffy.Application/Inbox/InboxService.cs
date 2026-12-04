using System.Text.Json;
using Griffy.Application.Arts;
using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Application.Teams;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Inbox;
using Griffy.Domain.Matches;
using Griffy.Domain.Participants;
using Griffy.Domain.Teams;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Inbox;

public sealed record InviteInput(Guid SeasonId, Guid TeamId, InviteKind Kind, int ValidityHours = 72, int MaxUses = 20);

public sealed record InviteDto(
    Guid Id,
    InviteKind Kind,
    Guid SeasonId,
    Guid TeamId,
    string Team,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    int MaxUses,
    DateTimeOffset? RevokedAt,
    bool Active,
    bool FromCaptain = false,
    int Received = 0);

/// <param name="Link">Shown once to the organizer; never stored nor logged (the token is in the URL fragment).</param>
public sealed record InviteCreatedDto(InviteDto Invite, string Link);

/// <param name="Applied">Applied without the organizer: check-ins, players links and results both sides agree on.</param>
public sealed record PullResultDto(int Received, int Refused, int AlreadyHere, int Applied = 0);

/// <summary>Results of the same match sent by both sides (M8).</summary>
public enum ResultAgreement
{
    OneSide = 0,
    Agree = 1,
    Diverge = 2,
}

public sealed record InboxItemDto(
    Guid Id,
    SubmissionKind Kind,
    Guid InviteId,
    Guid TeamId,
    string Team,
    InboxStatus Status,
    string? Reason,
    JsonElement Payload,
    bool HasImage,
    DateTimeOffset SubmittedAt,
    DateTimeOffset PulledAt,
    DateTimeOffset? DecidedAt,
    bool Automatic = false,
    string? Match = null,
    ResultAgreement? Agreement = null,
    IReadOnlyList<string>? Warnings = null);

public sealed record RejectInput(string Reason);

/// <summary>
/// ADR-007 on the organizer's machine: makes signed invites, pulls the Worker queue, validates every submission a
/// second time and applies it to the official database only when the organizer approves it (D15) or, for check-ins
/// and results both sides agree on, by the rule the organizer chose (D18, decision of 03/12/2026). Nothing pulled is
/// public: publication reads only the official tables, so a pending or refused item never reaches the site.
/// </summary>
public sealed class InboxService(
    IAppDbContext db,
    IInboxClient inbox,
    InviteSigner signer,
    IImageProcessor images,
    AssetService assets,
    ShareOptions share,
    MatchService matches,
    IndividualStatsService sheets,
    TimeProvider clock,
    Griffy.Application.Competitions.ParticipationGuard guard)
{
    public async Task<IReadOnlyList<InviteDto>> InvitesAsync(Guid seasonId, CancellationToken ct)
    {
        var invites = await db.Invites.AsNoTracking().Where(i => i.SeasonId == seasonId).OrderByDescending(i => i.CreatedAt).ToListAsync(ct);
        return await ToDtosAsync(invites, ct);
    }

    public async Task<InviteCreatedDto> CreateInviteAsync(InviteInput input, CancellationToken ct)
    {
        EnsureConfigured();
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == input.SeasonId, ct)
            ?? throw new NotFoundException("Campeonato não encontrado.");
        if (season.Status is SeasonStatus.Finished or SeasonStatus.Archived)
        {
            throw new DomainValidationException("seasonId", "Campeonato encerrado: não gera convites.");
        }

        if (input.Kind is InviteKind.Captain or InviteKind.Player && season.Modality != Modality.Clubs)
        {
            throw new DomainValidationException("kind", "Links de capitão e de jogadores só existem em campeonatos de Clubs.");
        }

        if (input.Kind == InviteKind.Competitor)
        {
            if (season.Modality == Modality.Clubs)
            {
                throw new DomainValidationException("kind", "Em Clubs o capitão usa o link do capitão para check-in e resultado.");
            }

            if (season.Schedule.CheckInMinutes == 0 && !season.Schedule.CompetitorResults)
            {
                throw new DomainValidationException("kind", "Ligue o check-in ou o resultado pelos participantes na agenda do campeonato.");
            }
        }

        if (!season.Divisions.SelectMany(d => d.Registrations).Any(r => r.ParticipantId == input.TeamId))
        {
            throw new DomainValidationException("teamId", input.Kind == InviteKind.Competitor
                ? "O participante não está inscrito neste campeonato."
                : "O time não está inscrito neste campeonato.");
        }

        var now = clock.GetUtcNow();
        var invite = Invite.Create(input.Kind, input.SeasonId, input.TeamId, input.ValidityHours, input.MaxUses, now);
        var closes = await RegistrationClosesAtAsync(season, ct);
        await inbox.RegisterInvitesAsync([Remote(invite, closes)], ct); // registered in the Worker first: a link never exists only here
        db.Invites.Add(invite);
        await db.SaveChangesAsync(ct);
        var link = $"{share.SiteUrl}/convite#{signer.Sign(invite)}";
        return new InviteCreatedDto((await ToDtosAsync([invite], ct))[0], link);
    }

    /// <summary>Revokes here and in the Worker at once (the Worker refuses the link, and its players links, from then on).</summary>
    public async Task<InviteDto> RevokeInviteAsync(Guid id, CancellationToken ct)
    {
        EnsureConfigured();
        var invite = await db.Invites.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Convite não encontrado.");
        var now = clock.GetUtcNow();
        invite.Revoke(now);
        var children = await db.Invites.Where(i => i.ParentId == id && i.RevokedAt == null).ToListAsync(ct);
        foreach (var child in children)
        {
            child.Revoke(now);
        }

        await inbox.RegisterInvitesAsync([Remote(invite, null), .. children.Select(c => Remote(c, null))], ct);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([invite], ct))[0];
    }

    /// <summary>
    /// Refreshes the active invites in the Worker (registration deadline), pulls the queue, validates every item again,
    /// stores it as pending (or refused, or applied by rule), acks, and sends the decisions back to the senders.
    /// </summary>
    public async Task<PullResultDto> PullAsync(CancellationToken ct)
    {
        EnsureConfigured();
        await RefreshInvitesAsync(ct);
        var queue = await inbox.QueueAsync(ct);
        if (queue.Count == 0)
        {
            await ReportAsync(ct);
            return new PullResultDto(0, 0, 0);
        }

        var ids = queue.Select(q => q.Id).ToList();
        var known = await db.InboxItems.Where(i => ids.Contains(i.Id)).Select(i => i.Id).ToHashSetAsync(ct);
        var now = clock.GetUtcNow();
        int received = 0, refused = 0, applied = 0;
        var touchedMatches = new HashSet<Guid>();
        foreach (var item in queue.Where(q => !known.Contains(q.Id)).OrderBy(q => q.CreatedAt))
        {
            var submittedAt = DateTimeOffset.FromUnixTimeMilliseconds(item.CreatedAt);
            var kind = Enum.TryParse<SubmissionKind>(item.Kind, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed) ? parsed : (SubmissionKind?)null;
            try
            {
                if (kind is null)
                {
                    throw new DomainValidationException("kind", "Tipo de envio desconhecido.");
                }

                var invite = await db.Invites.AsNoTracking().FirstOrDefaultAsync(i => i.Id == item.InviteId, ct)
                    ?? throw new DomainValidationException("invite", "Convite desconhecido nesta máquina.");
                await EnsureValidAtAsync(invite, submittedAt, ct);
                var payload = SubmissionPayloads.Check(kind.Value, item.Payload, invite);
                var outcome = await ReceiveAsync(item, kind.Value, invite, payload, submittedAt, now, ct);
                if (outcome.MatchId is { } matchId)
                {
                    touchedMatches.Add(matchId);
                }

                if (outcome.Applied)
                {
                    applied++;
                }
                else
                {
                    received++;
                }
            }
            catch (DomainValidationException ex)
            {
                var reason = $"Recusado na revalidação: {ex.Errors.Values.SelectMany(m => m).FirstOrDefault() ?? "dados inválidos"}";
                db.InboxItems.Add(InboxItem.Refused(item.Id, item.InviteId, kind ?? SubmissionKind.PlayerRegistration, reason, submittedAt, now));
                refused++;
            }

            await db.SaveChangesAsync(ct); // one item at a time: the next one sees its effect (duplicates, check-ins)
        }

        await inbox.AckAsync(ids, ct); // stored here: the Worker can forget them
        foreach (var matchId in touchedMatches)
        {
            if (await SettleAgreeingResultsAsync(matchId, ct))
            {
                applied += 2;
                received -= 2;
            }
        }

        await ReportAsync(ct);
        return new PullResultDto(Math.Max(received, 0), refused, known.Count, applied);
    }

    public async Task<IReadOnlyList<InboxItemDto>> ListAsync(InboxStatus? status, CancellationToken ct)
    {
        var items = await db.InboxItems.AsNoTracking()
            .Where(i => status == null || i.Status == status)
            .OrderBy(i => i.SubmittedAt)
            .ToListAsync(ct);
        return await ToItemDtosAsync(items, ct);
    }

    /// <summary>Private image of a pending crest or result (already re-encoded).</summary>
    public async Task<byte[]> ImageAsync(Guid id, CancellationToken ct) =>
        await db.InboxItems.AsNoTracking().Where(i => i.Id == id && i.Image != null).Select(i => i.Image!).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Imagem não encontrada.");

    /// <summary>Validates once more against the current state and applies the submission to the official database.</summary>
    public async Task<InboxItemDto> ApproveAsync(Guid id, CancellationToken ct)
    {
        var item = await db.InboxItems.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Envio não encontrado.");
        if (item.Status != InboxStatus.Pending)
        {
            throw new DomainValidationException("status", "Este envio já foi decidido.");
        }

        var invite = await db.Invites.AsNoTracking().FirstAsync(i => i.Id == item.InviteId, ct);
        SubmissionPayloads.Check(item.Kind, item.Payload, invite);
        var season = await db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.Id == invite.SeasonId, ct)
            ?? throw new NotFoundException("Campeonato não encontrado.");
        var now = clock.GetUtcNow();

        switch (item.Kind)
        {
            case SubmissionKind.PlayerRegistration:
                await ApplyRegistrationAsync(SubmissionPayloads.Registration(item.Payload), season, now, ct);
                item.Approve(now);
                break;
            case SubmissionKind.TeamCrest:
                {
                    var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == invite.TeamId, ct) ?? throw new NotFoundException("Time não encontrado.");
                    await using var stream = new MemoryStream(item.Image ?? throw new DomainValidationException("image", "Envio sem imagem."));
                    var asset = await assets.UploadAsync(stream, AssetKind.ClubCrest, ct);
                    team.SetCrest(asset.Id);
                    item.Approve(now);
                    break;
                }

            case SubmissionKind.TeamProfile:
                {
                    var p = SubmissionPayloads.Profile(item.Payload);
                    var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == invite.TeamId, ct) ?? throw new NotFoundException("Time não encontrado.");
                    if (await db.Teams.AnyAsync(t => t.Id != team.Id && t.Name == p.Name, ct))
                    {
                        throw new DomainValidationException("name", "Já existe outro time com esse nome.");
                    }

                    team.Update(new TeamData(p.Name, p.ShortName, p.PrimaryColor, p.SecondaryColor, team.PlatformId, team.IsDemo));
                    item.Approve(now);
                    break;
                }

            case SubmissionKind.MatchResult:
                await ApplyResultsAsync([item], null, ct);
                return (await ToItemDtosAsync([item], ct))[0];
            default:
                throw new DomainValidationException("kind", "Este envio é aplicado automaticamente.");
        }

        await db.SaveChangesAsync(ct);
        await ReportAsync(ct);
        return (await ToItemDtosAsync([item], ct))[0];
    }

    public async Task<InboxItemDto> RejectAsync(Guid id, RejectInput input, CancellationToken ct)
    {
        var item = await db.InboxItems.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Envio não encontrado.");
        item.Reject(input.Reason, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await ReportAsync(ct);
        return (await ToItemDtosAsync([item], ct))[0];
    }

    private sealed record Outcome(bool Applied, Guid? MatchId = null);

    private async Task<Outcome> ReceiveAsync(RemoteSubmission item, SubmissionKind kind, Invite invite, string payload, DateTimeOffset submittedAt, DateTimeOffset now, CancellationToken ct)
    {
        switch (kind)
        {
            case SubmissionKind.PlayerInvite:
                {
                    var p = SubmissionPayloads.PlayerInvite(payload);
                    if (!await db.Invites.AnyAsync(i => i.Id == p.InviteId, ct))
                    {
                        db.Invites.Add(Invite.Derived(p.InviteId, invite, DateTimeOffset.FromUnixTimeMilliseconds(p.ExpiresAt), p.MaxUses, submittedAt));
                    }

                    var created = InboxItem.Received(item.Id, item.InviteId, kind, payload, null, submittedAt, now);
                    created.ApproveAutomatically("Link de jogadores criado pelo capitão.", now);
                    db.InboxItems.Add(created);
                    return new Outcome(true);
                }

            case SubmissionKind.PlayerRegistration:
                {
                    var season = await db.Seasons.AsNoTracking().FirstAsync(s => s.Id == invite.SeasonId, ct);
                    if (await RegistrationClosesAtAsync(season, ct) is { } closes && submittedAt >= closes)
                    {
                        throw new DomainValidationException("deadline", "Enviado depois do prazo de inscrição.");
                    }

                    db.InboxItems.Add(InboxItem.Received(item.Id, item.InviteId, kind, payload, null, submittedAt, now));
                    return new Outcome(false);
                }

            case SubmissionKind.TeamCrest:
                {
                    var image = await ReencodeAsync(item, AssetKind.ClubCrest, ct);
                    db.InboxItems.Add(InboxItem.Received(item.Id, item.InviteId, kind, payload, image, submittedAt, now));
                    return new Outcome(false);
                }

            case SubmissionKind.TeamProfile:
                db.InboxItems.Add(InboxItem.Received(item.Id, item.InviteId, kind, payload, null, submittedAt, now));
                return new Outcome(false);

            case SubmissionKind.CheckIn:
                {
                    var p = SubmissionPayloads.CheckIn(payload);
                    var (season, match) = await MatchOfAsync(p.MatchId, invite, ct);
                    if (season.Schedule.CheckInMinutes == 0)
                    {
                        throw new DomainValidationException("checkIn", "Este campeonato não usa check-in.");
                    }

                    if (match.ScheduledAt is not { } kickOff || !season.Schedule.CheckInOpen(kickOff, submittedAt))
                    {
                        throw new DomainValidationException("checkIn", "Check-in fora da janela da partida.");
                    }

                    var created = InboxItem.Received(item.Id, item.InviteId, kind, payload, null, submittedAt, now, match.Id);
                    if (await db.MatchCheckIns.AnyAsync(c => c.MatchId == match.Id && c.CompetitorId == invite.TeamId, ct))
                    {
                        created.ApproveAutomatically("Check-in repetido: já estava confirmado.", now);
                    }
                    else
                    {
                        db.MatchCheckIns.Add(MatchCheckIn.Create(match.Id, invite.TeamId, submittedAt));
                        created.ApproveAutomatically("Check-in dentro da janela.", now);
                    }

                    db.InboxItems.Add(created);
                    return new Outcome(true);
                }

            case SubmissionKind.MatchResult:
                {
                    var p = SubmissionPayloads.Result(payload);
                    var (season, match) = await MatchOfAsync(p.MatchId, invite, ct);
                    if (!season.Schedule.CompetitorResults)
                    {
                        throw new DomainValidationException("result", "Este campeonato não recebe resultado pelos participantes.");
                    }

                    if (match.ScheduledAt is { } kickOff && submittedAt < kickOff)
                    {
                        throw new DomainValidationException("result", "Resultado enviado antes do horário da partida.");
                    }

                    if (p.ShootoutWinnerId is { } winner && winner != match.HomeId && winner != match.AwayId)
                    {
                        throw new DomainValidationException("shootoutWinnerId", "Vencedor dos pênaltis não é desta partida.");
                    }

                    if (p.Sheet is not null)
                    {
                        await CheckSheetAsync(season, match, invite.TeamId, p.Sheet, ct);
                    }

                    if (!item.HasImage)
                    {
                        throw new DomainValidationException("image", "Resultado sem o print do placar.");
                    }

                    var image = await ReencodeAsync(item, AssetKind.ParticipantPhoto, ct);
                    var older = await PendingResultsAsync(match.Id, ct);
                    foreach (var previous in older.Where(o => SubmissionPayloads.Result(o.Payload).TeamId == invite.TeamId))
                    {
                        previous.Reject("Substituído por um envio mais recente do mesmo lado.", now);
                    }

                    db.InboxItems.Add(InboxItem.Received(item.Id, item.InviteId, kind, payload, image, submittedAt, now, match.Id));
                    return new Outcome(false, match.Id);
                }

            default:
                throw new DomainValidationException("kind", "Tipo de envio desconhecido.");
        }
    }

    /// <summary>
    /// D18 (decision of 03/12/2026): when both sides sent the same score, it is applied without the organizer; a
    /// divergence stays in the queue with the "Divergem" badge for the organizer to decide.
    /// </summary>
    private async Task<bool> SettleAgreeingResultsAsync(Guid matchId, CancellationToken ct)
    {
        var pending = await PendingResultsAsync(matchId, ct);
        var bySide = pending.GroupBy(i => SubmissionPayloads.Result(i.Payload).TeamId)
            .Select(g => g.OrderByDescending(i => i.SubmittedAt).First())
            .ToList();
        if (bySide.Count != 2 || !SameScore(SubmissionPayloads.Result(bySide[0].Payload), SubmissionPayloads.Result(bySide[1].Payload)))
        {
            return false;
        }

        try
        {
            await ApplyResultsAsync(bySide, "Placar conferido pelos dois lados.", ct);
            return true;
        }
        catch (DomainValidationException)
        {
            return false; // e.g. a knockout draw without penalties: stays in the queue for the organizer
        }
    }

    private static bool SameScore(MatchResultPayload a, MatchResultPayload b) =>
        a.HomeGoals == b.HomeGoals && a.AwayGoals == b.AwayGoals && a.ShootoutWinnerId == b.ShootoutWinnerId;

    /// <summary>
    /// Confirms the score (same path as the admin), keeps the prints as private evidence, saves the merged sheet when
    /// both sides sent one and closes every other pending result of the match.
    /// </summary>
    private async Task ApplyResultsAsync(List<InboxItem> items, string? automaticNote, CancellationToken ct)
    {
        var first = SubmissionPayloads.Result(items[0].Payload);
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == first.MatchId, ct) ?? throw new NotFoundException("Partida não encontrada.");
        if (match.State != MatchState.Scheduled)
        {
            throw new DomainValidationException("result", "A partida já tem resultado; corrija pelo calendário se precisar.");
        }

        await matches.ConfirmAsync(match.Id, new ScoreInput(first.HomeGoals, first.AwayGoals, first.ShootoutWinnerId, null, "Resultado enviado pelo link do participante."), ct);
        var now = clock.GetUtcNow();
        foreach (var item in items.Where(i => i.Image is not null))
        {
            db.MatchEvidence.Add(MatchEvidence.Photo(match.Id, item.Image!, now));
        }

        foreach (var item in items)
        {
            if (automaticNote is null)
            {
                item.Approve(now);
            }
            else
            {
                item.ApproveAutomatically(automaticNote, now);
            }
        }

        foreach (var other in (await PendingResultsAsync(match.Id, ct)).Where(o => items.All(i => i.Id != o.Id)))
        {
            other.Reject("Outro envio foi aplicado a esta partida.", now);
        }

        await db.SaveChangesAsync(ct);
        await TrySaveSheetAsync(match, ct);
        await ReportAsync(ct);
    }

    /// <summary>D17: sheets of the two sides merged into one; when incomplete or inconsistent the organizer fills it in.</summary>
    private async Task TrySaveSheetAsync(Match match, CancellationToken ct)
    {
        var sent = (await db.InboxItems.AsNoTracking()
                .Where(i => i.MatchId == match.Id && i.Kind == SubmissionKind.MatchResult && i.Status == InboxStatus.Approved)
                .OrderBy(i => i.SubmittedAt)
                .ToListAsync(ct))
            .Select(i => SubmissionPayloads.Result(i.Payload))
            .Where(p => p.Sheet is not null)
            .GroupBy(p => p.TeamId)
            .ToDictionary(g => g.Key, g => g.Last().Sheet!);
        if (!sent.TryGetValue(match.HomeId, out var home) || !sent.TryGetValue(match.AwayId, out var away))
        {
            return;
        }

        var lines = home.Lines.Select(l => new SheetLine(l.ParticipantId, match.HomeId, l.Goals, l.Assists, l.Goalkeeper))
            .Concat(away.Lines.Select(l => new SheetLine(l.ParticipantId, match.AwayId, l.Goals, l.Assists, l.Goalkeeper)))
            .ToList();
        var mvp = home.ManOfTheMatchId == away.ManOfTheMatchId ? home.ManOfTheMatchId : null;
        try
        {
            // Own goals "for" one side are committed by the other side.
            await sheets.SaveSheetAsync(match.Id, new SheetInput(lines, away.OwnGoalsFor, home.OwnGoalsFor, mvp), ct);
        }
        catch (DomainValidationException)
        {
            // Left for the organizer (Calendário → Súmula): the score is official already.
        }
    }

    private async Task CheckSheetAsync(Season season, Match match, Guid teamId, SheetPayload sheet, CancellationToken ct)
    {
        if (season.Modality != Modality.Clubs || season.ClubsRules?.IndividualStats != true)
        {
            throw new DomainValidationException("sheet", "Este campeonato não usa súmula.");
        }

        var ids = sheet.Lines.Select(l => l.ParticipantId).ToList();
        var inSquad = await db.RosterEntries.AsNoTracking()
            .CountAsync(e => e.SeasonId == season.Id && e.TeamId == teamId && e.LeftAt == null && ids.Contains(e.ParticipantId), ct);
        // The man of the match plays for one of the two teams of this match.
        var mvpOk = sheet.ManOfTheMatchId is not { } mvp
            || await db.RosterEntries.AsNoTracking().AnyAsync(e => e.SeasonId == season.Id && e.ParticipantId == mvp && e.LeftAt == null
                && (e.TeamId == match.HomeId || e.TeamId == match.AwayId), ct);
        if (inSquad != ids.Count || !mvpOk)
        {
            throw new DomainValidationException("sheet", "Súmula com jogador fora do elenco.");
        }
    }

    private async Task<(Season Season, Match Match)> MatchOfAsync(Guid matchId, Invite invite, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId && m.SeasonId == invite.SeasonId, ct)
            ?? throw new DomainValidationException("matchId", "Partida não encontrada neste campeonato.");
        if (match.HomeId != invite.TeamId && match.AwayId != invite.TeamId)
        {
            throw new DomainValidationException("matchId", "A partida não é deste participante.");
        }

        if (match.State != MatchState.Scheduled)
        {
            throw new DomainValidationException("matchId", "A partida já tem resultado.");
        }

        var season = await db.Seasons.AsNoTracking().FirstAsync(s => s.Id == invite.SeasonId, ct);
        return (season, match);
    }

    private Task<List<InboxItem>> PendingResultsAsync(Guid matchId, CancellationToken ct) =>
        db.InboxItems.Where(i => i.MatchId == matchId && i.Kind == SubmissionKind.MatchResult && i.Status == InboxStatus.Pending).ToListAsync(ct);

    private async Task<byte[]> ReencodeAsync(RemoteSubmission item, AssetKind kind, CancellationToken ct)
    {
        if (!item.HasImage)
        {
            throw new DomainValidationException("image", "Envio sem imagem.");
        }

        await using var stream = new MemoryStream(await inbox.ImageAsync(item.Id, ct));
        return (await images.ProcessAsync(stream, kind, ct)).Content; // re-encoded, no metadata
    }

    /// <summary>The invite as this machine knows it, at the moment the Worker accepted the submission.</summary>
    private async Task EnsureValidAtAsync(Invite invite, DateTimeOffset submittedAt, CancellationToken ct)
    {
        if (invite.RevokedAt is { } revoked && revoked <= submittedAt)
        {
            throw new DomainValidationException("invite", "Enviado depois da revogação do convite.");
        }

        if (invite.ExpiresAt <= submittedAt)
        {
            throw new DomainValidationException("invite", "Enviado depois do vencimento do convite.");
        }

        if (invite.ParentId is { } parentId)
        {
            var parent = await db.Invites.AsNoTracking().FirstOrDefaultAsync(i => i.Id == parentId, ct);
            if (parent is null || (parent.RevokedAt is { } r && r <= submittedAt) || parent.ExpiresAt <= submittedAt)
            {
                throw new DomainValidationException("invite", "Convite do capitão revogado ou vencido.");
            }
        }
    }

    /// <summary>
    /// D16 limits a player registration can never pass: start of a short tournament (nobody added later can play) and
    /// the end of the transfer window after the freeze. Null while neither applies.
    /// </summary>
    private async Task<DateTimeOffset?> RegistrationClosesAtAsync(Season season, CancellationToken ct)
    {
        if (season.Modality != Modality.Clubs)
        {
            return null;
        }

        DateTimeOffset? closes = null;
        if (season.EventType == EventType.ShortTournament)
        {
            closes = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id && m.ScheduledAt != null).MinAsync(m => m.ScheduledAt, ct);
        }

        if (season.IsFrozen && season.ClubsRules is { TransferWindowEnd: { } end, TransferWindowStart: not null })
        {
            var windowEnd = LeagueTime.FromLocal(end.AddDays(1).ToDateTime(TimeOnly.MinValue));
            closes = closes is null || windowEnd < closes ? windowEnd : closes;
        }

        if (season.Status is SeasonStatus.Finished or SeasonStatus.Archived)
        {
            closes = clock.GetUtcNow();
        }

        return closes;
    }

    private async Task RefreshInvitesAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var active = await db.Invites.AsNoTracking().Where(i => i.RevokedAt == null && i.ExpiresAt > now).ToListAsync(ct);
        if (active.Count == 0)
        {
            return;
        }

        var seasonIds = active.Select(i => i.SeasonId).Distinct().ToList();
        var seasons = await db.Seasons.AsNoTracking().Where(s => seasonIds.Contains(s.Id)).ToListAsync(ct);
        var closes = new Dictionary<Guid, DateTimeOffset?>();
        foreach (var season in seasons)
        {
            closes[season.Id] = await RegistrationClosesAtAsync(season, ct);
        }

        await inbox.RegisterInvitesAsync(active.Select(i => Remote(i, closes.GetValueOrDefault(i.SeasonId))).ToList(), ct);
    }

    /// <summary>Best effort: the decision is kept here and sent again on the next pull if the Worker is unreachable.</summary>
    private async Task ReportAsync(CancellationToken ct)
    {
        if (!inbox.IsConfigured)
        {
            return;
        }

        var decided = await db.InboxItems.Where(i => i.Status != InboxStatus.Pending && i.ReportedAt == null).Take(200).ToListAsync(ct);
        if (decided.Count == 0)
        {
            return;
        }

        try
        {
            await inbox.ReportAsync(decided.Select(i => new RemoteReceipt(i.Id, i.Status == InboxStatus.Approved ? "approved" : "rejected", i.Reason)).ToList(), ct);
        }
        catch (UnavailableException)
        {
            return; // sent again on the next pull
        }

        var now = clock.GetUtcNow();
        foreach (var item in decided)
        {
            item.MarkReported(now);
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>New participant + squad entry in one save (all or nothing), with the same rules as the admin screens.</summary>
    private async Task ApplyRegistrationAsync(PlayerRegistrationPayload p, Season season, DateTimeOffset now, CancellationToken ct)
    {
        var platform = await db.Platforms.AsNoTracking().FirstOrDefaultAsync(x => x.Code == p.Platform, ct)
            ?? throw new DomainValidationException("platform", "Plataforma não encontrada.");

        // R6: one person = one participant. The same identifier (EA ID, PSN, gamertag...) is the same person: the
        // approval registers the existing player instead of creating a duplicate.
        var person = await Griffy.Application.Participants.IdentityRules.FindAsync(db, p.IdentityKind, p.Gamertag, null, ct);
        if (person is { ArchivedAt: not null })
        {
            throw new DomainValidationException("gamertag", $"Este identificador é de {person.DisplayName}, que está arquivado. Restaure o cadastro antes de aprovar.");
        }

        if (person is null)
        {
            if (await db.Participants.AnyAsync(x => x.DisplayName == p.DisplayName, ct))
            {
                throw new DomainValidationException("displayName", "Já existe um participante com esse nome. Recuse o envio ou ajuste o cadastro.");
            }

            var today = DateOnly.FromDateTime(LeagueTime.ToLocal(now));
            person = Participant.Create(new ParticipantData(p.DisplayName, null, ParticipantStatus.Active,
                $"Inscrito por convite (termos {p.TermsVersion}).", season.IsDemo, [platform.Id],
                [new PlatformIdentityData(p.IdentityKind, p.Gamertag, false)]), today);
            db.Participants.Add(person);
        }

        var entries = await db.RosterEntries.Where(e => e.SeasonId == season.Id).ToListAsync(ct);
        var entry = RosterRules.Add(season, season.ClubsRules ?? ClubsRules.Default, entries, p.TeamId, person.Id, p.Position, now);
        db.RosterEntries.Add(entry);
        // Signed up through a Pro Clubs link: the player also joins the team's permanent squad (DP-58: other teams kept).
        var memberships = await db.TeamMembers.Where(m => m.ParticipantId == person.Id).ToListAsync(ct);
        if (TeamMembership.Join(memberships, person.Id, p.TeamId, p.Position, now) is { } member)
        {
            db.TeamMembers.Add(member);
        }

        await guard.EnsureAsync(season, ct); // R1/R3 (D21)
    }

    private void EnsureConfigured()
    {
        if (!signer.IsConfigured || !inbox.IsConfigured || share.SiteUrl is null)
        {
            throw new DomainValidationException("inbox",
                "Escrita pública não configurada: defina Invites, Inbox e Publishing:SiteUrl nos user-secrets (docs/deploy.md).");
        }
    }

    private static RemoteInvite Remote(Invite i, DateTimeOffset? closes) => new(
        i.Id,
        InviteSigner.KindClaim(i.Kind),
        i.SeasonId,
        i.TeamId,
        i.ExpiresAt.ToUnixTimeMilliseconds(),
        i.MaxUses,
        i.RevokedAt?.ToUnixTimeMilliseconds(),
        closes?.ToUnixTimeMilliseconds());

    private async Task<IReadOnlyList<InviteDto>> ToDtosAsync(IReadOnlyList<Invite> invites, CancellationToken ct)
    {
        var names = await Competitors.NamesAsync(db, invites.Select(i => i.TeamId), ct);
        var ids = invites.Select(i => i.Id).ToList();
        var counts = await db.InboxItems.AsNoTracking()
            .Where(i => ids.Contains(i.InviteId) && i.Kind != SubmissionKind.PlayerInvite)
            .GroupBy(i => i.InviteId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var now = clock.GetUtcNow();
        return invites.Select(i => new InviteDto(i.Id, i.Kind, i.SeasonId, i.TeamId, names.GetValueOrDefault(i.TeamId, "?"),
            i.CreatedAt, i.ExpiresAt, i.MaxUses, i.RevokedAt, i.IsActive(now), i.ParentId is not null, counts.GetValueOrDefault(i.Id))).ToList();
    }

    private async Task<IReadOnlyList<InboxItemDto>> ToItemDtosAsync(List<InboxItem> items, CancellationToken ct)
    {
        var inviteIds = items.Select(i => i.InviteId).Distinct().ToList();
        var invites = await db.Invites.AsNoTracking().Where(i => inviteIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var matchIds = items.Where(i => i.MatchId != null).Select(i => i.MatchId!.Value).Distinct().ToList();
        var matchList = await db.Matches.AsNoTracking().Where(m => matchIds.Contains(m.Id)).ToListAsync(ct);
        var names = await Competitors.NamesAsync(db, invites.Values.Select(i => i.TeamId).Concat(matchList.SelectMany(m => new[] { m.HomeId, m.AwayId })), ct);
        var pendingResults = await db.InboxItems.AsNoTracking()
            .Where(i => i.MatchId != null && matchIds.Contains(i.MatchId!.Value) && i.Kind == SubmissionKind.MatchResult && i.Status == InboxStatus.Pending)
            .ToListAsync(ct);
        var warnings = await RegistrationWarningsAsync(items.Where(i => i.Kind == SubmissionKind.PlayerRegistration && i.Status == InboxStatus.Pending).ToList(), invites, ct);

        var result = new List<InboxItemDto>(items.Count);
        foreach (var i in items)
        {
            var teamId = invites.TryGetValue(i.InviteId, out var invite) ? invite.TeamId : Guid.Empty;
            var match = i.MatchId is { } mid ? matchList.Find(m => m.Id == mid) : null;
            var matchLabel = match is null ? null : $"{names.GetValueOrDefault(match.HomeId, "?")} x {names.GetValueOrDefault(match.AwayId, "?")}";
            ResultAgreement? agreement = null;
            if (i.Kind == SubmissionKind.MatchResult && i.Status == InboxStatus.Pending && match is not null)
            {
                var mine = SubmissionPayloads.Result(i.Payload);
                var other = pendingResults.Where(o => o.MatchId == match.Id && o.Id != i.Id)
                    .Select(o => SubmissionPayloads.Result(o.Payload))
                    .FirstOrDefault(o => o.TeamId != mine.TeamId);
                agreement = other is null ? ResultAgreement.OneSide : SameScore(mine, other) ? ResultAgreement.Agree : ResultAgreement.Diverge;
            }

            using var payload = JsonDocument.Parse(i.Payload);
            result.Add(new InboxItemDto(i.Id, i.Kind, i.InviteId, teamId, names.GetValueOrDefault(teamId, "?"), i.Status, i.Reason,
                payload.RootElement.Clone(), i.Image is not null, i.SubmittedAt, i.PulledAt, i.DecidedAt, i.Automatic, matchLabel, agreement,
                warnings.GetValueOrDefault(i.Id)));
        }

        return result;
    }

    /// <summary>
    /// D15 duplicate detection: same game id already in a squad of the championship, sent to another team, or a
    /// display name that already exists.
    /// </summary>
    private async Task<Dictionary<Guid, IReadOnlyList<string>>> RegistrationWarningsAsync(
        List<InboxItem> pending, Dictionary<Guid, Invite> invites, CancellationToken ct)
    {
        var result = new Dictionary<Guid, IReadOnlyList<string>>();
        if (pending.Count == 0)
        {
            return result;
        }

        var seasonIds = pending.Select(i => invites.TryGetValue(i.InviteId, out var inv) ? inv.SeasonId : Guid.Empty).Distinct().ToList();
        var roster = await db.RosterEntries.AsNoTracking().Where(e => seasonIds.Contains(e.SeasonId) && e.LeftAt == null).ToListAsync(ct);
        var participantIds = roster.Select(e => e.ParticipantId).Distinct().ToList();
        var people = await db.Participants.AsNoTracking().Where(p => participantIds.Contains(p.Id)).ToListAsync(ct);
        var allPending = await db.InboxItems.AsNoTracking()
            .Where(i => i.Kind == SubmissionKind.PlayerRegistration && i.Status == InboxStatus.Pending).ToListAsync(ct);
        var allInviteIds = allPending.Select(i => i.InviteId).Distinct().ToList();
        var allInvites = await db.Invites.AsNoTracking().Where(i => allInviteIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var teamNames = await Competitors.NamesAsync(db, roster.Select(e => e.TeamId).Concat(allInvites.Values.Select(i => i.TeamId)), ct);

        foreach (var item in pending)
        {
            if (!invites.TryGetValue(item.InviteId, out var invite))
            {
                continue;
            }

            var p = SubmissionPayloads.Registration(item.Payload);
            var list = new List<string>();
            foreach (var entry in roster.Where(e => e.SeasonId == invite.SeasonId))
            {
                var person = people.Find(x => x.Id == entry.ParticipantId);
                if (person is not null && person.Identities.Any(id => string.Equals(id.Value, p.Gamertag, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(entry.TeamId == invite.TeamId
                        ? "Mesmo identificador já está neste elenco."
                        : $"Mesmo identificador já está no time {teamNames.GetValueOrDefault(entry.TeamId, "?")}.");
                }
            }

            foreach (var other in allPending.Where(o => o.Id != item.Id))
            {
                if (allInvites.TryGetValue(other.InviteId, out var otherInvite) && otherInvite.SeasonId == invite.SeasonId
                    && string.Equals(SubmissionPayloads.Registration(other.Payload).Gamertag, p.Gamertag, StringComparison.OrdinalIgnoreCase))
                {
                    list.Add(otherInvite.TeamId == invite.TeamId
                        ? "Mesmo identificador enviado mais de uma vez para este time."
                        : $"Mesmo identificador também enviado para o time {teamNames.GetValueOrDefault(otherInvite.TeamId, "?")}.");
                }
            }

            if (await Griffy.Application.Participants.IdentityRules.FindAsync(db, p.IdentityKind, p.Gamertag, null, ct) is { } known)
            {
                list.Add($"Identificador já cadastrado para {known.DisplayName}: aprovar inscreve esse jogador (sem criar outro cadastro).");
            }
            else if (await db.Participants.AnyAsync(x => x.DisplayName == p.DisplayName, ct))
            {
                list.Add("Já existe um participante com este nome de exibição.");
            }

            if (list.Count > 0)
            {
                result[item.Id] = list.Distinct().ToList();
            }
        }

        return result;
    }
}
