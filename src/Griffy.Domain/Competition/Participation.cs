using Griffy.Domain.Competition.Engine;

namespace Griffy.Domain.Competition;

/// <summary>
/// R9 (ADR-009): the database guarantee of the participation rules. One row per person and championship where the
/// person is active; unique per (person, championship) — R2/R3 — and per (person, modality) — R1. Two operations at
/// the same time can never both pass: the second one hits the unique index.
/// Rows of championships that stopped holding the person (finished, archived, person eliminated) are removed lazily
/// the next time the person joins another championship of the same modality.
/// </summary>
public sealed class ParticipationClaim
{
    /// <summary>Name of the unique index of R1 (the API turns a violation into a clear message).</summary>
    public const string OneActivePerModalityIndex = "IX_participation_claims_PersonId_Modality";

    private ParticipationClaim()
    {
    }

    /// <summary>The person (participant), never a team.</summary>
    public Guid PersonId { get; private set; }

    public Guid SeasonId { get; private set; }

    /// <summary>Participation category (D21): the modality of the championship.</summary>
    public Modality Modality { get; private set; }

    public DateTimeOffset ClaimedAt { get; private set; }

    public static ParticipationClaim Create(Guid personId, Season season, DateTimeOffset now) =>
        new() { PersonId = personId, SeasonId = season.Id, Modality = season.Modality, ClaimedAt = now };
}

/// <summary>A person inside a championship: the person and the competitor (the person itself, or the Pro Clubs team).</summary>
public sealed record SeasonMember(Guid PersonId, Guid CompetitorId);

/// <summary>
/// MVP 3 participation rules R1–R5 (D21, ADR-009), pure.
/// R1: at most one active championship per modality. R2: one entry per person in a championship. R3: Pro Clubs, one
/// team per person in a championship. R5 (decided on 03/12/2026): active from the registration until the championship
/// finishes or the person is eliminated, unless the championship keeps everyone active until it finishes.
/// R4 (finalists stay active until the final) arrives with the event finals (E4).
/// </summary>
public static class ParticipationRules
{
    /// <summary>Only real championships hold people: demo, archived and finished ones never do.</summary>
    public static bool Holds(Season season) => !season.IsDemo && !season.IsArchived && season.Status != SeasonStatus.Finished;

    /// <summary>
    /// Competitors already out of the championship: in a division with a knockout bracket, those who did not reach it
    /// and those who lost a decided tie with nothing left to play (third place and repechage count as something to play).
    /// Without a bracket nobody is eliminated before the end.
    /// </summary>
    public static IReadOnlySet<Guid> Eliminated(Season season, Func<Division, IReadOnlyDictionary<string, TieState>> statesOf)
    {
        var result = new HashSet<Guid>();
        foreach (var division in season.Divisions.Where(d => d.Bracket.Count > 0))
        {
            var states = statesOf(division).Values.ToList();
            var inBracket = states.SelectMany(s => new[] { s.Home, s.Away }).OfType<Guid>()
                .Concat(division.Bracket.SelectMany(t => new[] { t.Home.ParticipantId, t.Away.ParticipantId }).OfType<Guid>())
                .ToHashSet();
            foreach (var registration in division.Registrations)
            {
                var id = registration.ParticipantId;
                if (!inBracket.Contains(id))
                {
                    result.Add(id); // did not qualify for the knockout
                    continue;
                }

                var lost = states.Any(s => s.Decided && (s.Loser == id || (s.DoubleDefeat && s.Winner != id && (s.Home == id || s.Away == id))));
                var pending = states.Any(s => !s.Decided && (s.Home == id || s.Away == id));
                if (lost && !pending)
                {
                    result.Add(id);
                }
            }
        }

        return result;
    }

    /// <summary>People the championship holds right now (R5).</summary>
    public static IReadOnlySet<Guid> ActivePeople(Season season, IReadOnlyCollection<SeasonMember> members, IReadOnlySet<Guid> eliminatedCompetitors) =>
        !Holds(season)
            ? new HashSet<Guid>()
            : members.Where(m => season.KeepActiveUntilFinished || !eliminatedCompetitors.Contains(m.CompetitorId)).Select(m => m.PersonId).ToHashSet();

    /// <summary>R2/R3: a person with two entries (two registrations, or two Pro Clubs teams) in the same championship.</summary>
    public static IReadOnlyList<Guid> Duplicated(IReadOnlyCollection<SeasonMember> members) =>
        members.GroupBy(m => m.PersonId).Where(g => g.Select(m => m.CompetitorId).Distinct().Count() > 1).Select(g => g.Key).ToList();
}
