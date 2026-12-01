using System.Reflection;
using Griffy.Application.Arts;
using SkiaSharp;

namespace Griffy.Infrastructure.Images;

/// <summary>
/// Deterministic art renderer (PROMPT 08): fixed layout, bundled Inter font (OFL), brand colors, PNG output. Long
/// names are shortened with an ellipsis, missing photos show the initials and missing crests are simply omitted.
/// </summary>
public sealed class SkiaArtRenderer : IArtRenderer
{
    private static readonly SKColor Background = SKColor.Parse("#0E1014");
    private static readonly SKColor Panel = SKColor.Parse("#1A1D24");
    private static readonly SKColor Gold = SKColor.Parse("#C9A45C");
    private static readonly SKColor GoldLight = SKColor.Parse("#E3C98F");
    private static readonly SKColor Ivory = SKColor.Parse("#F4EFE6");
    private static readonly SKColor Muted = SKColor.Parse("#9AA0AA");

    private static readonly Lazy<SKTypeface> Regular = new(() => Load("Inter_400Regular.ttf"));
    private static readonly Lazy<SKTypeface> Bold = new(() => Load("Inter_700Bold.ttf"));
    private static readonly Lazy<SKTypeface> Black = new(() => Load("Inter_800ExtraBold.ttf"));

    private static SKTypeface Load(string file)
    {
        var name = typeof(SkiaArtRenderer).Assembly.GetManifestResourceNames().Single(n => n.EndsWith(file, StringComparison.Ordinal));
        using var stream = typeof(SkiaArtRenderer).Assembly.GetManifestResourceStream(name)!;
        return SKTypeface.FromStream(stream) ?? throw new InvalidOperationException($"Fonte {file} inválida.");
    }

