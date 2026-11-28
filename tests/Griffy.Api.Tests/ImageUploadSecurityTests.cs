using System.Text;
using Griffy.Application.Assets;
using Griffy.Domain.Assets;
using Griffy.Domain.Common;
using Griffy.Infrastructure.Images;
using Shouldly;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace Griffy.Api.Tests;

/// <summary>D10 upload controls: allowed formats by signature, SVG forbidden, limits, re-encoding without metadata.</summary>
public sealed class ImageUploadSecurityTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly ImageSharpProcessor _processor = new();

    private static byte[] Png(int width, int height)
    {
        using var image = new Image<Rgba32>(width, height, new Rgba32(201, 164, 92));
        using var stream = new MemoryStream();
        image.Save(stream, new PngEncoder());
        return stream.ToArray();
    }

    private static byte[] JpegWithGps()
    {
        using var image = new Image<Rgba32>(64, 64, new Rgba32(14, 15, 18));
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.GPSLatitudeRef, "S");
        exif.SetValue(ExifTag.Artist, "private-person");
        image.Metadata.ExifProfile = exif;
        using var stream = new MemoryStream();
        image.Save(stream, new JpegEncoder());
        return stream.ToArray();
    }

    private Task<ProcessedImage> Process(byte[] bytes) => _processor.ProcessAsync(new MemoryStream(bytes), AssetKind.ParticipantPhoto, Ct);

    [Fact]
    public async Task Valid_png_is_reencoded_as_webp()
    {
        var result = await Process(Png(800, 400));
        result.ContentType.ShouldBe("image/webp");
        ImageSharpProcessor.HasAllowedSignature(result.Content).ShouldBeTrue();
        result.Width.ShouldBe(ImageLimits.MaxOutputDimension);
        result.Height.ShouldBe(256);
        result.Sha256.Length.ShouldBe(64);
    }

    [Fact]
    public async Task Exif_and_gps_metadata_are_removed()
    {
        var original = JpegWithGps();
        using (var source = Image.Load(original))
        {
            source.Metadata.ExifProfile.ShouldNotBeNull();
            source.Metadata.ExifProfile.TryGetValue(ExifTag.Artist, out var artist).ShouldBeTrue();
            artist!.Value.ShouldBe("private-person");
        }

        var result = await Process(original);

        using var decoded = Image.Load(result.Content);
        (decoded.Metadata.ExifProfile is null || decoded.Metadata.ExifProfile.Values.Count == 0).ShouldBeTrue();
        decoded.Metadata.XmpProfile.ShouldBeNull();
        decoded.Metadata.IccProfile.ShouldBeNull();
    }

    [Fact]
    public async Task Svg_is_rejected()
    {
        var svg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"><script>alert(1)</script></svg>");
        var ex = await Should.ThrowAsync<DomainValidationException>(() => Process(svg));
        ex.Errors["file"].ShouldContain("Formato não suportado. Envie PNG, JPEG ou WebP.");
    }

    [Fact]
    public async Task Html_disguised_as_png_is_rejected()
    {
        // A ".png" upload whose content is HTML: the extension is never trusted.
        var html = Encoding.UTF8.GetBytes("<html><script>alert(document.cookie)</script></html>");
        await Should.ThrowAsync<DomainValidationException>(() => Process(html));
    }

    [Fact]
    public async Task Gif_is_rejected()
    {
        var gif = "GIF89a"u8.ToArray().Concat(new byte[64]).ToArray();
        await Should.ThrowAsync<DomainValidationException>(() => Process(gif));
    }

    [Fact]
    public async Task Png_signature_with_garbage_content_is_rejected()
    {
        var fake = Png(32, 32).Take(8).Concat(Encoding.ASCII.GetBytes(new string('A', 200))).ToArray();
        var ex = await Should.ThrowAsync<DomainValidationException>(() => Process(fake));
        ex.Errors["file"].ShouldContain("Arquivo de imagem inválido ou corrompido.");
    }

    [Fact]
    public async Task Files_over_the_size_limit_are_rejected()
    {
        var big = Png(32, 32).Concat(new byte[ImageLimits.MaxUploadBytes]).ToArray();
        var ex = await Should.ThrowAsync<DomainValidationException>(() => Process(big));
        ex.Errors["file"].Single().ShouldStartWith("Arquivo muito grande");
    }

    [Theory]
    [InlineData(5000, 20)]
    [InlineData(20, 5000)]
    public async Task Images_over_the_dimension_limit_are_rejected(int width, int height)
    {
        var ex = await Should.ThrowAsync<DomainValidationException>(() => Process(Png(width, height)));
        ex.Errors["file"].Single().ShouldStartWith("Imagem muito grande");
    }

    [Fact]
    public async Task Tiny_images_are_rejected()
    {
        var ex = await Should.ThrowAsync<DomainValidationException>(() => Process(Png(8, 8)));
        ex.Errors["file"].Single().ShouldStartWith("Imagem muito pequena");
    }

    [Fact]
    public async Task Empty_files_are_rejected() =>
        await Should.ThrowAsync<DomainValidationException>(() => Process([]));
}
