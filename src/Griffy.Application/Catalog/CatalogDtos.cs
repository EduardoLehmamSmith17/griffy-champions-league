using Griffy.Domain.Catalog;

namespace Griffy.Application.Catalog;

public sealed record PlatformDto(Guid Id, string Code, string Name, bool IsActive);

public sealed record PlatformInput(string Code, string Name, bool IsActive = true);

public sealed record CompatibilityGroupDto(string Name, IReadOnlyList<Guid> PlatformIds);

public sealed record GameVersionDto(
    Guid Id,
    string Name,
    string ShortName,
    int ReleaseYear,
    GameVersionStatus Status,
    IReadOnlyList<CompatibilityGroupDto> CompatibilityGroups);

public sealed record GameVersionInput(
    string Name,
    string ShortName,
    int ReleaseYear,
    GameVersionStatus Status,
    IReadOnlyList<CompatibilityGroupDto>? CompatibilityGroups);

public sealed record ClubEditionDto(
    Guid Id,
    Guid GameVersionId,
    int StarsTenths,
    int? Attack,
    int? Midfield,
    int? Defence,
    int? Overall,
    string Source,
    DateOnly CollectedAt,
    bool IsActive);

public sealed record ClubDto(
    Guid Id,
    string Name,
    string? ShortName,
    string? Country,
    string? League,
    ClubType Type,
    string PrimaryColor,
    string? SecondaryColor,
    string? CrestUrl,
    bool IsActive,
    IReadOnlyList<ClubEditionDto> Editions);

public sealed record ClubInput(
    string Name,
    string? ShortName,
    string? Country,
    string? League,
    ClubType Type,
    string PrimaryColor,
    string? SecondaryColor,
    bool IsActive = true)
{
    public ClubData ToData() => new(Name, ShortName, Country, League, Type, PrimaryColor, SecondaryColor);
}

public sealed record ClubEditionInput(
    int StarsTenths,
    int? Attack,
    int? Midfield,
    int? Defence,
    int? Overall,
    string Source,
    DateOnly CollectedAt,
    bool IsActive = true)
{
    public ClubEditionData ToData() => new(StarsTenths, Attack, Midfield, Defence, Overall, Source, CollectedAt, IsActive);
}
