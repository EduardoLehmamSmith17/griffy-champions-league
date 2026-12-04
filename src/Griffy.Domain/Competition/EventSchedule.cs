using Griffy.Domain.Common;

namespace Griffy.Domain.Competition;

/// <summary>D16: how the championship is played over time. Any modality can use either type.</summary>
public enum EventType
{
    /// <summary>Matches on different days (the MVP 1 way; default of every existing championship).</summary>
    MultiDay = 0,

    /// <summary>"Tiro curto": starts and ends on the same day, with a short break between matches.</summary>
    ShortTournament = 1,
}

/// <summary>
/// D16 schedule parameters, frozen with the season. Defaults come from D16: 5 minutes of tolerance, at most 10 minutes
/// between matches in a short tournament and players registered up to 2 hours before each match of their team.
/// </summary>
public sealed record ScheduleSettings(
    int ToleranceMinutes = ScheduleSettings.DefaultToleranceMinutes,
    int MaxIntervalMinutes = ScheduleSettings.DefaultMaxIntervalMinutes,
    int MatchMinutes = ScheduleSettings.DefaultMatchMinutes,
    int RosterDeadlineHours = ScheduleSettings.DefaultRosterDeadlineHours,
    int CheckInMinutes = 0,
    bool CompetitorResults = false)
{
    /// <summary>D18 default when the organizer turns check-in on (decision of 03/12/2026).</summary>
    public const int DefaultCheckInMinutes = 60;

    public const int DefaultToleranceMinutes = 5;
    public const int DefaultMaxIntervalMinutes = 10;

    /// <summary>
    /// Interval between matches, from one kick-off to the next with the match included (decided on 03/12/2026). Plans
    /// the short tournament grid and the calendar.
    /// </summary>
    public const int DefaultMatchMinutes = 20;
    public const int DefaultRosterDeadlineHours = 2;

    public static ScheduleSettings Default { get; } = new();

    public bool IsDefault => this == Default;

    public ScheduleSettings Normalize(Validator v)
    {
        v.Require(ToleranceMinutes is >= 0 and <= 120, "schedule.toleranceMinutes", "Tolerância deve ser de 0 a 120 minutos.");
        v.Require(MaxIntervalMinutes is >= 0 and <= 60, "schedule.maxIntervalMinutes", "Intervalo máximo deve ser de 0 a 60 minutos.");
        v.Require(MatchMinutes is >= 5 and <= 180, "schedule.matchMinutes", "Intervalo entre partidas deve ser de 5 a 180 minutos.");
        v.Require(RosterDeadlineHours is >= 0 and <= 168, "schedule.rosterDeadlineHours", "Prazo de inscrição deve ser de 0 a 168 horas antes do jogo.");
        v.Require(CheckInMinutes == 0 || CheckInMinutes is >= 5 and <= 240, "schedule.checkInMinutes", "Check-in deve abrir de 5 a 240 minutos antes (ou ficar desligado).");
        return this;
    }

    /// <summary>D18: check-in is open from kick-off minus the window until kick-off plus the tolerance.</summary>
    public bool CheckInOpen(DateTimeOffset kickOff, DateTimeOffset at) =>
        CheckInMinutes > 0 && at >= kickOff.AddMinutes(-CheckInMinutes) && at <= kickOff.AddMinutes(ToleranceMinutes);
}

/// <summary>Official time zone of the league (PRD: America/Sao_Paulo). Times are stored in UTC.</summary>
public static class LeagueTime
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>A wall-clock time typed by the organizer (São Paulo) as an instant, in UTC (how it is stored).</summary>
    public static DateTimeOffset FromLocal(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, Zone.GetUtcOffset(unspecified)).ToUniversalTime();
    }

    public static DateTime ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone).DateTime;
}
