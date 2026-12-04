using Griffy.Application.Common;
using Griffy.Application.Matches;
using Griffy.Domain.Common;
using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace Griffy.Application.Competitions;

/// <summary>
/// R8 (D21, ADR-009): the single check of the participation rules, called by every entry point that puts people in a
/// championship (manual registration, link approval, Pro Clubs squads, clone, restore, modality change, draw) after the
/// change and before saving. Throws with the rule and the championship in conflict; otherwise keeps the
/// <see cref="ParticipationClaim"/> rows of the championship in step, so the unique indexes block any race (R9).
/// </summary>
public sealed class ParticipationGuard(IAppDbContext db, TimeProvider clock)
{
    public async Task EnsureAsync(Season season, CancellationToken ct)
    {
        var claims = await db.ParticipationClaims.Where(c => c.SeasonId == season.Id).ToListAsync(ct);
        var members = (await MembersAsync([season], ct))[season.Id];

        var duplicated = ParticipationRules.Duplicated(members);
        if (duplicated.Count > 0)
        {
            var names = await NamesAsync(duplicated, ct);
            var rule = season.Modality == Modality.Clubs ? "R3" : "R2";
            throw new DomainValidationException("registrations",
                $"{rule}: {Join(names.Values)} aparece em mais de um time ou inscrição deste campeonato. Cada pessoa joga por um só competidor.");
        }

        var active = ParticipationRules.ActivePeople(season, members, await EliminatedAsync(season, ct));
        if (active.Count > 0)
        {
            await EnsureNoOtherChampionshipAsync(season, active, ct);
        }

        // Keep the claims of this championship equal to the people it holds.
        foreach (var stale in claims.Where(c => !active.Contains(c.PersonId) || c.Modality != season.Modality))
        {
            db.ParticipationClaims.Remove(stale);
        }

        var held = claims.Where(c => active.Contains(c.PersonId) && c.Modality == season.Modality).Select(c => c.PersonId).ToHashSet();
        var joining = active.Where(p => !held.Contains(p)).ToList();
        if (joining.Count == 0)
        {
            return;
        }

        // Claims of championships that no longer hold these people (checked above) are released now.
        var released = await db.ParticipationClaims
            .Where(c => joining.Contains(c.PersonId) && c.Modality == season.Modality && c.SeasonId != season.Id)
            .ToListAsync(ct);
        db.ParticipationClaims.RemoveRange(released);
        var now = clock.GetUtcNow();
        foreach (var person in joining)
        {
            db.ParticipationClaims.Add(ParticipationClaim.Create(person, season, now));
        }
    }

    /// <summary>
    /// E4: people of the list that another championship of the modality holds right now (outside <paramref name="exclude"/>),
    /// with that championship's name. Used before giving a final slot (decided on 03/12/2026: the slot passes on).
    /// </summary>
    public async Task<Dictionary<Guid, string>> ActiveElsewhereAsync(Modality modality, IReadOnlyCollection<Guid> people, IReadOnlySet<Guid> exclude, CancellationToken ct)
    {
        var result = new Dictionary<Guid, string>();
        if (people.Count == 0)
        {
            return result;
        }

        var others = (await db.Seasons
            .Where(s => s.Modality == modality && !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Finished)
            .ToListAsync(ct)).Where(s => !exclude.Contains(s.Id)).ToList();
        var membersOf = await MembersAsync(others, ct);
        var wanted = people.ToHashSet();
        foreach (var other in others)
        {
            var overlap = membersOf[other.Id].Where(m => wanted.Contains(m.PersonId)).ToList();
            if (overlap.Count == 0)
            {
                continue;
            }

            foreach (var person in ParticipationRules.ActivePeople(other, overlap, await EliminatedAsync(other, ct)))
            {
                result.TryAdd(person, $"{other.Name} · {other.Edition}");
            }
        }

        return result;
    }

