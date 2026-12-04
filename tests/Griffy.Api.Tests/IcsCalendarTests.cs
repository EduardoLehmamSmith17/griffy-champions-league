using System.Text;
using Griffy.Application.Publishing;
using Shouldly;

namespace Griffy.Api.Tests;

/// <summary>M3 (D18): published .ics files are valid RFC 5545 and names cannot inject properties or events.</summary>
public sealed class IcsCalendarTests
{
    private static readonly DateTimeOffset Stamp = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Calendar_is_valid_icalendar_with_crlf_and_utc_times()
    {
        var start = new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.FromHours(-3));
        var ics = IcsCalendar.Build("Liga · 1", [new IcsEvent(Guid.Parse("01938000-0000-7000-8000-000000000001"), start, 20, "Ana x Bia", "Rodada 1")], Stamp);

        ics.ShouldStartWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n");
        ics.ShouldEndWith("END:VCALENDAR\r\n");
        ics.Replace("\r\n", string.Empty, StringComparison.Ordinal).ShouldNotContain("\n");
        ics.ShouldContain("DTSTART:20261205T230000Z\r\n");
        ics.ShouldContain("DTEND:20261205T232000Z\r\n");
        ics.ShouldContain("UID:0193800000007000800000000000001@griffy-champions-league\r\n".Replace("0193800000007000800000000000001", "01938000000070008000000000000001", StringComparison.Ordinal));
        ics.Split("BEGIN:VEVENT").Length.ShouldBe(2);
    }

    [Fact]
    public void Names_are_escaped_so_they_cannot_add_lines_or_events()
    {
        var evil = "Ana\r\nEND:VEVENT\r\nBEGIN:VEVENT;x,y\\";
        var ics = IcsCalendar.Build(evil, [new IcsEvent(Guid.CreateVersion7(), Stamp, 20, evil, evil)], Stamp);

        ics.Split("\r\n").Count(l => l == "BEGIN:VEVENT").ShouldBe(1);
        ics.Split("\r\n").Count(l => l == "END:VEVENT").ShouldBe(1);
        ics.ShouldContain(@"SUMMARY:Ana\nEND:VEVENT\nBEGIN:VEVENT\;x\,y\\");
    }

    [Fact]
    public void Long_lines_are_folded_at_75_octets_without_splitting_characters()
    {
        var name = string.Concat(Enumerable.Repeat("Ação ", 40));
        var ics = IcsCalendar.Build(name, [], Stamp);

        foreach (var line in ics.Split("\r\n"))
        {
            Encoding.UTF8.GetByteCount(line).ShouldBeLessThanOrEqualTo(75);
        }

        var unfolded = ics.Replace("\r\n ", string.Empty, StringComparison.Ordinal);
        unfolded.ShouldContain($"X-WR-CALNAME:{name}\r\n");
    }

    [Fact]
    public void Stable_content_ignores_the_stamp()
    {
        var e = new IcsEvent(Guid.CreateVersion7(), Stamp, 20, "A x B", "R1");
        IcsCalendar.StableContent(IcsCalendar.Build("L", [e], Stamp))
            .ShouldBe(IcsCalendar.StableContent(IcsCalendar.Build("L", [e], Stamp.AddDays(1))));
    }
}
