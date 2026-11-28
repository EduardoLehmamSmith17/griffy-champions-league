using Griffy.Domain.Common;

namespace Griffy.Domain.Catalog;

public enum GameVersionStatus
{
    Active = 0,
    Legacy = 1,
}

/// <summary>An EA SPORTS FC edition (D4). Every championship belongs to exactly one version.</summary>
public sealed class GameVersion
{
    private readonly List<PlatformCompatibilityGroup> _compatibilityGroups = [];

    private GameVersion()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string ShortName { get; private set; } = string.Empty;

    public int ReleaseYear { get; private set; }

    public GameVersionStatus Status { get; private set; }

    public IReadOnlyList<PlatformCompatibilityGroup> CompatibilityGroups => _compatibilityGroups;

    public static GameVersion Create(string name, string shortName, int releaseYear, GameVersionStatus status)
    {
        var version = new GameVersion { Id = Guid.CreateVersion7() };
        version.Update(name, shortName, releaseYear, status);
        return version;
    }

    public void Update(string name, string shortName, int releaseYear, GameVersionStatus status)
    {
        var v = new Validator();
        var normalizedName = v.Text(name, "name", "Nome", 1, 80);
        var normalizedShort = v.Text(shortName, "shortName", "Nome curto", 1, 20);
        v.Require(releaseYear is >= 2000 and <= 2100, "releaseYear", "Ano deve estar entre 2000 e 2100.");
        v.Require(Enum.IsDefined(status), "status", "Status inválido.");
        v.ThrowIfInvalid();

        Name = normalizedName;
        ShortName = normalizedShort;
        ReleaseYear = releaseYear;
        Status = status;
    }

    /// <summary>
    /// Replaces the compatibility groups. A platform belongs to at most one group per version;
    /// a platform without a group only plays against itself.
    /// </summary>
    public void ReplaceCompatibilityGroups(IEnumerable<(string Name, IReadOnlyCollection<Guid> PlatformIds)> groups)
    {
        var v = new Validator();
        var list = groups.ToList();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenPlatforms = new HashSet<Guid>();
        var result = new List<PlatformCompatibilityGroup>();

        for (var i = 0; i < list.Count; i++)
        {
            var (groupName, platformIds) = list[i];
            var field = $"compatibilityGroups[{i}]";
            var name = v.Text(groupName, $"{field}.name", "Nome do grupo", 1, 60);
            v.Require(seenNames.Add(name), $"{field}.name", "Nome de grupo repetido.");
            var distinct = platformIds.Distinct().ToList();
            v.Require(distinct.Count >= 2, $"{field}.platformIds", "Um grupo precisa de pelo menos 2 plataformas.");
            foreach (var platformId in distinct)
            {
                v.Require(seenPlatforms.Add(platformId), $"{field}.platformIds", "Uma plataforma só pode estar em um grupo por versão.");
            }

            result.Add(new PlatformCompatibilityGroup(Id, name, distinct));
        }

        v.ThrowIfInvalid();
        _compatibilityGroups.Clear();
        _compatibilityGroups.AddRange(result);
    }
}

public sealed class PlatformCompatibilityGroup
{
    private PlatformCompatibilityGroup()
    {
    }

    internal PlatformCompatibilityGroup(Guid gameVersionId, string name, IReadOnlyCollection<Guid> platformIds)
    {
        Id = Guid.CreateVersion7();
        GameVersionId = gameVersionId;
        Name = name;
        PlatformIds = [.. platformIds];
    }

    public Guid Id { get; private set; }

    public Guid GameVersionId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public List<Guid> PlatformIds { get; private set; } = [];
}
