using Griffy.Domain.Common;

namespace Griffy.Domain.Regulations;

/// <summary>
/// One version of a championship regulation (PROMPT 09). While the season is open the organizer edits the draft;
/// when registrations close it is frozen with the engine rules (PRD §6). Later changes create a new frozen version
/// with a public reason; finished championships never change. Markdown, rendered on the site with sanitization.
/// </summary>
public sealed class RegulationVersion
{
    public const int MaxLength = 50_000;

    /// <summary>Replaced, when rendering, by the engine parameters of the season (texto e sistema nunca divergem).</summary>
    public const string EnginePlaceholder = "{{regras-do-motor}}";

    private RegulationVersion()
    {
    }

    public Guid Id { get; private set; }

    public Guid SeasonId { get; private set; }

    public int Number { get; private set; }

    public string Markdown { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? FrozenAt { get; private set; }

    public string? PublicReason { get; private set; }

    public bool IsFrozen => FrozenAt is not null;

    public static RegulationVersion Create(Guid seasonId, int number, string markdown, string? publicReason, bool frozen, DateTimeOffset now)
    {
        var v = new Validator();
        var text = v.MultilineText(markdown, "markdown", "Regulamento", 20, MaxLength);
        var reason = v.OptionalText(publicReason, "publicReason", "Motivo público", 500);
        v.Require(number == 1 || reason is { Length: >= 5 }, "publicReason", "Explique o motivo público da nova versão (mínimo de 5 caracteres).");
        v.ThrowIfInvalid();
        return new RegulationVersion
        {
            Id = Guid.CreateVersion7(),
            SeasonId = seasonId,
            Number = number,
            Markdown = text,
            CreatedAt = now,
            FrozenAt = frozen ? now : null,
            PublicReason = reason,
        };
    }

    public void Edit(string markdown)
    {
        if (IsFrozen)
        {
            throw new DomainValidationException("markdown", "Versão congelada: crie uma nova versão com motivo público.");
        }

        var v = new Validator();
        var text = v.MultilineText(markdown, "markdown", "Regulamento", 20, MaxLength);
        v.ThrowIfInvalid();
        Markdown = text;
    }

    public void Freeze(DateTimeOffset now) => FrozenAt ??= now;
}
