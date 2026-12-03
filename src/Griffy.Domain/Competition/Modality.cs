using Griffy.Domain.Common;

namespace Griffy.Domain.Competition;

/// <summary>
/// D12: every championship has a modality. The engine (formats, verifiable draw, tables, tie-breakers) is the same for
/// all of them; what changes is the competitor and its identity. Existing championships are <see cref="RealClubs"/>.
/// Rush 5x5 is reserved for the future and is not accepted (no value until there is a decision).
/// </summary>
public enum Modality
{
    /// <summary>Real clubs of the game, drawn by stars or chosen by the organizer (MVP 1).</summary>
    RealClubs = 0,

    /// <summary>D13: each player brings their Ultimate Team; no club stage in the draw.</summary>
    UltimateTeam = 1,

    /// <summary>D14: the competitor is a team with a squad (prompt M4).</summary>
    Clubs = 2,
}

/// <summary>Who competes (ADR-006): a player (real clubs, Ultimate Team) or a team (Clubs).</summary>
public enum CompetitorKind
{
    Participant = 0,
    Team = 1,
}

/// <summary>
/// A competitor of a championship: the id the engine sees (matches, standings, draws) and what it is. In real clubs and
/// Ultimate Team the id is the participant id, so every existing result, draw and published id stays the same.
/// </summary>
public readonly record struct Competitor(Guid Id, CompetitorKind Kind);

public static class Modalities
{
    /// <summary>Every defined modality is available since prompt M4 (Clubs with teams and squads).</summary>
    public static bool IsAvailable(Modality modality) => Enum.IsDefined(modality);

    /// <summary>Portuguese name shown in messages.</summary>
    public static string Label(Modality modality) => modality switch
    {
        Modality.UltimateTeam => "Ultimate Team",
        Modality.Clubs => "Pro Clubs",
        _ => "Clubes reais",
    };

    public static CompetitorKind CompetitorKind(this Modality modality) =>
        modality == Modality.Clubs ? Competition.CompetitorKind.Team : Competition.CompetitorKind.Participant;

    /// <summary>Real clubs come from the catalog; in the other modalities nobody receives a catalog club.</summary>
    public static bool UsesCatalogClubs(this Modality modality) => modality == Modality.RealClubs;

    public static void Validate(Validator v, Modality modality)
    {
        v.Require(Enum.IsDefined(modality), "modality", "Modalidade inválida.");
    }
}

/// <summary>
/// D13: optional squad restrictions of an Ultimate Team championship, checked by evidence (squad screenshot). Every
/// field is optional; an empty set means "no restriction". Frozen with the rules and shown in the regulation.
/// </summary>
public sealed record SquadRules(
    int? MaxSquadOverall = null,
    int? MaxPlayersAboveOverall = null,
    int? AboveOverall = null,
    string? Rarity = null,
    string? League = null,
    string? Nationality = null,
    string? FreeText = null)
{
    public bool IsEmpty =>
        MaxSquadOverall is null && MaxPlayersAboveOverall is null && AboveOverall is null
        && string.IsNullOrWhiteSpace(Rarity) && string.IsNullOrWhiteSpace(League)
        && string.IsNullOrWhiteSpace(Nationality) && string.IsNullOrWhiteSpace(FreeText);

    /// <summary>Validated and trimmed copy (null when empty).</summary>
    public SquadRules? Normalize(Validator v)
    {
        v.Require(MaxSquadOverall is null or >= 40 and <= 99, "squadRules.maxSquadOverall", "Overall máximo do elenco deve ser de 40 a 99.");
        v.Require((MaxPlayersAboveOverall is null) == (AboveOverall is null), "squadRules.maxPlayersAboveOverall",
            "Informe juntos a quantidade de jogadores e o overall do limite.");
        v.Require(MaxPlayersAboveOverall is null or >= 0 and <= 23, "squadRules.maxPlayersAboveOverall", "Quantidade de jogadores deve ser de 0 a 23.");
        v.Require(AboveOverall is null or >= 40 and <= 99, "squadRules.aboveOverall", "Overall do limite deve ser de 40 a 99.");
        var rarity = v.OptionalText(Rarity, "squadRules.rarity", "Raridade", 120);
        var league = v.OptionalText(League, "squadRules.league", "Liga", 120);
        var nationality = v.OptionalText(Nationality, "squadRules.nationality", "Nacionalidade", 120);
        var freeText = v.OptionalText(FreeText, "squadRules.freeText", "Regra livre", 1000);
        var normalized = new SquadRules(MaxSquadOverall, MaxPlayersAboveOverall, AboveOverall, rarity, league, nationality, freeText);
        return normalized.IsEmpty ? null : normalized;
    }
}
