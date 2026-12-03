using System.Text.Json;
using Griffy.Application.Arts;
using Griffy.Application.Assets;
using Griffy.Application.Common;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Inbox;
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
    bool Active);

/// <param name="Link">Shown once to the organizer; never stored nor logged (the token is in the URL fragment).</param>
public sealed record InviteCreatedDto(InviteDto Invite, string Link);

public sealed record PullResultDto(int Received, int Refused, int AlreadyHere);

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
    DateTimeOffset? DecidedAt);

public sealed record RejectInput(string Reason);

/// <summary>
/// ADR-007 on the organizer's machine: makes signed invites, pulls the Worker queue, validates every submission a
/// second time and applies it to the official database only when the organizer approves. Nothing pulled is public:
/// publication reads only the official tables, so a pending or refused item never reaches the site.
/// </summary>
public sealed class InboxService(
    IAppDbContext db,
    IInboxClient inbox,
    InviteSigner signer,
    IImageProcessor images,
    AssetService assets,
    ShareOptions share,
    TimeProvider clock)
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
        if (season.Modality != Modality.Clubs)
        {
            throw new DomainValidationException("seasonId", "Convites só existem em campeonatos de Clubs.");
        }

        if (season.Status is SeasonStatus.Finished or SeasonStatus.Archived)
        {
            throw new DomainValidationException("seasonId", "Campeonato encerrado: não gera convites.");
        }

        if (!season.Divisions.SelectMany(d => d.Registrations).Any(r => r.ParticipantId == input.TeamId))
        {
            throw new DomainValidationException("teamId", "O time não está inscrito neste campeonato.");
        }

        var invite = Invite.Create(input.Kind, input.SeasonId, input.TeamId, input.ValidityHours, input.MaxUses, clock.GetUtcNow());
        await inbox.RegisterInvitesAsync([Remote(invite)], ct); // registered in the Worker first: a link never exists only here
        db.Invites.Add(invite);
        await db.SaveChangesAsync(ct);
        var link = $"{share.SiteUrl}/convite#{signer.Sign(invite)}";
        return new InviteCreatedDto((await ToDtosAsync([invite], ct))[0], link);
    }

    /// <summary>Revokes here and in the Worker at once (the Worker refuses the link from then on).</summary>
    public async Task<InviteDto> RevokeInviteAsync(Guid id, CancellationToken ct)
    {
        EnsureConfigured();
        var invite = await db.Invites.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Convite não encontrado.");
        invite.Revoke(clock.GetUtcNow());
        await inbox.RegisterInvitesAsync([Remote(invite)], ct);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync([invite], ct))[0];
    }

    /// <summary>Pulls the Worker queue, validates every item again and stores it as pending (or refused), then acks.</summary>
    public async Task<PullResultDto> PullAsync(CancellationToken ct)
    {
        EnsureConfigured();
        var queue = await inbox.QueueAsync(ct);
        if (queue.Count == 0)
        {
            return new PullResultDto(0, 0, 0);
        }

        var ids = queue.Select(q => q.Id).ToList();
        var known = await db.InboxItems.Where(i => ids.Contains(i.Id)).Select(i => i.Id).ToHashSetAsync(ct);
        var inviteIds = queue.Select(q => q.InviteId).Distinct().ToList();
        var invites = await db.Invites.AsNoTracking().Where(i => inviteIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var now = clock.GetUtcNow();
        int received = 0, refused = 0;
        foreach (var item in queue.Where(q => !known.Contains(q.Id)))
        {
            var submittedAt = DateTimeOffset.FromUnixTimeMilliseconds(item.CreatedAt);
            var kind = Enum.TryParse<SubmissionKind>(item.Kind, ignoreCase: false, out var parsed) && Enum.IsDefined(parsed) ? parsed : (SubmissionKind?)null;
            try
            {
                if (kind is null)
                {
                    throw new DomainValidationException("kind", "Tipo de envio desconhecido.");
                }

                if (!invites.TryGetValue(item.InviteId, out var invite))
                {
                    throw new DomainValidationException("invite", "Convite desconhecido nesta máquina.");
                }

                if (invite.RevokedAt is { } revoked && revoked <= submittedAt)
                {
                    throw new DomainValidationException("invite", "Enviado depois da revogação do convite.");
                }

                if (invite.ExpiresAt <= submittedAt)
                {
                    throw new DomainValidationException("invite", "Enviado depois do vencimento do convite.");
                }

                var payload = SubmissionPayloads.Check(kind.Value, item.Payload, invite);
                byte[]? image = null;
                if (kind == SubmissionKind.TeamCrest)
                {
                    if (!item.HasImage)
                    {
                        throw new DomainValidationException("image", "Envio de escudo sem imagem.");
                    }

                    await using var stream = new MemoryStream(await inbox.ImageAsync(item.Id, ct));
                    image = (await images.ProcessAsync(stream, AssetKind.ClubCrest, ct)).Content; // re-encoded, no metadata
                }

                db.InboxItems.Add(InboxItem.Received(item.Id, item.InviteId, kind.Value, payload, image, submittedAt, now));
                received++;
            }
            catch (DomainValidationException ex)
            {
                var reason = $"Recusado na revalidação: {ex.Errors.Values.SelectMany(m => m).FirstOrDefault() ?? "dados inválidos"}";
                db.InboxItems.Add(InboxItem.Refused(item.Id, item.InviteId, kind ?? SubmissionKind.PlayerRegistration, reason, submittedAt, now));
                refused++;
            }
        }

        await db.SaveChangesAsync(ct);
        await inbox.AckAsync(ids, ct); // stored here: the Worker can forget them
        return new PullResultDto(received, refused, known.Count);
    }

    public async Task<IReadOnlyList<InboxItemDto>> ListAsync(InboxStatus? status, CancellationToken ct)
    {
        var items = await db.InboxItems.AsNoTracking()
            .Where(i => status == null || i.Status == status)
            .OrderBy(i => i.SubmittedAt)
            .ToListAsync(ct);
        var inviteIds = items.Select(i => i.InviteId).Distinct().ToList();
        var invites = await db.Invites.AsNoTracking().Where(i => inviteIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var teams = await Competitors.NamesAsync(db, invites.Values.Select(i => i.TeamId), ct);
        return items.Select(i =>
        {
            var teamId = invites.TryGetValue(i.InviteId, out var invite) ? invite.TeamId : Guid.Empty;
            using var payload = JsonDocument.Parse(i.Payload);
            return new InboxItemDto(i.Id, i.Kind, i.InviteId, teamId, teams.GetValueOrDefault(teamId, "?"), i.Status, i.Reason,
                payload.RootElement.Clone(), i.Image is not null, i.SubmittedAt, i.PulledAt, i.DecidedAt);
        }).ToList();
    }

    /// <summary>Private image of a pending crest submission (already re-encoded).</summary>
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

        if (item.Kind == SubmissionKind.PlayerRegistration)
        {
            await ApplyRegistrationAsync(SubmissionPayloads.Registration(item.Payload), season, now, ct);
        }
        else
        {
            var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == invite.TeamId, ct) ?? throw new NotFoundException("Time não encontrado.");
            await using var stream = new MemoryStream(item.Image ?? throw new DomainValidationException("image", "Envio sem imagem."));
            var asset = await assets.UploadAsync(stream, AssetKind.ClubCrest, ct);
            team.SetCrest(asset.Id);
        }

        item.Approve(now);
        await db.SaveChangesAsync(ct);
        return (await ListAsync(null, ct)).First(i => i.Id == id);
    }

    public async Task<InboxItemDto> RejectAsync(Guid id, RejectInput input, CancellationToken ct)
    {
        var item = await db.InboxItems.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Envio não encontrado.");
        item.Reject(input.Reason, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return (await ListAsync(null, ct)).First(i => i.Id == id);
    }

    /// <summary>New participant + squad entry in one save (all or nothing), with the same rules as the admin screens.</summary>
    private async Task ApplyRegistrationAsync(PlayerRegistrationPayload p, Season season, DateTimeOffset now, CancellationToken ct)
    {
        var platform = await db.Platforms.AsNoTracking().FirstOrDefaultAsync(x => x.Code == p.Platform, ct)
            ?? throw new DomainValidationException("platform", "Plataforma não encontrada.");
        if (await db.Participants.AnyAsync(x => x.DisplayName == p.DisplayName, ct))
        {
            throw new DomainValidationException("displayName", "Já existe um participante com esse nome. Recuse o envio ou ajuste o cadastro.");
        }

        var today = DateOnly.FromDateTime(LeagueTime.ToLocal(now));
        var participant = Participant.Create(new ParticipantData(p.DisplayName, null, ParticipantStatus.Active,
            $"Inscrito por convite (termos {p.TermsVersion}).", season.IsDemo, [platform.Id],
            [new PlatformIdentityData(p.IdentityKind, p.Gamertag, false)]), today);
        var entries = await db.RosterEntries.Where(e => e.SeasonId == season.Id).ToListAsync(ct);
        var entry = RosterRules.Add(season, season.ClubsRules ?? ClubsRules.Default, entries, p.TeamId, participant.Id, p.Position, now);
        db.Participants.Add(participant);
        db.RosterEntries.Add(entry);
    }

    private void EnsureConfigured()
    {
        if (!signer.IsConfigured || !inbox.IsConfigured || share.SiteUrl is null)
        {
            throw new DomainValidationException("inbox",
                "Escrita pública não configurada: defina Invites, Inbox e Publishing:SiteUrl nos user-secrets (docs/deploy.md).");
        }
    }

    private static RemoteInvite Remote(Invite i) => new(
        i.Id, i.Kind == InviteKind.Captain ? "captain" : "player", i.SeasonId, i.TeamId,
        i.ExpiresAt.ToUnixTimeMilliseconds(), i.MaxUses, i.RevokedAt?.ToUnixTimeMilliseconds());

    private async Task<IReadOnlyList<InviteDto>> ToDtosAsync(IReadOnlyList<Invite> invites, CancellationToken ct)
    {
        var names = await Competitors.NamesAsync(db, invites.Select(i => i.TeamId), ct);
        var now = clock.GetUtcNow();
        return invites.Select(i => new InviteDto(i.Id, i.Kind, i.SeasonId, i.TeamId, names.GetValueOrDefault(i.TeamId, "?"),
            i.CreatedAt, i.ExpiresAt, i.MaxUses, i.RevokedAt, i.IsActive(now))).ToList();
    }
}
