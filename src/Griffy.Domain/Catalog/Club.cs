using System.Text.RegularExpressions;
using Griffy.Domain.Common;

namespace Griffy.Domain.Catalog;

public enum ClubType
{
    Club = 0,
    NationalTeam = 1,
    Special = 2,
}

/// <summary>Stable club identity across game versions. Ratings live in <see cref="ClubEdition"/>.</summary>
public sealed partial class Club
{
    private Club()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? ShortName { get; private set; }

    public string? Country { get; private set; }

    public string? League { get; private set; }

    public ClubType Type { get; private set; }

    public string PrimaryColor { get; private set; } = "#C9A45C";

    public string? SecondaryColor { get; private set; }

    public Guid? CrestAssetId { get; private set; }

    public bool IsActive { get; private set; }

    public static Club Create(ClubData data)
    {
        var club = new Club { Id = Guid.CreateVersion7(), IsActive = true };
        club.Update(data, isActive: true);
        return club;
    }

    public void Update(ClubData data, bool isActive)
    {
        var v = new Validator();
        var name = v.Text(data.Name, "name", "Nome", 1, 80);
        var shortName = v.OptionalText(data.ShortName, "shortName", "Nome curto", 20);
        var country = v.OptionalText(data.Country, "country", "País", 60);
        var league = v.OptionalText(data.League, "league", "Liga", 80);
        v.Require(Enum.IsDefined(data.Type), "type", "Tipo inválido.");
        var primary = NormalizeColor(data.PrimaryColor);
        v.Require(primary is not null, "primaryColor", "Cor principal deve estar no formato #RRGGBB.");
        string? secondary = null;
        if (!string.IsNullOrWhiteSpace(data.SecondaryColor))
        {
            secondary = NormalizeColor(data.SecondaryColor);
            v.Require(secondary is not null, "secondaryColor", "Cor secundária deve estar no formato #RRGGBB.");
        }

        v.ThrowIfInvalid();

        Name = name;
        ShortName = shortName;
        Country = country;
        League = league;
        Type = data.Type;
        PrimaryColor = primary!;
        SecondaryColor = secondary;
        IsActive = isActive;
    }

    public void SetCrest(Guid? assetId) => CrestAssetId = assetId;

    public static string? NormalizeColor(string? value)
    {
        var text = value?.Trim().ToUpperInvariant() ?? string.Empty;
        return HexColor().IsMatch(text) ? text : null;
    }

    [GeneratedRegex("^#[0-9A-F]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColor();
}

public sealed record ClubData(
    string Name,
    string? ShortName,
    string? Country,
    string? League,
    ClubType Type,
    string PrimaryColor,
    string? SecondaryColor);
