namespace Griffy.Application.Arts;

/// <summary>Output sizes: feed post, story/status and link preview (Open Graph).</summary>
public enum ArtFormat
{
    /// <summary>1080 × 1080.</summary>
    Square = 0,

    /// <summary>1080 × 1920.</summary>
    Story = 1,

    /// <summary>1200 × 630 (link previews).</summary>
    OpenGraph = 2,
}

public enum ArtKind
{
    PreMatch = 0,
    Result = 1,
    Standings = 2,
    TopScorers = 3,
    Rivalry = 4,
    Champion = 5,
    Draw = 6,

    /// <summary>Championship overview: divisions, players and format.</summary>
    Overview = 7,

    /// <summary>Upcoming games of a round (with deadlines).</summary>
    RoundFixtures = 8,

    /// <summary>Official results of a round.</summary>
    RoundResults = 9,

    /// <summary>Fewest goals conceded per game.</summary>
    BestDefence = 10,

    /// <summary>Games still to play whose deadline is in the next days.</summary>
    DeadlineAlert = 11,
}

/// <summary>What the share kit needs: a ready-to-edit caption (pt-BR) and the public link, if configured.</summary>
public sealed record ArtShare(string Caption, string? SiteUrl);

/// <summary>Public site address used in captions (Publishing:SiteUrl, not a secret). Null while there is no site.</summary>
public sealed record ShareOptions(string? SiteUrl);

/// <summary>A player on an art: name, photo and club crest (WebP bytes from the published images; optional).</summary>
public sealed record ArtPerson(string Name, byte[]? Photo, string? Club, byte[]? Crest);

/// <summary>A list line (standings, scorers, draw groups): position/label, person, value; highlighted lines are gold.</summary>
public sealed record ArtRow(string Label, ArtPerson? Person, string Text, string Value, bool Highlight);

/// <summary>
/// Everything an art shows, already confirmed by the system (results, tables, titles, draws). The renderer only
/// draws; it never reads data or decides anything.
/// </summary>
public sealed record ArtCard(
    string Kicker,
    string Title,
    string Subtitle,
    ArtPerson? Home,
    ArtPerson? Away,
    string? Center,
    IReadOnlyList<ArtRow> Rows,
    string Footer);

/// <summary>League identity on every art: name in the header, logo in the corner, Instagram in the footer.</summary>
public sealed record ArtBrand(string LeagueName, byte[]? Logo, string? Instagram)
{
    public static readonly ArtBrand Default = new("Griffy Champions League", null, null);
}

/// <summary>Deterministic image renderer (same card, same bytes). Implemented with SkiaSharp in Infrastructure.</summary>
public interface IArtRenderer
{
    byte[] Render(ArtCard card, ArtFormat format, ArtBrand? brand = null);
}

public static class ArtSizes
{
    public static (int Width, int Height) Of(ArtFormat format) => format switch
    {
        ArtFormat.Story => (1080, 1920),
        ArtFormat.OpenGraph => (1200, 630),
        _ => (1080, 1080),
    };

    /// <summary>How many list lines fit in each format.</summary>
    public static int Rows(ArtFormat format) => format switch
    {
        ArtFormat.Story => 16,
        ArtFormat.OpenGraph => 4,
        _ => 8,
    };
}
