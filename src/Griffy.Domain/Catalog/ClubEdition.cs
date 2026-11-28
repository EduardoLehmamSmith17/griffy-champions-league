using Griffy.Domain.Common;

namespace Griffy.Domain.Catalog;

/// <summary>
/// A club in a specific game version, with its star rating for that edition.
/// Stars are stored in tenths (50 = 5 stars, 45 = 4.5) to avoid floating point anywhere (ADR-003).
/// </summary>
public sealed class ClubEdition
{
    public const int MinStarsTenths = 5;
    public const int MaxStarsTenths = 50;

    private ClubEdition()
    {
    }

    public Guid Id { get; private set; }

    public Guid ClubId { get; private set; }

    public Guid GameVersionId { get; private set; }

    public int StarsTenths { get; private set; }

    public int? Attack { get; private set; }

    public int? Midfield { get; private set; }

    public int? Defence { get; private set; }

    public int? Overall { get; private set; }

    public string Source { get; private set; } = string.Empty;

    public DateOnly CollectedAt { get; private set; }

    public bool IsActive { get; private set; }

    public static ClubEdition Create(Guid clubId, Guid gameVersionId, ClubEditionData data)
    {
        var edition = new ClubEdition { Id = Guid.CreateVersion7(), ClubId = clubId, GameVersionId = gameVersionId };
        edition.Update(data);
        return edition;
    }

    public void Update(ClubEditionData data)
    {
        var v = new Validator();
        v.Require(IsValidStars(data.StarsTenths), "stars", "Estrelas devem ir de 0,5 a 5, em passos de 0,5.");
        Rating(v, data.Attack, "attack", "Ataque");
        Rating(v, data.Midfield, "midfield", "Meio-campo");
        Rating(v, data.Defence, "defence", "Defesa");
        Rating(v, data.Overall, "overall", "Geral");
        var source = v.Text(data.Source, "source", "Fonte", 1, 200);
        v.Require(data.CollectedAt.Year >= 2000 && data.CollectedAt.Year <= 2100, "collectedAt", "Data da coleta inválida.");
        v.ThrowIfInvalid();

        StarsTenths = data.StarsTenths;
        Attack = data.Attack;
        Midfield = data.Midfield;
        Defence = data.Defence;
        Overall = data.Overall;
        Source = source;
        CollectedAt = data.CollectedAt;
        IsActive = data.IsActive;
    }

    public static bool IsValidStars(int starsTenths) =>
        starsTenths is >= MinStarsTenths and <= MaxStarsTenths && starsTenths % 5 == 0;

    private static void Rating(Validator v, int? value, string field, string label) =>
        v.Require(value is null or >= 1 and <= 99, field, $"{label} deve estar entre 1 e 99.");
}

public sealed record ClubEditionData(
    int StarsTenths,
    int? Attack,
    int? Midfield,
    int? Defence,
    int? Overall,
    string Source,
    DateOnly CollectedAt,
    bool IsActive = true);
