using Griffy.Domain.Common;

namespace Griffy.Domain.Participants;

/// <summary>
/// D13: the Ultimate Team of a player in one game version (optional, at most one per version). Name and crest are
/// public; without a crest the site shows a monogram. The crest goes through the safe upload flow (D10).
/// </summary>
public sealed class UltimateTeam
{
    public const int MaxNameLength = 40;

    private UltimateTeam()
    {
    }

    public Guid Id { get; private set; }

    public Guid ParticipantId { get; private set; }

    public Guid GameVersionId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public Guid? CrestAssetId { get; private set; }

    public static UltimateTeam Create(Guid participantId, Guid gameVersionId, string name)
    {
        var team = new UltimateTeam { Id = Guid.CreateVersion7(), ParticipantId = participantId, GameVersionId = gameVersionId };
        team.Rename(name);
        return team;
    }

    /// <summary>R6: unifying two records of the same person moves the team to the record that stays.</summary>
    public void MoveTo(Guid participantId) => ParticipantId = participantId;

    public void Rename(string name)
    {
        var v = new Validator();
        var value = v.Text(name, "name", "Nome do time", 2, MaxNameLength);
        v.ThrowIfInvalid();
        Name = value;
    }

    public void SetCrest(Guid? assetId) => CrestAssetId = assetId;
}
