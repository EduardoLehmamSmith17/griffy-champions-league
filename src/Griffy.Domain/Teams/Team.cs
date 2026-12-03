using System.Text.RegularExpressions;
using Griffy.Domain.Catalog;
using Griffy.Domain.Common;

namespace Griffy.Domain.Teams;

/// <summary>
/// D14: a Clubs (Pro Clubs) team, the competitor of Clubs championships. It exists across championships; the squad of
/// each championship is its <see cref="RosterEntry"/> list, which also gives every player's team history.
/// </summary>
public sealed partial class Team
{
    private Team()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Abbreviation shown in tables and games (2 to 5 letters or digits, upper case).</summary>
    public string ShortName { get; private set; } = string.Empty;

    public string PrimaryColor { get; private set; } = "#C9A45C";

    public string? SecondaryColor { get; private set; }

    /// <summary>Platform the team plays on (crossplay follows the championship's platform policy).</summary>
    public Guid PlatformId { get; private set; }

    public Guid? CrestAssetId { get; private set; }

    public bool IsDemo { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Team Create(TeamData data, DateTimeOffset now)
    {
        var team = new Team { Id = Guid.CreateVersion7(), CreatedAt = now };
        team.Update(data);
        return team;
    }

    public void Update(TeamData data)
    {
        var v = new Validator();
        var name = v.Text(data.Name, "name", "Nome", 2, 40);
        var shortName = (data.ShortName ?? string.Empty).Trim().ToUpperInvariant();
        v.Require(ShortNamePattern().IsMatch(shortName), "shortName", "Sigla deve ter de 2 a 5 letras ou números.");
        var primary = Club.NormalizeColor(data.PrimaryColor);
        v.Require(primary is not null, "primaryColor", "Cor principal deve estar no formato #RRGGBB.");
        string? secondary = null;
        if (!string.IsNullOrWhiteSpace(data.SecondaryColor))
        {
            secondary = Club.NormalizeColor(data.SecondaryColor);
            v.Require(secondary is not null, "secondaryColor", "Cor secundária deve estar no formato #RRGGBB.");
        }

        v.Require(data.PlatformId != Guid.Empty, "platformId", "Escolha a plataforma do time.");
        v.ThrowIfInvalid();

        Name = name;
        ShortName = shortName;
        PrimaryColor = primary!;
        SecondaryColor = secondary;
        PlatformId = data.PlatformId;
        IsDemo = data.IsDemo;
    }

    public void SetCrest(Guid? assetId) => CrestAssetId = assetId;

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    [GeneratedRegex("^[A-Z0-9]{2,5}$", RegexOptions.CultureInvariant)]
    private static partial Regex ShortNamePattern();
}

public sealed record TeamData(string Name, string ShortName, string PrimaryColor, string? SecondaryColor, Guid PlatformId, bool IsDemo);
