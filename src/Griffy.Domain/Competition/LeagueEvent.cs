using Griffy.Domain.Common;

namespace Griffy.Domain.Competition;

/// <summary>D20: role of a championship (competition) inside its event.</summary>
public enum CompetitionRole
{
    /// <summary>The only competition of a standalone event (every championship created before MVP 3).</summary>
    Main = 0,

    /// <summary>Side by side with the other parallels of the event, same level.</summary>
    Parallel = 1,

    /// <summary>Hierarchical (Série A, B...), promotion and relegation between editions (E4).</summary>
    Division = 2,

    /// <summary>Fed by qualification rules from the other competitions of the event (E4).</summary>
    Final = 3,
}

/// <summary>D20: what an event is, derived from its competitions (never stored: the types are combinations of the same pieces).</summary>
public enum EventKind
{
    Standalone = 0,
    ParallelIndependent = 1,
    ParallelWithFinal = 2,
    Divisions = 3,
    MixedModality = 4,
}

/// <summary>E3: how the Real Clubs parallels of an event get their clubs (chosen with the event, published in the regulation).</summary>
public enum ClubPoolMode
{
    /// <summary>Each competition builds its own pool from its configuration (as before MVP 3).</summary>
    Separate = 0,

    /// <summary>
    /// Every parallel uses the same clubs: the first official draw (of a parallel with the most players) fixes the
    /// pool; the others draw their clubs inside it. Never a repeated club inside one competition.
    /// </summary>
    Shared = 1,

    /// <summary>
    /// Each competition has its own star band (maximum stars in its configuration, e.g. A: 5★, B: 4.5★); when the
    /// band is short of clubs the pool goes down half a star at a time (decided on 03/12/2026).
    /// </summary>
    Tiered = 2,
}

/// <summary>
/// D20 (ADR-008): groups one or more related championships ("Griffy Cup Dezembro", "Copa do Streamer X").
/// Every championship belongs to exactly one event; a standalone event shares the id of its only championship.
/// Period, modalities and kind are derived from the competitions.
/// </summary>
public sealed class LeagueEvent
{
    private LeagueEvent()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Soft delete: an archived event leaves lists and the public site with all its championships.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    public bool IsArchived => ArchivedAt is not null;

    /// <summary>E3: club pool of the Real Clubs parallels.</summary>
    public ClubPoolMode ClubPool { get; private set; }

    /// <summary>E4: how many go up from each series to the one above in the next edition.</summary>
    public int Promotion { get; private set; }

    /// <summary>E4: how many go down from each series to the one below in the next edition.</summary>
    public int Relegation { get; private set; }

    public void SetPromotion(int promotion, int relegation)
    {
        var v = new Validator();
        v.Require(promotion is >= 0 and <= 16, "promotion", "Acesso: de 0 a 16 por série.");
        v.Require(relegation is >= 0 and <= 16, "relegation", "Rebaixamento: de 0 a 16 por série.");
        v.ThrowIfInvalid();
        Promotion = promotion;
        Relegation = relegation;
    }

    public static LeagueEvent Create(string name, string? description, DateTimeOffset now)
    {
        var e = new LeagueEvent { Id = Guid.CreateVersion7(), CreatedAt = now };
        e.Update(name, description);
        return e;
    }

    /// <summary>The standalone event of a championship: same id and name (created with the championship and by the migration).</summary>
    public static LeagueEvent StandaloneFor(Season season) =>
        new() { Id = season.Id, Name = season.Name, CreatedAt = season.CreatedAt, ArchivedAt = season.ArchivedAt };

    public void Update(string name, string? description, ClubPoolMode? clubPool = null)
    {
        var v = new Validator();
        v.Require(clubPool is null || Enum.IsDefined(clubPool.Value), "clubPool", "Modo de pool de clubes inválido.");
        var cleanName = v.Text(name, "name", "Nome do evento", 2, 80);
        var cleanDescription = v.OptionalText(description, "description", "Descrição", 2000);
        v.ThrowIfInvalid();
        Name = cleanName;
        Description = cleanDescription;
        ClubPool = clubPool ?? ClubPool;
    }

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    /// <summary>Kind shown to the organizer and on the site, from the role and modality of each competition.</summary>
    public static EventKind KindOf(IReadOnlyCollection<(CompetitionRole Role, Modality Modality)> competitions)
    {
        if (competitions.Select(c => c.Modality).Distinct().Count() > 1)
        {
            return EventKind.MixedModality;
        }

        if (competitions.Any(c => c.Role == CompetitionRole.Division))
        {
            return EventKind.Divisions;
        }

        if (competitions.Any(c => c.Role == CompetitionRole.Final))
        {
            return EventKind.ParallelWithFinal;
        }

        return competitions.Any(c => c.Role == CompetitionRole.Parallel) ? EventKind.ParallelIndependent : EventKind.Standalone;
    }
}