    public byte[] Render(ArtCard card, ArtFormat format, ArtBrand? brand = null)
    {
        brand ??= ArtBrand.Default;
        var (width, height) = ArtSizes.Of(format);
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        DrawBackground(canvas, width, height);

        var scale = format == ArtFormat.OpenGraph ? 0.7f : 1f;
        var margin = 72 * scale;
        float y = margin;

        // Header: league and kicker, with the league logo in the top-right corner (when there is one).
        var logoSize = 150 * scale;
        var headerWidth = width - (2 * margin);
        if (Decode(brand.Logo) is { } logo)
        {
            using (logo)
            {
                var box = new SKRect(width - margin - logoSize, margin - (24 * scale), width - margin, margin - (24 * scale) + logoSize);
                canvas.DrawImage(logo, Contain(logo, box), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                headerWidth -= logoSize + (24 * scale);
            }
        }

        Text(canvas, brand.LeagueName.ToUpperInvariant(), margin, y + (28 * scale), 26 * scale, Bold.Value, Gold, headerWidth, spacing: 6 * scale);
        y += 70 * scale;
        Text(canvas, card.Kicker.ToUpperInvariant(), margin, y + (30 * scale), 30 * scale, Bold.Value, GoldLight, headerWidth, spacing: 4 * scale);
        y += 80 * scale;
        Text(canvas, card.Title, margin, y + (64 * scale), 72 * scale, Black.Value, Ivory, width - (2 * margin));
        y += 100 * scale;
        Text(canvas, card.Subtitle, margin, y + (32 * scale), 34 * scale, Regular.Value, Muted, width - (2 * margin));
        y += 80 * scale;

        if (card.Home is not null || card.Away is not null)
        {
            y = DrawVersus(canvas, card, width, y, scale, format) + (40 * scale);
        }

        if (card.Rows.Count > 0)
        {
            DrawRows(canvas, card.Rows.Take(ArtSizes.Rows(format)).ToList(), margin, y, width - (2 * margin), height - y - (140 * scale), scale);
        }

        // Footer
        using (var line = new SKPaint { Color = Gold.WithAlpha(120), StrokeWidth = 2, IsAntialias = true })
        {
            canvas.DrawLine(margin, height - (110 * scale), width - margin, height - (110 * scale), line);
        }

        var footerWidth = width - (2 * margin);
        if (brand.Instagram is { } instagram)
        {
            var handle = $"@{instagram}";
            using var handleFont = new SKFont(Bold.Value, 28 * scale);
            footerWidth -= handleFont.MeasureText(handle) + (32 * scale);
            RightText(canvas, handle, width - margin, height - (60 * scale), 28 * scale, Bold.Value, Gold);
        }

        Text(canvas, card.Footer, margin, height - (60 * scale), 28 * scale, Regular.Value, Muted, footerWidth);

        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static void DrawBackground(SKCanvas canvas, int width, int height)
    {
        canvas.Clear(Background);
        using var glow = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateRadialGradient(new SKPoint(width * 0.15f, height * 0.05f), Math.Max(width, height) * 0.9f,
                [Gold.WithAlpha(70), Background.WithAlpha(0)], SKShaderTileMode.Clamp),
        };
        canvas.DrawRect(0, 0, width, height, glow);
        using var border = new SKPaint { Color = Gold.WithAlpha(160), Style = SKPaintStyle.Stroke, StrokeWidth = 6, IsAntialias = true };
        canvas.DrawRoundRect(18, 18, width - 36, height - 36, 36, 36, border);
    }

    private static float DrawVersus(SKCanvas canvas, ArtCard card, int width, float top, float scale, ArtFormat format)
    {
        var radius = (format == ArtFormat.Story ? 150 : 120) * scale;
        var centerY = top + radius + (10 * scale);
        var leftX = width * 0.25f;
        var rightX = width * 0.75f;
        var nameWidth = width * 0.42f;

        if (card.Home is { } home)
        {
            Avatar(canvas, home, leftX, centerY, radius);
            CenteredText(canvas, home.Name, leftX, centerY + radius + (60 * scale), 40 * scale, Bold.Value, Ivory, nameWidth);
            if (home.Club is { } club)
            {
                CenteredText(canvas, club, leftX, centerY + radius + (105 * scale), 28 * scale, Regular.Value, Muted, nameWidth);
            }
        }

        if (card.Away is { } away)
        {
            Avatar(canvas, away, rightX, centerY, radius);
            CenteredText(canvas, away.Name, rightX, centerY + radius + (60 * scale), 40 * scale, Bold.Value, Ivory, nameWidth);
            if (away.Club is { } club)
            {
                CenteredText(canvas, club, rightX, centerY + radius + (105 * scale), 28 * scale, Regular.Value, Muted, nameWidth);
            }
        }

        if (card.Center is { } center)
        {
            CenteredText(canvas, center, width / 2f, centerY + (30 * scale), (center.Length > 6 ? 64 : 96) * scale, Black.Value, Gold, width * 0.3f);
        }

        return centerY + radius + (120 * scale);
    }

    private static void Avatar(SKCanvas canvas, ArtPerson person, float cx, float cy, float radius)
    {
        using var ring = new SKPaint { Color = Gold, Style = SKPaintStyle.Stroke, StrokeWidth = 6, IsAntialias = true };
        using var fill = new SKPaint { Color = Panel, IsAntialias = true };
        canvas.DrawCircle(cx, cy, radius, fill);
        if (Decode(person.Photo) is { } photo)
        {
            using (photo)
            {
                canvas.Save();
                using var clip = new SKRoundRect(new SKRect(cx - radius, cy - radius, cx + radius, cy + radius), radius);
                canvas.ClipRoundRect(clip, antialias: true);
                canvas.DrawImage(photo, Cover(photo, new SKRect(cx - radius, cy - radius, cx + radius, cy + radius)), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                canvas.Restore();
            }
        }
        else
        {
            CenteredText(canvas, Initials(person.Name), cx, cy + (radius * 0.3f), radius * 0.8f, Bold.Value, GoldLight, radius * 1.8f);
        }

        canvas.DrawCircle(cx, cy, radius, ring);

        if (Decode(person.Crest) is { } crest)
        {
            using (crest)
            {
                var r = radius * 0.38f;
                var crestCenter = new SKPoint(cx + (radius * 0.72f), cy + (radius * 0.72f));
                canvas.DrawCircle(crestCenter, r, fill);
                canvas.DrawCircle(crestCenter, r, ring);
                canvas.DrawImage(crest, Contain(crest, new SKRect(crestCenter.X - (r * 0.75f), crestCenter.Y - (r * 0.75f), crestCenter.X + (r * 0.75f), crestCenter.Y + (r * 0.75f))), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            }
        }
    }

    private static void DrawRows(SKCanvas canvas, List<ArtRow> rows, float left, float top, float width, float available, float scale)
    {
        var rowHeight = Math.Min(96 * scale, available / Math.Max(1, rows.Count));
        using var panel = new SKPaint { Color = Panel.WithAlpha(220), IsAntialias = true };
        using var highlight = new SKPaint { Color = Gold.WithAlpha(60), IsAntialias = true };
        var font = Math.Min(38 * scale, rowHeight * 0.42f);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var y = top + (i * rowHeight);
            canvas.DrawRoundRect(left, y + 4, width, rowHeight - 8, 18, 18, row.Highlight ? highlight : panel);
            var baseline = y + (rowHeight / 2) + (font * 0.36f);
            Text(canvas, row.Label, left + 24, baseline, font, Bold.Value, row.Highlight ? Gold : Muted, 90 * scale);
            var x = string.IsNullOrEmpty(row.Label) ? left + 24 : left + (110 * scale);
            if (row.Person is { } person)
            {
                var r = (rowHeight - 24) / 2;
                Avatar(canvas, person, x + r, y + (rowHeight / 2), r);
                x += (2 * r) + 24;
            }

            // The value (right) keeps its full width up to 55% of the row; the text (left) takes the rest, never overlapping.
            using var valueFont = new SKFont(Black.Value, font);
            var value = Fit(row.Value, valueFont, width * 0.55f);
            var valueWidth = string.IsNullOrEmpty(value) ? 0 : valueFont.MeasureText(value) + (32 * scale);
            Text(canvas, row.Text, x, baseline, font, Bold.Value, Ivory, left + width - 24 - valueWidth - x);
            RightText(canvas, value, left + width - 24, baseline, font, Black.Value, row.Highlight ? Gold : Ivory);
        }
    }

    private static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));

