using Griffy.Domain.Competition;
using Griffy.Domain.Competition.Engine;
using Griffy.Domain.Teams;

namespace Griffy.Application.Competitions;

public sealed record SeasonSummaryDto(
    Guid Id,
    string Name,
    string Edition,
    Guid GameVersionId,
    string GameVersionName,
    SeasonStatus Status,
    bool IsDemo,
    int Registrations,
    DateTimeOffset? FrozenAt,
    bool IsArchived,
    Modality Modality = Modality.RealClubs,
    EventType EventType = EventType.MultiDay,
    Guid EventId = default,
    CompetitionRole Role = CompetitionRole.Main);

public sealed record RegistrationDto(Guid ParticipantId, Guid PlatformId, Guid? ClubEditionId);

public sealed record PlatformMergeDto(IReadOnlyList<Guid> PlatformIds, string PublicReason);

public sealed record DivisionDto(
    Guid Id,
    string Name,
    int Order,
    DivisionConfig Config,
    IReadOnlyList<RegistrationDto> Registrations,
    IReadOnlyList<PlatformMergeDto> PlatformMerges);

public sealed record SeasonDto(
    Guid Id,
    string Name,
    string Edition,
    Guid GameVersionId,
    string? Description,
    DateOnly? StartDate,
    DateOnly? EndDate,
    SeasonStatus Status,
    bool IsDemo,
    ScoringRules Rules,
    IReadOnlyList<DivisionDto> Divisions,
    DateTimeOffset? FrozenAt,
    string? FrozenConfigHash,
    Guid? ClonedFromSeasonId,
    CompetitionCategory Category,
    DateTimeOffset? FinishedAt,
    Modality Modality = Modality.RealClubs,
    SquadRules? SquadRules = null,
    EventType EventType = EventType.MultiDay,
    ScheduleSettings? Schedule = null,
    ClubsRules? ClubsRules = null,
    Guid EventId = default,
    CompetitionRole Role = CompetitionRole.Main,
    bool KeepActiveUntilFinished = false);

public sealed record DivisionInput(Guid? Id, string Name, DivisionConfig Config);

public sealed record SeasonInput(
    string Name,
    string Edition,
    Guid GameVersionId,
    string? Description,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsDemo,
    ScoringRules? Rules,
    IReadOnlyList<DivisionInput>? Divisions,
    CompetitionCategory Category = CompetitionCategory.Main,
    Modality Modality = Modality.RealClubs,
    SquadRules? SquadRules = null,
    EventType EventType = EventType.MultiDay,
    ScheduleSettings? Schedule = null,
    ClubsRules? ClubsRules = null,
    bool KeepActiveUntilFinished = false)
{
    public SeasonData ToData(ScoringRules fallbackRules) => new(
        Name, Edition, GameVersionId, Description, StartDate, EndDate, IsDemo, Rules ?? fallbackRules,
        Divisions?.Select(d => new DivisionData(d.Id, d.Name, d.Config)).ToList(), Category, Modality, SquadRules, EventType, Schedule, ClubsRules,
        KeepActiveUntilFinished);
}

public sealed record CloneInput(string Name, string Edition, Guid? GameVersionId, bool IncludeRegistrations);

public sealed record TemplateDto(Guid Id, string Name, ScoringRules Rules, IReadOnlyList<TemplateDivision> Divisions, DateTimeOffset CreatedAt, bool IsArchived);

public sealed record FromTemplateInput(Guid TemplateId, string Name, string Edition, Guid GameVersionId);

public sealed record PlatformCountDto(string Platform, int Entrants);

public sealed record PoolPreviewDto(IReadOnlyList<string> Platforms, int Entrants, IReadOnlyList<int> GroupSizes);

public sealed record ClubPoolPreviewDto(int Guaranteed, int? CutoffStarsTenths, int CutoffBandSize, int CutoffSlots);

public sealed record DivisionPreviewDto(
    Guid DivisionId,
    string Name,
    int Entrants,
    IReadOnlyList<PlatformCountDto> Platforms,
    IReadOnlyList<PoolPreviewDto> Pools,
    int GroupStageMatches,
    int KnockoutQualifiers,
    int KnockoutMatches,
    int Byes,
    ClubPoolPreviewDto? ClubPool,
    IReadOnlyList<string> Issues,
    Prize? Prize = null);

public sealed record SeasonPreviewDto(bool CanFreeze, IReadOnlyList<DivisionPreviewDto> Divisions);
