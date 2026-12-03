using System.Globalization;
using System.Text;

namespace Griffy.Application.Publishing;

/// <summary>One match in a calendar file.</summary>
public sealed record IcsEvent(Guid Id, DateTimeOffset Start, int Minutes, string Summary, string Description);

/// <summary>
/// D18: iCalendar (RFC 5545) files published with the site. Text values are escaped (backslash, semicolon, comma and
/// line breaks), so a name can never add properties or events; lines are folded at 75 octets with CRLF.
/// </summary>
public static class IcsCalendar
{
    public const string ContentType = "text/calendar; charset=utf-8";

    public static string Build(string name, IEnumerable<IcsEvent> events, DateTimeOffset stamp)
    {
        var b = new StringBuilder();
        Line(b, "BEGIN:VCALENDAR");
        Line(b, "VERSION:2.0");
        Line(b, "PRODID:-//Griffy Champions League//Calendario//PT-BR");
        Line(b, "CALSCALE:GREGORIAN");
        Line(b, "METHOD:PUBLISH");
        Line(b, $"X-WR-CALNAME:{Escape(name)}");
        Line(b, "X-WR-TIMEZONE:America/Sao_Paulo");
        foreach (var e in events.OrderBy(e => e.Start).ThenBy(e => e.Id))
        {
            Line(b, "BEGIN:VEVENT");
            Line(b, $"UID:{e.Id:N}@griffy-champions-league");
            Line(b, $"DTSTAMP:{Utc(stamp)}");
            Line(b, $"DTSTART:{Utc(e.Start)}");
            Line(b, $"DTEND:{Utc(e.Start.AddMinutes(e.Minutes))}");
            Line(b, $"SUMMARY:{Escape(e.Summary)}");
            Line(b, $"DESCRIPTION:{Escape(e.Description)}");
            Line(b, "END:VEVENT");
        }

        Line(b, "END:VCALENDAR");
        return b.ToString();
    }

    /// <summary>The content without DTSTAMP lines: two publications of the same schedule are the same file.</summary>
    public static string StableContent(string ics) =>
        string.Join("\r\n", ics.Split("\r\n").Where(l => !l.StartsWith("DTSTAMP:", StringComparison.Ordinal)));

    public static string Escape(string text) => text
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace(";", "\\;", StringComparison.Ordinal)
        .Replace(",", "\\,", StringComparison.Ordinal)
        .Replace("\r\n", "\\n", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal)
        .Replace("\r", "\\n", StringComparison.Ordinal);

    private static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    /// <summary>Folds at 75 octets (UTF-8) without splitting a character; continuation lines start with a space.</summary>
    private static void Line(StringBuilder b, string content)
    {
        var octets = 0;
        var limit = 75;
        foreach (var rune in content.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (octets + size > limit)
            {
                b.Append("\r\n ");
                octets = 0;
                limit = 74; // the leading space counts
            }

            b.Append(rune);
            octets += size;
        }

        b.Append("\r\n");
    }
}
