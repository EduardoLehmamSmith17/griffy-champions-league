using Griffy.Application.Arts;
using Griffy.Infrastructure.Images;
using Shouldly;
using SkiaSharp;

namespace Griffy.Api.Tests;

/// <summary>PROMPT 08: deterministic arts in every format, robust to long names, missing photos and crests.</summary>
public sealed class ArtRendererTests
{
    private static readonly SkiaArtRenderer Renderer = new();

    private static ArtCard Card(string name, byte[]? photo = null, byte[]? crest = null) => new(
        "Resultado",
        $"{name} x Adversário",
        "Grupo A · rodada 1",
        new ArtPerson(name, photo, "Clube com um nome muito, muito comprido mesmo", crest),
        new ArtPerson("Adversário", null, null, null),
        "2 x 1",
        [new ArtRow("1º", new ArtPerson(name, photo, null, crest), name, "12 pts", true)],
        "Liga · Temporada 1 · 30/11/2026");

    [Theory]
    [InlineData(ArtFormat.Square, 1080, 1080)]
    [InlineData(ArtFormat.Story, 1080, 1920)]
    [InlineData(ArtFormat.OpenGraph, 1200, 630)]
    public void Renders_png_in_each_format(ArtFormat format, int width, int height)
    {
        var bytes = Renderer.Render(Card("Jogador"), format);
        using var image = SKBitmap.Decode(bytes);
        (image.Width, image.Height).ShouldBe((width, height));
    }

    [Fact]
    public void Same_card_gives_the_same_image()
    {
        Renderer.Render(Card("Jogador"), ArtFormat.Square).ShouldBe(Renderer.Render(Card("Jogador"), ArtFormat.Square));
    }

    [Fact]
    public void Long_names_are_shortened_to_fit()
    {
        using var font = new SKFont(SKTypeface.Default, 40);
        var fitted = SkiaArtRenderer.Fit(new string('W', 200), font, 300);
        fitted.ShouldEndWith("…");
        font.MeasureText(fitted).ShouldBeLessThanOrEqualTo(300);
        Renderer.Render(Card(new string('N', 120)), ArtFormat.Story).Length.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Missing_or_broken_photos_and_crests_never_break_the_art()
    {
        Renderer.Render(Card("Sem Foto"), ArtFormat.Square).Length.ShouldBeGreaterThan(0);
        Renderer.Render(Card("Foto Quebrada", photo: [1, 2, 3], crest: [9, 9]), ArtFormat.Square).Length.ShouldBeGreaterThan(0);
    }
}
