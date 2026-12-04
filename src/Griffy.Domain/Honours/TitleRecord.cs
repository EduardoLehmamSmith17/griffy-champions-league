using Griffy.Domain.Common;
using Griffy.Domain.Competition;

namespace Griffy.Domain.Honours;

public enum TitleSource
{
    /// <summary>Proposed by the system (table or bracket) and confirmed by the organizer.</summary>
    Computed = 0,

    /// <summary>Chosen by the organizer (different from the proposal, or format without a decider) with a public reason.</summary>
    Organizer = 1,

    /// <summary>Imported from championships played before the system existed.</summary>
    Historical = 2,
}

/// <summary>
/// A podium place (1st, 2nd or 3rd) of one division of a finished championship (PRD §11). Append-only: reopening a
/// season revokes its records with a public reason instead of deleting them.
/// </summary>
public sealed class TitleRecord
{
    private TitleRecord()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Null for historical imports (no championship in the system).</summary>
    public Guid? SeasonId { get; private set; }

    public Guid? DivisionId { get; private set; }

    public string SeasonLabel { get; private set; } = string.Empty;

    public string DivisionName { get; private set; } = string.Empty;

    public string GameVersion { get; private set; } = string.Empty;

    public CompetitionCategory Category { get; private set; }

    /// <summary>DP-13: title importance (1 to 5 stars).</summary>
    public int Weight { get; private set; }

    /// <summary>1 = champion, 2 = runner-up, 3 = third place.</summary>
    public int Position { get; private set; }

    public Guid ParticipantId { get; private set; }

    /// <summary>The division was decided in a final (knockout); used by "Mais finais disputadas".</summary>
    public bool HadFinal { get; private set; }

    public TitleSource Source { get; private set; }

    public string? PublicReason { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedReason { get; private set; }

    public bool IsActive => RevokedAt is null;

    public static TitleRecord Create(
        Guid? seasonId,
        Guid? divisionId,
        string seasonLabel,
        string divisionName,
        string gameVersion,
        CompetitionCategory category,
        int weight,
        int position,
        Guid participantId,
        bool hadFinal,
        TitleSource source,
        string? publicReason,
        DateTimeOffset now)
    {
        var v = new Validator();
        var label = v.Text(seasonLabel, "seasonLabel", "Campeonato", 2, 140);
        var division = v.Text(divisionName, "divisionName", "Divisão", 1, 40);
        var version = v.Text(gameVersion, "gameVersion", "Versão do jogo", 1, 80);
        v.Require(weight is >= 1 and <= 5, "weight", "Peso do título deve ser de 1 a 5 estrelas.");
        v.Require(position is >= 1 and <= 3, "position", "Posição deve ser 1º, 2º ou 3º.");
        v.Require(category != CompetitionCategory.Friendly, "category", "Amistoso não dá título.");
        v.Require(participantId != Guid.Empty, "participantId", "Informe o jogador.");
        var reason = v.OptionalText(publicReason, "publicReason", "Motivo público", 500);
        v.Require(source == TitleSource.Computed || reason is { Length: >= 5 }, "publicReason", "Explique o motivo público (mínimo de 5 caracteres).");
        v.ThrowIfInvalid();

        return new TitleRecord
        {
            Id = Guid.CreateVersion7(),
            SeasonId = seasonId,
            DivisionId = divisionId,
            SeasonLabel = label,
            DivisionName = division,
            GameVersion = version,
            Category = category,
            Weight = weight,
            Position = position,
            ParticipantId = participantId,
            HadFinal = hadFinal,
            Source = source,
            PublicReason = reason,
            RecordedAt = now,
        };
    }

    public void Revoke(string publicReason, DateTimeOffset now)
    {
        var v = new Validator();
        var reason = v.Text(publicReason, "publicReason", "Motivo público", 5, 500);
        v.ThrowIfInvalid();
        RevokedAt ??= now;
        RevokedReason ??= reason;
    }
}

/// <summary>Organizer settings for rankings and rivalries (single row).</summary>
public sealed partial class LeagueSettings
{
    public static readonly Guid SingletonId = new("0193a000-0000-7000-8000-00000000f001");