    private static SKImage? Decode(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            return SKImage.FromEncodedData(bytes);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static SKRect Cover(SKImage image, SKRect target)
    {
        var s = Math.Max(target.Width / image.Width, target.Height / image.Height);
        var w = image.Width * s;
        var h = image.Height * s;
        return new SKRect(target.MidX - (w / 2), target.MidY - (h / 2), target.MidX + (w / 2), target.MidY + (h / 2));
    }

    private static SKRect Contain(SKImage image, SKRect target)
    {
        var s = Math.Min(target.Width / image.Width, target.Height / image.Height);
        var w = image.Width * s;
        var h = image.Height * s;
        return new SKRect(target.MidX - (w / 2), target.MidY - (h / 2), target.MidX + (w / 2), target.MidY + (h / 2));
    }

    /// <summary>Shortens the text with an ellipsis until it fits the width (long names never overflow).</summary>
    public static string Fit(string text, SKFont font, float maxWidth)
    {
        if (font.MeasureText(text) <= maxWidth)
        {
            return text;
        }

        var value = text;
        while (value.Length > 1 && font.MeasureText(value + "…") > maxWidth)
        {
            value = value[..^1];
        }

        return value.TrimEnd() + "…";
    }

    private static void Text(SKCanvas canvas, string text, float x, float y, float size, SKTypeface face, SKColor color, float maxWidth, float spacing = 0)
    {
        using var font = new SKFont(face, size);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        var fitted = Fit(text, font, maxWidth - (spacing * text.Length));
        if (spacing == 0)
        {
            canvas.DrawText(fitted, x, y, SKTextAlign.Left, font, paint);
            return;
        }

        foreach (var c in fitted)
        {
            var s = c.ToString();
            canvas.DrawText(s, x, y, SKTextAlign.Left, font, paint);
            x += font.MeasureText(s) + spacing;
        }
    }

    private static void CenteredText(SKCanvas canvas, string text, float cx, float y, float size, SKTypeface face, SKColor color, float maxWidth)
    {
        using var font = new SKFont(face, size);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawText(Fit(text, font, maxWidth), cx, y, SKTextAlign.Center, font, paint);
    }

    private static void RightText(SKCanvas canvas, string text, float right, float y, float size, SKTypeface face, SKColor color)
    {
        using var font = new SKFont(face, size);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawText(text, right, y, SKTextAlign.Right, font, paint);
    }
}
