namespace Griffy.Application.Publishing;

/// <summary>
/// Public read model of participant profiles. Contract: packages/contracts (participants schema) and
/// fixtures/participants.example.json. Built from an allow-list: only fields declared here can ever be published.
/// Never contains: full name, admin notes, status (DP-15), identities without consent (DP-10), demo participants.
/// </summary>
public sealed record PublicParticipants(int SchemaVersion, DateTimeOffset GeneratedAt, IReadOnlyList<PublicParticipant> Participants)
{
    public const int CurrentSchemaVersion = 1;
    public const string Key = "participants.json";
}

public sealed record PublicParticipant(
    Guid Id,
    string DisplayName,
    string? PhotoPath,
    IReadOnlyList<PublicPlatform> Platforms,
    IReadOnlyList<PublicIdentity> Identities,
    PublicClubBadge? Club,
    bool Archived,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<PublicUltimateTeam>? UltimateTeams = null);

/// <summary>D13: the player's Ultimate Team per game version (left out of the JSON when the player has none).</summary>
public sealed record PublicUltimateTeam(string GameVersion, string Name, string? CrestPath);

public sealed record PublicPlatform(string Code, string Name);

public sealed record PublicIdentity(string Kind, string Value);
