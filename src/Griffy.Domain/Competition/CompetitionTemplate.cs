using Griffy.Domain.Common;
using Griffy.Domain.Competition.Engine;

namespace Griffy.Domain.Competition;

/// <summary>
/// Reusable configuration (rules + division structure). Never carries participants, results, statistics,
/// validations or occurrences (PRD §6 "Modelos e clonagem").
/// </summary>
public sealed class CompetitionTemplate
{
    private CompetitionTemplate()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public ScoringRules Rules { get; private set; } = ScoringRules.Default;

    public List<TemplateDivision> Divisions { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public static CompetitionTemplate FromSeason(string name, Season season, DateTimeOffset now)
    {
        var v = new Validator();
        var normalized = v.Text(name, "name", "Nome do modelo", 2, 80);
        v.ThrowIfInvalid();
        return new CompetitionTemplate
        {
            Id = Guid.CreateVersion7(),
            Name = normalized,
            Rules = season.Rules,
            Divisions = season.Divisions.OrderBy(d => d.Order).Select(d => new TemplateDivision(d.Name, d.Config)).ToList(),
            CreatedAt = now,
        };
    }
}

public sealed record TemplateDivision(string Name, DivisionConfig Config);
