using Griffy.Application.Arts;
using Shouldly;

namespace Griffy.Api.Tests.Arts;

/// <summary>PROMPT 10: share captions are deterministic and built only from the confirmed card.</summary>
public sealed class ArtCaptionTests
{
    private static readonly ArtPerson Home = new("Ana", null, "Leões", null);
    private static readonly ArtPerson Away = new("Beto", null, null, null);

    [Fact]
    public void Result_caption_has_score_clubs_footer_link_and_hashtag()
    {
        var card = new ArtCard("Resultado", "Ana x Beto", "Rodada 2", Home, Away, "3 x 1", [], "Liga · T1 · 30/11/2026");
        var text = ArtCaption.Build(ArtKind.Result, card, "Griffy Champions League", "https://griffy.example");

        text.ShouldStartWith("📣 Resultado oficial: Ana x Beto");
        text.ShouldContain("Ana 3 x 1 Beto");
        text.ShouldContain("(Leões x -)");
        text.ShouldContain("Tudo no site: https://griffy.example");
        text.ShouldEndWith("#GriffyChampionsLeague");
        ArtCaption.Build(ArtKind.Result, card, "Griffy Champions League", "https://griffy.example").ShouldBe(text);
    }

    [Fact]
    public void List_caption_writes_each_row_and_no_link_without_a_site()
    {
        var card = new ArtCard("Artilharia", "Artilheiros", "Gols", null, null, null,
            [new ArtRow("1º", Home, "Ana", "5 gols", true), new ArtRow("2º", Away, "Beto", "3 gols", false)], "Rodapé");
        var text = ArtCaption.Build(ArtKind.TopScorers, card, "Liga dos Amigos", null);

        text.ShouldContain("1º Ana — 5 gols");
        text.ShouldContain("2º Beto — 3 gols");
        text.ShouldNotContain("Tudo no site");
        text.ShouldNotContain("Instagram");
        ArtCaption.Build(ArtKind.TopScorers, card, "Liga dos Amigos", null, "griffy.fc").ShouldContain("Siga no Instagram: @griffy.fc");
        text.ShouldEndWith("#LigadosAmigos");
    }

    [Fact]
    public void Double_defeat_score_is_readable_in_text()
    {
        var card = new ArtCard("Resultado", "Ana x Beto", "Rodada 1", Home, Away, "0x3|3x0", [], "Rodapé");
        ArtCaption.Build(ArtKind.Result, card, "Liga", null).ShouldContain("Ana 0x3 / 3x0 Beto");
    }
}