    /// <summary>R1/R4/R5: nobody active here may be active in another championship of the same modality.</summary>
    private async Task EnsureNoOtherChampionshipAsync(Season season, IReadOnlySet<Guid> active, CancellationToken ct)
    {
        var others = await db.Seasons
            .Where(s => s.Id != season.Id && s.Modality == season.Modality && !s.IsDemo && s.ArchivedAt == null && s.Status != SeasonStatus.Finished)
            .ToListAsync(ct);
        if (others.Count == 0)
        {
            return;
        }

        var membersOf = await MembersAsync(others, ct);
        var conflicts = new List<(Guid Person, Season Other)>();
        foreach (var other in others)
        {
            var overlap = membersOf[other.Id].Where(m => active.Contains(m.PersonId)).ToList();
            if (overlap.Count == 0)
            {
                continue;
            }

            var stillThere = ParticipationRules.ActivePeople(other, overlap, await EliminatedAsync(other, ct));
            conflicts.AddRange(stillThere.Select(p => (p, other)));
        }

        if (conflicts.Count == 0)
        {
            return;
        }

        var names = await NamesAsync(conflicts.Select(c => c.Person).Distinct().ToList(), ct);
        var lines = conflicts.GroupBy(c => c.Other.Id).Take(3).Select(g =>
        {
            var other = g.First().Other;
            return $"{Join(g.Select(c => names[c.Person]))} já joga {other.Name} · {other.Edition}";
        });
        throw new DomainValidationException("registrations",
            $"R1: {string.Join("; ", lines)}. Uma pessoa só pode estar ativa em uma competição por modalidade "
            + $"({Modalities.Label(season.Modality)}) até ser eliminada ou a competição terminar.");
    }

    /// <summary>People of each championship: the registered players, or the active squads of the Pro Clubs teams.</summary>
    private async Task<Dictionary<Guid, List<SeasonMember>>> MembersAsync(IReadOnlyList<Season> seasons, CancellationToken ct)
    {
        var result = seasons.ToDictionary(s => s.Id, _ => new List<SeasonMember>());
        var clubs = seasons.Where(s => s.Modality == Modality.Clubs).Select(s => s.Id).ToList();
        if (clubs.Count > 0)
        {
            // Tracking load: the context then holds every squad row, including the ones this request is adding or ending.
            await db.RosterEntries.Where(e => clubs.Contains(e.SeasonId)).LoadAsync(ct);
        }

        foreach (var season in seasons)
        {
            var competitors = season.Divisions.SelectMany(d => d.Registrations).Select(r => r.ParticipantId).ToHashSet();
            if (season.Modality == Modality.Clubs)
            {
                // DP-57: an exempt entry (substitute team of a final) never holds the player under R1.
                result[season.Id].AddRange(db.RosterEntries.Local
                    .Where(e => e.SeasonId == season.Id && e.LeftAt == null && !e.ParticipationExempt && competitors.Contains(e.TeamId))
                    .Select(e => new SeasonMember(e.ParticipantId, e.TeamId)));
            }
            else
            {
                result[season.Id].AddRange(competitors.Select(id => new SeasonMember(id, id)));
            }
        }

        return result;
    }

    private async Task<IReadOnlySet<Guid>> EliminatedAsync(Season season, CancellationToken ct)
    {
        if (season.KeepActiveUntilFinished || season.Divisions.All(d => d.Bracket.Count == 0))
        {
            return new HashSet<Guid>();
        }

        var knockout = await db.Matches.AsNoTracking().Where(m => m.SeasonId == season.Id && m.Stage == MatchStage.Knockout).ToListAsync(ct);
        return ParticipationRules.Eliminated(season, division =>
            BracketProgress.Resolve(division.Bracket, KnockoutService.Legs(division.Bracket, knockout.Where(m => m.DivisionId == division.Id).ToList())));
    }

    private async Task<Dictionary<Guid, string>> NamesAsync(IReadOnlyList<Guid> people, CancellationToken ct)
    {
        var known = await db.Participants.AsNoTracking().Where(p => people.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        foreach (var added in db.Participants.Local.Where(p => people.Contains(p.Id)))
        {
            known[added.Id] = added.DisplayName; // created in this request (link sign-up)
        }

        return people.ToDictionary(p => p, p => known.GetValueOrDefault(p, "?"));
    }

    private static string Join(IEnumerable<string> names)
    {
        var list = names.Distinct().ToList();
        return list.Count <= 3 ? string.Join(", ", list) : $"{string.Join(", ", list.Take(3))} e mais {list.Count - 3}";
    }
}