    private LeagueSettings()
    {
    }

    public Guid Id { get; private set; } = SingletonId;

    /// <summary>Minimum matches between two players before a rivalry label is shown (decided default: 10).</summary>
    public int RivalryMinimumMatches { get; private set; } = 10;

    /// <summary>Minimum official matches to enter the "Melhor aproveitamento" ranking (PRD §11, configurable).</summary>
    public int RankingMinimumMatches { get; private set; } = 10;

    /// <summary>Brand (PROMPT 09): league name shown on the site, arts and link previews.</summary>
    public string LeagueName { get; private set; } = DefaultLeagueName;

    /// <summary>Short line under the league name on the public home.</summary>
    public string? Tagline { get; private set; }

    /// <summary>League logo (validated, re-encoded image). Null: the built-in Griffy emblem.</summary>
    public Guid? LogoAssetId { get; private set; }

    /// <summary>Instagram profile (without @), shown on arts, captions and the site. Optional.</summary>
    public string? Instagram { get; private set; }

    public const string DefaultLeagueName = "Griffy Champions League";

    /// <summary>E8 (LGPD): public e-mail for data requests (export or removal), shown on the privacy page. Optional.</summary>
    public string? ContactEmail { get; private set; }

    /// <summary>
    /// E8: words the organizer wants flagged in names (offensive). Only a warning in the admin (decided on 03/12/2026):
    /// nothing is refused automatically.
    /// </summary>
    public List<string> FlaggedTerms { get; private set; } = [];

    public const int MaxFlaggedTerms = 500;

    public void UpdateContact(string? email)
    {
        var v = new Validator();
        var value = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        v.Require(value is null || (value.Length <= 254 && EmailAddress().IsMatch(value)), "contactEmail", "Informe um e-mail válido.");
        v.ThrowIfInvalid();
        ContactEmail = value;
    }

    public void SetFlaggedTerms(IEnumerable<string> terms)
    {
        var list = terms.Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var v = new Validator();
        v.Require(list.Count <= MaxFlaggedTerms, "flaggedTerms", $"No máximo {MaxFlaggedTerms} termos.");
        v.Require(list.All(t => t.Length is >= 2 and <= 40), "flaggedTerms", "Cada termo deve ter de 2 a 40 caracteres.");
        v.ThrowIfInvalid();
        FlaggedTerms = list;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^[^@\s<>""']+@[^@\s<>""']+\.[^@\s<>""']{2,}$")]
    private static partial System.Text.RegularExpressions.Regex EmailAddress();

    public void UpdateBrand(string leagueName, string? tagline, string? instagram = null)
    {
        var v = new Validator();
        var name = v.Text(leagueName, "leagueName", "Nome da liga", 3, 80);
        var line = v.OptionalText(tagline, "tagline", "Frase de apresentação", 140);
        var handle = string.IsNullOrWhiteSpace(instagram) ? null : instagram.Trim().TrimStart('@');
        v.Require(handle is null || InstagramHandle().IsMatch(handle), "instagram",
            "Use só o nome do perfil (letras, números, ponto e _), até 30 caracteres. Ex.: griffy.fc");
        v.ThrowIfInvalid();
        LeagueName = name;
        Tagline = line;
        Instagram = handle;
    }

    public void SetLogo(Guid? assetId) => LogoAssetId = assetId;

    [System.Text.RegularExpressions.GeneratedRegex("^[A-Za-z0-9._]{1,30}$")]
    private static partial System.Text.RegularExpressions.Regex InstagramHandle();

    public static LeagueSettings Default() => new();

    public void Update(int rivalryMinimumMatches, int rankingMinimumMatches)
    {
        var v = new Validator();
        v.Require(rivalryMinimumMatches is >= 2 and <= 100, "rivalryMinimumMatches", "Use de 2 a 100 confrontos.");
        v.Require(rankingMinimumMatches is >= 1 and <= 200, "rankingMinimumMatches", "Use de 1 a 200 partidas.");
        v.ThrowIfInvalid();
        RivalryMinimumMatches = rivalryMinimumMatches;
        RankingMinimumMatches = rankingMinimumMatches;
    }
}
