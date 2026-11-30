using Griffy.Application.Arts;

namespace Griffy.Application.Publishing;

/// <summary>
/// Link preview images (Open Graph, 1200 × 630) of the public pages, regenerated at every publication with the
/// current data (league, last champion, current championship). The public build writes one HTML per page pointing
/// to <c>og/{slug}.png</c>, so WhatsApp/Discord show the right card for each link.
/// </summary>
public static class OpenGraphImages
{
    public static readonly IReadOnlyList<(string Slug, string Title, string Description)> Pages =
    [
        ("inicio", "Griffy Champions League", "Campeonato atual, último campeão e destaques"),
        ("campeonato", "Campeonato atual", "Divisões, grupos e mata-mata"),
        ("tabelas", "Tabelas", "Classificação e chaveamento"),
        ("jogos", "Jogos", "Resultados oficiais e próximos confrontos"),
        ("jogadores", "Jogadores", "Perfis com números da temporada e da carreira"),
        ("rivalidades", "Rivalidades", "Confrontos diretos com números transparentes"),
        ("hall-da-fama", "Hall da Fama", "Campeões e rankings de todas as versões"),
        ("regulamento", "Regulamento", "Regras congeladas de cada edição"),
        ("transparencia", "Transparência", "Sorteios verificáveis e histórico de correções"),
    ];

    public static string Key(string slug) => $"og/{slug}.png";

    public static IEnumerable<(string Key, ArtCard Card)> Cards(string league, PublicDashboard dashboard, PublicSeasons seasons, IReadOnlyDictionary<Guid, string> names)
    {
        var current = seasons.Seasons.FirstOrDefault(s => s.Id == dashboard.CurrentSeason?.SeasonId);
        var champion = dashboard.LastChampion;
        var championLine = champion is null ? null : $"Último campeão: {names.GetValueOrDefault(champion.ChampionId, "?")} · {champion.Season}";
        var seasonLine = current is null ? "Hub de competições EA SPORTS FC" : $"{current.Name} · {current.Edition} · {current.GameVersion}";
        var footer = $"{league} · site oficial";

        foreach (var (slug, title, description) in Pages)
        {
            var subtitle = slug == "inicio" ? championLine ?? seasonLine : seasonLine;
            yield return (Key(slug), new ArtCard(slug == "inicio" ? "Site oficial" : league, title, subtitle, null, null, null,
                [new ArtRow("•", null, description, string.Empty, false)], footer));
        }
    }
}
